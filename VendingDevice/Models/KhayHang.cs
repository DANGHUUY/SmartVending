using System.ComponentModel;
using VendingDesktop;

namespace VendingDevice.Models;

internal sealed class KhayHang(string ma, string ten, int gia, int tonBanDau, string mau) : INotifyPropertyChanged
{
    private int tonKho = tonBanDau;
    private bool biKet;

    public string Ma { get; } = ma;
    public string Ten { get; } = ten;
    public int Gia { get; } = gia;
    public string GiaHienThi => TienViet.DinhDang(Gia);
    public string Mau { get; } = mau;
    public int SucChua => 8;
    public bool CoTheMua => TonKho > 0 && !BiKet;
    public string ThongTinTon => BiKet ? $"Kẹt · {TonKho}/{SucChua}" : TonKho == 0 ? "Hết hàng" : $"{TonKho}/{SucChua}";

    public int TonKho
    {
        get => tonKho;
        set
        {
            tonKho = value;
            CapNhatHienThi();
        }
    }

    public bool BiKet
    {
        get => biKet;
        set
        {
            biKet = value;
            CapNhatHienThi();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void CapNhatHienThi()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CoTheMua)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ThongTinTon)));
    }
}

internal enum TinHieuQuang { Cho, DangKiemTra, ThanhCong, Ket }

internal sealed record HienThiThietBi(
    double NhietDo, string TrangThai, KhayHang? KhayDaChon, string? MaGiaoDich,
    bool DangNha, TinHieuQuang CamBien, string ThongDiep, int DaGui, int DangCho);
