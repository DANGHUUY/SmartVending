using System.Globalization;

namespace VendingDesktop;

internal static class TienViet
{
    private static readonly CultureInfo VanHoa = CultureInfo.GetCultureInfo("vi-VN");

    public static string DinhDang(long soTien) => soTien.ToString("N0", VanHoa) + " đ";
}
