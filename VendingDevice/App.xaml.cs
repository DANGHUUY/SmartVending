using System.Windows;

namespace VendingDevice;

public partial class App : Application
{
    internal const string MaMayMacDinh = "SVM01";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var viTri = Array.IndexOf(e.Args, "--ma-may");
        var maMay = viTri >= 0
            ? e.Args.ElementAtOrDefault(viTri + 1) ?? ""
            : Environment.GetEnvironmentVariable("VendingDevice__MaMay") ?? MaMayMacDinh;
        if (string.IsNullOrWhiteSpace(maMay) || maMay.Length > 20 ||
            maMay.Any(kyTu => kyTu is '/' or '+' or '#' || char.IsControl(kyTu)))
        {
            MessageBox.Show("Mã máy phải có 1–20 ký tự và không chứa /, +, # hoặc ký tự điều khiển.",
                "VendingDevice", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        MainWindow = new MainWindow(maMay);
        MainWindow.Show();
    }
}
