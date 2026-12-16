using System.Globalization;
using System.Text.Json.Serialization;

namespace VendingServer.Models;

internal sealed record Telemetry(
    [property: JsonPropertyName("maMay"), JsonRequired] string? MaMay,
    [property: JsonPropertyName("nhietDo"), JsonRequired] double NhietDo,
    [property: JsonPropertyName("trangThai"), JsonRequired] string? TrangThai,
    [property: JsonPropertyName("khay"), JsonRequired] KhayTelemetry?[]? Khay,
    [property: JsonPropertyName("thoiGian"), JsonRequired] DateTime ThoiGian);

internal sealed record KhayTelemetry(
    [property: JsonPropertyName("ma"), JsonRequired] string? Ma,
    [property: JsonPropertyName("tonKho"), JsonRequired] int TonKho,
    [property: JsonPropertyName("sucChua"), JsonRequired] int SucChua,
    [property: JsonPropertyName("biKet"), JsonRequired] bool BiKet);

internal sealed record GiaoDich(
    [property: JsonPropertyName("ma"), JsonRequired] string? Ma,
    [property: JsonPropertyName("maMay"), JsonRequired] string? MaMay,
    [property: JsonPropertyName("maKhay"), JsonRequired] string? MaKhay,
    [property: JsonPropertyName("soTien"), JsonRequired] int SoTien,
    [property: JsonPropertyName("phuongThuc"), JsonRequired] string? PhuongThuc,
    [property: JsonPropertyName("thoiGian"), JsonRequired] DateTime ThoiGian);

internal sealed record CanhBaoThietBi(
    [property: JsonPropertyName("maMay"), JsonRequired] string? MaMay,
    [property: JsonPropertyName("maKhay"), JsonRequired] string? MaKhay,
    [property: JsonPropertyName("loai"), JsonRequired] string? Loai,
    [property: JsonPropertyName("mucDo"), JsonRequired] string? MucDo,
    [property: JsonPropertyName("noiDung"), JsonRequired] string? NoiDung,
    [property: JsonPropertyName("thoiGian"), JsonRequired] DateTime ThoiGian);

internal sealed record LenhAdmin(
    [property: JsonPropertyName("hanhDong"), JsonRequired] string? HanhDong,
    [property: JsonPropertyName("maKhay"), JsonRequired] string? MaKhay,
    [property: JsonPropertyName("nhanVienId"), JsonRequired] int NhanVienId);

internal sealed record LenhThietBi(
    [property: JsonPropertyName("hanhDong")] string HanhDong,
    [property: JsonPropertyName("maKhay")] string? MaKhay,
    [property: JsonPropertyName("thoiGian")] string ThoiGian);

internal sealed record TrangThaiMay(
    [property: JsonPropertyName("maMay")] string MaMay,
    [property: JsonPropertyName("ten")] string Ten,
    [property: JsonPropertyName("diaDiem")] string? DiaDiem,
    [property: JsonPropertyName("nhietDo")] double NhietDo,
    [property: JsonPropertyName("trangThai")] string TrangThai,
    [property: JsonPropertyName("doanhThuHomNay")] long DoanhThuHomNay,
    [property: JsonPropertyName("soGiaoDichHomNay")] int SoGiaoDichHomNay,
    [property: JsonPropertyName("khay")] IReadOnlyList<TrangThaiKhay> Khay,
    [property: JsonPropertyName("thoiGian")] string ThoiGian);

internal sealed record TrangThaiKhay(
    [property: JsonPropertyName("ma")] string Ma,
    [property: JsonPropertyName("tenSanPham")] string TenSanPham,
    [property: JsonPropertyName("gia")] int Gia,
    [property: JsonPropertyName("tonKho")] int TonKho,
    [property: JsonPropertyName("sucChua")] int SucChua,
    [property: JsonPropertyName("biKet")] bool BiKet);

internal sealed record CanhBaoServer(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("maKhay")] string? MaKhay,
    [property: JsonPropertyName("loai")] string? Loai,
    [property: JsonPropertyName("mucDo")] string? MucDo,
    [property: JsonPropertyName("noiDung")] string? NoiDung,
    [property: JsonPropertyName("thoiGian")] string ThoiGian);

internal static class ThoiGianGoiTin
{
    public static string DinhDang(DateTime thoiGian) =>
        thoiGian.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
}
