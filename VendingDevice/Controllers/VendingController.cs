using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingDesktop;
using VendingDevice.Models;

namespace VendingDevice.Controllers;

internal sealed class VendingController
{
    private const double NhietDoMacDinh = 5.5;
    private const double NguongQuaNhiet = 10;
    private const int NguongSapHet = 2;
    private const byte Qos0 = MqttMsgBase.QOS_LEVEL_AT_MOST_ONCE;
    private const byte Qos1 = MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE;

    private readonly string maMay;
    private readonly string topicLenh;
    private readonly TepTrangThai tepTrangThai;
    private readonly Dispatcher dispatcher;
    private readonly DispatcherTimer timer;
    private readonly KetNoiMqtt mqtt;
    private readonly Queue<GoiCho> goiCho = new();
    private LanGuiMqtt? dangGui;
    private KhayHang? khayDaChon;
    private string? maGiaoDich;
    private DateTime giayTaoMaCuoi;
    private double nhietDo = NhietDoMacDinh;
    private bool dangNha;
    private bool daDong;
    private int soGoiDaGui;
    private string? loiLuu;
    private string thongDiep = "Xin mời chọn đồ uống.";
    private TinHieuQuang camBien = TinHieuQuang.Cho;

    public IReadOnlyList<KhayHang> Khay { get; } =
    [
        new("A1", "Coca-Cola Lon 320ml", 12000, 6, "#ef4444"),
        new("A2", "Pepsi Chanh 320ml", 12000, 5, "#2563eb"),
        new("A3", "Nước Aquafina 500ml", 8000, 8, "#0284c7"),
        new("A4", "Trà Xanh Không Độ", 10000, 2, "#16a34a"),
        new("B1", "Sting Dâu 330ml", 12000, 4, "#e11d48"),
        new("B2", "Trà Ô Long TEA+", 11000, 5, "#d97706"),
        new("B3", "Nước Revive 500ml", 10000, 0, "#0d9488"),
        new("B4", "Cà Phê Highlands Lon", 15000, 3, "#78350f")
    ];

    public event Action<HienThiThietBi>? OnDataUpdated;
    public event Action<bool, string>? OnMqttStatusChanged;

    public VendingController(Dispatcher dispatcher, string maMay)
    {
        this.dispatcher = dispatcher;
        this.maMay = maMay;
        topicLenh = $"server/{maMay}/command";
        mqtt = new KetNoiMqtt("VD", [topicLenh], [Qos1]);
        tepTrangThai = new TepTrangThai(maMay);
        DocTrangThai();
        timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => DongBo();
        mqtt.TrangThaiThayDoi += (daNoi, tin) => TrenGiaoDien(() =>
        {
            OnMqttStatusChanged?.Invoke(daNoi, tin);
            if (daNoi)
                DongBo();
            else
                dangGui = null;
        });
        mqtt.NhanGoi += (topic, bytes) => TrenGiaoDien(() => NhanLenh(topic, bytes));
        mqtt.XacNhanGui += (lanGui, thanhCong) => TrenGiaoDien(() => NhanXacNhan(lanGui, thanhCong));
    }

    public void Start()
    {
        PhatTrangThai();
        mqtt.Start();
        timer.Start();
    }

    public void Stop()
    {
        daDong = true;
        timer.Stop();
        mqtt.Stop();
    }

    public void ChonKhay(KhayHang khay)
    {
        if (dangNha || !khay.CoTheMua)
            return;

        khayDaChon = khay;
        maGiaoDich = TaoMaGiaoDich();
        camBien = TinHieuQuang.Cho;
        thongDiep = $"Đã chọn khay {khay.Ma}. Chờ thanh toán.";
        PhatTrangThai();
    }

    private string TaoMaGiaoDich()
    {
        var hienTai = DateTime.Now;
        var giay = hienTai.AddTicks(-hienTai.Ticks % TimeSpan.TicksPerSecond);
        giayTaoMaCuoi = giay > giayTaoMaCuoi ? giay : giayTaoMaCuoi.AddSeconds(1);
        return "TX" + maMay + giayTaoMaCuoi.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    }

    public void HuyMua()
    {
        if (dangNha || khayDaChon is null)
            return;

        XoaDonCho();
        camBien = TinHieuQuang.Cho;
        thongDiep = "Đã hủy. Xin mời chọn đồ uống.";
        PhatTrangThai();
    }

    public async Task XacNhanThanhToan(string phuongThuc, bool giaLapKet)
    {
        if (dangNha || khayDaChon is not { CoTheMua: true } khay || maGiaoDich is not { } ma ||
            phuongThuc is not ("VietQR" or "MoMo"))
            return;

        dangNha = true;
        camBien = TinHieuQuang.DangKiemTra;
        thongDiep = $"Mô-tơ đang nhả hàng ở khay {khay.Ma}…";
        PhatTrangThai();
        await Task.Delay(TimeSpan.FromSeconds(1));
        if (daDong)
            return;

        dangNha = false;
        XoaDonCho();
        if (giaLapKet)
        {
            DanhDauKet(khay);
            return;
        }

        var tonTruoc = khay.TonKho;
        khay.TonKho--;
        goiCho.Enqueue(new GoiCho(new GoiGiaoDich(ma, maMay, khay.Ma, khay.Gia, phuongThuc, GioHienTai()), null));
        camBien = TinHieuQuang.ThanhCong;
        thongDiep = $"Mời nhận {khay.Ten}. Cảm biến đã xác nhận chai rơi.";

        if (khay.TonKho == 0)
            ThemCanhBao(khay.Ma, "OUT_OF_STOCK", "CRITICAL", $"Khay {khay.Ma} ({khay.Ten}) đã hết hàng.");
        else if (khay.TonKho <= NguongSapHet && tonTruoc > NguongSapHet)
            ThemCanhBao(khay.Ma, "LOW_STOCK", "WARNING", $"Khay {khay.Ma} ({khay.Ten}) còn {khay.TonKho}/{khay.SucChua} chai.");

        LuuTrangThai();
        DongBo();
    }

    public void GiaLapKet(KhayHang khay)
    {
        if (dangNha || khay.BiKet)
            return;

        if (khayDaChon == khay)
            XoaDonCho();
        DanhDauKet(khay);
    }

    public void DoiNhietDo(double nhietMoi)
    {
        if (nhietMoi == nhietDo)
            return;

        var daQuaNhiet = nhietDo > NguongQuaNhiet;
        nhietDo = nhietMoi;
        if (!daQuaNhiet && nhietDo > NguongQuaNhiet)
            ThemCanhBao(null, "OVERHEAT", "CRITICAL", $"Nhiệt độ tủ vượt ngưỡng 10°C ({nhietDo:0.0}°C).");

        LuuTrangThai();
        DongBo();
    }

    private void DanhDauKet(KhayHang khay)
    {
        khay.BiKet = true;
        camBien = TinHieuQuang.Ket;
        thongDiep = $"Kẹt khay {khay.Ma}. Cảm biến không thấy chai rơi.";
        ThemCanhBao(khay.Ma, "JAM", "CRITICAL", $"Kẹt khay {khay.Ma} ({khay.Ten}) - cảm biến quang không xác nhận chai rơi.");
        LuuTrangThai();
        DongBo();
    }

    private void NhanLenh(string topic, byte[] bytes)
    {
        if (topic != topicLenh)
            return;

        LenhThietBi? lenh;
        try { lenh = JsonSerializer.Deserialize<LenhThietBi>(bytes); }
        catch (JsonException) { return; }
        if (lenh is null)
            return;

        switch (lenh.HanhDong)
        {
            case "RESTOCK":
                var canNap = Khay.Where(khay => lenh.MaKhay is null || khay.Ma == lenh.MaKhay).ToArray();
                if (canNap.Length == 0)
                    return;
                foreach (var khay in canNap)
                    khay.TonKho = khay.SucChua;
                thongDiep = lenh.MaKhay is null ? "Đã nạp đầy tất cả các khay." : $"Đã nạp đầy khay {lenh.MaKhay}.";
                break;
            case "RESET_ERROR":
                foreach (var khay in Khay)
                    khay.BiKet = false;
                if (nhietDo > NguongQuaNhiet)
                    nhietDo = NhietDoMacDinh;
                camBien = TinHieuQuang.Cho;
                thongDiep = "Đã reset lỗi. Cảm biến quang sẵn sàng.";
                break;
            default:
                return;
        }

        LuuTrangThai();
        DongBo();
    }

    private void DongBo()
    {
        ThuGuiGoiCho();
        GuiTelemetry();
        PhatTrangThai();
    }

    private void GuiTelemetry()
    {
        var khay = Khay.Select(k => new GoiKhay(k.Ma, k.TonKho, k.SucChua, k.BiKet)).ToArray();
        GuiGoi("telemetry", new GoiTelemetry(maMay, nhietDo, TinhTrangThai(), khay, GioHienTai()), Qos0);
    }

    private void ThuGuiGoiCho()
    {
        if (dangGui is not null || !goiCho.TryPeek(out var goi))
            return;

        dangGui = goi.GiaoDich is { } giaoDich
            ? GuiGoi("transaction", giaoDich, Qos1)
            : GuiGoi("alert", goi.CanhBao!, Qos1);
    }

    private void NhanXacNhan(LanGuiMqtt lanGui, bool thanhCong)
    {
        if (dangGui != lanGui)
            return;

        dangGui = null;
        // Giữ gói ở đầu hàng đợi đến khi broker xác nhận.
        if (thanhCong)
        {
            var daGui = goiCho.Dequeue();
            LuuTrangThai();
            ThuGuiGoiCho();
            if (daGui.CanhBao?.Loai == "OVERHEAT" && nhietDo <= NguongQuaNhiet)
                GuiTelemetry();
        }
        PhatTrangThai();
    }

    private LanGuiMqtt? GuiGoi<T>(string loai, T goi, byte qos)
    {
        var lanGui = mqtt.Gui($"device/{maMay}/{loai}", goi, qos);
        if (lanGui is not null)
            soGoiDaGui++;
        return lanGui;
    }

    private void ThemCanhBao(string? maKhay, string loai, string mucDo, string noiDung) =>
        goiCho.Enqueue(new GoiCho(null, new GoiCanhBao(maMay, maKhay, loai, mucDo, noiDung, GioHienTai())));

    private void DocTrangThai()
    {
        try
        {
            var banLuu = tepTrangThai.Doc();
            if (banLuu is null)
                return;
            if (banLuu.Khay is null || banLuu.Khay.Length != Khay.Count || banLuu.GoiCho is null ||
                !double.IsFinite(banLuu.NhietDo) || banLuu.NhietDo is < 2 or > 20 ||
                banLuu.GiayTaoMaCuoi > DateTime.MaxValue.AddSeconds(-1) ||
                banLuu.Khay.Any(item => item is null || !Khay.Any(khay => khay.Ma == item.Ma &&
                    item.TonKho >= 0 && item.TonKho <= khay.SucChua)) ||
                banLuu.Khay.Select(item => item.Ma).Distinct().Count() != Khay.Count ||
                banLuu.GoiCho.Any(goi => !GoiHopLe(goi)))
            {
                throw new InvalidDataException("File trạng thái chứa dữ liệu không hợp lệ.");
            }

            foreach (var item in banLuu.Khay)
            {
                var khay = Khay.Single(k => k.Ma == item.Ma);
                khay.TonKho = item.TonKho;
                khay.BiKet = item.BiKet;
            }

            nhietDo = banLuu.NhietDo;
            giayTaoMaCuoi = banLuu.GiayTaoMaCuoi;
            foreach (var goi in banLuu.GoiCho)
                goiCho.Enqueue(goi);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            thongDiep = "Không đọc được file trạng thái. Đang dùng dữ liệu mẫu.";
            Console.Error.WriteLine(ex.Message);
        }
    }

    private bool GoiHopLe(GoiCho? goi)
    {
        if (goi is { GiaoDich: { } giaoDich, CanhBao: null })
        {
            return giaoDich.MaMay == maMay && MaGiaoDichHopLe(giaoDich.Ma) &&
                giaoDich.PhuongThuc is "VietQR" or "MoMo" && giaoDich.SoTien >= 0 &&
                Khay.Any(khay => khay.Ma == giaoDich.MaKhay) && CoGioHopLe(giaoDich.ThoiGian);
        }

        return goi is { GiaoDich: null, CanhBao: { } canhBao } && canhBao.MaMay == maMay &&
            canhBao.MucDo is "WARNING" or "CRITICAL" && canhBao.NoiDung is { Length: > 0 and <= 500 } &&
            CoGioHopLe(canhBao.ThoiGian) &&
            (canhBao.Loai == "OVERHEAT" ? canhBao.MaKhay is null :
                canhBao.Loai is "JAM" or "LOW_STOCK" or "OUT_OF_STOCK" && Khay.Any(khay => khay.Ma == canhBao.MaKhay));
    }

    private bool MaGiaoDichHopLe(string? ma)
    {
        if (ma is null || !ma.StartsWith("TX", StringComparison.Ordinal))
            return false;

        // Đọc lại các mã đã lưu từ trước khi đổi định dạng.
        if (ma.Length == 16 && ma.Skip(2).All(char.IsAsciiDigit))
            return true;

        return ma.Length == maMay.Length + 16 && ma.StartsWith("TX" + maMay, StringComparison.Ordinal) &&
            ma.Skip(2 + maMay.Length).All(char.IsAsciiDigit);
    }

    private void LuuTrangThai()
    {
        var khay = Khay.Select(k => new KhayDaLuu(k.Ma, k.TonKho, k.BiKet)).ToArray();
        try
        {
            tepTrangThai.Luu(new TrangThaiDaLuu(nhietDo, giayTaoMaCuoi, khay, goiCho.ToArray()));
            loiLuu = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            loiLuu = "Chưa lưu được file trạng thái.";
            Console.Error.WriteLine(ex.Message);
        }
    }

    private string TinhTrangThai()
    {
        if (Khay.Any(khay => khay.BiKet))
            return "ERROR";
        return nhietDo > NguongQuaNhiet || Khay.Any(khay => khay.TonKho <= NguongSapHet) ? "WARNING" : "ONLINE";
    }

    private void XoaDonCho()
    {
        khayDaChon = null;
        maGiaoDich = null;
    }

    private void PhatTrangThai() => OnDataUpdated?.Invoke(new HienThiThietBi(
        nhietDo, TinhTrangThai(), khayDaChon, maGiaoDich, dangNha, camBien,
        loiLuu is null ? thongDiep : thongDiep + " " + loiLuu, soGoiDaGui, goiCho.Count(goi => goi.GiaoDich is not null)));

    private void TrenGiaoDien(Action action) => dispatcher.BeginInvoke(() =>
    {
        if (!daDong)
            action();
    });

    private const string DinhDangGio = "yyyy-MM-dd'T'HH:mm:ss";

    private static string GioHienTai() => DateTime.Now.ToString(DinhDangGio, CultureInfo.InvariantCulture);

    private static bool CoGioHopLe(string? gio) =>
        DateTime.TryParseExact(gio, DinhDangGio, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
