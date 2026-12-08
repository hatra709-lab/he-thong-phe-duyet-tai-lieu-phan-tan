# Document Approval System

**Hệ thống quản lý và phê duyệt tài liệu**
**Phát triển ứng dụng phân tán**.

> **Tiến độ:** Hoàn thành các chức năng từ tuần 1 đến tuần 5. Phần giao diện đang là bản thiết kế HTML độc lập; giao diện Blazor kết nối API được lên kế hoạch cho tuần 6.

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
| Giao diện dự kiến | Blazor Web App | Kết nối API trong tuần 6 |
| Triển khai | Docker, Docker Compose | Chạy các dịch vụ độc lập |

## 3. Kiến trúc

```text
             [GiaoDien/index.html]      [Document.Web]
                 Mockup hiện tại         Blazor dự kiến
                        |                      |
                        |    Chưa kết nối      | (tuần 6)
                        +----------------------+
                                        |
                                 HTTP REST
                                        v
                                 [Document.Api]
                                   |         |
                            SQL / EF Core   | Publish event
                                   |         v
                                   |   [RabbitMQ]
                                   |         |
                                   |  notification.events
                                   |         v
                                   | [Notification.Service]
                                   |         |
                                   v         v
                                  [PostgreSQL]
```

Luồng nghiệp vụ đang chạy được từ API:

1. Nhân viên tạo tài liệu `Draft`.
2. Nhân viên gửi tài liệu; API lưu trạng thái `Submitted` và phát `DocumentSubmittedEvent`.
3. `Notification.Service` nhận sự kiện qua hàng đợi `notification.events` và lưu thông báo cho trưởng phòng.
4. Trưởng phòng phê duyệt hoặc từ chối. API phát `DocumentApprovedEvent` hoặc `DocumentRejectedEvent`.
5. Worker lưu thông báo trả về cho nhân viên; người dùng có thể truy vấn qua API.

## 4. Cấu trúc thư mục

```text
DocumentApprovalSystem/
├── src/
│   ├── Document.Api/          # Minimal API, EF Core, Publisher, migrations
│   ├── Document.Contracts/    # Các lớp sự kiện dùng chung
│   ├── Notification.Service/  # RabbitMQ Consumer / Worker
│   └── Document.Web/          # Khung dự án Blazor, chưa kết nối API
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
docker compose up -d --build postgres rabbitmq api notification-service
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

Địa chỉ truy cập từ máy Windows:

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

### 5.6. Mở giao diện mẫu

```powershell
Start-Process .\GiaoDien\index.html
```

Đây là mockup HTML/CSS/JavaScript. Các màn hình, tìm kiếm, tạo bản nháp mô phỏng **chưa gửi dữ liệu tới API và PostgreSQL**. Không nhầm dữ liệu mẫu với dữ liệu thực tế. Thiết kế màu sáng và mã tài liệu chỉ hiển thị số, không có dấu `#`.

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

Các kết quả được kiểm tra từ PowerShell, log Docker, RabbitMQ Management và truy vấn PostgreSQL. Chi tiết theo tuần xem `docs/weekly-progress.md`.

## 9. Tiến độ 9 tuần

| Tuần | Nội dung | Trạng thái |
|---|---|---|
| 1 | Khởi tạo solution, Docker, GitHub | Hoàn thành |
| 2 | PostgreSQL, EF Core, API quản lý tài liệu | Hoàn thành |
| 3 | Submit, Approve, Reject và lịch sử | Hoàn thành |
| 4 | RabbitMQ Publisher, sự kiện và giao diện mẫu | Hoàn thành |
| 5 | Consumer, lưu thông báo, EventId, API thông báo | Hoàn thành chức năng; chuẩn bị commit |
| 6 | Giao diện Blazor kết nối REST API | Dự kiến |
| 7 | Hoàn thiện triển khai toàn bộ bằng Docker Compose | Dự kiến |
| 8 | Kiểm thử tích hợp, phục hồi, logging | Dự kiến |
| 9 | Báo cáo, hướng dẫn demo, hoàn thiện sản phẩm | Dự kiến |

## 10. Hạn chế và kế hoạch cải tiến

- Bản mockup `GiaoDien/index.html` chưa kết nối API; `Document.Web` chưa hoàn thiện.
- Chưa có đăng nhập và phân quyền bằng token/phiên người dùng.
- Chưa có Dead Letter Queue để lưu thông điệp hỏng.
- Publisher phát sự kiện sau commit database nên chưa bảo đảm tuyệt đối trước lỗi RabbitMQ; có thể nghiên cứu Transactional Outbox.
- Cần tiếp tục kiểm thử tình huống dừng/khởi động lại các dịch vụ và độ tin cậy của hàng đợi.

## 11. Tài liệu tham khảo trong repository

- `docs/requirements.md` – yêu cầu và phạm vi nghiệp vụ.
- `docs/architecture.md` – kiến trúc các thành phần.
- `docs/weekly-progress.md` – nhật ký triển khai từng tuần.

---

*Đồ án học phần Phát triển ứng dụng phân tán – phạm vi doanh nghiệp nhỏ, phê duyệt tài liệu một cấp.*
