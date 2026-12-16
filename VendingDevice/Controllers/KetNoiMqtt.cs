using System.IO;
using System.Text.Json;
using uPLibrary.Networking.M2Mqtt;
using uPLibrary.Networking.M2Mqtt.Messages;

namespace VendingDesktop;

internal readonly record struct LanGuiMqtt(int Phien, ushort MaGoi);

internal sealed class KetNoiMqtt(string tienTo, string[] topics, byte[] qos)
{
    private readonly string host = Environment.GetEnvironmentVariable("Mqtt__Host") ?? "broker.hivemq.com";
    private readonly int port = int.TryParse(Environment.GetEnvironmentVariable("Mqtt__Port"), out var cong)
        && cong is > 0 and <= 65535 ? cong : 1883;
    private readonly CancellationTokenSource dung = new();
    private readonly object khoa = new();
    private MqttClient? client;
    private Task? congViec;
    private int phien;

    public event Action<bool, string>? TrangThaiThayDoi;
    public event Action<string, byte[]>? NhanGoi;
    public event Action<LanGuiMqtt, bool>? XacNhanGui;

    public void Start() => congViec ??= Task.Run(ChayAsync);

    public void Stop() => dung.Cancel();

    public LanGuiMqtt? Gui<T>(string topic, T goi, byte mucQos)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(goi);
        lock (khoa)
        {
            if (client?.IsConnected != true)
                return null;

            try
            {
                return new LanGuiMqtt(phien, client.Publish(topic, bytes, mucQos, retain: false));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Lỗi gửi MQTT: {ex.GetBaseException().Message}");
                return null;
            }
        }
    }

    private async Task ChayAsync()
    {
        var token = dung.Token;
        var soLan = 0;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var lan = ++soLan;
                MqttClient? ketNoi = null;
                try
                {
                    ketNoi = new MqttClient(host, port, false, null, null, MqttSslProtocols.None);
                    var daNgat = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var daDangKy = new TaskCompletionSource<MqttMsgSubscribedEventArgs>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

                    ketNoi.ConnectionClosed += (_, _) => daNgat.TrySetResult();
                    ketNoi.MqttMsgSubscribed += (_, e) => daDangKy.TrySetResult(e);
                    ketNoi.MqttMsgPublishReceived += (_, e) => NhanGoi?.Invoke(e.Topic, e.Message);
                    ketNoi.MqttMsgPublished += (_, e) => XacNhanGui?.Invoke(new LanGuiMqtt(lan, e.MessageId), e.IsPublished);

                    var maClient = $"{tienTo}{Guid.NewGuid():N}"[..23];
                    var maKetNoi = ketNoi.Connect(maClient, null, null, cleanSession: true, keepAlivePeriod: 10);
                    if (maKetNoi != MqttMsgConnack.CONN_ACCEPTED)
                        throw new IOException($"Broker từ chối kết nối (mã {maKetNoi}).");

                    var maDangKy = ketNoi.Subscribe(topics, qos);
                    var xacNhan = await daDangKy.Task.WaitAsync(TimeSpan.FromSeconds(6), token);
                    if (xacNhan.MessageId != maDangKy || !xacNhan.GrantedQoSLevels.SequenceEqual(qos))
                        throw new IOException("Broker chưa xác nhận đăng ký đúng QoS.");

                    lock (khoa)
                    {
                        client = ketNoi;
                        phien = lan;
                    }

                    TrangThaiThayDoi?.Invoke(true, $"MQTT đã kết nối {host}:{port}");
                    await daNgat.Task.WaitAsync(token);
                    TrangThaiThayDoi?.Invoke(false, "MQTT mất kết nối. Đang thử lại…");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    TrangThaiThayDoi?.Invoke(false, $"MQTT chưa kết nối: {ex.GetBaseException().Message}");
                }
                finally
                {
                    lock (khoa)
                        client = null;

                    if (ketNoi?.IsConnected == true)
                    {
                        try { ketNoi.Disconnect(); }
                        catch (Exception ex) { Console.Error.WriteLine($"Lỗi đóng MQTT: {ex.Message}"); }
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(3), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Cửa sổ đã đóng.
        }
    }
}
