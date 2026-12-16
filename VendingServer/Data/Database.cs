using System.Data;
using Microsoft.Data.SqlClient;
using VendingServer.Models;

namespace VendingServer.Data;

internal static class Database
{
    internal const string KetNoiMacDinh =
        @"Server=(localdb)\MSSQLLocalDB;Database=SmartVending;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=5;";

    internal static string ChuoiKetNoi { get; set; } = KetNoiMacDinh;

    public static void ExecProc(string ten, params SqlParameter[] thamSo)
    {
        using var ketNoi = new SqlConnection(ChuoiKetNoi);
        ketNoi.Open();
        using var lenh = TaoLenh(ketNoi, ten, thamSo);
        lenh.ExecuteNonQuery();
    }

    public static DataSet QueryProc(string ten, params SqlParameter[] thamSo)
    {
        using var ketNoi = new SqlConnection(ChuoiKetNoi);
        ketNoi.Open();
        using var lenh = TaoLenh(ketNoi, ten, thamSo);
        using var adapter = new SqlDataAdapter(lenh);
        var ketQua = new DataSet();
        adapter.Fill(ketQua);
        return ketQua;
    }

    public static void CapNhatTelemetry(string maMay, double nhietDo, string? trangThai, IReadOnlyList<KhayTelemetry> khay)
    {
        using var ketNoi = new SqlConnection(ChuoiKetNoi);
        ketNoi.Open();
        // Cập nhật máy và mọi khay trong cùng một lần lưu.
        using var giaoDich = ketNoi.BeginTransaction();
        using var lenhMay = TaoLenh(ketNoi, "dbo.sp_CapNhatMayBan",
        [
            Chuoi("@MaMay", 20, maMay),
            new SqlParameter("@NhietDo", SqlDbType.Float) { Value = nhietDo },
            Chuoi("@TrangThai", 20, trangThai)
        ]);
        lenhMay.Transaction = giaoDich;
        lenhMay.ExecuteNonQuery();

        foreach (var item in khay)
        {
            using var lenhKhay = TaoLenh(ketNoi, "dbo.sp_CapNhatKhayHang",
            [
                Chuoi("@MaMay", 20, maMay),
                Chuoi("@MaKhay", 5, item.Ma),
                new SqlParameter("@TonKho", SqlDbType.Int) { Value = item.TonKho },
                new SqlParameter("@BiKet", SqlDbType.Bit) { Value = item.BiKet }
            ]);
            lenhKhay.Transaction = giaoDich;
            lenhKhay.ExecuteNonQuery();
        }

        giaoDich.Commit();
    }

    public static TrangThaiMay? LayTrangThaiMay(string maMay)
    {
        using var ketQua = QueryProc("dbo.sp_LayTrangThaiMay", Chuoi("@MaMay", 20, maMay));
        if (ketQua.Tables[0].Rows.Count == 0)
            return null;

        var may = ketQua.Tables[0].Rows[0];
        var khay = ketQua.Tables[1].AsEnumerable().Select(row => new TrangThaiKhay(
            row.Field<string>("MaKhay")!,
            row.Field<string>("TenSanPham")!,
            row.Field<int>("Gia"),
            row.Field<int>("TonKho"),
            row.Field<int>("SucChua"),
            row.Field<bool>("BiKet"))).ToArray();

        return new TrangThaiMay(
            may.Field<string>("MaMay")!,
            may.Field<string>("Ten")!,
            may.Field<string>("DiaDiem"),
            may.Field<double>("NhietDo"),
            may.Field<string>("TrangThai")!,
            may.Field<long>("DoanhThuHomNay"),
            may.Field<int>("SoGiaoDichHomNay"),
            khay,
            ThoiGianGoiTin.DinhDang(DateTime.Now));
    }

    public static SqlParameter Chuoi(string ten, int doDai, string? giaTri, SqlDbType kieu = SqlDbType.VarChar) =>
        new(ten, kieu, doDai) { Value = (object?)giaTri ?? DBNull.Value };

    private static SqlCommand TaoLenh(SqlConnection ketNoi, string ten, SqlParameter[] thamSo)
    {
        var lenh = new SqlCommand(ten, ketNoi) { CommandType = CommandType.StoredProcedure };
        lenh.Parameters.AddRange(thamSo);
        return lenh;
    }
}
