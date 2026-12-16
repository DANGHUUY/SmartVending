using System.Text.Json.Serialization;

namespace VendingDevice.Models;

internal sealed record TrangThaiDaLuu(
    [property: JsonRequired] double NhietDo,
    [property: JsonRequired] DateTime GiayTaoMaCuoi,
    [property: JsonRequired] KhayDaLuu[] Khay,
    [property: JsonRequired] GoiCho[] GoiCho);

internal sealed record KhayDaLuu(
    [property: JsonRequired] string Ma,
    [property: JsonRequired] int TonKho,
    [property: JsonRequired] bool BiKet);

internal sealed record GoiCho(GoiGiaoDich? GiaoDich, GoiCanhBao? CanhBao);
