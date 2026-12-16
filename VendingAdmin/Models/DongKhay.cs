using System.ComponentModel;

namespace VendingAdmin.Models;

// Một dòng trong bảng tồn kho. Dòng được giữ nguyên, chỉ thay số liệu bên trong khi có status mới.
internal sealed class DongKhay(KhayQuanLy khay) : INotifyPropertyChanged
{
    private KhayQuanLy khay = khay;

    public string Ma { get; } = khay.Ma;

    public KhayQuanLy Khay
    {
        get => khay;
        set
        {
            if (khay == value)
                return;

            khay = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Khay)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
