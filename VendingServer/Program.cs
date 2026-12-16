using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using uPLibrary.Networking.M2Mqtt;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingServer.Api;
using VendingServer.Controllers;
using VendingServer.Data;

namespace VendingServer;

internal static class Program
{
    private const string BrokerMacDinh = "broker.hivemq.com";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static HashSet<string> maMayHopLe = new(StringComparer.Ordinal);
    private static long soGoiBiBoQua;

    private static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var builder = WebApplication.CreateBuilder(args);
        var broker = builder.Configuration["Mqtt:Host"] ?? BrokerMacDinh;
        var port = builder.Configuration.GetValue("Mqtt:Port", MqttSettings.MQTT_BROKER_DEFAULT_PORT);
        Database.ChuoiKetNoi = builder.Configuration.GetConnectionString("SmartVending") ?? Database.KetNoiMacDinh;
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

        var app = builder.Build();
        app.Urls.Add("http://0.0.0.0:5000");
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseCors();
        ApiEndpoints.Map(app);

        var loiSql = false;
        try
        {
            TaiDanhSachMaMay();
        }
        catch (Exception ex)
        {
            loiSql = true;
            Console.Error.WriteLine($"Lỗi SQL khi nạp danh sách máy: {ex.Message}. Sẽ thử ở lượt tiếp theo.");
        }

        using var dung = new CancellationTokenSource();
        var mqtt = Task.Run(() => ChayMqtt(broker, port, dung.Token));
        var offline = ChayKiemTraOffline(dung.Token, loiSql);
        var thongKe = ChayThongKeGoiBiBoQua(dung.Token);

        try
        {
            await app.RunAsync();
        }
        finally
        {
            await dung.CancelAsync();
            try
            {
                await Task.WhenAll(mqtt, offline, thongKe);
            }
            catch (OperationCanceledException) when (dung.IsCancellationRequested)
            {
                // Dừng các vòng lặp khi tắt Server.
            }
        }
    }

    private static void Client_MqttMsgPublishReceived(object sender, MqttMsgPublishEventArgs e)
    {
        if (!ReferenceEquals(sender, BaseController.Client))
            return;

        try
        {
            string topic = e.Topic;
            int viTri = topic.IndexOf('/');
            if (viTri <= 0)
            {
                Interlocked.Increment(ref soGoiBiBoQua);
                return;
            }

            string role = topic[..viTri];
            topic = topic[(viTri + 1)..];
            var tachMaMay = topic.IndexOf('/');
            if (role is not ("device" or "admin") || tachMaMay <= 0 || tachMaMay == topic.Length - 1 ||
                topic.IndexOf('/', tachMaMay + 1) >= 0 || !Volatile.Read(ref maMayHopLe).Contains(topic[..tachMaMay]))
            {
                Interlocked.Increment(ref soGoiBiBoQua);
                return;
            }

            string json = Utf8.GetString(e.Message);

            BaseController? controller = null;
            switch (role)
            {
                case "device":
                    controller = new DeviceController();
                    break;
                case "admin":
                    controller = new AdminController();
                    break;
            }

            controller?.ProcessReceivedData(topic, json);
            if (controller is not null)
                Console.WriteLine($"Đã xử lý {e.Topic}.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or DecoderFallbackException or MayKhongTonTaiException)
        {
            Console.Error.WriteLine($"Bỏ qua gói {e.Topic}: {ex.Message}");
        }
        catch (SqlException ex)
        {
            Console.Error.WriteLine($"Lỗi SQL khi xử lý {e.Topic}: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Lỗi khi xử lý {e.Topic}: {ex.Message}");
        }
    }

    private static async Task ChayMqtt(string broker, int port, CancellationToken dung)
    {
        var topics = new[] { "device/+/#", "admin/+/#" };
        byte[] qos = [MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE, MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE];

        while (!dung.IsCancellationRequested)
        {
            MqttClient? client = null;
            try
            {
                client = new MqttClient(broker, port, false, null, null, MqttSslProtocols.None);
                var daNgat = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var daSubscribe = new TaskCompletionSource<MqttMsgSubscribedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

                client.MqttMsgPublishReceived += Client_MqttMsgPublishReceived;
                client.ConnectionClosed += (_, _) => daNgat.TrySetResult();
                client.MqttMsgSubscribed += (_, e) => daSubscribe.TrySetResult(e);

                string clientId = $"VendingServer_{Guid.NewGuid():N}"[..23];
                var maKetNoi = client.Connect(clientId, null, null, cleanSession: true, keepAlivePeriod: 10);
                if (maKetNoi != MqttMsgConnack.CONN_ACCEPTED)
                    throw new IOException($"Broker từ chối kết nối (mã {maKetNoi}).");

                BaseController.Client = client;
                var maSubscribe = client.Subscribe(topics, qos);
                var xacNhan = await daSubscribe.Task.WaitAsync(TimeSpan.FromSeconds(6), dung);
                if (xacNhan.MessageId != maSubscribe || !xacNhan.GrantedQoSLevels.SequenceEqual(qos))
                    throw new IOException("Broker không cấp đủ QoS cho hai topic.");

                Console.WriteLine($"MQTT đã kết nối {broker}:{port} và subscribe {string.Join(", ", topics)}.");
                // Gửi trạng thái mới nhất sau khi kết nối lại.
                try
                {
                    lock (BaseController.KhoaDuLieu)
                        PublishStatusCacMay();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Lỗi SQL khi đọc trạng thái ban đầu: {ex.Message}");
                }

                await daNgat.Task.WaitAsync(dung);
                Console.Error.WriteLine("MQTT mất kết nối. Sẽ thử kết nối lại sau 3 giây.");
            }
            catch (OperationCanceledException) when (dung.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Lỗi kết nối MQTT {broker}:{port}: {ex.GetBaseException().Message}. Sẽ thử lại sau 3 giây.");
            }
            finally
            {
                BaseController.Client = null;
                if (client?.IsConnected == true)
                {
                    try
                    {
                        client.Disconnect();
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Lỗi đóng MQTT: {ex.Message}");
                    }
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(3), dung);
        }
    }

    private static async Task ChayKiemTraOffline(CancellationToken dung, bool loiSql)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(dung))
        {
            try
            {
                lock (BaseController.KhoaDuLieu)
                {
                    using var ketQua = Database.QueryProc("dbo.sp_DanhDauOffline");
                    var danhSach = ketQua.Tables[0].AsEnumerable().Select(row => row.Field<string>("Ma")!).ToArray();
                    foreach (var maMay in danhSach)
                    {
                        BaseController.PublishStatus(maMay);
                        Console.WriteLine($"Máy {maMay} chuyển sang OFFLINE.");
                    }

                    TaiDanhSachMaMay();
                    if (loiSql)
                    {
                        PublishStatusCacMay(danhSach);
                        loiSql = false;
                        Console.WriteLine("SQL đã kết nối lại.");
                    }
                }
            }
            catch (Exception ex)
            {
                loiSql = true;
                Console.Error.WriteLine($"Lỗi SQL khi kiểm tra OFFLINE: {ex.Message}. Sẽ thử ở lượt tiếp theo.");
            }
        }
    }

    private static void TaiDanhSachMaMay()
    {
        using var cacMay = Database.QueryProc("dbo.sp_LayDanhSachMayBan");
        var danhSachMoi = cacMay.Tables[0].AsEnumerable().Select(row => row.Field<string>("Ma")!)
            .ToHashSet(StringComparer.Ordinal);
        // Thay cả tập sau khi đọc thành công, không sửa tập đang được đọc.
        Volatile.Write(ref maMayHopLe, danhSachMoi);
    }

    private static async Task ChayThongKeGoiBiBoQua(CancellationToken dung)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (await timer.WaitForNextTickAsync(dung))
        {
            var soGoi = Interlocked.Exchange(ref soGoiBiBoQua, 0);
            if (soGoi > 0)
                Console.WriteLine($"Đã bỏ qua {soGoi} gói không thuộc hệ thống.");
        }
    }

    private static void PublishStatusCacMay(string[]? daGui = null)
    {
        foreach (var maMay in Volatile.Read(ref maMayHopLe))
        {
            if (daGui?.Contains(maMay) != true)
                BaseController.PublishStatus(maMay);
        }
    }
}
