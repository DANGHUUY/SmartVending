using System.Data;
using Microsoft.Data.SqlClient;
using uPLibrary.Networking.M2Mqtt.Messages;
using VendingServer.Data;
using VendingServer.Models;

namespace VendingServer.Controllers;

internal sealed class AdminController : BaseController
{
    protected override void ProcessReceivedDataCore(TrangThaiMay may, string loai, string json)
    {
        YeuCau(loai == "command", "Loại gói từ admin không hợp lệ.");
        var lenh = DocJson<LenhAdmin>(json);
        KiemTraLenh(lenh);
        XuLyLenh(may, lenh);
    }

    // MQTT và API dùng chung hàm xử lý lệnh.
    public static bool XuLyLenh(string maMay, LenhAdmin lenh)
    {
        KiemTraLenh(lenh);
        lock (KhoaDuLieu)
            return XuLyLenh(LayMay(maMay), lenh);
    }

    private static void KiemTraLenh(LenhAdmin lenh)
    {
        YeuCau(lenh.NhanVienId > 0, "Mã nhân viên không hợp lệ.");
        YeuCau(lenh.HanhDong is "RESTOCK" or "RESET_ERROR", "Hành động không hợp lệ.");
    }

    private static bool XuLyLenh(TrangThaiMay may, LenhAdmin lenh)
    {
        var maMay = may.MaMay;
        var maKhay = lenh.HanhDong == "RESTOCK" ? lenh.MaKhay : null;
        YeuCau(maKhay is null || may.Khay.Any(khay => khay.Ma == maKhay), "Mã khay nạp hàng không tồn tại.");

        if (Client?.IsConnected != true)
        {
            Console.Error.WriteLine("MQTT đã ngắt kết nối, chưa xử lý lệnh điều khiển.");
            return false;
        }

        var nhanVien = new SqlParameter("@NhanVienId", SqlDbType.Int) { Value = lenh.NhanVienId };

        switch (lenh.HanhDong)
        {
            case "RESTOCK":
                Database.ExecProc("dbo.sp_NapHang",
                    Database.Chuoi("@MaMay", 20, maMay),
                    Database.Chuoi("@MaKhay", 5, maKhay),
                    nhanVien);
                break;
            case "RESET_ERROR":
                Database.ExecProc("dbo.sp_ResetLoi", Database.Chuoi("@MaMay", 20, maMay), nhanVien);
                break;
        }

        var goi = new LenhThietBi(lenh.HanhDong!, maKhay, ThoiGianGoiTin.DinhDang(DateTime.Now));
        var daGui = Publish($"server/{maMay}/command", goi, MqttMsgBase.QOS_LEVEL_AT_LEAST_ONCE);
        PublishStatus(maMay);
        return daGui;
    }
}
