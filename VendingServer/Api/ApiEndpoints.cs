using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using VendingServer.Controllers;
using VendingServer.Data;
using VendingServer.Models;

namespace VendingServer.Api;

internal static class ApiEndpoints
{
    internal static void Map(WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.AddEndpointFilter(XuLyLoi);
        api.MapPost("/dang-nhap", DangNhap);

        var mayBan = api.MapGroup("/may-ban");
        mayBan.MapGet("", DanhSachMay);
        mayBan.MapGet("/{ma}/khay", (string ma) => Results.Ok(BaseController.LayMay(ma).Khay));
        mayBan.MapGet("/{ma}/trang-thai", (string ma) => Results.Ok(BaseController.LayMay(ma)));
        mayBan.MapGet("/{ma}/giao-dich", GiaoDichTheoNgay);
        mayBan.MapGet("/{ma}/canh-bao", CanhBao);
        mayBan.MapGet("/{ma}/doanh-thu", DoanhThu);
        mayBan.MapPost("/{ma}/lenh", GuiLenh);
    }

    private static async ValueTask<object?> XuLyLoi(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (MayKhongTonTaiException ex)
        {
            return Loi(StatusCodes.Status404NotFound, ex.Message);
        }
        catch (Exception ex) when (ex is JsonException or BadHttpRequestException)
        {
            return Loi(StatusCodes.Status400BadRequest, "Dữ liệu JSON không hợp lệ hoặc thiếu trường bắt buộc.");
        }
        catch (InvalidDataException ex)
        {
            return Loi(StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (SqlException ex)
        {
            Console.Error.WriteLine($"Lỗi SQL khi xử lý {context.HttpContext.Request.Path}: {ex.Message}");
            return Loi(StatusCodes.Status503ServiceUnavailable, "Tạm thời không truy cập được cơ sở dữ liệu.");
        }
    }

    private static async Task<IResult> DangNhap(HttpRequest request)
    {
        var goi = await DocJson<ThongTinDangNhap>(request);
        if (string.IsNullOrWhiteSpace(goi.TenDangNhap) || goi.TenDangNhap.Length > 50 ||
            string.IsNullOrWhiteSpace(goi.MatKhau) || goi.MatKhau.Length > 100)
        {
            return Loi(StatusCodes.Status400BadRequest, "Tên đăng nhập hoặc mật khẩu không hợp lệ.");
        }

        using var ketQua = Database.QueryProc("dbo.sp_DangNhap",
            Database.Chuoi("@TenDangNhap", 50, goi.TenDangNhap),
            Database.Chuoi("@MatKhau", 100, goi.MatKhau, SqlDbType.NVarChar));
        var nhanVien = ketQua.Tables[0].Rows;
        if (nhanVien.Count == 0)
            return Loi(StatusCodes.Status401Unauthorized, "Tên đăng nhập hoặc mật khẩu không đúng.");

        return Results.Ok(new
        {
            id = nhanVien[0].Field<int>("Id"),
            hoTen = nhanVien[0].Field<string>("HoTen"),
            vaiTro = nhanVien[0].Field<string>("VaiTro")
        });
    }

    private static IResult DanhSachMay()
    {
        using var ketQua = Database.QueryProc("dbo.sp_LayDanhSachMayBan");
        return Results.Ok(ketQua.Tables[0].AsEnumerable().Select(row => new
        {
            ma = row.Field<string>("Ma"),
            ten = row.Field<string>("Ten"),
            diaDiem = row.Field<string>("DiaDiem"),
            trangThai = row.Field<string>("TrangThai"),
            toaNha = row.Field<string>("ToaNha")
        }).ToArray());
    }

    private static IResult GiaoDichTheoNgay(string ma, HttpRequest request)
    {
        var giaTri = request.Query["ngay"];
        object ngay = DBNull.Value;
        if (giaTri.Count > 0)
        {
            if (giaTri.Count != 1 || !DateOnly.TryParseExact(giaTri[0], "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var ngayDaChon))
            {
                return Loi(StatusCodes.Status400BadRequest, "Ngày phải có định dạng yyyy-MM-dd.");
            }

            ngay = ngayDaChon.ToDateTime(TimeOnly.MinValue);
        }

        var may = BaseController.LayMay(ma);
        using var ketQua = Database.QueryProc("dbo.sp_LayGiaoDichTheoNgay",
            Database.Chuoi("@MaMay", 20, may.MaMay),
            new SqlParameter("@Ngay", SqlDbType.Date) { Value = ngay });
        return Results.Ok(ketQua.Tables[0].AsEnumerable().Select(row => new
        {
            ma = row.Field<string>("Ma"),
            maKhay = row.Field<string>("MaKhay"),
            tenSanPham = row.Field<string>("TenSanPham"),
            soTien = row.Field<int>("SoTien"),
            phuongThuc = row.Field<string>("PhuongThuc"),
            thoiGian = ThoiGianGoiTin.DinhDang(row.Field<DateTime>("ThoiGian"))
        }).ToArray());
    }

    private static IResult CanhBao(string ma, HttpRequest request)
    {
        var giaTri = request.Query["chuaXuLy"];
        var chuaXuLy = false;
        if (giaTri.Count > 0 && (giaTri.Count != 1 || !bool.TryParse(giaTri[0], out chuaXuLy)))
            return Loi(StatusCodes.Status400BadRequest, "chuaXuLy phải là true hoặc false.");

        var may = BaseController.LayMay(ma);
        using var ketQua = Database.QueryProc("dbo.sp_LayCanhBao",
            Database.Chuoi("@MaMay", 20, may.MaMay),
            new SqlParameter("@ChuaXuLy", SqlDbType.Bit) { Value = chuaXuLy });
        return Results.Ok(ketQua.Tables[0].AsEnumerable().Select(row => new
        {
            id = row.Field<int>("Id"),
            maKhay = row.Field<string>("MaKhay"),
            loai = row.Field<string>("Loai"),
            mucDo = row.Field<string>("MucDo"),
            noiDung = row.Field<string>("NoiDung"),
            daXuLy = row.Field<bool>("DaXuLy"),
            thoiGian = ThoiGianGoiTin.DinhDang(row.Field<DateTime>("ThoiGian"))
        }).ToArray());
    }

    private static IResult DoanhThu(string ma)
    {
        var may = BaseController.LayMay(ma);
        using var ketQua = Database.QueryProc("dbo.sp_LayDoanhThu7Ngay", Database.Chuoi("@MaMay", 20, may.MaMay));
        return Results.Ok(ketQua.Tables[0].AsEnumerable().Select(row => new
        {
            ngay = row.Field<DateTime>("Ngay").ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            soGiaoDich = row.Field<int>("SoGiaoDich"),
            tongTien = row.Field<long>("TongTien")
        }).ToArray());
    }

    private static async Task<IResult> GuiLenh(string ma, HttpRequest request)
    {
        var lenh = await DocJson<LenhAdmin>(request);
        try
        {
            return AdminController.XuLyLenh(ma, lenh)
                ? Results.Ok(new { ok = true })
                : Loi(StatusCodes.Status503ServiceUnavailable, "MQTT đang mất kết nối. Chưa gửi được lệnh đến máy.");
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Khóa ngoại lịch sử lệnh kiểm tra nhân viên trong SQL.
            return Loi(StatusCodes.Status400BadRequest, "Nhân viên không tồn tại.");
        }
        catch (SqlException ex) when (ex.Number == 50001)
        {
            return Loi(StatusCodes.Status404NotFound, "Mã máy không tồn tại.");
        }
        catch (SqlException ex) when (ex.Number == 50002)
        {
            return Loi(StatusCodes.Status400BadRequest, "Mã khay không tồn tại trong máy.");
        }
    }

    private static async Task<T> DocJson<T>(HttpRequest request) where T : class
    {
        if (!request.HasJsonContentType())
            throw new InvalidDataException("Yêu cầu phải gửi dữ liệu JSON.");

        try
        {
            return await request.ReadFromJsonAsync<T>(request.HttpContext.RequestAborted)
                ?? throw new InvalidDataException("Thiếu dữ liệu JSON.");
        }
        catch (InvalidOperationException)
        {
            throw new InvalidDataException("Không đọc được định dạng JSON của yêu cầu.");
        }
    }

    private static IResult Loi(int statusCode, string thongBao) =>
        Results.Json(new { thongBao }, statusCode: statusCode);

    private sealed record ThongTinDangNhap(string? TenDangNhap, string? MatKhau);
}
