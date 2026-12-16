IF DB_NAME() <> N'SmartVending'
BEGIN
    PRINT N'Hãy chọn database SmartVending.';
    SET NOEXEC ON;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_DangNhap
    @TenDangNhap VARCHAR(50)
    ,@MatKhau NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id
        ,HoTen
        ,VaiTro
    FROM dbo.NhanVien
    WHERE TenDangNhap = @TenDangNhap
        AND MatKhau = HASHBYTES('SHA2_256', CONVERT(VARCHAR(100), @MatKhau));
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_CapNhatMayBan
    @MaMay VARCHAR(20)
    ,@NhietDo FLOAT
    ,@TrangThai VARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    UPDATE dbo.MayBan
    SET
        NhietDo = @NhietDo
        ,TrangThai = @TrangThai
        ,LanCuoiOnline = GETDATE()
    WHERE Ma = @MaMay;

    IF @NhietDo <= 10
    BEGIN
        UPDATE c
        SET DaXuLy = 1
        FROM dbo.CanhBao c
        JOIN dbo.MayBan m ON m.Id = c.MayBanId
        WHERE m.Ma = @MaMay AND c.Loai = 'OVERHEAT' AND c.DaXuLy = 0;
    END;

    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_DanhDauOffline
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.MayBan
    SET TrangThai = 'OFFLINE'
    OUTPUT inserted.Ma
    WHERE TrangThai <> 'OFFLINE'
        AND (LanCuoiOnline IS NULL OR LanCuoiOnline < DATEADD(SECOND, -10, GETDATE()));
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_CapNhatKhayHang
    @MaMay VARCHAR(20)
    ,@MaKhay VARCHAR(5)
    ,@TonKho INT
    ,@BiKet BIT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE k
    SET
        TonKho = @TonKho
        ,BiKet = @BiKet
    FROM dbo.KhayHang k
    JOIN dbo.MayBan m ON m.Id = k.MayBanId
    WHERE m.Ma = @MaMay AND k.Ma = @MaKhay;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ThemGiaoDich
    @Ma VARCHAR(36)
    ,@MaMay VARCHAR(20)
    ,@MaKhay VARCHAR(5)
    ,@SoTien INT
    ,@PhuongThuc VARCHAR(10)
AS
BEGIN
    SET NOCOUNT ON;

    -- QoS 1 có thể gửi lại giao dịch đã lưu.
    INSERT INTO dbo.GiaoDich (Ma, MayBanId, KhayHangId, SoTien, PhuongThuc)
    SELECT
        @Ma
        ,m.Id
        ,k.Id
        ,@SoTien
        ,@PhuongThuc
    FROM dbo.MayBan m
    JOIN dbo.KhayHang k ON k.MayBanId = m.Id
    WHERE m.Ma = @MaMay AND k.Ma = @MaKhay
        AND NOT EXISTS (SELECT 1 FROM dbo.GiaoDich WITH (UPDLOCK, HOLDLOCK) WHERE Ma = @Ma);
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ThemCanhBao
    @MaMay VARCHAR(20)
    ,@MaKhay VARCHAR(5)
    ,@Loai VARCHAR(20)
    ,@MucDo VARCHAR(10)
    ,@NoiDung NVARCHAR(500)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.CanhBao (MayBanId, KhayHangId, Loai, MucDo, NoiDung)
    OUTPUT inserted.Id
    SELECT
        m.Id
        ,k.Id
        ,@Loai
        ,@MucDo
        ,@NoiDung
    FROM dbo.MayBan m
    LEFT JOIN dbo.KhayHang k ON k.MayBanId = m.Id AND k.Ma = @MaKhay
    WHERE m.Ma = @MaMay AND (@MaKhay IS NULL OR k.Id IS NOT NULL);
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_NapHang
    @MaMay VARCHAR(20)
    ,@MaKhay VARCHAR(5)
    ,@NhanVienId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @MayBanId INT = (SELECT Id FROM dbo.MayBan WHERE Ma = @MaMay);
    IF @MayBanId IS NULL
        THROW 50001, N'Mã máy không tồn tại.', 1;

    BEGIN TRANSACTION;

    UPDATE dbo.KhayHang
    SET TonKho = SucChua
    WHERE MayBanId = @MayBanId AND (@MaKhay IS NULL OR Ma = @MaKhay);

    IF @MaKhay IS NOT NULL AND @@ROWCOUNT = 0
        THROW 50002, N'Mã khay không tồn tại trong máy.', 1;

    UPDATE c
    SET DaXuLy = 1
    FROM dbo.CanhBao c
    JOIN dbo.KhayHang k ON k.Id = c.KhayHangId
    WHERE c.MayBanId = @MayBanId AND c.DaXuLy = 0
        AND c.Loai IN ('LOW_STOCK', 'OUT_OF_STOCK')
        AND (@MaKhay IS NULL OR k.Ma = @MaKhay);

    INSERT INTO dbo.LenhDieuKhien (MayBanId, NhanVienId, HanhDong, MaKhay)
    VALUES (@MayBanId, @NhanVienId, 'RESTOCK', @MaKhay);

    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ResetLoi
    @MaMay VARCHAR(20)
    ,@NhanVienId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @MayBanId INT = (SELECT Id FROM dbo.MayBan WHERE Ma = @MaMay);
    IF @MayBanId IS NULL
        THROW 50001, N'Mã máy không tồn tại.', 1;

    BEGIN TRANSACTION;

    UPDATE dbo.KhayHang
    SET BiKet = 0
    WHERE MayBanId = @MayBanId AND BiKet = 1;

    UPDATE dbo.CanhBao
    SET DaXuLy = 1
    WHERE MayBanId = @MayBanId AND DaXuLy = 0 AND Loai IN ('JAM', 'OVERHEAT');

    INSERT INTO dbo.LenhDieuKhien (MayBanId, NhanVienId, HanhDong, MaKhay)
    VALUES (@MayBanId, @NhanVienId, 'RESET_ERROR', NULL);

    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_LayTrangThaiMay
    @MaMay VARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        m.Ma AS MaMay
        ,m.Ten
        ,CONCAT_WS(N' - ', NULLIF(m.DiaDiem, N''), t.Ten) AS DiaDiem
        ,m.NhietDo
        ,m.TrangThai
        ,m.LanCuoiOnline
        ,ISNULL(d.TongTien, 0) AS DoanhThuHomNay
        ,ISNULL(d.SoGiaoDich, 0) AS SoGiaoDichHomNay
    FROM dbo.MayBan m
    JOIN dbo.ToaNha t ON t.Id = m.ToaNhaId
    LEFT JOIN dbo.vw_DoanhThuTheoNgay d ON d.MaMay = m.Ma AND d.Ngay = CAST(GETDATE() AS DATE)
    WHERE m.Ma = @MaMay;

    SELECT
        MaMay
        ,MaKhay
        ,TenSanPham
        ,Gia
        ,TonKho
        ,SucChua
        ,BiKet
    FROM dbo.vw_TonKhoKhay
    WHERE MaMay = @MaMay
    ORDER BY MaKhay;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_LayDanhSachMayBan
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        m.Ma
        ,m.Ten
        ,CONCAT_WS(N' - ', NULLIF(m.DiaDiem, N''), t.Ten) AS DiaDiem
        ,m.TrangThai
        ,t.Ma AS ToaNha
    FROM dbo.MayBan m
    JOIN dbo.ToaNha t ON t.Id = m.ToaNhaId
    ORDER BY m.Ma;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_LayGiaoDichTheoNgay
    @MaMay VARCHAR(20)
    ,@Ngay DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @Ngay = ISNULL(@Ngay, CAST(GETDATE() AS DATE));

    SELECT
        MaGiaoDich AS Ma
        ,MaKhay
        ,TenSanPham
        ,SoTien
        ,PhuongThuc
        ,ThoiGian
    FROM dbo.vw_GiaoDichChiTiet
    WHERE MaMay = @MaMay AND CAST(ThoiGian AS DATE) = @Ngay
    ORDER BY ThoiGian DESC, MaGiaoDich DESC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_LayCanhBao
    @MaMay VARCHAR(20)
    ,@ChuaXuLy BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        c.Id
        ,k.Ma AS MaKhay
        ,c.Loai
        ,c.MucDo
        ,c.NoiDung
        ,c.DaXuLy
        ,c.ThoiGian
    FROM dbo.CanhBao c
    JOIN dbo.MayBan m ON m.Id = c.MayBanId
    LEFT JOIN dbo.KhayHang k ON k.Id = c.KhayHangId
    WHERE m.Ma = @MaMay AND (@ChuaXuLy = 0 OR c.DaXuLy = 0)
    ORDER BY c.ThoiGian DESC, c.Id DESC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_LayDoanhThu7Ngay
    @MaMay VARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @HomNay DATE = CAST(GETDATE() AS DATE);

    SELECT
        DATEADD(DAY, n.SoNgay, @HomNay) AS Ngay
        ,ISNULL(d.SoGiaoDich, 0) AS SoGiaoDich
        ,ISNULL(d.TongTien, 0) AS TongTien
    FROM dbo.MayBan m
    CROSS JOIN (VALUES
        (-6)
        ,(-5)
        ,(-4)
        ,(-3)
        ,(-2)
        ,(-1)
        ,(0)
    ) n(SoNgay)
    LEFT JOIN dbo.vw_DoanhThuTheoNgay d ON d.MaMay = m.Ma AND d.Ngay = DATEADD(DAY, n.SoNgay, @HomNay)
    WHERE m.Ma = @MaMay
    ORDER BY Ngay;
END;
GO

SET NOEXEC OFF;
