# Document Approval System

**Hệ thống quản lý và phê duyệt tài liệu**  
*Đồ án học phần Phát triển ứng dụng phân tán*

> **Tiến độ (30/12/2026):** Đã hoàn thành và kiểm thử chức năng tuần 1–7. Tuần 7 bổ sung đăng nhập JWT, Cookie, phân quyền API và các trang Blazor, đăng xuất, kiểm tra điều hướng theo vai trò. Đã cập nhật tài liệu; **commit/push GitHub tuần 7 chưa thực hiện**. Tuần 8 tập trung hoàn thiện FIFO và kiểm thử tích hợp.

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
| Giao diện web | Blazor Web App (.NET 10) | Kết nối REST API, đăng nhập và thao tác nghiệp vụ |
| Xác thực/phân quyền | JWT Bearer (API), Cookie (Blazor), ASP.NET Core Authorization | Employee/Manager và kiểm tra danh tính người thao tác |
| Triển khai | Docker, Docker Compose | Chạy các dịch vụ độc lập |

## 3. Kiến trúc

```text
   [Trình duyệt]                 [GiaoDien/index.html]
         |                          Mockup độc lập
         v
   [Document.Web - Blazor]
   Cookie đăng nhập + giao diện Employee/Manager
         |
         | HTTP REST + JWT Bearer qua Docker network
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
6. Trưởng phòng chỉ xử lý tài liệu đứng đầu hàng chờ của mình; API kiểm tra vai trò từ JWT, đồng thời kiểm tra FIFO theo `UpdatedAt` và `Id` (chưa bảo đảm an toàn khi có nhiều yêu cầu đồng thời).
7. Người dùng đăng nhập qua `/login`; Web lưu phiên Cookie và gắn JWT khi gọi Document.Api. Endpoint tài liệu/thông báo kiểm tra quyền truy cập dựa vào danh tính đã xác thực.

## 4. Cấu trúc thư mục

```text
DocumentApprovalSystem/
├── src/
│   ├── Document.Api/          # Minimal API, EF Core, JWT, Publisher, migrations
│   ├── Document.Contracts/    # Các lớp sự kiện dùng chung
│   ├── Notification.Service/  # RabbitMQ Consumer / Worker
│   └── Document.Web/          # Blazor: đăng nhập, phân quyền, dashboard, tài liệu, thông báo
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

# Tạo khóa Base64 ngẫu nhiên (ít nhất 32 byte; khuyến nghị 64 byte)
JWT_SIGNING_KEY=REPLACE_WITH_RANDOM_BASE64_KEY
```

Tạo chuỗi ngẫu nhiên cho `JWT_SIGNING_KEY` trong PowerShell, rồi dán kết quả vào `.env` (chỉ cần thực hiện khi tạo/cấp lại khóa):

```powershell
$bytes = New-Object byte[] 64
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

`Document.Api` đọc `Jwt:SigningKey` qua cấu hình Compose (biến `.env` `JWT_SIGNING_KEY`); cùng với `Jwt:Issuer`, `Jwt:Audience` và thời hạn token. **Giữ khóa ký bí mật và ổn định**, nếu đổi khóa thì token đã cấp sẽ không còn hợp lệ.

**Không commit hoặc gửi `.env`, mật khẩu hay khóa JWT thật lên GitHub.** Tên dịch vụ bên trong Docker Compose là `postgres` và `rabbitmq`, không phải `localhost`. Các tài khoản `employee2` và `manager1` đã được cấu hình mật khẩu hash trong database thử nghiệm; khi tạo database mới cần tạo/cập nhật mật khẩu hash tương ứng trước khi đăng nhập.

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

- Trang đăng nhập: <http://localhost:5400/login>
- Website Blazor sau đăng nhập: <http://localhost:5400/employee/dashboard> hoặc <http://localhost:5400/manager/dashboard>
- API health: <http://localhost:5200/health>
- Danh sách tài liệu API: <http://localhost:5200/documents> (yêu cầu JWT Bearer)
- RabbitMQ Management: <http://localhost:15672> (đăng nhập bằng tài khoản trong `.env`).

### 5.4. Migration trên cơ sở dữ liệu mới

Nếu chạy trên **database mới hoàn toàn**, cần áp dụng các migration EF Core trước khi sử dụng API. Có thể dùng service `ef-tools` đã cấu hình trong Compose:

```powershell
docker compose run --rm ef-tools sh -c 'dotnet tool install --global dotnet-ef --version 10.0.4 && export PATH="$PATH:/root/.dotnet/tools" && dotnet restore src/Document.Api/Document.Api.csproj --force && dotnet ef database update --project src/Document.Api/Document.Api.csproj --startup-project src/Document.Api/Document.Api.csproj'
```

Các migration bao gồm `InitialCreate`, `AddNotificationEventId` (chống trùng thông báo) và migration tuần 7 `AddUserCredentials` (thêm `Username`, `PasswordHash` cho người dùng). Nếu database đã được cập nhật, không cần tạo migration mới. **Migration không tự tạo mật khẩu đăng nhập**: với database mới, cần thiết lập username/hash cho tài khoản mẫu bằng công cụ hoặc quy trình tạo hash của dự án.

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

### 5.6. Đăng nhập và mở giao diện Blazor

1. Mở <http://localhost:5400/login>.
2. Đăng nhập bằng tài khoản đã cấu hình trong PostgreSQL: `employee2` (Employee, ID 2) hoặc `manager1` (Manager, ID 1). Mật khẩu là giá trị đã thiết lập khi tạo hash; không ghi mật khẩu thật trong README.
3. Sau khi đăng nhập, hệ thống chuyển tới Dashboard tương ứng. Sử dụng nút **Đăng xuất** để kết thúc phiên.

| Giao diện | Đường dẫn | Chức năng |
|---|---|---|
| Trang đăng nhập | <http://localhost:5400/login> | Xác thực người dùng |
| Nhân viên – Tổng quan | <http://localhost:5400/employee/dashboard> | Thống kê tài liệu cá nhân |
| Nhân viên – Tài liệu | <http://localhost:5400/documents> | Xem, tìm kiếm, lọc và gửi bản nháp |
| Nhân viên – Tạo tài liệu | <http://localhost:5400/create-document> | Tạo tài liệu trong PostgreSQL |
| Nhân viên – Chi tiết/lịch sử | <http://localhost:5400/document-detail/1> | Xem tài liệu có mã `1` (ví dụ) |
| Nhân viên – Thông báo | <http://localhost:5400/employee/notifications> | Xem và đánh dấu đã đọc |
| Trưởng phòng – Tổng quan | <http://localhost:5400/manager/dashboard> | Thống kê và hàng chờ FIFO |
| Trưởng phòng – Quản lý tài liệu | <http://localhost:5400/manager/documents> | Phê duyệt/từ chối tài liệu đến lượt |
| Trưởng phòng – Chi tiết/lịch sử | <http://localhost:5400/manager/document-detail/1> | Xem tài liệu có mã `1` (ví dụ) |
| Trưởng phòng – Thông báo | <http://localhost:5400/manager/notifications> | Xem và đánh dấu đã đọc |

`AuthorizeRouteView`, thuộc tính `[Authorize]`, kiểm tra URL theo vai trò và quyền trên `Document.Api` giúp hạn chế truy cập trái phép. **Không chỉ dựa vào việc ẩn menu hoặc đường dẫn.** Một số vị trí thống kê/hiển thị ở Web vẫn tham chiếu ID demo `1`/`2`; phần này cần tổng quát hóa nếu mở rộng số lượng người dùng.

### 5.7. Mở giao diện HTML mẫu

```powershell
Start-Process .\GiaoDien\index.html
```

`GiaoDien/index.html` chỉ là mockup tham khảo, các thao tác mô phỏng trong file này **không lưu vào API/PostgreSQL**. Thiết kế ưu tiên màu sáng, mã tài liệu chỉ hiển thị số và không thêm dấu `#`.

## 6. REST API đã xây dựng

### 6.1. Tài liệu

> Các endpoint nghiệp vụ bên dưới cần JWT hợp lệ; quyền truy cập cụ thể tùy vai trò.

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

### 6.1.1. Đăng nhập JWT và gọi API từ PowerShell

API nghiệp vụ sau tuần 7 yêu cầu `Authorization: Bearer <JWT>`. Ví dụ đăng nhập tài khoản Nhân viên rồi tạo/gửi tài liệu:

```powershell
$password = Read-Host "Mat khau employee2"
$loginBody = @{ username = "employee2"; password = $password } | ConvertTo-Json
$login = Invoke-RestMethod -Uri "http://localhost:5200/auth/login" -Method Post -ContentType "application/json" -Body $loginBody
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

# Kiểm tra danh tính đang đăng nhập
Invoke-RestMethod -Uri "http://localhost:5200/auth/me" -Headers $headers

# Nhân viên tạo tài liệu
$body = @{
    title = "De xuat mua thiet bi"
    documentType = "PurchaseRequest"
    content = "De xuat bo sung thiet bi van phong"
    createdById = 2
} | ConvertTo-Json
$doc = Invoke-RestMethod -Uri "http://localhost:5200/documents" -Method Post -Headers $headers -ContentType "application/json" -Body $body
$doc | Select-Object Id, Title, Status, CreatedById, ApproverId

# Gửi tài liệu chờ phê duyệt
$submitBody = @{ actorId = 2 } | ConvertTo-Json
Invoke-RestMethod -Uri "http://localhost:5200/documents/$($doc.id)/submit" -Method Post -Headers $headers -ContentType "application/json" -Body $submitBody
```

Tài khoản `manager1` dùng để kiểm tra quyền phê duyệt/từ chối. Dù body có chứa `actorId` hay query có `userId`, API vẫn đối chiếu với danh tính được ký trong JWT.

**Không đưa mật khẩu hoặc access token thật vào ảnh minh chứng, commit hay log công khai.**

### 6.2. Thông báo (tuần 5, đã bảo vệ bằng JWT ở tuần 7)

| Phương thức | Endpoint | Chức năng |
|---|---|---|
| GET | `/notifications?userId=2` | Lấy thông báo theo người nhận |
| POST | `/notifications/{id}/read?userId=2` | Đánh dấu một thông báo đã đọc |

Ví dụ sau khi đã thực hiện đăng nhập `employee2` và có `$headers` ở mục 6.1.1:

```powershell
Invoke-RestMethod -Uri "http://localhost:5200/notifications?userId=2" -Headers $headers
```

Số lượng chưa đọc được tính từ danh sách thông báo ở giao diện. Nhật ký tuần 5 có ghi endpoint `/notifications/unread-count`; cần kiểm tra lại endpoint này trong phiên bản API đang chạy trước khi dùng độc lập. API hiện đối chiếu `userId` với claim trong JWT, không coi ID do client gửi là bằng chứng xác thực.

### 6.3. FIFO và thao tác trên website (tuần 6)

- Tài liệu mới tạo ở trạng thái `Draft`, chỉ tham gia hàng chờ sau khi `submit` thành công.
- Hàng chờ của **mỗi trưởng phòng** được sắp theo thời điểm cập nhật lúc gửi (`UpdatedAt` tăng dần), sau đó theo `Id` để phân định trường hợp trùng thời gian.
- Chỉ tài liệu đầu hàng chờ có nút Phê duyệt / Từ chối; API còn kiểm tra vai trò Manager và thứ tự hàng chờ trước khi xử lý.
- Khi tài liệu đầu được xử lý, các tài liệu còn chờ được tính lại vị trí. **Mã `Id` không thay đổi**.
- Tại `/documents`, danh sách mã tài liệu được hiển thị tăng dần; đây là thứ tự mã tài liệu, không phải thứ tự gửi phê duyệt.
- Để bảo đảm FIFO chính xác và an toàn về sau, cần lưu riêng `SubmittedAt` và kiểm soát các yêu cầu xử lý đồng thời ở backend.

### 6.4. Xác thực và phân quyền (tuần 7)

- `POST /auth/login` kiểm tra `Username` và mật khẩu hash trong PostgreSQL, trả về JWT có các claim `sub` (UserId), `name` và `role`.
- `GET /auth/me` chỉ cho phép token hợp lệ, trả về thông tin người dùng.
- Chính sách `EmployeeOnly` giới hạn tạo và gửi tài liệu; `ManagerOnly` giới hạn duyệt/từ chối.
- Endpoint đọc tài liệu, lịch sử và thông báo yêu cầu xác thực; Nhân viên chỉ được xem tài liệu của mình, API thông báo chỉ trả dữ liệu cho đúng `userId` đăng nhập.
- Khi duyệt, API đối chiếu cả vai trò và người phê duyệt được giao; không tin trực tiếp `ActorId` trong request.
- Web dùng Cookie để duy trì phiên; Blazor lấy JWT từ phiên để gửi tới API qua `Authorization: Bearer`.
- Website có `POST /account/login`, `POST /account/logout` và phân quyền giao diện bằng `[Authorize]`, `AuthorizeRouteView` cùng kiểm tra tiền tố đường dẫn `/employee/`, `/manager/`.
- Đã thử trực tiếp URL sai vai trò và điều hướng trên sidebar; kết quả chuyển về Dashboard đúng người đang đăng nhập.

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

**Bổ sung kiểm thử tuần 7 (30/12/2026):**

- Đăng nhập `employee2`/`manager1`, lấy JWT, truy vấn `GET /auth/me`.
- Thử API thiếu token (`401`), sai vai trò (`403`), sai người thao tác, truy cập tài liệu hoặc thông báo không thuộc quyền.
- Kiểm tra Cookie đăng nhập/đăng xuất và điều hướng Dashboard theo vai trò.
- Kiểm tra Nhân viên tạo/gửi tài liệu, xem chi tiết/lịch sử, thông báo và đánh dấu đã đọc.
- Kiểm tra Trưởng phòng quản lý/phê duyệt/từ chối, xem chi tiết/lịch sử và thông báo.
- Thử mở URL của vai trò khác trực tiếp trên trình duyệt; chuyển hướng đúng Dashboard.
- Sửa và kiểm thử các liên kết ở sidebar Trưởng phòng; không chuyển nhầm sang giao diện Nhân viên.

Các kết quả được kiểm tra qua PowerShell, log Docker, RabbitMQ Management, PostgreSQL và trình duyệt. Xem nhật ký tại `docs/weekly-progress.md`. **Chưa thực hiện kiểm thử chịu tải, bảo mật chuyên sâu hoặc các tình huống FIFO đồng thời của tuần 8.**

## 9. Nhật ký phát triển theo từng tuần

> **Quy ước tiến độ:** Tuần 1–7 đã triển khai và kiểm thử các chức năng theo từng mốc. Tài liệu tuần 7 được cập nhật ngày 30/12/2026 nhưng **chưa commit/push tuần 7**. Tuần 8–9 là kế hoạch tiếp theo.

### 9.1. Tổng quan tiến độ

| Tuần | Trọng tâm | Tình trạng |
|---|---|---|
| **Tuần 1** | Khởi tạo solution, Docker và GitHub | Hoàn thành |
| **Tuần 2** | PostgreSQL 17, EF Core, migration, seed, REST API cơ bản | Hoàn thành |
| **Tuần 3** | Nghiệp vụ tạo/gửi/phê duyệt/từ chối và lịch sử | Hoàn thành |
| **Tuần 4** | RabbitMQ Publisher, sự kiện tài liệu, giao diện HTML mẫu | Hoàn thành |
| **Tuần 5** | Notification.Service, lưu thông báo, chống ghi trùng | Hoàn thành |
| **Tuần 6** | Blazor, hai giao diện demo, thông báo và hàng chờ FIFO | Hoàn thành |
| **Tuần 7** | JWT, Cookie, đăng xuất, phân quyền API/Web và điều hướng theo vai trò | Hoàn thành chức năng; chuẩn bị commit |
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

**Trạng thái:** Hoàn thành các chức năng của tuần 6 (những giới hạn nêu trên phản ánh đúng tình trạng tại ngày 27/12/2026).

### 9.8. Tuần 7 – Đăng nhập, xác thực và phân quyền (đã hoàn thành chức năng)

**Ngày kiểm thử hoàn thành:** 30/12/2026.

**Mục tiêu:** Thay cơ chế phân biệt vai trò bằng URL demo sang đăng nhập thực tế, kiểm tra vai trò ở cả API và giao diện.

**Công việc đã thực hiện:**

- Bổ sung `Username`, `PasswordHash`, migration `AddUserCredentials` và tạo hash mật khẩu bằng `PasswordHasher`.
- Thiết lập tài khoản thử nghiệm `employee2` (ID 2) và `manager1` (ID 1) với mật khẩu hash trong PostgreSQL.
- Cấu hình JWT Bearer (issuer, audience, signing key, expiry); tạo API `POST /auth/login`, `GET /auth/me`.
- Thiết lập `EmployeeOnly`/`ManagerOnly`, yêu cầu JWT cho các API tài liệu và thông báo; đối chiếu `ActorId`/`userId` với claim từ token.
- Tạo trang `/login` và Cookie phiên trong Blazor, gửi JWT Bearer từ Web sang Document.Api.
- Bổ sung đăng xuất, chống giả mạo yêu cầu đăng xuất bằng antiforgery, xóa Cookie.
- Dùng `[Authorize]`, `AuthorizeRouteView` và kiểm tra đường dẫn theo vai trò để bảo vệ giao diện.
- Sửa các trang danh sách, chi tiết/lịch sử, thông báo và sidebar để có đường dẫn riêng cho Trưởng phòng; giữ nguyên chức năng nghiệp vụ và giao diện sáng.

**Kết quả kiểm thử:** Đăng nhập/đăng xuất thành công, các thao tác nghiệp vụ hoạt động trên hai vai trò; API từ chối request không có token hoặc sai vai trò; thử truy cập trực tiếp URL sai vai trò và kiểm thử menu không còn chuyển nhầm Dashboard/giao diện.

**Vấn đề đã xử lý:** Lỗi `401` ở Blazor do chưa gắn JWT; lỗi gọi đệ quy `CreateAuthorizedClientAsync()`; lỗi trang Thông báo; lỗi chuyển nhầm trang chi tiết/lịch sử và thông báo của Trưởng phòng.

**Giới hạn:** FIFO đồng thời và `SubmittedAt` chưa được hoàn thiện; một số thống kê/điều kiện hiển thị còn dựa vào ID demo `1`/`2`, cần tổng quát hóa khi bổ sung thêm tài khoản; thông báo chưa cập nhật đẩy theo thời gian thực.

**Trạng thái:** Hoàn thành và đã kiểm thử chức năng; tài liệu cập nhật, **chưa commit/push GitHub tuần 7**.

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
- Đã có đăng nhập JWT ở API và Cookie ở Web, phân quyền Employee/Manager. Tuy nhiên một số thống kê/điều kiện hiển thị trong Blazor vẫn gắn với ID demo `1`/`2` và cần tổng quát hóa cho nhiều tài khoản; chưa kiểm thử bảo mật chuyên sâu.
- FIFO hiện tạm dựa vào `UpdatedAt` và bước kiểm tra thứ tự trước transaction; chưa có `SubmittedAt` riêng và chưa bảo đảm tính nguyên tử khi nhiều yêu cầu xử lý đồng thời.
- Dashboard và trang thông báo đang tải dữ liệu theo yêu cầu; chưa có cập nhật đẩy thời gian thực trên Blazor.
- Chưa có Dead Letter Queue để lưu thông điệp hỏng.
- Publisher phát sự kiện sau commit database nên chưa bảo đảm tuyệt đối trước lỗi RabbitMQ; có thể nghiên cứu Transactional Outbox.
- Cần tiếp tục kiểm thử tình huống dừng/khởi động lại các dịch vụ và độ tin cậy của hàng đợi.
- Bản chạy thử sử dụng HTTP ở `localhost`; trước khi đưa lên môi trường thật cần HTTPS, Cookie Secure, quản lý khóa bí mật, thời hạn phiên và kiểm thử bảo mật kỹ hơn.

## 11. Tài liệu tham khảo trong repository

- `docs/requirements.md` – yêu cầu và phạm vi nghiệp vụ.
- `docs/architecture.md` – kiến trúc các thành phần.
- `docs/weekly-progress.md` – nhật ký triển khai từng tuần.

---

*Đồ án học phần Phát triển ứng dụng phân tán – phạm vi doanh nghiệp nhỏ, phê duyệt tài liệu một cấp.*
