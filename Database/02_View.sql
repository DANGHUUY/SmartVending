IF DB_NAME() <> N'SmartVending'
BEGIN
    PRINT N'Hãy chọn database SmartVending.';
    SET NOEXEC ON;
END;
GO

CREATE OR ALTER VIEW dbo.vw_TonKhoKhay AS
SELECT
    m.Ma AS MaMay
    ,k.Ma AS MaKhay
    ,s.Ten AS TenSanPham
    ,s.Gia
    ,k.TonKho
    ,k.SucChua
    ,k.BiKet
FROM dbo.KhayHang k
JOIN dbo.MayBan m ON m.Id = k.MayBanId
JOIN dbo.SanPham s ON s.Id = k.SanPhamId;
GO

CREATE OR ALTER VIEW dbo.vw_GiaoDichChiTiet AS
SELECT
    m.Ma AS MaMay
    ,g.Ma AS MaGiaoDich
    ,k.Ma AS MaKhay
    ,s.Ten AS TenSanPham
    ,g.SoTien
    ,g.PhuongThuc
    ,g.ThoiGian
FROM dbo.GiaoDich g
JOIN dbo.MayBan m ON m.Id = g.MayBanId
JOIN dbo.KhayHang k ON k.Id = g.KhayHangId
JOIN dbo.SanPham s ON s.Id = k.SanPhamId;
GO

CREATE OR ALTER VIEW dbo.vw_DoanhThuTheoNgay AS
SELECT
    m.Ma AS MaMay
    ,CAST(g.ThoiGian AS DATE) AS Ngay
    ,COUNT(*) AS SoGiaoDich
    ,SUM(CAST(g.SoTien AS BIGINT)) AS TongTien
FROM dbo.GiaoDich g
JOIN dbo.MayBan m ON m.Id = g.MayBanId
GROUP BY m.Ma, CAST(g.ThoiGian AS DATE);
GO

CREATE OR ALTER VIEW dbo.vw_CanhBaoChuaXuLy AS
SELECT
    c.Id
    ,m.Ma AS MaMay
    ,k.Ma AS MaKhay
    ,c.Loai
    ,c.MucDo
    ,c.NoiDung
    ,c.DaXuLy
    ,c.ThoiGian
FROM dbo.CanhBao c
JOIN dbo.MayBan m ON m.Id = c.MayBanId
LEFT JOIN dbo.KhayHang k ON k.Id = c.KhayHangId
WHERE c.DaXuLy = 0;
GO

SET NOEXEC OFF;
