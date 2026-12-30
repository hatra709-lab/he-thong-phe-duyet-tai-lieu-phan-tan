NHẬT KÝ PHÁT TRIỂN DỰ ÁN
Tuần 1 - Khởi tạo hệ thống
Mục tiêu
Tạo bộ khung dự án .NET 10 và hoàn thành
phân tích yêu cầu, kiến trúc ban đầu.
Công việc
- [ ] Tạo .NET Solution.
- [ ] Tạo Document.Api.
- [ ] Tạo Document.Web.
- [ ] Tạo Notification.Service.
- [ ] Tạo Document.Contracts.
- [ ] Thiết lập Project References.
- [ ] Xây dựng API /health.
- [ ] Chạy API bằng Docker.
- [ ] Build Solution thành công.
- [ ] Viết requirements.md.
- [ ] Viết architecture.md.
- [ ] Tạo README.md.
- [ ] Commit và push GitHub.
Kết quả
Cập nhật sau khi hoàn thành tuần 1.
Vấn đề gặp phải
Windows Application Control chặn
file .exe và .dll được build cục bộ.

Giải pháp: build và chạy ứng dụng
bên trong Linux container Docker.
Tuần 2
Thiết kế PostgreSQL và xây dựng
API quản lý tài liệu cơ bản.
Tuần 2 - PostgreSQL và Document API
1. Mục tiêu
Xây dựng cơ sở dữ liệu PostgreSQL và
3 API đầu tiên để quản lý tài liệu.
2. Công việc đã thực hiện
- [x] Chạy PostgreSQL 17 bằng Docker Compose.
- [x] Cấu hình kết nối database.
- [x] Thiết kế 5 Entity.
- [x] Xây dựng AppDbContext.
- [x] Cài đặt Entity Framework Core.
- [x] Tạo Migration InitialCreate.
- [x] Tạo 5 bảng trong PostgreSQL.
- [x] Thêm 4 phòng ban mẫu.
- [x] Thêm 8 người dùng mẫu.
- [x] Xây dựng POST /documents.
- [x] Xây dựng GET /documents.
- [x] Xây dựng GET /documents/{id}.
- [x] Kiểm tra lọc theo trạng thái và người tạo.
- [x] Kiểm tra lưu trữ dữ liệu trong PostgreSQL.
- [x] Kiểm tra dữ liệu sau khi restart API.
3. Kết quả
Hệ thống đã tạo thành công tài liệu:
- ID: 1
- Tiêu đề: Đề xuất mua máy tính
- Người tạo: Nguyễn Văn An (ID 2)
- Người duyệt: Trần Văn Bình (ID 1)
- Trạng thái: Draft
Dữ liệu được lưu trong PostgreSQL
và vẫn tồn tại sau khi khởi động lại API.
4. Công nghệ sử dụng
- .NET 10
- ASP.NET Core Minimal API
- Entity Framework Core 10
- PostgreSQL 17
- Docker Compose
5. Khó khăn và cách khắc phục
Khi tạo Migration trong Docker, xuất hiện lỗi
do đường dẫn NuGet được sinh trên Windows.

Giải pháp:
Tách thư mục bin/obj giữa Windows và
Linux container, sau đó restore package
trong Docker.
6. Kế hoạch tuần 3
- Xây dựng API gửi tài liệu.
- Xây dựng API phê duyệt.
- Xây dựng API từ chối.
- Kiểm tra quy tắc chuyển trạng thái.
- Lưu lịch sử xử lý tài liệu.
Tuần 3 - Quy trình phê duyệt tài liệu
1. Mục tiêu
Xây dựng quy trình phê duyệt tài liệu một cấp
cho doanh nghiệp nhỏ.
2. Công việc đã thực hiện
- [x] API gửi tài liệu phê duyệt.
- [x] API phê duyệt tài liệu.
- [x] API từ chối tài liệu có lý do.
- [x] API xem lịch sử xử lý.
- [x] Lưu lịch sử vào PostgreSQL.
- [x] Kiểm tra vai trò người xử lý.
- [x] Kiểm tra điều kiện chuyển trạng thái.
- [x] Sử dụng transaction khi cập nhật tài liệu.
- [x] Kiểm thử HTTP 403 và 409.
- [x] Kiểm thử lý do từ chối bắt buộc.
3. API mới
- POST /documents/{id}/submit
- POST /documents/{id}/approve
- POST /documents/{id}/reject
- GET /documents/{id}/history
4. Kết quả
Đã thực hiện thành công hai quy trình:
- Tài liệu 1: Draft -> Submitted -> Approved.
- Tài liệu 2: Draft -> Submitted -> Rejected.
Hệ thống ghi lại người thực hiện, hành động,
lý do xử lý và thời gian thực hiện.
5. Kế hoạch tuần 4
- Tích hợp RabbitMQ.
- Tạo sự kiện khi tài liệu được gửi phê duyệt.
- Tạo sự kiện khi tài liệu được duyệt hoặc từ chối.
- Chuẩn bị Notification Service nhận sự kiện.
Tuần 4: Tích hợp RabbitMQ và thiết kế giao diện mẫu
1. Mục tiêu
Tích hợp RabbitMQ để thực hiện giao tiếp bất đồng bộ
giữa các dịch vụ, đồng thời xây dựng giao diện mẫu
cho hệ thống phê duyệt tài liệu.
2. Công việc đã thực hiện
- Triển khai RabbitMQ bằng Docker Compose.
- Cấu hình RabbitMQ Management.
- Cài đặt thư viện RabbitMQ.Client cho Document.Api.
- Tạo các sự kiện trong Document.Contracts:
  - DocumentSubmittedEvent
  - DocumentApprovedEvent
  - DocumentRejectedEvent
- Xây dựng RabbitMqPublisher.
- Tích hợp gửi sự kiện khi:
  - Nhân viên gửi tài liệu phê duyệt.
  - Trưởng phòng phê duyệt tài liệu.
  - Trưởng phòng từ chối tài liệu.
- Tạo exchange document.events.
- Sử dụng hàng đợi notification.events.
- Thiết kế giao diện mẫu tại GiaoDien/index.html.
3. Kết quả kiểm thử
- PostgreSQL hoạt động bình thường.
- Document.Api kết nối RabbitMQ thành công.
- RabbitMQ nhận được 5 thông điệp kiểm thử.
- Xác nhận đủ 3 loại sự kiện Submit, Approve, Reject.
- Nội dung sự kiện được gửi dưới định dạng JSON.
- Giao diện mẫu có các màn hình:
  - Tổng quan tài liệu.
  - Tài liệu của tôi.
  - Danh sách chờ phê duyệt.
  - Chi tiết và lịch sử tài liệu.
  - Tạo tài liệu mới.
4. Hạn chế
- Chưa có Consumer xử lý thông điệp RabbitMQ.
- Chưa tạo thông báo thực tế cho người dùng.
- Giao diện HTML mới sử dụng dữ liệu mẫu.
- Chưa kết nối giao diện với Document.Api.
5. Kế hoạch tuần 5
- Xây dựng Notification.Service.
- Xây dựng RabbitMQ Consumer.
- Nhận và xử lý các sự kiện từ Document.Api.
- Lưu thông báo vào PostgreSQL.
- Xây dựng API quản lý thông báo.
- Kiểm thử giao tiếp giữa các dịch vụ.
Tuần 5: Xây dựng Notification.Service
1. Mục tiêu
Xây dựng dịch vụ thông báo độc lập, nhận sự kiện
từ RabbitMQ và lưu thông báo vào PostgreSQL.
2. Công việc đã thực hiện
- Cấu hình Notification.Service chạy bằng Docker.
- Cài đặt RabbitMQ.Client và Npgsql.
- Xây dựng RabbitMQ Consumer.
- Nhận ba sự kiện:
  - DocumentSubmittedEvent
  - DocumentApprovedEvent
  - DocumentRejectedEvent
- Lưu thông báo vào bảng Notifications.
- Bổ sung EventId và migration AddNotificationEventId.
- Chống tạo thông báo trùng lặp.
- Xử lý thông điệp có dữ liệu sai định dạng.
- Xây dựng các API:
  - GET /notifications
  - GET /notifications/unread-count
  - POST /notifications/{id}/read
3. Kết quả kiểm thử
- Nhân viên gửi tài liệu: trưởng phòng nhận thông báo.
- Trưởng phòng phê duyệt: nhân viên nhận thông báo.
- Trưởng phòng từ chối: nhân viên nhận được lý do.
- Đánh dấu thông báo đã đọc thành công.
- Sự kiện có EventId trùng được bỏ qua.
- Thông điệp sai định dạng không bị xử lý lặp vô hạn.
4. Hạn chế
- Giao diện HTML chưa kết nối với API thật.
- Chưa triển khai xác thực người dùng.
- Chưa có Dead Letter Queue cho thông điệp lỗi.
- Chưa có cơ chế Transactional Outbox.
5. Kế hoạch tuần 6
- Xây dựng giao diện Blazor trong Document.Web.
- Sử dụng thiết kế GiaoDien/index.html đã thống nhất.
- Kết nối các API tài liệu và thông báo.
- Kiểm thử thao tác của nhân viên và trưởng phòng.
Tuần 6 – Xây dựng giao diện Blazor và tích hợp hệ thống
Ngày hoàn thành: 27/12/2026
Công việc đã thực hiện
- Triển khai Document.Web bằng Blazor trên Docker.
- Xây dựng Dashboard Nhân viên và Trưởng phòng.
- Kết nối giao diện với Document.Api và PostgreSQL.
- Hiển thị danh sách tài liệu, tìm kiếm và lọc trạng thái.
- Xây dựng chức năng tạo tài liệu và gửi phê duyệt.
- Hiển thị thông tin chi tiết và lịch sử xử lý tài liệu.
- Thực hiện phê duyệt và từ chối tài liệu trên website.
- Áp dụng kiểm tra FIFO trong luồng xử lý tài liệu.
- Xây dựng hai giao diện theo vai trò Nhân viên và Trưởng phòng.
- Tích hợp trang thông báo từ RabbitMQ và Notification.Service.
- Bổ sung chức năng đánh dấu thông báo đã đọc.
- Hiển thị thông báo thành công tự ẩn sau 3 giây.
Kiểm thử
- Website chạy tại http://localhost:5400.
- Kiểm thử tạo và gửi tài liệu thành công.
- Kiểm thử phê duyệt, từ chối và chuyển lượt FIFO.
- Kiểm tra lịch sử tài liệu và thông báo.
- Kiểm tra Dashboard và menu của hai vai trò.
Hạn chế hiện tại
- Hai vai trò vẫn sử dụng tài khoản demo.
- Chưa triển khai đăng nhập và phân quyền bảo mật thực tế.
- FIFO đang dựa vào UpdatedAt và cần hoàn thiện xử lý đồng thời.
- Chưa có cơ chế tự động cập nhật thông báo theo thời gian thực.
Công việc tiếp theo
- Tuần 7: Đăng nhập, xác thực và phân quyền.
- Tuần 8: Hoàn thiện FIFO và kiểm thử tích hợp.
- Tuần 9: Hoàn thiện giao diện, README và báo cáo.
Tuần 7 – Đăng nhập, xác thực JWT và phân quyền người dùng
Ngày hoàn thành chức năng và kiểm thử giao diện: 30/12/2026
Trạng thái: Hoàn thành chức năng; cập nhật tài liệu và chuẩn bị commit GitHub tuần 7.
1. Mục tiêu
Thay xác thực demo bằng đăng nhập thực tế, giới hạn truy cập theo vai trò Employee/Manager trên cả REST API và giao diện Blazor. Giữ nguyên quy trình phê duyệt tài liệu một cấp.
2. Công việc đã thực hiện
- [x] Bổ sung Username, PasswordHash cho người dùng; tạo và áp dụng migration AddUserCredentials.
- [x] Lưu mật khẩu dưới dạng hash với ASP.NET Core PasswordHasher; không lưu mật khẩu gốc trong database.
- [x] Thiết lập tài khoản thử nghiệm employee2 (Nhân viên, ID 2) và manager1 (Trưởng phòng, ID 1).
- [x] Cấu hình JWT Bearer trong Document.Api, gồm khóa ký từ biến môi trường, issuer, audience và thời hạn token.
- [x] Xây dựng POST /auth/login để xác thực và cấp token; GET /auth/me để lấy thông tin từ token hợp lệ.
- [x] Thiết lập chính sách EmployeeOnly, ManagerOnly và yêu cầu đăng nhập ở các endpoint nghiệp vụ.
- [x] Kiểm tra danh tính người thao tác bằng claim sub thay vì chỉ tin ActorId/userId do client gửi.
- [x] Hạn chế Nhân viên truy cập tài liệu/thông báo của người khác; Trưởng phòng được xử lý tài liệu đúng quyền.
- [x] Tạo trang /login và phiên đăng nhập Cookie ở Document.Web; sử dụng JWT khi Blazor gọi Document.Api.
- [x] Bổ sung đăng xuất qua /account/logout, kiểm tra antiforgery và xóa Cookie.
- [x] Phân quyền các trang bằng [Authorize] và AuthorizeRouteView.
- [x] Kiểm tra đường dẫn /employee/* và /manager/* theo vai trò trong middleware của Web.
- [x] Chỉnh điều hướng riêng cho Trưởng phòng: quản lý tài liệu, chi tiết/lịch sử và thông báo.
- [x] Giữ giao diện sáng và các thao tác tạo, gửi, phê duyệt, từ chối, FIFO, đánh dấu thông báo đã đọc.
3. API và đường dẫn sử dụng
Thành phần	Endpoint/đường dẫn	Ghi chú
API	POST /auth/login	Kiểm tra tài khoản, mật khẩu và cấp JWT
API	GET /auth/me	Yêu cầu JWT hợp lệ
Web	/login	Đăng nhập
Web	POST /account/logout	Đăng xuất, xóa Cookie
Nhân viên	/employee/dashboard, /documents, /create-document	Chức năng Nhân viên
Nhân viên	/document-detail/{id}, /employee/notifications	Chi tiết/lịch sử và thông báo
Trưởng phòng	/manager/dashboard, /manager/documents	Tổng quan và quản lý tài liệu
Trưởng phòng	/manager/document-detail/{id}, /manager/notifications	Chi tiết/lịch sử và thông báo
4. Kết quả kiểm thử
- [x] Đăng nhập đúng mật khẩu, nhận được JWT; GET /auth/me xác nhận danh tính.
- [x] Truy cập API không có token trả về 401; token sai vai trò trả về 403 ở endpoint được phân quyền.
- [x] Thử dùng sai ActorId, truy cập tài liệu hoặc thông báo không thuộc quyền bị từ chối.
- [x] Đăng nhập và đăng xuất trên giao diện thành công với hai tài khoản employee2, manager1.
- [x] Nhân viên tạo/gửi tài liệu, xem chi tiết/lịch sử, thông báo và đánh dấu đã đọc.
- [x] Trưởng phòng xem tổng quan, danh sách quản lý, phê duyệt/từ chối, chi tiết/lịch sử và thông báo.
- [x] Truy cập trực tiếp URL của vai trò khác bị chặn/chuyển về đúng Dashboard của tài khoản đang đăng nhập.
- [x] Kiểm thử lại các nút điều hướng menu sau khi sửa đường dẫn của Trưởng phòng.
- [x] Build và chạy Web bằng Docker Compose, kiểm thử trên trình duyệt tại http://localhost:5400.
5. Khó khăn và cách khắc phục
- Một số trang Blazor trả về HTTP 401 vì gọi API chưa gắn Authorization: Bearer <token>; đã tạo HttpClient có token lấy từ phiên đăng nhập.
- Lỗi tự gọi lại hàm CreateAuthorizedClientAsync() gây mất kết nối Blazor; đã sửa để hàm này tạo HttpClient trực tiếp.
- Trang Thông báo từng lỗi 401, đã sửa việc tải và đánh dấu đã đọc bằng client có JWT đúng người dùng.
- Điều hướng Trưởng phòng từng chuyển nhầm sang trang Nhân viên; đã bổ sung URL /manager/document-detail/{id}, /manager/notifications và kiểm tra vai trò theo đường dẫn.
6. Giới hạn và kế hoạch tuần 8
- FIFO vẫn sắp theo UpdatedAt, Id; chưa có SubmittedAt riêng và chưa kiểm thử đầy đủ các phê duyệt đồng thời.
- Một số thống kê/điều kiện hiển thị ở giao diện còn dựa trên ID demo 1 và 2, cần tiếp tục đồng bộ với danh tính đăng nhập khi mở rộng nhiều tài khoản.
- Thông báo chưa tự cập nhật theo thời gian thực.
- Chưa có DLQ và Transactional Outbox cho quy trình thông điệp.
- Tuần 8 sẽ hoàn thiện FIFO, các tình huống xử lý đồng thời và kiểm thử tích hợp nhiều dịch vụ.
Lưu ý: Các hạn chế ở mục “Tuần 6” là trạng thái tại thời điểm 27/12/2026; những hạn chế liên quan đến đăng nhập và phân quyền cơ bản đã được giải quyết trong tuần 7.