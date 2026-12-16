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
    private const double NguongQuaNhiet = 10;
    private const byte Qos0 = MqttMsgBase.QOS_LEVEL_AT_MOST_ONCE;
    private const byte Qos1 = MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE;
    private readonly Dispatcher dispatcher;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly CancellationTokenSource dung = new();
    private PhienMay? phienHienTai;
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

    public async Task<MayBan[]?> LayDanhSachMay()
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/may-ban");
            return await GoiApi<MayBan[]>(request);
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            if (!daDong)
                OnNotice?.Invoke(MoTaLoi(ex));
            return null;
        }
    }

    public void ChonMay(string maMay)
    {
        if (daDong || phienHienTai?.Ma == maMay)
            return;

        var phienCu = phienHienTai;
        var phien = new PhienMay(maMay);
        phienHienTai = phien;
        // Phiên MQTT sạch sẽ bỏ đăng ký cũ khi đóng kết nối.
        phienCu?.Mqtt.Stop();
        phien.Mqtt.TrangThaiThayDoi += (daNoi, tin) => TrenGiaoDien(phien, () =>
        {
            OnMqttStatusChanged?.Invoke(daNoi, tin);
            if (daNoi)
            {
                _ = TaiTrangThai(phien);
                _ = TaiLichSuCanhBao();
            }
        });
        phien.Mqtt.NhanGoi += (topic, bytes) => TrenGiaoDien(phien, () => NhanGoiMqtt(phien, topic, bytes));
        OnMqttStatusChanged?.Invoke(false, "Đang kết nối MQTT…");
        phien.Mqtt.Start();
        _ = TaiTrangThai(phien);
        _ = TaiLichSuCanhBao();
    }

    public void Stop()
    {
        daDong = true;
        phienHienTai?.Mqtt.Stop();
        dung.Cancel();
        http.Dispose();
        NhanVienHienTai = null;
    }

    public async Task TaiLichSu(DateTime ngay)
    {
        if (phienHienTai is not { } phien)
            return;

        var lanTai = ++phien.LanTaiGiaoDich;
        var ngayTim = ngay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{phien.DuongDanApi}/giao-dich?ngay={ngayTim}");
            var giaoDich = await GoiApi<GiaoDich[]>(request);
            if (LaPhienHienTai(phien) && lanTai == phien.LanTaiGiaoDich)
                OnHistoryUpdated?.Invoke(giaoDich);
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            if (LaPhienHienTai(phien) && lanTai == phien.LanTaiGiaoDich)
                OnNotice?.Invoke(MoTaLoi(ex));
        }
    }

    private async Task TaiTrangThai(PhienMay phien)
    {
        var lanTai = ++phien.LanTaiTrangThai;
        var phienBan = phien.PhienBanMqtt;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{phien.DuongDanApi}/trang-thai");
            var may = await GoiApi<TrangThaiMay>(request);
            // Phản hồi HTTP đến muộn không ghi đè gói MQTT mới hơn.
            if (LaPhienHienTai(phien) && lanTai == phien.LanTaiTrangThai && phienBan == phien.PhienBanMqtt)
                CapNhatTrangThai(phien, may);
        }
        catch (Exception ex) when (LaLoiApi(ex))
        {
            if (LaPhienHienTai(phien) && lanTai == phien.LanTaiTrangThai && phienBan == phien.PhienBanMqtt)
                OnNotice?.Invoke(MoTaLoi(ex));
        }
    }

    public async Task TaiLichSuCanhBao()
    {
        if (phienHienTai is not { } phien)
            return;

        phien.CanTaiCanhBao = true;
        if (phien.DangTaiCanhBao)
            return;

        phien.DangTaiCanhBao = true;
        try
        {
            // Gộp các yêu cầu đến trong lúc đang tải thành một lượt tiếp theo.
            while (phien.CanTaiCanhBao && LaPhienHienTai(phien))
            {
                phien.CanTaiCanhBao = false;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, $"{phien.DuongDanApi}/canh-bao");
                    var lichSu = await GoiApi<CanhBao[]>(request);
                    if (!LaPhienHienTai(phien))
                        return;
                    foreach (var item in lichSu)
                        phien.CanhBao[item.Id] = item;
                    PhatDanhSachCanhBao(phien);
                }
                catch (Exception ex) when (LaLoiApi(ex))
                {
                    if (LaPhienHienTai(phien))
                        OnNotice?.Invoke(MoTaLoi(ex));
                }
            }
        }
        finally
        {
            phien.DangTaiCanhBao = false;
        }
    }

    public void GuiLenh(string hanhDong, string? maKhay)
    {
        if (NhanVienHienTai is not { } nhanVien || phienHienTai is not { } phien)
            return;

        var lenh = new LenhAdmin(hanhDong, maKhay, nhanVien.Id);
        var daGui = phien.Mqtt.Gui($"admin/{phien.Ma}/command", lenh, Qos1);
        OnNotice?.Invoke(daGui is null ? "MQTT chưa kết nối, chưa gửi được lệnh." : $"Đã gửi lệnh {hanhDong}.");
    }

    private void NhanGoiMqtt(PhienMay phien, string topic, byte[] bytes)
    {
        try
        {
            if (topic == phien.TopicTrangThai)
            {
                var may = JsonSerializer.Deserialize<TrangThaiMay>(bytes);
                if (may is not null)
                    CapNhatTrangThai(phien, may, tuMqtt: true);
            }
            else if (topic == phien.TopicCanhBao)
            {
                var item = JsonSerializer.Deserialize<CanhBao>(bytes);
                if (item is { Id: > 0 } && phien.CanhBao.TryAdd(item.Id, item))
                {
                    PhatDanhSachCanhBao(phien);
                    OnNotice?.Invoke($"{item.MucDo} · {item.NoiDung}");
                }
            }
        }
        catch (JsonException)
        {
            OnNotice?.Invoke("Bỏ qua gói MQTT sai định dạng.");
        }
    }

    private void CapNhatTrangThai(PhienMay phien, TrangThaiMay may, bool tuMqtt = false)
    {
        if (may.MaMay != phien.Ma || may.Khay is null || may.Khay.Any(khay => khay is null))
            return;

        if (tuMqtt)
            phien.PhienBanMqtt++;
        var cu = phien.TrangThaiCuoi;
        phien.TrangThaiCuoi = may;
        OnDataUpdated?.Invoke(may);

        var tinhTrangDaDoi = cu is not null && (cu.NhietDo != may.NhietDo || cu.Khay.Length != may.Khay.Length ||
            may.Khay.Any(khay => !cu.Khay.Any(truoc => truoc.Ma == khay.Ma &&
                truoc.TonKho == khay.TonKho && truoc.BiKet == khay.BiKet)));
        // Cảnh báo quá nhiệt có thể đến muộn sau khi Device nối lại.
        var canDoiChieuNhiet = tuMqtt && may.NhietDo <= NguongQuaNhiet &&
            phien.CanhBao.Values.Any(item => item.Loai == "OVERHEAT" && !item.DaXuLy);
        if (tinhTrangDaDoi || canDoiChieuNhiet)
        {
            _ = TaiLichSuCanhBao();
        }
    }

    private void PhatDanhSachCanhBao(PhienMay phien) =>
        OnAlertsUpdated?.Invoke(phien.CanhBao.Values.OrderByDescending(item => item.Id).ToArray());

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

    private bool LaPhienHienTai(PhienMay phien) => !daDong && ReferenceEquals(phienHienTai, phien);

    private void TrenGiaoDien(PhienMay phien, Action action) => dispatcher.BeginInvoke(() =>
    {
        if (LaPhienHienTai(phien))
            action();
    });

    private sealed class PhienMay
    {
        public string Ma { get; }
        public string DuongDanApi { get; }
        public string TopicTrangThai { get; }
        public string TopicCanhBao { get; }
        public KetNoiMqtt Mqtt { get; }
        public Dictionary<int, CanhBao> CanhBao { get; } = new();
        public TrangThaiMay? TrangThaiCuoi { get; set; }
        public int PhienBanMqtt { get; set; }
        public int LanTaiTrangThai { get; set; }
        public int LanTaiGiaoDich { get; set; }
        public bool DangTaiCanhBao { get; set; }
        public bool CanTaiCanhBao { get; set; }

        public PhienMay(string ma)
        {
            Ma = ma;
            DuongDanApi = $"api/may-ban/{Uri.EscapeDataString(ma)}";
            TopicTrangThai = $"server/{ma}/status";
            TopicCanhBao = $"server/{ma}/alert";
            Mqtt = new KetNoiMqtt("VA", [TopicTrangThai, TopicCanhBao], [Qos0, Qos1]);
        }
    }

    private sealed record LoiApi(string ThongBao);
}
