using System.Data;
using Microsoft.Data.SqlClient;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingServer.Data;
using VendingServer.Models;

namespace VendingServer.Controllers;

internal sealed class DeviceController : BaseController
{
    private const int DoDaiMaGiaoDich = 36;

    protected override void ProcessReceivedDataCore(TrangThaiMay may, string loai, string json)
    {
        switch (loai)
        {
            case "telemetry":
                XuLyTelemetry(may, DocJson<Telemetry>(json));
                break;
            case "transaction":
                XuLyGiaoDich(may, DocJson<GiaoDich>(json));
                break;
            case "alert":
                XuLyCanhBao(may, DocJson<CanhBaoThietBi>(json));
                break;
            default:
                throw new InvalidDataException("Loại gói từ thiết bị không hợp lệ.");
        }
    }

    private static void XuLyTelemetry(TrangThaiMay may, Telemetry goi)
    {
        var maMay = may.MaMay;
        YeuCau(goi.MaMay == maMay, "Mã máy trong JSON khác mã trên topic.");
        YeuCau(double.IsFinite(goi.NhietDo), "Nhiệt độ không hợp lệ.");
        YeuCau(goi.TrangThai is "ONLINE" or "WARNING" or "ERROR" or "OFFLINE", "Trạng thái máy không hợp lệ.");
        YeuCau(goi.Khay is not null, "Thiếu danh sách khay.");

        var sucChuaTheoMa = may.Khay.ToDictionary(khay => khay.Ma, khay => khay.SucChua);
        var danhSachKhay = new List<KhayTelemetry>();
        foreach (var khay in goi.Khay)
        {
            if (khay?.Ma is null || !sucChuaTheoMa.Remove(khay.Ma, out var sucChua))
                throw new InvalidDataException("Telemetry có mã khay lạ hoặc bị trùng.");
            YeuCau(khay.SucChua == sucChua && khay.TonKho >= 0 && khay.TonKho <= sucChua,
                $"Sức chứa hoặc tồn kho của khay {khay.Ma} không hợp lệ.");
            danhSachKhay.Add(khay);
        }

        Database.CapNhatTelemetry(maMay, goi.NhietDo, goi.TrangThai, danhSachKhay);
        PublishStatus(maMay);
    }

    private static void XuLyGiaoDich(TrangThaiMay may, GiaoDich goi)
    {
        var maMay = may.MaMay;
        YeuCau(goi.MaMay == maMay, "Mã máy trong JSON khác mã trên topic.");
        YeuCau(!string.IsNullOrWhiteSpace(goi.Ma) && goi.Ma.Length <= DoDaiMaGiaoDich, "Mã giao dịch không hợp lệ.");
        YeuCau(goi.SoTien >= 0 && goi.PhuongThuc is "VietQR" or "MoMo", "Số tiền hoặc phương thức không hợp lệ.");
        YeuCau(may.Khay.Any(khay => khay.Ma == goi.MaKhay), "Mã khay giao dịch không tồn tại.");

        Database.ExecProc("dbo.sp_ThemGiaoDich",
            Database.Chuoi("@Ma", DoDaiMaGiaoDich, goi.Ma),
            Database.Chuoi("@MaMay", 20, maMay),
            Database.Chuoi("@MaKhay", 5, goi.MaKhay),
            new SqlParameter("@SoTien", SqlDbType.Int) { Value = goi.SoTien },
            Database.Chuoi("@PhuongThuc", 10, goi.PhuongThuc));
        PublishStatus(maMay);
    }

    private static void XuLyCanhBao(TrangThaiMay may, CanhBaoThietBi goi)
    {
        var maMay = may.MaMay;
        YeuCau(goi.MaMay == maMay, "Mã máy trong JSON khác mã trên topic.");
        YeuCau(goi.Loai is "JAM" or "OVERHEAT" or "LOW_STOCK" or "OUT_OF_STOCK", "Loại cảnh báo không hợp lệ.");
        YeuCau(goi.MucDo is "WARNING" or "CRITICAL", "Mức độ cảnh báo không hợp lệ.");
        YeuCau(!string.IsNullOrWhiteSpace(goi.NoiDung) && goi.NoiDung.Length <= 500, "Nội dung cảnh báo không hợp lệ.");
        YeuCau(goi.Loai == "OVERHEAT" ? goi.MaKhay is null : may.Khay.Any(khay => khay.Ma == goi.MaKhay),
            "Mã khay cảnh báo không hợp lệ.");

        using var ketQua = Database.QueryProc("dbo.sp_ThemCanhBao",
            Database.Chuoi("@MaMay", 20, maMay),
            Database.Chuoi("@MaKhay", 5, goi.MaKhay),
            Database.Chuoi("@Loai", 20, goi.Loai),
            Database.Chuoi("@MucDo", 10, goi.MucDo),
            Database.Chuoi("@NoiDung", 500, goi.NoiDung, SqlDbType.NVarChar));
        if (ketQua.Tables[0].Rows.Count == 0)
            return;

        var id = ketQua.Tables[0].Rows[0].Field<int>("Id");
        var canhBao = new CanhBaoServer(id, goi.MaKhay, goi.Loai, goi.MucDo, goi.NoiDung,
            ThoiGianGoiTin.DinhDang(goi.ThoiGian));
        Publish($"server/{maMay}/alert", canhBao, MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE);
    }
}
