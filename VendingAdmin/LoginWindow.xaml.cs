using System.Windows;
using VendingAdmin.Controllers;

namespace VendingAdmin;

public partial class LoginWindow : Window
{
    private readonly AdminController controller;
    private bool daMoQuanLy;
    private bool daDong;

    public LoginWindow()
    {
        InitializeComponent();
        controller = new AdminController(Dispatcher);
        Loaded += (_, _) => TenDangNhap.Focus();
    }

    private async void DangNhap_Click(object sender, RoutedEventArgs e)
    {
        NutDangNhap.IsEnabled = false;
        LoiDangNhap.Text = "";
        var loi = await controller.DangNhap(TenDangNhap.Text.Trim(), MatKhau.Password);
        if (daDong)
            return;

        NutDangNhap.IsEnabled = true;
        if (loi is not null)
        {
            LoiDangNhap.Text = loi;
            return;
        }

        MatKhau.Clear();
        var quanLy = new MainWindow(controller);
        Application.Current.MainWindow = quanLy;
        quanLy.Show();
        daMoQuanLy = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        daDong = true;
        if (!daMoQuanLy)
            controller.Stop();
        base.OnClosed(e);
    }
}
