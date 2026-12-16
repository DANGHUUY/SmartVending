using System.Text.Json.Serialization;
using VendingDesktop;

namespace VendingAdmin.Models;

internal sealed record NhanVien(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("hoTen")] string HoTen,
    [property: JsonPropertyName("vaiTro")] string VaiTro);

internal sealed record MayBan(string Ma, string Ten, string ToaNha)
{
    public string Nhan => $"{Ma} – Nhà {ToaNha}";

    public override string ToString() => Nhan;
}

internal sealed record KhayQuanLy(
    [property: JsonPropertyName("ma")] string Ma,
    [property: JsonPropertyName("tenSanPham")] string TenSanPham,
    [property: JsonPropertyName("gia")] int Gia,
    [property: JsonPropertyName("tonKho")] int TonKho,
    [property: JsonPropertyName("sucChua")] int SucChua,
    [property: JsonPropertyName("biKet")] bool BiKet)
{
    [JsonIgnore]
    public string GiaHienThi => TienViet.DinhDang(Gia);
    public string TinhTrang => BiKet ? "Kẹt" : TonKho == 0 ? "Hết hàng" : TonKho <= 2 ? "Sắp hết" : "Sẵn hàng";
}

internal sealed record TrangThaiMay(
    [property: JsonPropertyName("maMay")] string MaMay,
    [property: JsonPropertyName("ten")] string Ten,
    [property: JsonPropertyName("diaDiem")] string? DiaDiem,
    [property: JsonPropertyName("nhietDo")] double NhietDo,
    [property: JsonPropertyName("trangThai")] string TrangThai,
    [property: JsonPropertyName("doanhThuHomNay")] long DoanhThuHomNay,
    [property: JsonPropertyName("soGiaoDichHomNay")] int SoGiaoDichHomNay,
    [property: JsonPropertyName("khay")] KhayQuanLy[] Khay,
    [property: JsonPropertyName("thoiGian")] string ThoiGian)
{
    [JsonIgnore]
    public string DoanhThuHienThi => TienViet.DinhDang(DoanhThuHomNay);
}

internal sealed record CanhBao(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("maKhay")] string? MaKhay,
    [property: JsonPropertyName("loai")] string Loai,
    [property: JsonPropertyName("mucDo")] string MucDo,
    [property: JsonPropertyName("noiDung")] string NoiDung,
    [property: JsonPropertyName("thoiGian")] string ThoiGian,
    [property: JsonPropertyName("daXuLy")] bool DaXuLy = false)
{
    public string TinhTrang => DaXuLy ? "Đã xử lý" : "Chưa xử lý";
}

internal sealed record GiaoDich(
    [property: JsonPropertyName("ma")] string Ma,
    [property: JsonPropertyName("maKhay")] string MaKhay,
    [property: JsonPropertyName("tenSanPham")] string TenSanPham,
    [property: JsonPropertyName("soTien")] int SoTien,
    [property: JsonPropertyName("phuongThuc")] string PhuongThuc,
    [property: JsonPropertyName("thoiGian")] string ThoiGian)
{
    [JsonIgnore]
    public string SoTienHienThi => TienViet.DinhDang(SoTien);
}

internal sealed record LenhAdmin(
    [property: JsonPropertyName("hanhDong")] string HanhDong,
    [property: JsonPropertyName("maKhay"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MaKhay,
    [property: JsonPropertyName("nhanVienId")] int NhanVienId);
