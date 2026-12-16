# Smart Vending Machine — Bản nháp Người 1

## Chương 1. Tổng quan về hệ thống máy bán nước thông minh

Chương này trình bày phạm vi mô phỏng, các thành phần của hệ thống, khái niệm nền tảng và công cụ được sử dụng trong triển khai.

### 1.1 Tổng quan hệ thống

Hệ thống Smart Vending Machine mô phỏng hoạt động bán nước của máy `SVM01`, từ chọn khay, xác nhận thanh toán, nhả sản phẩm đến cập nhật tồn kho, doanh thu và cảnh báo. Việc theo dõi được thực hiện bằng ứng dụng quản lý WPF hoặc trang web. Trang web phục vụ cả việc tra cứu sản phẩm của khách và việc điều khiển máy sau khi đăng nhập.

Các thành phần và kênh liên lạc được trình bày tại Hình 1.1. VendingDevice và VendingAdmin trao đổi thông điệp với VendingServer thông qua broker MQTT. Giao diện web sử dụng HTTP để gọi API. VendingAdmin cũng sử dụng API để đăng nhập, tải trạng thái ban đầu và tra cứu lịch sử. Việc đọc và ghi SQL Server LocalDB được thực hiện tại VendingServer thông qua stored procedure.

```mermaid
flowchart LR
    D["VendingDevice · WPF"] <-->|MQTT| M["Broker MQTT"]
    A["VendingAdmin · WPF"] <-->|MQTT| M
    S["VendingServer · ASP.NET Core"] <-->|MQTT| M
    A <-->|HTTP| S
    W["Trang web · trình duyệt"] <-->|HTTP| S
    S <-->|Stored procedure| Q[("SQL Server LocalDB · SmartVending")]
```

*Hình 1.1. Kiến trúc tổng quan của hệ thống Smart Vending Machine*

Tại Device, giao dịch chỉ được tạo khi cảm biến quang mô phỏng xác nhận chai đã rơi. Tồn kho và trạng thái kẹt được truyền trong telemetry. Tại Server, doanh thu được tính từ dữ liệu giao dịch và được gửi cùng trạng thái máy. Việc nạp hàng có thể được yêu cầu từ desktop hoặc web. Cả hai đường gửi đều sử dụng cùng một hàm xử lý tại Server.

#### 1.1.1 Khái niệm sử dụng

- **MQTT** là giao thức truyền thông điệp theo cơ chế phát và đăng ký nhận. Client phát thông điệp vào một topic. Broker chuyển thông điệp cho các client đã đăng ký bộ lọc phù hợp. [1]
- **QoS** là mức bảo đảm chuyển giao trong MQTT. QoS 0 chuyển tối đa một lần và có thể mất gói. QoS 1 chuyển ít nhất một lần và có thể sinh bản sao. QoS 2 chuyển đúng một lần ở tầng giao thức. Telemetry của dự án dùng QoS 0, còn giao dịch dùng QoS 1 và được kiểm tra trùng theo mã tại Server. [1]
- **Web API** cung cấp các chức năng hoặc dữ liệu qua HTTP. Mỗi endpoint được gọi bằng phương thức và URL, chẳng hạn GET để đọc trạng thái và POST để gửi lệnh. Dự án triển khai các endpoint bằng ASP.NET Core Minimal API và trả JSON. [2]
- **Stored procedure** là tập hợp lệnh được lưu trong cơ sở dữ liệu và được gọi theo tên. Thủ tục có thể nhận tham số, thực hiện thao tác SQL và trả kết quả. Trong dự án, thủ tục lưu được dùng để đọc trạng thái, cập nhật tồn kho và ghi giao dịch. [4]
- **Model–View–Controller (MVC)** tách dữ liệu, cách hiển thị và logic xử lý. Model biểu diễn dữ liệu khay và giao dịch. View trình bày dữ liệu trên cửa sổ WPF. Controller xử lý thao tác và điều phối cập nhật. Cách tổ chức này được áp dụng cho hai ứng dụng WPF. [3] [5]

### 1.3 Công cụ sử dụng

Các công cụ, nền tảng và thư viện xuất hiện trong phần triển khai được trình bày tại Bảng 1.1.

**Bảng 1.1. Công cụ và công nghệ sử dụng**

| Công cụ hoặc công nghệ | Vai trò |
|---|---|
| .NET 8 và C# | Nền tảng triển khai VendingServer, VendingDevice và VendingAdmin. |
| WPF và XAML | Xây dựng cửa sổ mô phỏng máy bán và cửa sổ quản lý trên Windows. [3] |
| ASP.NET Core Minimal API | Đăng ký các endpoint HTTP tại VendingServer và phục vụ trang `wwwroot/index.html` tại cổng 5000. [2] |
| MQTT và M2MqttDotnetCore 1.1.0 | Phát và nhận telemetry, giao dịch, cảnh báo, trạng thái và lệnh. Broker mặc định được cấu hình là `broker.hivemq.com:1883`. |
| SQL Server LocalDB và Microsoft.Data.SqlClient 6.1.8 | Lưu trữ dữ liệu trong `SmartVending` và cho phép VendingServer thực thi stored procedure bằng lệnh có tham số. |
| `System.Text.Json` | Đọc và tạo JSON theo cấu trúc gói tin MQTT. |
| HTML và JavaScript | Hiển thị khay hàng và chức năng quản lý trên trình duyệt. API được gọi bằng `fetch`. |

MQTTX được nêu trong kế hoạch để thử publish và subscribe thủ công. Ảnh sản phẩm và ảnh máy dùng trong giao diện được tạo bằng công cụ AI. Tệp ảnh máy được sử dụng có tên `may.png`.

**Kết luận chương 1.** Kiến trúc phân định rõ chức năng mô phỏng, xử lý tập trung, quản lý và lưu trữ. Từ kiến trúc này, đường đi của thông điệp MQTT và cách xử lý yêu cầu HTTP được phân tích trong chương 2.

## Chương 2. Phân tích và thiết kế hệ thống

Trong phần phân tích tầng Server, việc tiếp nhận dữ liệu được mô tả theo vai trò và theo hai luồng nghiệp vụ chính.

### 2.2 Phân tích và thiết kế tầng Server

Phần đầu topic MQTT được cắt trong callback `Client_MqttMsgPublishReceived` tại `Program.cs`. Giá trị `device` hoặc `admin` được dùng để chọn `DeviceController` hoặc `AdminController` trước khi gọi `ProcessReceivedData`. Hai controller được kế thừa từ `BaseController`. Phần xử lý chung kiểm tra cấu trúc topic và mã máy. Yêu cầu nạp hàng qua HTTP được tiếp nhận tại `ApiEndpoints` rồi chuyển đến `AdminController.XuLyLenh`. Cách phân luồng được trình bày tại Hình 2.1.

```mermaid
flowchart TD
    M["Broker MQTT"] --> P["Program.Client_MqttMsgPublishReceived"]
    P --> R{"switch theo role"}
    R -->|device| D["DeviceController"]
    R -->|admin| A["AdminController"]
    W["POST /api/may-ban/{ma}/lenh"] --> E["ApiEndpoints.GuiLenh"]
    E --> X["AdminController.XuLyLenh"]
    A --> X
    D -. Kế thừa .-> B["BaseController"]
    A -. Kế thừa .-> B
    D --> Q["Database · stored procedure"]
    X --> Q
```

*Hình 2.1. Phân luồng controller của VendingServer*

Đối với telemetry, `sp_CapNhatMayBan` và các lần gọi `sp_CapNhatKhayHang` được thực thi trong cùng một giao dịch SQL. Đối với cảnh báo, `sp_ThemCanhBao` trả mã định danh mới để Server dựng gói alert. `sp_LayTrangThaiMay` trả thông tin máy và danh sách khay trong hai tập kết quả. Thủ tục `sp_DanhDauOffline` được gọi mỗi 5 giây và trả mã những máy vừa chuyển sang `OFFLINE` khi quá 10 giây chưa nhận telemetry hoặc chưa ghi nhận lần online.

#### 2.2.1 Luồng mua hàng thành công

Luồng mua A1 được trình bày tại Hình 2.2. Sau khi chai được xác nhận đã rơi, giao dịch được đưa vào hàng đợi cục bộ cùng mã đã tạo tại Device. Trên Server, `sp_ThemGiaoDich` ngăn ghi trùng mã. Việc cập nhật tồn kho tại SQL được thực hiện ở nhánh telemetry. Status được dựng lại từ SQL và phát tới VendingAdmin.

```mermaid
---
config:
  sequence:
    actorMargin: 18
    width: 95
    mirrorActors: false
    messageFontSize: 13
    noteFontSize: 12
---
sequenceDiagram
    autonumber
    actor K as Khách
    participant D as VendingDevice
    participant M as Broker MQTT
    participant S as VendingServer
    participant Q as LocalDB
    participant A as VendingAdmin

    K->>D: Chọn khay và xác nhận thanh toán
    D->>D: Xác nhận chai rơi rồi trừ tồn<br/>Lưu giao dịch vào hàng đợi
    D->>M: device/SVM01/transaction
    M-->>D: PUBACK từ broker
    M->>S: device/SVM01/transaction
    S->>Q: sp_ThemGiaoDich
    D->>M: device/SVM01/telemetry
    M->>S: device/SVM01/telemetry
    S->>Q: sp_CapNhatMayBan<br/>sp_CapNhatKhayHang
    S->>Q: sp_LayTrangThaiMay
    S->>M: server/SVM01/status
    M-->>A: server/SVM01/status
    Note over S,A: Server phát status sau khi lưu giao dịch<br/>và sau khi cập nhật telemetry.
```

*Hình 2.2. Sơ đồ tuần tự mua hàng thành công* [Tệp Mermaid](../SoDo/mua-hang-thanh-cong.mmd)

#### 2.2.2 Luồng gửi lệnh nạp hàng

Luồng nạp đầy từ VendingAdmin được trình bày tại Hình 2.3. Lệnh `RESTOCK` được phát qua MQTT. `sp_NapHang` cập nhật tồn kho, đóng cảnh báo tồn và ghi lịch sử lệnh trong cùng một giao dịch SQL. Device nhận lệnh, nạp đầy các khay mô phỏng và gửi telemetry. Luồng web gọi `POST /api/may-ban/{ma}/lenh` và sử dụng cùng hàm `AdminController.XuLyLenh`.

```mermaid
---
config:
  sequence:
    actorMargin: 18
    width: 95
    mirrorActors: false
    messageFontSize: 13
    noteFontSize: 12
---
sequenceDiagram
    autonumber
    actor N as Nhân viên
    participant A as VendingAdmin
    participant M as Broker MQTT
    participant S as VendingServer
    participant Q as LocalDB
    participant D as VendingDevice

    N->>A: Bấm Nạp đầy hàng
    A->>M: admin/SVM01/command<br/>RESTOCK, maKhay null
    M->>S: admin/SVM01/command
    S->>Q: sp_NapHang<br/>Nạp đầy và ghi lịch sử lệnh
    S->>M: server/SVM01/command
    M-->>D: server/SVM01/command
    D->>D: Nạp đầy các khay mô phỏng<br/>Lưu trạng thái cục bộ
    D->>M: device/SVM01/telemetry
    M->>S: device/SVM01/telemetry
    S->>Q: sp_CapNhatMayBan<br/>sp_CapNhatKhayHang<br/>sp_LayTrangThaiMay
    S->>M: server/SVM01/status
    M-->>A: server/SVM01/status
    Note over A,S: Server cũng phát status ngay sau khi gửi lệnh.
```

*Hình 2.3. Sơ đồ tuần tự gửi lệnh nạp hàng* [Tệp Mermaid](../SoDo/admin-nap-hang.mmd)

**Kết luận chương 2.** Việc chọn controller theo vai trò và sử dụng chung hàm xử lý lệnh cho MQTT và HTTP tập trung các quy tắc ghi dữ liệu tại VendingServer. Chương 3 trình bày hợp đồng giao tiếp được hiện thực từ thiết kế này.

## Chương 3. Triển khai hệ thống

Hai kênh giao tiếp được triển khai gồm MQTT cho thông điệp thiết bị và HTTP cho Web API. Payload và phản hồi được truyền ở định dạng JSON.

### 3.1 Giao tiếp MQTT

Bảy loại thông điệp cùng bên publish và bên subscribe được liệt kê tại Bảng 3.1. VendingServer đăng ký `device/SVM01/#` và `admin/SVM01/#`. VendingDevice đăng ký `server/SVM01/command`. VendingAdmin đăng ký `server/SVM01/status` và `server/SVM01/alert`. Telemetry được gửi mỗi 3 giây và được phát thêm sau một số thao tác thay đổi trạng thái. Các client đăng ký lại topic sau khi kết nối được khôi phục.

**Bảng 3.1. Topic MQTT và hướng truyền thông điệp**

| Topic | Publish | Subscribe | QoS khi phát | Nội dung |
|---|---|---|---:|---|
| `device/SVM01/telemetry` | VendingDevice | VendingServer | 0 | Nhiệt độ, trạng thái máy, tồn kho và trạng thái kẹt từng khay. |
| `device/SVM01/transaction` | VendingDevice | VendingServer | 1 | Mã giao dịch, khay, số tiền và phương thức thanh toán mô phỏng. |
| `device/SVM01/alert` | VendingDevice | VendingServer | 1 | Loại cảnh báo, mức độ, nội dung và khay nếu có. |
| `admin/SVM01/command` | VendingAdmin | VendingServer | 1 | Yêu cầu `RESTOCK` hoặc `RESET_ERROR`, kèm mã nhân viên. |
| `server/SVM01/command` | VendingServer | VendingDevice | 1 | Lệnh thiết bị cần thực hiện sau khi xử lý tại Server. |
| `server/SVM01/status` | VendingServer | VendingAdmin | 0 | Trạng thái, doanh thu và tồn kho đọc từ SQL. |
| `server/SVM01/alert` | VendingServer | VendingAdmin | 1 | Cảnh báo có mã định danh của bản ghi vừa được lưu. |

Các payload minh họa được dựng theo model hiện tại, theo thứ tự telemetry, giao dịch và cảnh báo tại Bảng 3.2, Bảng 3.3 và Bảng 3.4. Lệnh gửi vào Server và lệnh Device nhận được trình bày tại Bảng 3.5 và Bảng 3.6. Status và cảnh báo mà VendingAdmin nhận được trình bày tại Bảng 3.7 và Bảng 3.8. Trong ví dụ nạp đầy, `maKhay` có giá trị `null`. Trường này cũng có giá trị `null` trong cảnh báo quá nhiệt của toàn máy.

**Bảng 3.2. Telemetry được VendingDevice phát để VendingServer nhận**

<table>
<thead>
<tr><th><code>device/SVM01/telemetry</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "maMay": "SVM01",
  "nhietDo": 5.5,
  "trangThai": "WARNING",
  "khay": [
    {"ma":"A1","tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"A2","tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"A3","tonKho":8,"sucChua":8,"biKet":false},
    {"ma":"A4","tonKho":2,"sucChua":8,"biKet":false},
    {"ma":"B1","tonKho":4,"sucChua":8,"biKet":false},
    {"ma":"B2","tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"B3","tonKho":0,"sucChua":8,"biKet":false},
    {"ma":"B4","tonKho":3,"sucChua":8,"biKet":false}
  ],
  "thoiGian": "2026-12-13T15:46:13"
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.3. Giao dịch được VendingDevice phát để VendingServer nhận**

<table>
<thead>
<tr><th><code>device/SVM01/transaction</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "ma": "TX20261213154612",
  "maMay": "SVM01",
  "maKhay": "A1",
  "soTien": 12000,
  "phuongThuc": "VietQR",
  "thoiGian": "2026-12-13T15:46:13"
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.4. Cảnh báo được VendingDevice phát để VendingServer nhận**

<table>
<thead>
<tr><th><code>device/SVM01/alert</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "maMay": "SVM01",
  "maKhay": "A2",
  "loai": "JAM",
  "mucDo": "CRITICAL",
  "noiDung": "Kẹt khay A2 (Pepsi Chanh 320ml) - cảm biến quang không xác nhận chai rơi.",
  "thoiGian": "2026-12-13T15:48:05"
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.5. Lệnh được VendingAdmin phát để VendingServer nhận**

<table>
<thead>
<tr><th><code>admin/SVM01/command</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "hanhDong": "RESTOCK",
  "maKhay": null,
  "nhanVienId": 1
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.6. Lệnh được VendingServer phát để VendingDevice nhận**

<table>
<thead>
<tr><th><code>server/SVM01/command</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "hanhDong": "RESTOCK",
  "maKhay": null,
  "thoiGian": "2026-12-13T15:50:00"
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.7. Trạng thái được VendingServer phát để VendingAdmin nhận**

<table>
<thead>
<tr><th><code>server/SVM01/status</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "maMay": "SVM01",
  "ten": "Smart Vending Tòa D3",
  "diaDiem": "Tầng 1, Nhà D3 - ĐHBK Hà Nội",
  "nhietDo": 5.5,
  "trangThai": "WARNING",
  "doanhThuHomNay": 51000,
  "soGiaoDichHomNay": 4,
  "khay": [
    {"ma":"A1","tenSanPham":"Coca-Cola Lon 320ml","gia":12000,"tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"A2","tenSanPham":"Pepsi Chanh 320ml","gia":12000,"tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"A3","tenSanPham":"Nước Aquafina 500ml","gia":8000,"tonKho":8,"sucChua":8,"biKet":false},
    {"ma":"A4","tenSanPham":"Trà Xanh Không Độ","gia":10000,"tonKho":2,"sucChua":8,"biKet":false},
    {"ma":"B1","tenSanPham":"Sting Dâu 330ml","gia":12000,"tonKho":4,"sucChua":8,"biKet":false},
    {"ma":"B2","tenSanPham":"Trà Ô Long TEA+","gia":11000,"tonKho":5,"sucChua":8,"biKet":false},
    {"ma":"B3","tenSanPham":"Nước Revive 500ml","gia":10000,"tonKho":0,"sucChua":8,"biKet":false},
    {"ma":"B4","tenSanPham":"Cà Phê Highlands Lon","gia":15000,"tonKho":3,"sucChua":8,"biKet":false}
  ],
  "thoiGian": "2026-12-13T15:46:14"
}</code></pre></td></tr>
</tbody>
</table>

**Bảng 3.8. Cảnh báo được VendingServer phát để VendingAdmin nhận**

<table>
<thead>
<tr><th><code>server/SVM01/alert</code></th></tr>
</thead>
<tbody>
<tr><td><pre style="font-family:Consolas,monospace;font-size:10pt"><code>{
  "id": 3,
  "maKhay": "A2",
  "loai": "JAM",
  "mucDo": "CRITICAL",
  "noiDung": "Kẹt khay A2 (Pepsi Chanh 320ml) - cảm biến quang không xác nhận chai rơi.",
  "thoiGian": "2026-12-13T15:48:05"
}</code></pre></td></tr>
</tbody>
</table>

### 3.2 Web API

VendingServer phục vụ HTTP tại cổng `5000`. Bảng 3.9 liệt kê đủ tám endpoint, dữ liệu đầu vào và cấu trúc phản hồi thành công. Ký hiệu `{ma}` biểu thị mã máy trong đường dẫn, ví dụ `SVM01`. Hai endpoint POST nhận body kiểu `application/json`. Dữ liệu lỗi nghiệp vụ được trả dưới trường `thongBao`, theo Bảng 3.10.

**Bảng 3.9. URL, Request và Response của Web API**

| Method | URL | Request | Response thành công |
|---|---|---|---|
| POST | `/api/dang-nhap` | Body `{"tenDangNhap":"admin","matKhau":"123456"}`. | `200` với đối tượng `{"id":1,"hoTen":"Quản trị viên","vaiTro":"ADMIN"}` trên bộ dữ liệu mẫu mới. |
| GET | `/api/may-ban` | Không có tham số. | `200` với mảng đối tượng có `ma`, `ten`, `diaDiem`, `trangThai`. |
| GET | `/api/may-ban/{ma}/khay` | Mã máy trên URL. | `200` với mảng đối tượng có `ma`, `tenSanPham`, `gia`, `tonKho`, `sucChua`, `biKet`. |
| GET | `/api/may-ban/{ma}/trang-thai` | Mã máy trên URL. | `200` với đối tượng theo cấu trúc status tại Bảng 3.7. |
| GET | `/api/may-ban/{ma}/giao-dich?ngay=2026-12-13` | Mã máy và query `ngay` tùy chọn dạng `yyyy-MM-dd`. Mặc định dùng ngày hiện tại của SQL Server. | `200` với mảng đối tượng có `ma`, `maKhay`, `tenSanPham`, `soTien`, `phuongThuc`, `thoiGian`. |
| GET | `/api/may-ban/{ma}/canh-bao?chuaXuLy=true` | Mã máy và query boolean `chuaXuLy` tùy chọn. `true` lọc cảnh báo chưa xử lý. `false` hoặc bỏ query trả toàn bộ lịch sử. | `200` với mảng đối tượng có `id`, `maKhay`, `loai`, `mucDo`, `noiDung`, `daXuLy`, `thoiGian`. |
| GET | `/api/may-ban/{ma}/doanh-thu` | Mã máy trên URL. | `200` với mảng bảy ngày có `ngay`, `soGiaoDich`, `tongTien`. Ngày chưa phát sinh giao dịch có số liệu bằng 0. |
| POST | `/api/may-ban/{ma}/lenh` | Mã máy và body, ví dụ `{"hanhDong":"RESTOCK","maKhay":null,"nhanVienId":1}`. Hành động được hỗ trợ gồm `RESTOCK` và `RESET_ERROR`. | `200` với `{"ok":true}`. |

**Bảng 3.10. Phản hồi lỗi nghiệp vụ**

| Mã | Trường hợp được xử lý | Ví dụ Response |
|---:|---|---|
| 400 | Body thiếu hoặc sai, query không hợp lệ, lệnh sai hoặc mã nhân viên không tồn tại. | `{"thongBao":"Nhân viên không tồn tại."}` |
| 401 | Tên đăng nhập hoặc mật khẩu không khớp. | `{"thongBao":"Tên đăng nhập hoặc mật khẩu không đúng."}` |
| 404 | Không tìm thấy mã máy trên các endpoint theo máy. | `{"thongBao":"Mã máy không tồn tại."}` |
| 503 | Thao tác SQL thất bại hoặc không gửi được lệnh qua MQTT. | `{"thongBao":"Tạm thời không truy cập được cơ sở dữ liệu."}` |

Kết quả đăng nhập cung cấp mã nhân viên, họ tên và vai trò. Trang web lưu kết quả trong `localStorage` và tải lại dữ liệu định kỳ mỗi 3 giây. Khi mở cửa sổ quản lý hoặc khi MQTT nối lại, VendingAdmin gọi API trạng thái để lấy thông tin máy và khay. Status nhận qua MQTT tiếp tục cập nhật số liệu trong lúc hoạt động. Thông báo lỗi SQL chi tiết được ghi vào log Server.

**Kết luận chương 3.** Hợp đồng MQTT quy định dữ liệu trao đổi giữa các tiến trình. Web API cung cấp dữ liệu truy vấn và chức năng điều khiển từ trình duyệt. Các khả năng đã triển khai là cơ sở để xác định những giới hạn còn tồn tại.

## Kết luận

Hệ thống đã triển khai luồng bán nước mô phỏng, quản lý tồn kho và điều khiển nạp hàng qua MQTT và Web API.

### Hạn chế

- **Xác thực API.** Endpoint đăng nhập trả thông tin nhân viên. API chưa phát hoặc kiểm tra token cho các yêu cầu quản lý. Lệnh được gửi kèm `nhanVienId`.
- **Độ bền của giao dịch.** Hàng đợi ở Device được lưu cục bộ và mục chờ được gỡ sau PUBACK của broker. PUBACK xác nhận broker đã nhận gói [1]. Cơ chế này chưa có xác nhận ghi SQL trả về Device, nên giao dịch có thể bị mất nếu VendingServer hoặc SQL Server dừng trước khi bản ghi được lưu. Mã giao dịch được dùng để tránh ghi trùng khi cùng gói được nhận lại.
- **Phần cứng.** Mô-tơ, cảm biến và nhiệt độ hiện được mô phỏng bằng WPF. QR và thao tác xác nhận thanh toán chỉ phục vụ luồng mô phỏng, chưa kết nối thiết bị hoặc dịch vụ thanh toán thật.

## Tài liệu tham khảo

1. OASIS. [MQTT Version 3.1.1](https://docs.oasis-open.org/mqtt/mqtt/v3.1.1/os/mqtt-v3.1.1-os.html). Đặc tả giao thức và các mức QoS.
2. Microsoft Learn. [Tutorial: Create a Minimal API with ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/tutorials/min-web-api?view=aspnetcore-8.0).
3. Microsoft Learn. [Windows Presentation Foundation Overview](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview/).
4. Microsoft Learn. [Stored procedures (Database Engine)](https://learn.microsoft.com/en-us/sql/relational-databases/stored-procedures/stored-procedures-database-engine?view=sql-server-ver17).
5. MDN Web Docs. [MVC](https://developer.mozilla.org/en-US/docs/Glossary/MVC).
