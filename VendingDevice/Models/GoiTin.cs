using System.Text.Json.Serialization;

namespace VendingDevice.Models;

internal sealed record GoiTelemetry(
    [property: JsonPropertyName("maMay")] string MaMay,
    [property: JsonPropertyName("nhietDo")] double NhietDo,
    [property: JsonPropertyName("trangThai")] string TrangThai,
    [property: JsonPropertyName("khay")] IReadOnlyList<GoiKhay> Khay,
    [property: JsonPropertyName("thoiGian")] string ThoiGian);

internal sealed record GoiKhay(
    [property: JsonPropertyName("ma")] string Ma,
    [property: JsonPropertyName("tonKho")] int TonKho,
    [property: JsonPropertyName("sucChua")] int SucChua,
    [property: JsonPropertyName("biKet")] bool BiKet);

internal sealed record GoiGiaoDich(
    [property: JsonPropertyName("ma"), JsonRequired] string Ma,
    [property: JsonPropertyName("maMay"), JsonRequired] string MaMay,
    [property: JsonPropertyName("maKhay"), JsonRequired] string MaKhay,
    [property: JsonPropertyName("soTien"), JsonRequired] int SoTien,
    [property: JsonPropertyName("phuongThuc"), JsonRequired] string PhuongThuc,
    [property: JsonPropertyName("thoiGian"), JsonRequired] string ThoiGian);

internal sealed record GoiCanhBao(
    [property: JsonPropertyName("maMay"), JsonRequired] string MaMay,
    [property: JsonPropertyName("maKhay"), JsonRequired] string? MaKhay,
    [property: JsonPropertyName("loai"), JsonRequired] string Loai,
    [property: JsonPropertyName("mucDo"), JsonRequired] string MucDo,
    [property: JsonPropertyName("noiDung"), JsonRequired] string NoiDung,
    [property: JsonPropertyName("thoiGian"), JsonRequired] string ThoiGian);

internal sealed record LenhThietBi(
    [property: JsonPropertyName("hanhDong"), JsonRequired] string? HanhDong,
    [property: JsonPropertyName("maKhay"), JsonRequired] string? MaKhay,
    [property: JsonPropertyName("thoiGian"), JsonRequired] string? ThoiGian);
