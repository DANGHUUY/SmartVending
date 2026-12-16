using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VendingAdmin.Controllers;
using VendingAdmin.Models;

namespace VendingAdmin;

public partial class MainWindow : Window
{
    private const double NguongQuaNhiet = 10;
    private readonly AdminController controller;
    private readonly ObservableCollection<DongKhay> cacKhay = [];

    internal MainWindow(AdminController controller)
    {
        this.controller = controller;
        InitializeComponent();
        DanhSachKhay.ItemsSource = cacKhay;
        NhanVien.Text = AdminController.NhanVienHienTai is { } nguoi ? $"{nguoi.HoTen} · {nguoi.VaiTro}" : "";
        NgayGiaoDich.SelectedDate = DateTime.Today;
        controller.OnDataUpdated += HienThiTrangThai;
        controller.OnAlertsUpdated += HienThiCanhBao;
        controller.OnHistoryUpdated += danhSach => DanhSachGiaoDich.ItemsSource = danhSach;
        controller.OnNotice += HienThiThongBao;
        controller.OnMqttStatusChanged += (daNoi, tin) =>
        {
            TrangThaiMqtt.Text = tin;
            TrangThaiMqtt.Foreground = daNoi ? Brushes.LightGreen : Brushes.LightCoral;
            NapTatCa.IsEnabled = daNoi;
            ResetLoi.IsEnabled = daNoi;
        };
        Loaded += TaiDanhSachMay;
    }

    private async void TaiDanhSachMay(object sender, RoutedEventArgs e)
    {
        Loaded -= TaiDanhSachMay;
        var danhSach = await controller.LayDanhSachMay();
        if (!IsLoaded || danhSach is null)
            return;

        ChonMay.ItemsSource = danhSach;
        if (danhSach.Length > 0)
            ChonMay.SelectedIndex = 0;
        else
            HienThiThongBao("Chưa có máy bán trong danh sách.");
    }

    private void ChonMay_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ChonMay.SelectedItem is not MayBan may)
            return;

        Title = $"VendingAdmin · {may.Ma}";
        TenMay.Text = may.Ten;
        TrangThaiMay.Text = "Đang tải…";
        OTrangThai.Background = Mau("Ray");
        TrangThaiMay.Foreground = Mau("ChuPhu");
        NhietDo.Text = SoGiaoDich.Text = DoanhThu.Text = "—";
        ToDo(ONhietDo, NhietDo, false);
        cacKhay.Clear();
        DanhSachGiaoDich.ItemsSource = null;
        HienThiCanhBao([]);
        HienThiThongBao("");

        controller.ChonMay(may.Ma);
        if (NgayGiaoDich.SelectedDate is { } ngay)
            _ = controller.TaiLichSu(ngay);
    }

    private void HienThiTrangThai(TrangThaiMay may)
    {
        TenMay.Text = may.Ten;
        TrangThaiMay.Text = may.TrangThai;
        var (nen, chu) = may.TrangThai switch
        {
            "ONLINE" => ("XanhNen", "XanhChu"),
            "WARNING" => ("CamNen", "CamChu"),
            "ERROR" => ("Do", "Khung"),
            _ => ("Ray", "ChuPhu")
        };
        OTrangThai.Background = Mau(nen);
        TrangThaiMay.Foreground = Mau(chu);
        NhietDo.Text = $"{may.NhietDo:0.0} °C";
        ToDo(ONhietDo, NhietDo, may.NhietDo > NguongQuaNhiet);
        SoGiaoDich.Text = may.SoGiaoDichHomNay.ToString();
        DoanhThu.Text = may.DoanhThuHienThi;
        CapNhatKhay(may.Khay);
    }

    // Giữ nguyên các dòng đang hiển thị, để nút Nạp không bị tạo lại giữa lúc người dùng đang bấm.
    private void CapNhatKhay(KhayQuanLy[] khayMoi)
    {
        foreach (var khay in khayMoi)
        {
            if (cacKhay.FirstOrDefault(dong => dong.Ma == khay.Ma) is { } dongCu)
                dongCu.Khay = khay;
            else
                cacKhay.Add(new DongKhay(khay));
        }

        foreach (var dong in cacKhay.Where(dong => !khayMoi.Any(khay => khay.Ma == dong.Ma)).ToArray())
            cacKhay.Remove(dong);
    }

    private void HienThiCanhBao(IReadOnlyList<CanhBao> danhSach)
    {
        DanhSachCanhBao.ItemsSource = danhSach;
        var chuaXuLy = danhSach.Count(item => !item.DaXuLy);
        SoCanhBao.Text = chuaXuLy.ToString();
        ToDo(OCanhBao, SoCanhBao, chuaXuLy > 0);
        HuyHieu.Visibility = chuaXuLy > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HienThiThongBao(string tin)
    {
        ThongBao.Text = tin;
        // Tin cảnh báo từ máy bắt đầu bằng mức độ, ví dụ "CRITICAL · Kẹt khay A1".
        var nghiemTrong = tin.StartsWith("CRITICAL");
        KhungThongBao.BorderThickness = new Thickness(nghiemTrong ? 5 : 1, 1, 1, 1);
        ToDo(KhungThongBao, ThongBao, nghiemTrong);
        ThongBao.FontWeight = nghiemTrong ? FontWeights.Bold : FontWeights.Normal;
    }

    private void ToDo(Border khung, TextBlock chu, bool canhBao)
    {
        khung.Background = Mau(canhBao ? "DoNen" : "Khung");
        khung.BorderBrush = Mau(canhBao ? "Do" : "Vien");
        chu.Foreground = Mau(canhBao ? "DoChu" : "Chu");
    }

    private Brush Mau(string ten) => (Brush)FindResource(ten);

    private void NapTatCa_Click(object sender, RoutedEventArgs e) => controller.GuiLenh("RESTOCK", null);

    private void ResetLoi_Click(object sender, RoutedEventArgs e) => controller.GuiLenh("RESET_ERROR", null);

    private void NapKhay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string maKhay })
            controller.GuiLenh("RESTOCK", maKhay);
    }

    private async void TaiGiaoDich_Click(object sender, RoutedEventArgs e)
    {
        if (NgayGiaoDich.SelectedDate is not { } ngay)
        {
            HienThiThongBao("Chọn ngày để xem giao dịch.");
            return;
        }
        TaiGiaoDich.IsEnabled = false;
        try { await controller.TaiLichSu(ngay); }
        finally { TaiGiaoDich.IsEnabled = true; }
    }

    private async void TaiCanhBao_Click(object sender, RoutedEventArgs e)
    {
        TaiCanhBao.IsEnabled = false;
        try { await controller.TaiLichSuCanhBao(); }
        finally { TaiCanhBao.IsEnabled = true; }
    }

    protected override void OnClosed(EventArgs e)
    {
        controller.Stop();
        base.OnClosed(e);
    }
}
