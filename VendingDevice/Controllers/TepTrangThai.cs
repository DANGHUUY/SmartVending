using System.IO;
using System.Text.Json;
using VendingDevice.Models;

namespace VendingDevice.Controllers;

internal sealed class TepTrangThai(string maMay)
{
    private readonly string duongDan = Path.Combine(AppContext.BaseDirectory, $"vending-device-state.{Uri.EscapeDataString(maMay)}.json");
    private static readonly JsonSerializerOptions TuyChon = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public TrangThaiDaLuu? Doc()
    {
        // Chuyển file cũ sang tên mới của SVM01 trong lần đọc đầu tiên.
        if (maMay == App.MaMayMacDinh && !File.Exists(duongDan))
        {
            var duongDanCu = Path.Combine(AppContext.BaseDirectory, "vending-device-state.json");
            if (File.Exists(duongDanCu))
                File.Move(duongDanCu, duongDan);
        }

        try
        {
            using var tep = File.OpenRead(duongDan);
            return JsonSerializer.Deserialize<TrangThaiDaLuu>(tep, TuyChon)
                ?? throw new InvalidDataException("File trạng thái rỗng.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public void Luu(TrangThaiDaLuu trangThai)
    {
        var tepTam = duongDan + ".tmp";
        using (var tep = File.Create(tepTam))
        {
            JsonSerializer.Serialize(tep, trangThai, TuyChon);
            tep.Flush(flushToDisk: true);
        }
        // Chỉ thay bản cũ khi đã ghi xong toàn bộ trạng thái mới.
        File.Move(tepTam, duongDan, overwrite: true);
    }
}
