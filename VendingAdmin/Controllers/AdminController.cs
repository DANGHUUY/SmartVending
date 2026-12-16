using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows.Threading;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingAdmin.Models;
using VendingDesktop;

namespace VendingAdmin.Controllers;

internal sealed class AdminController
{
    private const string MaMay = "SVM01";
    private const string TopicTrangThai = $"server/{MaMay}/status";
    private const string TopicCanhBao = $"server/{MaMay}/alert";
    private const double NguongQuaNhiet = 10;
    private const byte Qos0 = MqttMsgBase.QOS_LEVEL_AT_MOST_ONCE;
    private const byte Qos1 = MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE;
    private readonly KetNoiMqtt mqtt = new("VA", [TopicTrangThai, TopicCanhBao], [Qos0, Qos1]);
    private readonly Dispatcher dispatcher;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly CancellationTokenSource dung = new();
    private readonly Dictionary<int, CanhBao> canhBao = new();
    private TrangThaiMay? trangThaiCuoi;
    private int phienBanMqtt;
    private int lanTaiTrangThai;
    private bool dangTaiCanhBao;
    private bool canTaiCanhBao;
    private bool daDong;

    public static NhanVien? NhanVienHienTai { get; private set; }

    public event Action<TrangThaiMay>? OnDataUpdated;
    public event Action<IReadOnlyList<CanhBao>>? OnAlertsUpdated;
    public event Action<IReadOnlyList<GiaoDich>>? OnHistoryUpdated;
    public event Action<bool, string>? OnMqttStatusChanged;
    public event Action<string>? OnNotice;

    public AdminController(Dispatcher dispatcher)
    {
        this.dispatcher = dispatcher;
        var diaChi = Environment.GetEnvironmentVariable("Api__BaseUrl") ?? "http://localhost:5000";
        if (Uri.TryCreate(diaChi.TrimEnd('/') + "/", UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            http.BaseAddress = uri;

        mqtt.TrangThaiThayDoi += (daNoi, tin) => TrenGiaoDien(() =>
        {
            OnMqttStatusChanged?.Invoke(daNoi, tin);
            if (daNoi)
                _ = TaiTrangThai();
        });
        mqtt.NhanGoi += (topic, bytes) => TrenGiaoDien(() => NhanGoiMqtt(topic, bytes));
    }

    public async Task<string?> DangNhap(string tenDangNhap, string matKhau)
    {
        if (string.IsNullOrWhiteSpace(tenDangNhap) || string.IsNullOrWhiteSpace(matKhau))
            return "Nhập tên đăng nhập và mật khẩu.";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/dang-nhap")
            {
                Content = JsonContent.Create(new { tenDangNhap, matKhau })
            };
            NhanVienHienTai = await GoiApi<NhanVien>(request);
            return null;
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            return MoTaLoi(ex);
        }
    }

    public void Start()
    {
        mqtt.Start();
        _ = TaiTrangThai();
        _ = TaiLichSuCanhBao();
    }

    public void Stop()
    {
        daDong = true;
        mqtt.Stop();
        dung.Cancel();
        http.Dispose();
        NhanVienHienTai = null;
    }

    public async Task TaiLichSu(DateTime ngay)
    {
        var ngayTim = ngay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/may-ban/{MaMay}/giao-dich?ngay={ngayTim}");
            var giaoDich = await GoiApi<GiaoDich[]>(request);
            if (!daDong)
                OnHistoryUpdated?.Invoke(giaoDich);
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            if (!daDong)
                OnNotice?.Invoke(MoTaLoi(ex));
        }
    }

    private async Task TaiTrangThai()
    {
        var lanTai = ++lanTaiTrangThai;
        var phienBan = phienBanMqtt;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/may-ban/{MaMay}/trang-thai");
            var may = await GoiApi<TrangThaiMay>(request);
            // Phản hồi HTTP đến muộn không ghi đè gói MQTT mới hơn.
            if (!daDong && lanTai == lanTaiTrangThai && phienBan == phienBanMqtt)
                CapNhatTrangThai(may);
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            if (!daDong)
                OnNotice?.Invoke(MoTaLoi(ex));
        }
    }

    public async Task TaiLichSuCanhBao()
    {
        canTaiCanhBao = true;
        if (dangTaiCanhBao)
            return;

        dangTaiCanhBao = true;
        try
        {
            // Gộp các yêu cầu đến trong lúc đang tải thành một lượt tiếp theo.
            while (canTaiCanhBao && !daDong)
            {
                canTaiCanhBao = false;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, $"api/may-ban/{MaMay}/canh-bao");
                    var lichSu = await GoiApi<CanhBao[]>(request);
                    if (daDong)
                        return;
                    foreach (var item in lichSu)
                        canhBao[item.Id] = item;
                    PhatDanhSachCanhBao();
                }
                catch (Exception ex) when (LaLoiApi(ex))
                {
                    if (!daDong)
                        OnNotice?.Invoke(MoTaLoi(ex));
                }
            }
        }
        finally
        {
            dangTaiCanhBao = false;
        }
    }

    public void GuiLenh(string hanhDong, string? maKhay)
    {
        if (NhanVienHienTai is not { } nhanVien)
            return;

        var lenh = new LenhAdmin(hanhDong, maKhay, nhanVien.Id);
        var daGui = mqtt.Gui($"admin/{MaMay}/command", lenh, Qos1);
        OnNotice?.Invoke(daGui is null ? "MQTT chưa kết nối, chưa gửi được lệnh." : $"Đã gửi lệnh {hanhDong}.");
    }

    private void NhanGoiMqtt(string topic, byte[] bytes)
    {
        try
        {
            switch (topic)
            {
                case TopicTrangThai:
                    var may = JsonSerializer.Deserialize<TrangThaiMay>(bytes);
                    if (may is not null)
                        CapNhatTrangThai(may, tuMqtt: true);
                    break;
                case TopicCanhBao:
                    var item = JsonSerializer.Deserialize<CanhBao>(bytes);
                    if (item is { Id: > 0 } && canhBao.TryAdd(item.Id, item))
                    {
                        PhatDanhSachCanhBao();
                        OnNotice?.Invoke($"{item.MucDo} · {item.NoiDung}");
                    }
                    break;
            }
        }
        catch (JsonException)
        {
            OnNotice?.Invoke("Bỏ qua gói MQTT sai định dạng.");
        }
    }

    private void CapNhatTrangThai(TrangThaiMay may, bool tuMqtt = false)
    {
        if (may.MaMay != MaMay || may.Khay is null || may.Khay.Any(khay => khay is null))
            return;

        if (tuMqtt)
            phienBanMqtt++;
        var cu = trangThaiCuoi;
        trangThaiCuoi = may;
        OnDataUpdated?.Invoke(may);

        var tinhTrangDaDoi = cu is not null && (cu.NhietDo != may.NhietDo || cu.Khay.Length != may.Khay.Length ||
            may.Khay.Any(khay => !cu.Khay.Any(truoc => truoc.Ma == khay.Ma &&
                truoc.TonKho == khay.TonKho && truoc.BiKet == khay.BiKet)));
        // Cảnh báo quá nhiệt có thể đến muộn sau khi Device nối lại.
        var canDoiChieuNhiet = tuMqtt && may.NhietDo <= NguongQuaNhiet &&
            canhBao.Values.Any(item => item.Loai == "OVERHEAT" && !item.DaXuLy);
        if (tinhTrangDaDoi || canDoiChieuNhiet)
        {
            _ = TaiLichSuCanhBao();
        }
    }

    private void PhatDanhSachCanhBao() =>
        OnAlertsUpdated?.Invoke(canhBao.Values.OrderByDescending(item => item.Id).ToArray());

    private async Task<T> GoiApi<T>(HttpRequestMessage request) where T : class
    {
        if (http.BaseAddress is null)
            throw new InvalidOperationException("Địa chỉ API không hợp lệ. Kiểm tra Api__BaseUrl.");

        using var phanHoi = await http.SendAsync(request, dung.Token);
        if (!phanHoi.IsSuccessStatusCode)
        {
            LoiApi? loi = null;
            try { loi = await phanHoi.Content.ReadFromJsonAsync<LoiApi>(dung.Token); }
            catch (Exception ex) when (ex is JsonException or NotSupportedException) { }
            throw new HttpRequestException(loi?.ThongBao ?? $"API trả HTTP {(int)phanHoi.StatusCode}.", null, phanHoi.StatusCode);
        }

        return await phanHoi.Content.ReadFromJsonAsync<T>(dung.Token)
            ?? throw new InvalidOperationException("API trả dữ liệu rỗng.");
    }

    private static bool LaLoiApi(Exception ex) => ex is HttpRequestException or OperationCanceledException
        or JsonException or InvalidOperationException or NotSupportedException;

    private static string MoTaLoi(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: null } => "Không kết nối được với API.",
        OperationCanceledException => "Yêu cầu API đã hết thời gian chờ hoặc bị hủy.",
        JsonException => "API trả JSON sai định dạng.",
        _ => ex.Message
    };

    private void TrenGiaoDien(Action action) => dispatcher.BeginInvoke(() =>
    {
        if (!daDong)
            action();
    });

    private sealed record LoiApi(string ThongBao);
}
