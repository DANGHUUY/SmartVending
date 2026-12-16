-- Nạp dữ liệu sau khi tạo mới các bảng.
IF DB_NAME() <> N'SmartVending'
    THROW 50000, N'Hãy chọn database SmartVending.', 1;

SET XACT_ABORT ON;
BEGIN TRANSACTION;

INSERT INTO dbo.MayBan (Ma, Ten, DiaDiem, NhietDo)
VALUES ('SVM01', N'Smart Vending Tòa D3', N'Tầng 1, Nhà D3 - ĐHBK Hà Nội', 5.5);
DECLARE @MayBanId INT = CONVERT(INT, SCOPE_IDENTITY());

DECLARE @DanhMuc TABLE (
    MaKhay VARCHAR(5) PRIMARY KEY
    ,Ten NVARCHAR(100) NOT NULL
    ,Gia INT NOT NULL
    ,TonKho INT NOT NULL
);

INSERT INTO @DanhMuc (MaKhay, Ten, Gia, TonKho)
VALUES
    ('A1', N'Coca-Cola Lon 320ml', 12000, 6)
    ,('A2', N'Pepsi Chanh 320ml', 12000, 5)
    ,('A3', N'Nước Aquafina 500ml', 8000, 8)
    ,('A4', N'Trà Xanh Không Độ', 10000, 2)
    ,('B1', N'Sting Dâu 330ml', 12000, 4)
    ,('B2', N'Trà Ô Long TEA+', 11000, 5)
    ,('B3', N'Nước Revive 500ml', 10000, 0)
    ,('B4', N'Cà Phê Highlands Lon', 15000, 3);

INSERT INTO dbo.SanPham (Ten, Gia)
SELECT
    Ten
    ,Gia
FROM @DanhMuc;

INSERT INTO dbo.KhayHang (MayBanId, SanPhamId, Ma, TonKho)
SELECT
    @MayBanId
    ,s.Id
    ,d.MaKhay
    ,d.TonKho
FROM @DanhMuc d
JOIN dbo.SanPham s ON s.Ten = d.Ten;

INSERT INTO dbo.NhanVien (HoTen, TenDangNhap, MatKhau, VaiTro, SoDienThoai)
VALUES
    (N'Quản trị viên', 'admin', HASHBYTES('SHA2_256', '123456'), 'ADMIN', '0900000001')
    ,(N'Nhân viên 1', 'nhanvien1', HASHBYTES('SHA2_256', '123456'), 'NHANVIEN', '0900000002');

INSERT INTO dbo.PhanCong (NhanVienId, MayBanId)
SELECT
    Id
    ,@MayBanId
FROM dbo.NhanVien
WHERE TenDangNhap IN ('admin', 'nhanvien1');

DECLARE @BayGio DATETIME = GETDATE();

INSERT INTO dbo.GiaoDich (Ma, MayBanId, KhayHangId, SoTien, PhuongThuc, ThoiGian)
SELECT
    g.Ma
    ,@MayBanId
    ,k.Id
    ,s.Gia
    ,g.PhuongThuc
    ,DATEADD(DAY, -g.SoNgayTruoc, @BayGio)
FROM (VALUES
    ('TXMAU001', 'A1', 'VietQR', 0)
    ,('TXMAU002', 'B1', 'MoMo', 0)
    ,('TXMAU003', 'B4', 'VietQR', 0)
    ,('TXMAU004', 'A2', 'VietQR', 1)
    ,('TXMAU005', 'A3', 'MoMo', 1)
    ,('TXMAU006', 'A1', 'VietQR', 2)
    ,('TXMAU007', 'B3', 'MoMo', 2)
    ,('TXMAU008', 'B2', 'VietQR', 3)
    ,('TXMAU009', 'A4', 'VietQR', 3)
    ,('TXMAU010', 'B4', 'MoMo', 4)
    ,('TXMAU011', 'A2', 'VietQR', 4)
    ,('TXMAU012', 'B3', 'MoMo', 5)
    ,('TXMAU013', 'B1', 'VietQR', 5)
    ,('TXMAU014', 'A3', 'VietQR', 6)
    ,('TXMAU015', 'A1', 'MoMo', 6)
) g(Ma, MaKhay, PhuongThuc, SoNgayTruoc)
JOIN dbo.KhayHang k ON k.MayBanId = @MayBanId AND k.Ma = g.MaKhay
JOIN dbo.SanPham s ON s.Id = k.SanPhamId;

INSERT INTO dbo.CanhBao (MayBanId, KhayHangId, Loai, MucDo, NoiDung)
SELECT
    @MayBanId
    ,k.Id
    ,c.Loai
    ,c.MucDo
    ,c.NoiDung
FROM (VALUES
    ('A4', 'LOW_STOCK', 'WARNING', N'Khay A4 (Trà Xanh Không Độ) còn 2/8 chai.')
    ,('B3', 'OUT_OF_STOCK', 'CRITICAL', N'Khay B3 (Nước Revive 500ml) đã hết hàng.')
) c(MaKhay, Loai, MucDo, NoiDung)
JOIN dbo.KhayHang k ON k.MayBanId = @MayBanId AND k.Ma = c.MaKhay;

COMMIT TRANSACTION;
