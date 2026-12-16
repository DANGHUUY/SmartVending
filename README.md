# Smart Vending Machine

Máy bán nước `SVM01` được mô phỏng bằng WPF. VendingServer là tiến trình truy cập SQL Server LocalDB, điều phối MQTT và phục vụ API cùng trang quản lý web.

## 1. Chuẩn bị

- Máy Windows có **.NET SDK hỗ trợ .NET 8** để chạy solution gồm ASP.NET Core và hai ứng dụng WPF. Có thể mở `SmartVending.sln` trong Visual Studio với workload **.NET desktop development** và **ASP.NET and web development**.
- Cài **SQL Server Express LocalDB** và dùng **SSMS** hoặc SQL Server Object Explorer trong Visual Studio để chạy script. Instance mặc định là `(localdb)\MSSQLLocalDB` với Windows Authentication.
- Ba ứng dụng dùng cùng broker MQTT. Mặc định là `broker.hivemq.com:1883`. Có thể dùng **Mosquitto** trên máy nếu muốn kiểm thử cục bộ. Các gói NuGet được khai báo trong project và được khôi phục khi chạy bằng .NET SDK.

## 2. Tạo cơ sở dữ liệu

1. Kết nối `(localdb)\MSSQLLocalDB` bằng Windows Authentication. Tạo cơ sở dữ liệu tên **`SmartVending`** nếu chưa có.
2. Chọn `SmartVending` trong danh sách database của cửa sổ truy vấn. Mở và chạy từng script theo thứ tự sau, trong cùng cơ sở dữ liệu.
   1. [01_TaoBang.sql](Database/01_TaoBang.sql)
   2. [02_View.sql](Database/02_View.sql)
   3. [03_Proc.sql](Database/03_Proc.sql)
   4. [04_DuLieuMau.sql](Database/04_DuLieuMau.sql)

> **Chạy lại `01_TaoBang.sql` sẽ xóa các bảng và làm mất dữ liệu hiện có.** Chỉ chạy chuỗi 01 → 04 khi khởi tạo hoặc chủ động dựng lại dữ liệu mẫu.

Script dữ liệu mẫu tạo máy `SVM01`, tám khay A1–B4 và tài khoản `admin` / `123456` cùng `nhanvien1` / `123456`.

## 3. Bật hệ thống

Mở ba cửa sổ PowerShell tại thư mục chứa `SmartVending.sln`. Chạy từng bước trong một cửa sổ riêng và giữ các tiến trình đã mở.

| Thứ tự | Thành phần | Lệnh hoặc địa chỉ |
|---|---|---|
| 1 | VendingServer | `dotnet run --project .\VendingServer` |
| 2 | VendingDevice | `dotnet run --project .\VendingDevice` |
| 3 | VendingAdmin | `dotnet run --project .\VendingAdmin`, rồi đăng nhập bằng tài khoản mẫu |
| 4 | Web | Mở [trang máy bán nước](http://localhost:5000/) |

Khi dùng broker cục bộ, khởi động broker trước bước 1. Ví dụ, với Mosquitto lắng nghe cổng 18837 trên cùng máy, đặt hai biến sau trong **cả ba** cửa sổ PowerShell trước khi chạy ứng dụng.

```powershell
$env:Mqtt__Host = '127.0.0.1'
$env:Mqtt__Port = '18837'
```

VendingAdmin gọi API ở `http://localhost:5000` theo mặc định. Nếu chạy VendingAdmin trên máy Windows khác, đặt `Api__BaseUrl` thành địa chỉ HTTP của máy chạy VendingServer.

### Mở web trên điện thoại

1. Kết nối điện thoại và máy chạy VendingServer vào cùng mạng Wi-Fi.
2. Trên máy chạy VendingServer, dùng `ipconfig` để tìm địa chỉ IPv4 của bộ điều hợp Wi-Fi đang dùng.
3. Trên điện thoại, mở `http://<IPv4-của-máy-chạy-Server>:5000/`, ví dụ `http://192.168.1.20:5000/`. Nếu truy cập từ máy tính được nhưng từ điện thoại không được, kiểm tra tường lửa của máy chạy Server có cho phép kết nối đến cổng TCP 5000 trên mạng nội bộ.

Trang khách hiển thị tên sản phẩm, giá và tồn kho. Đăng nhập trên web để xem số liệu quản lý, cảnh báo và gửi lệnh.

## 4. Đưa Device về dữ liệu mẫu

1. Đóng VendingDevice.
2. Xóa `vending-device-state.json` nằm cạnh **`VendingDevice.exe` đang dùng**. Ví dụ với bản Debug mặc định, file ở `VendingDevice\bin\Debug\net8.0-windows\vending-device-state.json`.
3. Mở lại VendingDevice. Khi thiếu file, Device khởi tạo số tồn và trạng thái khay từ dữ liệu mặc định trong code.

Thao tác này xóa hàng đợi giao dịch và cảnh báo cục bộ của Device. Lịch sử giao dịch và lệnh đã lưu vẫn nằm trong SQL. Khi Device nối MQTT, telemetry tiếp theo đồng bộ tồn kho từ Device về Server.
