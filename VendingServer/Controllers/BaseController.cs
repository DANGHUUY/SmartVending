using System.Diagnostics.CodeAnalysis;
using System.Text.Encodings.Web;
using System.Text.Json;
using uPLibrary.Networking.M2Mqtt;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingServer.Data;
using VendingServer.Models;

namespace VendingServer.Controllers;

internal abstract class BaseController
{
    private static readonly JsonSerializerOptions JsonMqtt = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal static volatile MqttClient? Client;
    // Giữ thứ tự cập nhật và publish khi timer chạy cùng MQTT.
    internal static readonly object KhoaDuLieu = new();

    public void ProcessReceivedData(string topic, string json)
    {
        var viTri = topic.IndexOf('/');
        YeuCau(viTri > 0 && viTri < topic.Length - 1 && topic.IndexOf('/', viTri + 1) < 0,
            "Topic phải có mã máy và loại gói.");

        var maMay = topic[..viTri];
        lock (KhoaDuLieu)
        {
            var may = LayMay(maMay);
            if (maMay != may.MaMay)
                throw new MayKhongTonTaiException();

            ProcessReceivedDataCore(may, topic[(viTri + 1)..], json);
        }
    }

    protected abstract void ProcessReceivedDataCore(TrangThaiMay may, string loai, string json);

    protected static T DocJson<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json) ?? throw new JsonException("Gói JSON rỗng.");

    protected static void YeuCau([DoesNotReturnIf(false)] bool hopLe, string thongBao)
    {
        if (!hopLe)
            throw new InvalidDataException(thongBao);
    }

    internal static TrangThaiMay LayMay(string maMay)
    {
        if (string.IsNullOrWhiteSpace(maMay) || maMay.Length > 20)
            throw new MayKhongTonTaiException();

        return Database.LayTrangThaiMay(maMay) ?? throw new MayKhongTonTaiException();
    }

    internal static void PublishStatus(string maMay)
    {
        var trangThai = Database.LayTrangThaiMay(maMay);
        if (trangThai is not null)
            Publish($"server/{maMay}/status", trangThai, MqttMsgBase.QOS_LEVEL_AT_MOST_ONCE);
    }

    protected static bool Publish(string topic, object payload, byte qos)
    {
        var client = Client;
        if (client?.IsConnected != true)
        {
            Console.Error.WriteLine($"MQTT đã ngắt kết nối, chưa gửi được {topic}.");
            return false;
        }

        try
        {
            client.Publish(topic, JsonSerializer.SerializeToUtf8Bytes(payload, JsonMqtt), qos, retain: false);
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Lỗi MQTT khi gửi {topic}: {ex.Message}");
            return false;
        }
    }
}

internal sealed class MayKhongTonTaiException() : Exception("Mã máy không tồn tại.");
