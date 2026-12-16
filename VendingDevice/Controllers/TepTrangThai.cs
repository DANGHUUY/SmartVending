using System.IO;
using System.Text.Json;
using VendingDevice.Models;

namespace VendingDevice.Controllers;

internal static class TepTrangThai
{
    private static readonly string DuongDan = Path.Combine(AppContext.BaseDirectory, "vending-device-state.json");
    private static readonly JsonSerializerOptions TuyChon = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static TrangThaiDaLuu? Doc()
    {
        try
        {
            using var tep = File.OpenRead(DuongDan);
            return JsonSerializer.Deserialize<TrangThaiDaLuu>(tep, TuyChon)
                ?? throw new InvalidDataException("File trạng thái rỗng.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public static void Luu(TrangThaiDaLuu trangThai)
    {
        var tepTam = DuongDan + ".tmp";
        using (var tep = File.Create(tepTam))
        {
            JsonSerializer.Serialize(tep, trangThai, TuyChon);
            tep.Flush(flushToDisk: true);
        }
        // Chỉ thay bản cũ khi đã ghi xong toàn bộ trạng thái mới.
        File.Move(tepTam, DuongDan, overwrite: true);
    }
}
