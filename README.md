# Document Approval System

**Hệ thống quản lý và phê duyệt tài liệu**  
*Đồ án học phần Phát triển ứng dụng phân tán*

> **Tiến độ (27/12/2026):** Đã hoàn thành chức năng từ tuần 1 đến tuần 6. `Document.Web` (Blazor) đã kết nối API và PostgreSQL, có giao diện demo riêng cho Nhân viên / Trưởng phòng; đang chuẩn bị commit tuần 6. Xác thực và phân quyền bảo mật thực tế là công việc tiếp theo.

## 1. Giới thiệu

Hệ thống số hóa quy trình tạo, gửi và phê duyệt tài liệu trong doanh nghiệp nhỏ có bốn phòng ban: Kinh doanh, Kế toán, Nhân sự và Hành chính.

Phạm vi đồ án là **phê duyệt một cấp**:

- **Employee (nhân viên):** Tạo tài liệu, gửi phê duyệt, xem trạng thái, lịch sử và thông báo.
- **Manager (trưởng phòng):** Nhận tài liệu của phòng ban, phê duyệt hoặc từ chối kèm lý do và xem thông báo.

Các trạng thái tài liệu:

```text
Draft ── Gửi phê duyệt ──> Submitted ── Duyệt ──> Approved
                                     └─ Từ chối ─> Rejected
```

`Approved` và `Rejected` là trạng thái kết thúc trong phiên bản hiện tại.

## 2. Công nghệ

| Thành phần | Công nghệ | Vai trò |
|---|---|---|
| API | .NET 10, ASP.NET Core Minimal API | Xử lý tài liệu và cung cấp REST API |
| Cơ sở dữ liệu | PostgreSQL 17, EF Core 10 / Npgsql | Lưu tài liệu, lịch sử, người dùng và thông báo |
| Message broker | RabbitMQ 4.2 | Truyền sự kiện bất đồng bộ |
| Dịch vụ thông báo | .NET 10 Worker Service, RabbitMQ.Client, Npgsql | Nhận sự kiện và ghi thông báo |
| Giao diện mẫu | HTML, CSS, JavaScript | Bản thiết kế tại `GiaoDien/index.html` |
| Giao diện web | Blazor Web App (.NET 10) | Đã kết nối REST API, hiển thị dữ liệu thật và xử lý nghiệp vụ |
| Triển khai | Docker, Docker Compose | Chạy các dịch vụ độc lập |

## 3. Kiến trúc

```text
   [Trình duyệt]                 [GiaoDien/index.html]
         |                          Mockup độc lập
         v
   [Document.Web - Blazor]
   Nhân viên / Trưởng phòng (demo)
         |
         | HTTP REST qua Docker network
         v
   [Document.Api] --------------------> [RabbitMQ]
         |                                  |
         | EF Core / PostgreSQL             | notification.events
         v                                  v
   [PostgreSQL] <---------------- [Notification.Service]
       (Documents, Histories,           (Consumer / Worker)
        Users, Notifications)
```

`GiaoDien/index.html` được giữ làm bản thiết kế tham khảo. Website Blazor thực tế chạy ở `http://localhost:5400` và giao tiếp với `Document.Api` qua HTTP; các thông báo được Worker ghi vào PostgreSQL để API truy vấn.

Luồng nghiệp vụ đã chạy được từ API và giao diện Blazor:

1. Nhân viên tạo tài liệu `Draft`.
2. Nhân viên gửi tài liệu; API lưu trạng thái `Submitted` và phát `DocumentSubmittedEvent`.
3. `Notification.Service` nhận sự kiện qua hàng đợi `notification.events` và lưu thông báo cho trưởng phòng.
4. Trưởng phòng phê duyệt hoặc từ chối. API phát `DocumentApprovedEvent` hoặc `DocumentRejectedEvent`.
5. Worker lưu thông báo cho người nhận tương ứng; website Blazor có thể đọc và đánh dấu thông báo đã đọc qua API.
6. Trên giao diện demo, trưởng phòng chỉ thấy nút xử lý cho tài liệu đứng đầu hàng chờ của mình; API đã có bước kiểm tra FIFO theo `UpdatedAt` và `Id` (chưa bảo đảm an toàn khi có nhiều yêu cầu đồng thời).

## 4. Cấu trúc thư mục

```text
DocumentApprovalSystem/
├── src/
│   ├── Document.Api/          # Minimal API, EF Core, Publisher, migrations
│   ├── Document.Contracts/    # Các lớp sự kiện dùng chung
│   ├── Notification.Service/  # RabbitMQ Consumer / Worker
│   └── Document.Web/          # Blazor: dashboard, tài liệu, chi tiết, thông báo
├── GiaoDien/
│   └── index.html             # Giao diện mẫu màu sáng
├── docs/
│   ├── requirements.md
│   ├── architecture.md
│   └── weekly-progress.md
├── docker-compose.yml
├── .env.example
└── README.md
```

## 5. Hướng dẫn cài đặt và chạy

### 5.1. Chuẩn bị

- Docker Desktop đang chạy (Docker Compose v2).
- PowerShell / terminal ở thư mục gốc `DocumentApprovalSystem`.
- Git để quản lý và cập nhật mã nguồn.

Do Windows Smart App Control từng chặn các chương trình .NET build cục bộ, đồ án ưu tiên **build và chạy bằng Docker**. Không bắt buộc chạy các tệp `.exe` trên Windows.

### 5.2. Cấu hình môi trường

Tạo `.env` từ tệp mẫu (chỉ làm lần đầu):

```powershell
Copy-Item .env.example .env
```

Sửa `.env` và thay các giá trị `CHANGE_ME` bằng mật khẩu riêng:

```dotenv
POSTGRES_DB=document_approval_db
POSTGRES_USER=user
POSTGRES_PASSWORD=CHANGE_ME

RABBITMQ_USER=docapp
RABBITMQ_PASSWORD=CHANGE_ME
```

**Không commit hoặc gửi `.env` chứa mật khẩu thật lên GitHub.** Tên dịch vụ bên trong Docker Compose là `postgres` và `rabbitmq`, không phải `localhost`.

### 5.3. Khởi chạy các dịch vụ

```powershell
docker compose up -d --build postgres rabbitmq api notification-service web
```

Kiểm tra trạng thái:

```powershell
docker compose ps
```

Các dịch vụ cần xuất hiện:

- `postgres`: `Up (healthy)`.
- `rabbitmq`: `Up (healthy)`.
- `api`: `Up`.
- `notification-service`: `Up`.
- `web`: `Up`.

Địa chỉ truy cập từ máy Windows:

- Website Blazor: <http://localhost:5400/employee/dashboard>
- API health: <http://localhost:5200/health>
- Danh sách tài liệu: <http://localhost:5200/documents>
- RabbitMQ Management: <http://localhost:15672> (đăng nhập bằng tài khoản trong `.env`).

### 5.4. Migration trên cơ sở dữ liệu mới

Nếu chạy trên **database mới hoàn toàn**, cần áp dụng các migration EF Core trước khi sử dụng API. Có thể dùng service `ef-tools` đã cấu hình trong Compose:

```powershell
docker compose run --rm ef-tools sh -c 'dotnet tool install --global dotnet-ef --version 10.0.4 && export PATH="$PATH:/root/.dotnet/tools" && dotnet restore src/Document.Api/Document.Api.csproj --force && dotnet ef database update --project src/Document.Api/Document.Api.csproj --startup-project src/Document.Api/Document.Api.csproj'
```

Các migration hiện có gồm `InitialCreate` và `AddNotificationEventId` (bổ sung `EventId` cùng chỉ mục chống trùng). Nếu database đã được cập nhật, không cần tạo migration mới.

**Không sử dụng `docker compose down -v`** khi muốn giữ nguyên dữ liệu PostgreSQL/RabbitMQ.

### 5.5. Xem log

```powershell
docker compose logs --tail 50 api
docker compose logs --tail 50 notification-service
```

Để dừng dịch vụ mà vẫn giữ dữ liệu:

```powershell
docker compose down
```

### 5.6. Mở giao diện Blazor đã kết nối API

Sau khi các container đã chạy, mở các trang bằng trình duyệt Windows:

| Giao diện | Đường dẫn | Chức năng |
|---|---|---|
| Nhân viên – Tổng quan | <http://localhost:5400/employee/dashboard> | Thống kê tài liệu cá nhân, vị trí chờ xử lý |
| Nhân viên – Tài liệu | <http://localhost:5400/documents> | Xem, tìm kiếm, lọc và gửi bản nháp |
| Nhân viên – Tạo tài liệu | <http://localhost:5400/create-document> | Tạo tài liệu mới trong PostgreSQL |
| Nhân viên – Thông báo | <http://localhost:5400/employee/notifications> | Xem, đánh dấu đã đọc |
| Trưởng phòng – Tổng quan | <http://localhost:5400/manager/dashboard> | Thống kê và hàng chờ FIFO |
| Trưởng phòng – Quản lý tài liệu | <http://localhost:5400/manager/documents> | Xem và phê duyệt / từ chối tài liệu đến lượt |
| Trưởng phòng – Thông báo | <http://localhost:5400/manager/notifications> | Xem thông báo tài liệu được gửi đến |
| Chi tiết & lịch sử (đang dùng chung) | <http://localhost:5400/document-detail> | Xem thông tin và lịch sử theo mã tài liệu |

Hai giao diện hiện là **demo theo đường dẫn**, với tài khoản mẫu nhân viên ID `2` và trưởng phòng ID `1`. Chưa có đăng nhập thật, không xem đây là cơ chế bảo mật hay phân quyền truy cập.

### 5.7. Mở giao diện HTML mẫu

```powershell
Start-Process .\GiaoDien\index.html
```

`GiaoDien/index.html` chỉ là mockup tham khảo, các thao tác mô phỏng trong file này **không lưu vào API/PostgreSQL**. Thiết kế ưu tiên màu sáng, mã tài liệu chỉ hiển thị số và không thêm dấu `#`.

## 6. REST API đã xây dựng

### 6.1. Tài liệu

| Phương thức | Endpoint | Chức năng |
|---|---|---|
| GET | `/health` | Kiểm tra API |
| POST | `/documents` | Tạo tài liệu Draft |
| GET | `/documents` | Liệt kê, lọc theo `status`, `createdById`, `approverId` |
| GET | `/documents/{id}` | Xem tài liệu |
| POST | `/documents/{id}/submit` | Gửi tài liệu chờ duyệt |
| POST | `/documents/{id}/approve` | Trưởng phòng phê duyệt |
| POST | `/documents/{id}/reject` | Trưởng phòng từ chối kèm lý do |
| GET | `/documents/{id}/history` | Xem lịch sử xử lý |

Ví dụ tạo tài liệu trong PowerShell:

```powershell
$body = @{
    title = "De xuat mua thiet bi"
    documentType = "PurchaseRequest"
    content = "De xuat bo sung thiet bi van phong"
    createdById = 2
} | ConvertTo-Json

$doc = Invoke-RestMethod -Uri "http://localhost:5200/documents" -Method Post -ContentType "application/json" -Body $body
$doc | Select-Object Id, Title, Status, CreatedById, ApproverId
```

Gửi phê duyệt:

```powershell
$body = @{ actorId = 2 } | ConvertTo-Json
Invoke-RestMethod -Uri "http://localhost:5200/documents/$($doc.id)/submit" -Method Post -ContentType "application/json" -Body $body
```

### 6.2. Thông báo (tuần 5)

| Phương thức | Endpoint | Chức năng |
|---|---|---|
| GET | `/notifications?userId=2` | Lấy thông báo theo người nhận |
| GET | `/notifications/unread-count?userId=2` | Đếm thông báo chưa đọc |
| POST | `/notifications/{id}/read?userId=2` | Đánh dấu một thông báo đã đọc |

Ví dụ:

```powershell
Invoke-RestMethod "http://localhost:5200/notifications?userId=2"
Invoke-RestMethod "http://localhost:5200/notifications/unread-count?userId=2"
```

API hiện dùng ID người dùng mẫu (`actorId`, `userId`) để mô phỏng vai trò; **chưa có hệ thống đăng nhập và xác thực bảo mật thực tế**.

### 6.3. FIFO và thao tác trên website (tuần 6)

- Tài liệu mới tạo ở trạng thái `Draft`, chỉ tham gia hàng chờ sau khi `submit` thành công.
- Hàng chờ của **mỗi trưởng phòng** được sắp theo thời điểm cập nhật lúc gửi (`UpdatedAt` tăng dần), sau đó theo `Id` để phân định trường hợp trùng thời gian.
- Trong bản demo, chỉ tài liệu đầu hàng chờ có nút Phê duyệt / Từ chối; API cũng kiểm tra tài liệu đầu hàng chờ trước khi xử lý.
- Khi tài liệu đầu được xử lý, các tài liệu còn chờ được tính lại vị trí. **Mã `Id` không thay đổi**.
- Tại `/documents`, danh sách mã tài liệu được hiển thị tăng dần; đây là thứ tự mã tài liệu, không phải thứ tự gửi phê duyệt.
- Để bảo đảm FIFO chính xác và an toàn về sau, cần lưu riêng `SubmittedAt` và kiểm soát các yêu cầu xử lý đồng thời ở backend.

## 7. RabbitMQ và Notification.Service

- **Exchange:** `document.events` (kiểu `fanout`).
- **Queue:** `notification.events` (durable).
- **Định dạng message:** JSON gồm hai trường `EventType` và `Data`.
- **Sự kiện:** `DocumentSubmittedEvent`, `DocumentApprovedEvent`, `DocumentRejectedEvent`.

| Sự kiện | Người nhận thông báo |
|---|---|
| `DocumentSubmittedEvent` | `ApproverId` – trưởng phòng |
| `DocumentApprovedEvent` | `CreatedById` – nhân viên |
| `DocumentRejectedEvent` | `CreatedById` – nhân viên, kèm lý do |

Worker sử dụng ACK sau khi xử lý. `EventId` cùng chỉ mục unique trong bảng `Notifications` giúp tránh ghi trùng khi nhận lại cùng một sự kiện. Thông điệp sai định dạng được từ chối không đưa lại vào hàng đợi (`requeue: false`), tránh lặp lỗi vô hạn.

## 8. Kiểm thử đã thực hiện

- Tạo tài liệu, gửi, phê duyệt và từ chối đúng quyền và trạng thái.
- Kiểm tra các trường hợp sai: HTTP 400, 403, 404, 409 theo từng API.
- RabbitMQ nhận và phân phối sự kiện cho Worker.
- Khi gửi tài liệu, trưởng phòng nhận thông báo.
- Khi duyệt/từ chối, nhân viên nhận thông báo và lý do từ chối nếu có.
- API lấy danh sách, đếm chưa đọc và đánh dấu đã đọc hoạt động.
- Sự kiện gửi lại có cùng `EventId` được Worker phát hiện và bỏ qua.
- Thông điệp có `EventId` sai định dạng được ghi cảnh báo và không requeue vô hạn.

**Bổ sung kiểm thử giao diện tuần 6:**

- Blazor chạy qua Docker tại cổng `5400`, lấy danh sách và chi tiết tài liệu từ API.
- Nhân viên tạo bản nháp, gửi phê duyệt và xem trạng thái trực tiếp trên website.
- Trưởng phòng phê duyệt / từ chối tài liệu đứng đầu hàng chờ; vị trí chờ được cập nhật sau khi xử lý.
- Kiểm tra Dashboard riêng cho hai vai trò, tìm kiếm / lọc, lịch sử, trang thông báo và menu tương ứng.
- Thông báo từ RabbitMQ được truy vấn qua API trên Blazor; đánh dấu đã đọc từ giao diện.

Các kết quả được kiểm tra từ PowerShell, log Docker, RabbitMQ Management, truy vấn PostgreSQL và trình duyệt. Chi tiết theo tuần xem `docs/weekly-progress.md`. Đây là kiểm thử luồng demo; chưa thay thế kiểm thử phân quyền/bảo mật hoặc kiểm thử đồng thời.

## 9. Nhật ký phát triển theo từng tuần

> **Quy ước tiến độ:** Tuần 1–6 là các công việc đã triển khai trong quá trình thực hành. Tuần 6 đã hoàn thành phần chức năng và đang chuẩn bị commit/push GitHub. Tuần 7–9 là kế hoạch, chưa đánh dấu là đã hoàn thành.

### 9.1. Tổng quan tiến độ

| Tuần | Trọng tâm | Tình trạng |
|---|---|---|
| **Tuần 1** | Khởi tạo solution, Docker và GitHub | Hoàn thành |
| **Tuần 2** | PostgreSQL 17, EF Core, migration, seed, REST API cơ bản | Hoàn thành |
| **Tuần 3** | Nghiệp vụ tạo/gửi/phê duyệt/từ chối và lịch sử | Hoàn thành |
| **Tuần 4** | RabbitMQ Publisher, sự kiện tài liệu, giao diện HTML mẫu | Hoàn thành |
| **Tuần 5** | Notification.Service, lưu thông báo, chống ghi trùng | Hoàn thành |
| **Tuần 6** | Blazor, hai giao diện demo, thông báo và hàng chờ FIFO | Hoàn thành chức năng; chuẩn bị commit |
| **Tuần 7** | Đăng nhập, xác thực, phân quyền thực tế | Dự kiến |
| **Tuần 8** | Hoàn thiện FIFO, kiểm thử tích hợp và độ tin cậy | Dự kiến |
| **Tuần 9** | Hoàn thiện sản phẩm, README, báo cáo và demo | Dự kiến |

### 9.2. Tuần 1 – Khởi tạo dự án và môi trường triển khai

**Mục tiêu:** Xây dựng bộ khung cho hệ thống phê duyệt tài liệu phân tán, thiết lập quy trình làm việc bằng Docker và GitHub.

**Công việc đã thực hiện:**

- Khởi tạo dự án .NET 10 và tổ chức các thành phần `Document.Api`, `Document.Contracts`, `Document.Web`, `Notification.Service`.
- Tạo cấu trúc thư mục nguồn để tách REST API, hợp đồng sự kiện, giao diện và dịch vụ nền.
- Chuẩn bị Dockerfile/Docker Compose, kiểm tra Docker Desktop và chạy thử API trong container.
- Khởi tạo Git, liên kết repository và đẩy mã nguồn lên nhánh `main`.
- Lựa chọn bối cảnh **doanh nghiệp nhỏ**, một cấp duyệt: Nhân viên → Trưởng phòng.

**Kết quả kiểm tra:** API khởi động trong Docker và lắng nghe tại cổng `5200` bên trong ứng dụng. Việc chạy qua Docker giúp tránh hạn chế Smart App Control trên máy Windows.

**Trạng thái:** Hoàn thành và đã có commit tuần 1.

### 9.3. Tuần 2 – Cơ sở dữ liệu PostgreSQL và API cơ bản

**Mục tiêu:** Xây dựng mô hình dữ liệu và có thể lưu, đọc tài liệu thật từ PostgreSQL.

**Công việc đã thực hiện:**

- Triển khai PostgreSQL 17 bằng Docker Compose; dùng cơ sở dữ liệu `document_approval_db`.
- Cấu hình Entity Framework Core 10, Npgsql, migration và dữ liệu seed.
- Tạo các bảng nghiệp vụ `Departments`, `Users`, `Documents`, `DocumentHistories`, `Notifications` cùng bảng theo dõi migration.
- Seed bốn phòng ban: **Kinh doanh, Kế toán, Nhân sự, Hành chính**; bổ sung người dùng mẫu với vai trò Employee/Manager.
- Cung cấp API xem danh sách tài liệu và lọc theo trạng thái; kiểm thử kết nối API–PostgreSQL.
- Cập nhật tài liệu API và hướng dẫn chạy dịch vụ.

**Kết quả kiểm tra:** Container PostgreSQL hoạt động, truy vấn được bảng và dữ liệu seed; `GET /documents` trả về tài liệu mẫu ở trạng thái `Draft`.

**Trạng thái:** Hoàn thành và đã có commit tuần 2.

### 9.4. Tuần 3 – Hoàn thiện quy trình phê duyệt một cấp

**Mục tiêu:** Xử lý đầy đủ vòng đời của tài liệu và ghi nhận lịch sử thao tác.

**Công việc đã thực hiện:**

- Xây dựng `POST /documents` để nhân viên tạo tài liệu ở trạng thái `Draft`; kiểm tra các trường bắt buộc và độ dài dữ liệu.
- Tự xác định trưởng phòng phê duyệt dựa trên phòng ban của người tạo.
- Xây dựng `POST /documents/{id}/submit` để chuyển `Draft` → `Submitted`.
- Xây dựng `POST /documents/{id}/approve` và `POST /documents/{id}/reject` (bắt buộc có lý do khi từ chối).
- Xây dựng `GET /documents/{id}` và `GET /documents/{id}/history`.
- Bổ sung kiểm tra người thao tác, trạng thái hợp lệ, phản hồi lỗi và lưu các thao tác vào `DocumentHistories`.
- Áp dụng cập nhật trạng thái có điều kiện để hạn chế xử lý sai trạng thái khi nhiều yêu cầu đến.

**Kết quả kiểm tra:** Luồng tạo → gửi → duyệt/từ chối có thể thực hiện qua API, lịch sử thay đổi được ghi lại trong PostgreSQL.

**Trạng thái:** Hoàn thành.

### 9.5. Tuần 4 – Phát sự kiện RabbitMQ và thiết kế giao diện mẫu

**Mục tiêu:** Tách phần phát sự kiện khỏi xử lý tài liệu và chuẩn bị thiết kế giao diện cho người dùng.

**Công việc đã thực hiện:**

- Kết nối `Document.Api` tới RabbitMQ qua `RabbitMQ.Client`.
- Tạo các hợp đồng sự kiện `DocumentSubmittedEvent`, `DocumentApprovedEvent`, `DocumentRejectedEvent` trong `Document.Contracts`.
- Cấu hình exchange `document.events` kiểu `fanout` và hàng đợi `notification.events`.
- Phát sự kiện khi tài liệu được gửi, được duyệt hoặc bị từ chối.
- Bổ sung RabbitMQ Management vào Docker Compose (truy cập tại `http://localhost:15672`).
- Tạo giao diện HTML/CSS/JavaScript tham khảo tại `GiaoDien/index.html`, sử dụng màu sáng và không đặt dấu `#` trước mã tài liệu.

**Kết quả kiểm tra:** API phát sự kiện tới RabbitMQ; trang quản trị RabbitMQ hiển thị exchange/queue; có bản mockup giao diện làm cơ sở triển khai Blazor.

**Trạng thái:** Hoàn thành.

### 9.6. Tuần 5 – Xây dựng Notification.Service và API thông báo

**Mục tiêu:** Tiêu thụ sự kiện bất đồng bộ, lưu thông báo vào PostgreSQL và cho phép người dùng truy vấn thông báo.

**Công việc đã thực hiện:**

- Xây dựng `Notification.Service` dưới dạng .NET Worker Service, kết nối RabbitMQ và PostgreSQL qua Npgsql.
- Tiêu thụ `DocumentSubmittedEvent` để tạo thông báo cho trưởng phòng; `DocumentApprovedEvent`/`DocumentRejectedEvent` để tạo thông báo cho nhân viên.
- Bổ sung nội dung lý do từ chối trong thông báo tương ứng.
- Cấu hình xác nhận xử lý message (ACK), xử lý lỗi payload và không đưa lại message hỏng vào hàng đợi vô hạn.
- Bổ sung trường `EventId`, migration và unique index để tránh ghi lặp khi cùng một sự kiện được nhận lại.
- Triển khai `GET /notifications`, `GET /notifications/unread-count`, `POST /notifications/{id}/read`.
- Đóng gói Worker trong Docker và cho chạy cùng API, RabbitMQ, PostgreSQL.

**Kết quả kiểm tra:** Thông báo được ghi đúng người nhận; kiểm tra thông điệp trùng `EventId` không tạo thêm bản ghi; API đọc/đếm/đánh dấu đã đọc hoạt động.

**Trạng thái:** Hoàn thành.

### 9.7. Tuần 6 – Giao diện Blazor và hai vai trò demo

**Mục tiêu:** Chuyển từ bản mockup HTML sang website Blazor có thao tác nghiệp vụ với dữ liệu thật, đồng thời tách trải nghiệm Nhân viên và Trưởng phòng.

**Công việc đã thực hiện:**

- Đưa `Document.Web` chạy bằng Docker tại `http://localhost:5400`, cấu hình `HttpClient` gọi `Document.Api` trong mạng Docker.
- Xây dựng Dashboard riêng cho **Nhân viên** và **Trưởng phòng**, lấy số liệu từ API thay cho dữ liệu mẫu.
- Triển khai trang danh sách tài liệu với tìm kiếm theo tên, lọc trạng thái, mã tài liệu hiển thị tăng dần.
- Triển khai tạo tài liệu `Draft`, gửi phê duyệt, xem chi tiết và lịch sử xử lý trực tiếp trên website.
- Triển khai thao tác phê duyệt/từ chối với lý do từ chối; thông báo thành công tự biến mất sau khoảng 3 giây.
- Tạo hàng chờ FIFO theo `UpdatedAt` và `Id`; tài liệu gửi trước được xếp trước trong hàng chờ của cùng trưởng phòng. Sau khi xử lý, vị trí của các tài liệu đang chờ được tính lại, **không thay đổi mã tài liệu**.
- Bổ sung kiểm tra thứ tự FIFO ở API phê duyệt/từ chối; hiện chưa xử lý an toàn tuyệt đối khi có nhiều yêu cầu đồng thời.
- Tạo các tuyến giao diện demo `/employee/dashboard`, `/documents`, `/manager/dashboard`, `/manager/documents` và menu tương ứng.
- Tạo trang thông báo cho hai vai trò, truy vấn PostgreSQL thông qua REST API và đánh dấu thông báo đã đọc.
- Giữ phong cách giao diện sáng, dễ đọc; mã tài liệu chỉ là số, không có tiền tố `#`.

**Kết quả kiểm tra:** Đã thử tạo/gửi tài liệu, phê duyệt/từ chối theo lượt FIFO, mở chi tiết và lịch sử, kiểm tra thông báo và chuyển đổi giao diện theo đường dẫn. Các thao tác nghiệp vụ chính đã được thử trên website.

**Giới hạn của bản tuần 6:** Nhân viên mẫu có ID `2`, trưởng phòng mẫu có ID `1`; lựa chọn giao diện dựa vào đường dẫn, **không phải đăng nhập hoặc phân quyền bảo mật thực tế**. Trang chi tiết đang dùng chung; thông báo không tự đẩy theo thời gian thực.

**Trạng thái:** Hoàn thành phần chức năng; cập nhật README và chuẩn bị commit/push tuần 6.

### 9.8. Tuần 7 – Đăng nhập, xác thực và phân quyền (dự kiến)

**Mục tiêu:** Thay tài khoản mẫu bằng danh tính đăng nhập thực tế.

**Kế hoạch:**

- Xây dựng trang đăng nhập và quản lý phiên người dùng.
- Xác thực vai trò Employee/Manager và phòng ban liên quan.
- Chỉ cho nhân viên tạo, gửi và truy cập tài liệu thuộc quyền của mình; trưởng phòng có quyền xử lý tài liệu được giao.
- Ẩn/hiển thị menu, nút thao tác theo quyền **và đồng thời kiểm tra quyền ở API**.
- Loại bỏ việc tin vào các giá trị `actorId`/`userId` do trình duyệt tự cung cấp để xác định quyền.

**Trạng thái:** Dự kiến, chưa triển khai.

### 9.9. Tuần 8 – Hoàn thiện FIFO và kiểm thử tích hợp (dự kiến)

**Mục tiêu:** Tăng tính chính xác và độ tin cậy của luồng xử lý.

**Kế hoạch:**

- Lưu thời điểm gửi `SubmittedAt` riêng để sắp xếp FIFO theo đúng thời gian gửi phê duyệt.
- Bảo vệ việc kiểm tra và cập nhật thứ tự FIFO trong transaction, xử lý tình huống hai yêu cầu đồng thời.
- Kiểm thử tài liệu gửi trước, gửi sau, duyệt, từ chối, thay đổi lượt và kiểm tra chéo phòng ban.
- Kiểm tra luồng RabbitMQ → Worker → PostgreSQL khi có lỗi kết nối hoặc khởi động lại dịch vụ.
- Rà soát log, phản hồi lỗi và các trường hợp biên; đánh giá thêm DLQ/Outbox nếu phạm vi và thời gian cho phép.

**Trạng thái:** Dự kiến, chưa triển khai.

### 9.10. Tuần 9 – Hoàn thiện sản phẩm, báo cáo và bàn giao (dự kiến)

**Mục tiêu:** Chuẩn bị bản đồ án có thể chạy, trình bày và bảo vệ.

**Kế hoạch:**

- Rà soát giao diện Nhân viên/Trưởng phòng lần cuối và thống nhất khoảng cách, màu sắc, cách hiển thị mã tài liệu.
- Hoàn thiện Docker Compose, hướng dẫn cài đặt, migration/seed và các lệnh kiểm thử.
- Cập nhật README và tài liệu kiến trúc/tiến độ theo kết quả thực tế, không ghi tính năng chưa làm thành đã hoàn thành.
- Chuẩn bị kịch bản demo: Nhân viên tạo/gửi → Trưởng phòng xử lý FIFO → Nhân viên nhận thông báo và xem lịch sử.
- Tổng hợp ảnh minh chứng, kiểm thử cuối cùng và viết báo cáo học phần.
- Commit/push phiên bản hoàn thiện lên GitHub.

**Trạng thái:** Dự kiến, chưa triển khai.

## 10. Hạn chế và kế hoạch cải tiến

- `GiaoDien/index.html` vẫn là mockup độc lập; giao diện thực tế là `Document.Web` đã kết nối API.
- Chưa có đăng nhập, xác thực và phân quyền bảo mật theo token/phiên. Hiện các trang theo vai trò chỉ là **demo theo đường dẫn**, API sử dụng ID mẫu.
- FIFO hiện tạm dựa vào `UpdatedAt` và bước kiểm tra thứ tự trước transaction; chưa có `SubmittedAt` riêng và chưa bảo đảm tính nguyên tử khi nhiều yêu cầu xử lý đồng thời.
- Dashboard và trang thông báo đang tải dữ liệu theo yêu cầu; chưa có cập nhật đẩy thời gian thực trên Blazor.
- Chưa có Dead Letter Queue để lưu thông điệp hỏng.
- Publisher phát sự kiện sau commit database nên chưa bảo đảm tuyệt đối trước lỗi RabbitMQ; có thể nghiên cứu Transactional Outbox.
- Cần tiếp tục kiểm thử tình huống dừng/khởi động lại các dịch vụ và độ tin cậy của hàng đợi.

## 11. Tài liệu tham khảo trong repository

- `docs/requirements.md` – yêu cầu và phạm vi nghiệp vụ.
- `docs/architecture.md` – kiến trúc các thành phần.
- `docs/weekly-progress.md` – nhật ký triển khai từng tuần.

---

*Đồ án học phần Phát triển ứng dụng phân tán – phạm vi doanh nghiệp nhỏ, phê duyệt tài liệu một cấp.*
