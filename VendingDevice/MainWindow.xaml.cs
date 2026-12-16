using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using VendingDevice.Controllers;
using VendingDevice.Models;

namespace VendingDevice;

public partial class MainWindow : Window
{
    private readonly VendingController controller;
    private TinHieuQuang camBienTruoc = TinHieuQuang.Cho;
    private KhayHang? khayDangNha;
    private KhayHang? khayDangXem;

    public MainWindow() : this(App.MaMayMacDinh)
    {
    }

    internal MainWindow(string maMay)
    {
        controller = new VendingController(Dispatcher, maMay);
        InitializeComponent();
        Title = $"VendingDevice · {maMay}";
        TieuDeMay.Text = $"Máy bán nước {maMay}";
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        AnhMay.Source = TaiAnh("may.png");
        LuoiKhay.ItemsSource = controller.Khay;
        ChonKhayKet.ItemsSource = controller.Khay;
        ChonKhayKet.SelectedIndex = 0;
        controller.OnDataUpdated += HienThiMay;
        controller.OnMqttStatusChanged += HienThiMqtt;
        Loaded += (_, _) => controller.Start();
        HienThiQr();
    }

    private void HienThiMay(HienThiThietBi may)
    {
        TrangThaiMay.Text = "Trạng thái máy · " + may.TrangThai;
        SoGoi.Text = $"Đã gửi {may.DaGui} gói · Giao dịch đang chờ {may.DangCho}";
        NhietDo.Value = may.NhietDo;
        NhietDoHienThi.Text = $"Nhiệt độ {may.NhietDo:0.0} °C";
        ThongDiepMay.Text = may.ThongDiep;
        LuoiKhay.IsEnabled = !may.DangNha;
        TaoKet.IsEnabled = !may.DangNha;
        KetKhiNha.IsEnabled = !may.DangNha;
        ThanhToanPanel.IsEnabled = !may.DangNha;
        ThanhToanPanel.Visibility = may.KhayDaChon is null ? Visibility.Collapsed : Visibility.Visible;
        ChiTietDon.Text = may.KhayDaChon is { } khay ? $"{khay.Ma} · {khay.Ten} · {khay.GiaHienThi}" : "";
        MaDon.Text = may.MaGiaoDich ?? "";

        (CamBienQuang.Text, CamBienQuang.Foreground) = may.CamBien switch
        {
            TinHieuQuang.DangKiemTra => ("Cảm biến quang · Đang kiểm tra", Brushes.DarkGoldenrod),
            TinHieuQuang.ThanhCong => ("Cảm biến quang · Đã thấy chai rơi", Brushes.DarkGreen),
            TinHieuQuang.Ket => ("Cảm biến quang · Không thấy chai rơi", Brushes.DarkRed),
            _ => ("Cảm biến quang · Sẵn sàng", Brushes.Black)
        };

        // Khi nhả xong, KhayDaChon đã bị xóa nên phải nhớ khay từ lúc đang nhả.
        if (may.DangNha)
            khayDangNha = may.KhayDaChon;
        // Sự kiện này lặp lại mỗi 3 giây, chỉ thả chai đúng lúc cảm biến đổi trạng thái.
        if (camBienTruoc == TinHieuQuang.DangKiemTra && may.CamBien == TinHieuQuang.ThanhCong && khayDangNha is not null)
            ThaChai(khayDangNha);
        camBienTruoc = may.CamBien;
        HienThiXemNhanh();
    }

    // Khi chưa chọn khay, sản phẩm đang được rê chuột tạm thay cho thông điệp của máy.
    private void HienThiXemNhanh()
    {
        var dangXem = khayDangXem is not null && ThanhToanPanel.Visibility != Visibility.Visible;
        XemNhanh.DataContext = khayDangXem;
        XemNhanh.Visibility = dangXem ? Visibility.Visible : Visibility.Collapsed;
        ThongDiepMay.Visibility = dangXem ? Visibility.Hidden : Visibility.Visible;
    }

    private void Khay_MouseEnter(object sender, MouseEventArgs e)
    {
        khayDangXem = (sender as FrameworkElement)?.DataContext as KhayHang;
        HienThiXemNhanh();
    }

    private void Khay_MouseLeave(object sender, MouseEventArgs e)
    {
        khayDangXem = null;
        HienThiXemNhanh();
    }

    private void ThaChai(KhayHang khay)
    {
        if (LuoiKhay.ItemContainerGenerator.ContainerFromItem(khay) is not FrameworkElement o)
            return;

        var dinhO = o.TranslatePoint(new Point(o.ActualWidth / 2, 0), KhungMay);
        ChaiTrongTu.Source = ChaiTrongKhay.Source = TaiAnh(khay.Ma.ToLowerInvariant() + ".png");
        Canvas.SetLeft(ChaiTrongTu, dinhO.X - ChaiTrongTu.Width / 2);
        Canvas.SetTop(ChaiTrongTu, dinhO.Y);
        // Chai nằm ngang nên giữ tâm cách hai đầu khay nhận.
        Canvas.SetLeft(ChaiTrongKhay, Math.Clamp(dinhO.X, 210, 580) - ChaiTrongKhay.Width / 2);
        ((Storyboard)FindResource("ChaiRoi")).Begin(this);
    }

    private void HienThiMqtt(bool daNoi, string tin)
    {
        ChamMqtt.Foreground = daNoi ? Brushes.DarkGreen : Brushes.DarkRed;
        TrangThaiMqtt.Text = tin;
    }

    private void ChonKhay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: KhayHang khay })
            controller.ChonKhay(khay);
    }

    private void TaoKet_Click(object sender, RoutedEventArgs e)
    {
        if (ChonKhayKet.SelectedItem is KhayHang khay)
            controller.GiaLapKet(khay);
    }

    private void Huy_Click(object sender, RoutedEventArgs e) => controller.HuyMua();

    private async void ThanhToan_Click(object sender, RoutedEventArgs e)
    {
        var giaLapKet = KetKhiNha.IsChecked == true;
        KetKhiNha.IsChecked = false;
        await controller.XacNhanThanhToan(PhuongThucDaChon, giaLapKet);
    }

    private void NhietDo_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsLoaded)
            controller.DoiNhietDo(e.NewValue);
    }

    private string PhuongThucDaChon => (PhuongThuc?.SelectedItem as ComboBoxItem)?.Content as string ?? "VietQR";

    private void PhuongThuc_SelectionChanged(object sender, SelectionChangedEventArgs e) => HienThiQr();

    private void HienThiQr()
    {
        if (AnhQr is not null)
            AnhQr.Source = TaiAnh(PhuongThucDaChon == "MoMo" ? "momo-demo.png" : "vietqr-demo.png");
    }

    private void AnhKhay_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image { DataContext: KhayHang khay } anh)
            anh.Source = TaiAnh(khay.Ma.ToLowerInvariant() + ".png");
    }

    private static ImageSource? TaiAnh(string ten)
    {
        var duongDan = Path.Combine(AppContext.BaseDirectory, "Assets", ten);
        if (!File.Exists(duongDan))
            return null;

        try
        {
            using var file = File.OpenRead(duongDan);
            var anh = new BitmapImage();
            anh.BeginInit();
            anh.CacheOption = BitmapCacheOption.OnLoad;
            anh.StreamSource = file;
            anh.EndInit();
            anh.Freeze();
            return anh;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        controller.Stop();
        base.OnClosed(e);
    }
}

// KhayHang chỉ báo thay đổi qua ThongTinTon, nên gộp vào đây để giao diện biết khay kẹt hay hết.
internal sealed class TinhTrangKhay : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values[0] is not KhayHang khay ? "" : khay.BiKet ? "Ket" : khay.TonKho == 0 ? "Het" : "Con";

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
