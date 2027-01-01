using Document.Api.Messaging;
using Document.Api.Models;
using Document.Api.Data;
using Document.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using DocumentEntity = global::Document.Api.Models.Document;
using Document.Api.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<JwtTokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var secret = builder.Configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException(
                "Thieu cau hinh Jwt:SigningKey");

        var keyBytes = Convert.FromBase64String(secret);

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "Khoa JWT phai co it nhat 32 byte");
        }

        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"],

                ValidateAudience = true,
                ValidAudience = builder.Configuration["Jwt:Audience"],

                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                IssuerSigningKey =
                    new SymmetricSecurityKey(keyBytes),

                NameClaimType = "name",
                RoleClaimType = "role",

                ClockSkew = TimeSpan.FromSeconds(30)
            };
    });

builder.Services.AddAuthorization(options =>
{
    // Chi nhan vien duoc truy cap
    options.AddPolicy("EmployeeOnly", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Employee");
    });

    // Chi truong phong duoc truy cap
    options.AddPolicy("ManagerOnly", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Manager");
    });
});

// ========================================
// 1. CẤU HÌNH KẾT NỐI POSTGRESQL
// ========================================

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Missing DefaultConnection configuration.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Đăng ký dịch vụ gửi sự kiện RabbitMQ
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/auth/login", async (
    LoginRequest request,
    AppDbContext db,
    JwtTokenService jwtService,
    CancellationToken cancellationToken) =>
{
    // Kiem tra du lieu dang nhap
    if (string.IsNullOrWhiteSpace(request.Username) ||
        string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new
        {
            message = "Vui long nhap ten dang nhap va mat khau."
        });
    }

    var username = request.Username.Trim();

    // Tim tai khoan trong PostgreSQL
    var user = await db.Users
        .AsNoTracking()
        .FirstOrDefaultAsync(
            u => u.Username == username,
            cancellationToken);

    // Khong de lo tai khoan co ton tai hay khong
    if (user == null ||
        string.IsNullOrWhiteSpace(user.PasswordHash))
    {
        return Results.Unauthorized();
    }

    // Kiem tra mat khau
    var isValidPassword = PasswordService.VerifyPassword(
        request.Password,
        user.PasswordHash);

    if (!isValidPassword)
    {
        return Results.Unauthorized();
    }

    // Chi cap token cho vai tro hop le
    if (user.Role != "Employee" &&
        user.Role != "Manager")
    {
        return Results.Unauthorized();
    }

    // Tao token JWT
    var response = jwtService.CreateToken(
        user.Id,
        user.FullName,
        user.Role);

    return Results.Ok(response);
});

app.MapGet("/auth/me", (HttpContext context) =>
{
    var user = context.User;

    return Results.Ok(new
    {
        UserId = user.FindFirst("sub")?.Value,
        FullName = user.FindFirst("name")?.Value,
        Role = user.FindFirst("role")?.Value,
        IsAuthenticated = user.Identity?.IsAuthenticated ?? false
    });
})
.RequireAuthorization();


// Thêm dữ liệu mẫu khi được bật
if (app.Configuration.GetValue<bool>("SeedDemoData"))
{
    await DbSeeder.SeedAsync(app.Services);
}

// ========================================
// 2. API KIỂM TRA HỆ THỐNG
// ========================================

app.MapGet("/", () => "Document API is running!");

app.MapGet("/health", () =>
{
    return Results.Ok(new
    {
        Service = "Document.Api",
        Status = "Healthy"
    });
});

// ========================================
// API 1: TẠO TÀI LIỆU
// POST /documents
// ========================================

app.MapPost("/documents", async (
    CreateDocumentRequest request,
    AppDbContext db,
    HttpContext httpContext) =>
{

    // Kiem tra nguoi tao theo JWT
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != request.CreatedById)
    {
        return Results.Forbid();
    }

    // Kiểm tra tiêu đề
    if (string.IsNullOrWhiteSpace(request.Title) ||
        request.Title.Length > 200)
    {
        return Results.BadRequest(new
        {
            Message = "Tiêu đề không hợp lệ (tối đa 200 ký tự)."
        });
    }

    // Kiểm tra loại tài liệu
    if (string.IsNullOrWhiteSpace(request.DocumentType) ||
        request.DocumentType.Length > 50)
    {
        return Results.BadRequest(new
        {
            Message = "Loại tài liệu không hợp lệ."
        });
    }

    // Kiểm tra nội dung
    if (string.IsNullOrWhiteSpace(request.Content))
    {
        return Results.BadRequest(new
        {
            Message = "Nội dung không được để trống."
        });
    }

    // Tìm nhân viên tạo tài liệu
    var employee = await db.Users
        .AsNoTracking()
        .FirstOrDefaultAsync(u =>
            u.Id == request.CreatedById);

    if (employee == null)
    {
        return Results.BadRequest(new
        {
            Message = "Không tìm thấy người tạo tài liệu."
        });
    }

    // Chỉ Employee được tạo tài liệu
    if (employee.Role != "Employee")
    {
        return Results.BadRequest(new
        {
            Message = "Người tạo phải có vai trò Employee."
        });
    }

    // Tìm trưởng phòng cùng phòng ban
    var manager = await db.Users
        .AsNoTracking()
        .FirstOrDefaultAsync(u =>
            u.DepartmentId == employee.DepartmentId &&
            u.Role == "Manager");

    if (manager == null)
    {
        return Results.Conflict(new
        {
            Message = "Phòng ban chưa có trưởng phòng."
        });
    }

    var now = DateTime.UtcNow;

    // Tạo tài liệu ở trạng thái Draft
    var document = new DocumentEntity
    {
        Title = request.Title.Trim(),
        DocumentType = request.DocumentType.Trim(),
        Content = request.Content.Trim(),
        CreatedById = employee.Id,
        ApproverId = manager.Id,
        Status = "Draft",
        CreatedAt = now,
        UpdatedAt = now
    };

    // Lưu tài liệu vào PostgreSQL
    db.Documents.Add(document);
    await db.SaveChangesAsync();

    return Results.Created(
        $"/documents/{document.Id}",
        document);
}).RequireAuthorization("EmployeeOnly");

// ========================================
// API 2: LẤY DANH SÁCH TÀI LIỆU
// GET /documents
// ========================================

app.MapGet("/documents", async (
    AppDbContext db,
    string? status,
    int? createdById,
    int? approverId,
    HttpContext httpContext) =>
{
    var query = db.Documents
        .AsNoTracking()
        .AsQueryable();

    // Lay danh tinh nguoi dang nhap tu JWT
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId))
    {
        return Results.Forbid();
    }

    var role = httpContext.User.FindFirst("role")?.Value;

    if (role == "Employee")
    {
        // Nhan vien chi duoc xem tai lieu cua minh
        query = query.Where(d =>
            d.CreatedById == currentUserId);
    }
    else if (role != "Manager")
    {
        return Results.Forbid();
    }

    // Lọc theo trạng thái
    if (!string.IsNullOrWhiteSpace(status))
    {
        query = query.Where(d =>
            d.Status == status);
    }

    // Lọc theo người tạo
    if (createdById.HasValue)
    {
        query = query.Where(d =>
            d.CreatedById == createdById.Value);
    }

    // Lọc theo người phê duyệt
    if (approverId.HasValue)
    {
        query = query.Where(d =>
            d.ApproverId == approverId.Value);
    }
    
    List<DocumentEntity> documents;

    if (role == "Manager")
    {
        // Tai lieu dang cho duyet hien thi truoc
        // Trong nhom cho duyet, tai lieu moi gui len dau
        documents = await query
            .OrderByDescending(d => d.Status == "Submitted")
            .ThenByDescending(d => d.SubmittedAt ?? d.UpdatedAt)
            .ThenByDescending(d => d.Id)
            .ToListAsync();
    }
    else
    {
        // Nhan vien: tai lieu moi tao len dau
        documents = await query
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .ToListAsync();
    }

    return Results.Ok(documents);

}).RequireAuthorization();

// ========================================
// API 3: XEM CHI TIẾT TÀI LIỆU
// GET /documents/{id}
// ========================================

app.MapGet("/documents/{id:int}", async (
        int id,
    AppDbContext db,
    HttpContext httpContext) =>
{

    // Lay thong tin nguoi dang nhap tu JWT
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId))
    {
        return Results.Forbid();
    }

    var role = httpContext.User.FindFirst("role")?.Value;

    if (role != "Employee" && role != "Manager")
    {
        return Results.Forbid();
    }

    var document = await db.Documents
        .AsNoTracking()
        .FirstOrDefaultAsync(d =>
            d.Id == id &&
            (role == "Manager" ||
             d.CreatedById == currentUserId));

    if (document == null)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy tài liệu."
        });
    }

    return Results.Ok(document);
}).RequireAuthorization();


 // API TAI TEP DINH KEM
 // POST /documents/{id}/attachments

app.MapPost("/documents/{id:int}/attachments", async (
    int id,
    IFormFile file,
    AppDbContext db,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    // Lay ID nhan vien tu JWT
    if (!int.TryParse(
        context.User.FindFirst("sub")?.Value,
        out var userId))
    {
        return Results.Forbid();
    }

    // Chi cho phep tai tep vao tai lieu nhap cua chinh minh
    var document = await db.Documents
        .AsNoTracking()
        .FirstOrDefaultAsync(
            d => d.Id == id &&
                 d.CreatedById == userId &&
                 d.Status == "Draft",
            cancellationToken);

    if (document is null)
    {
        return Results.NotFound(new
        {
            Message = "Khong tim thay ban nhap hop le."
        });
    }

    // Gioi han kich thuoc 20 MB
    const long maxFileSize = 20 * 1024 * 1024;

    if (file.Length == 0 || file.Length > maxFileSize)
    {
        return Results.BadRequest(new
        {
            Message = "Tep phai co du lieu va khong qua 20 MB."
        });
    }

    // Khong tin tuong ten tep do nguoi dung cung cap
    var originalName = Path.GetFileName(
        file.FileName.Replace('\\', '/'));

    var extension = Path.GetExtension(originalName)
        .ToLowerInvariant();

    var allowedExtensions = new HashSet<string>
    {
        ".jpg", ".jpeg", ".png",
        ".pdf", ".doc", ".docx"
    };

    if (!allowedExtensions.Contains(extension) ||
        originalName.Length == 0 ||
        originalName.Length > 255)
    {
        return Results.BadRequest(new
        {
            Message = "Ten hoac dinh dang tep khong hop le."
        });
    }

    var contentType = file.ContentType;

    if (string.IsNullOrWhiteSpace(contentType) ||
        contentType.Length > 100)
    {
        return Results.BadRequest(new
        {
            Message = "Content-Type khong hop le."
        });
    }

    // Luu tai /app/uploads trong Docker Volume
    var uploadFolder = Path.Combine(
        app.Environment.ContentRootPath, "uploads");

    Directory.CreateDirectory(uploadFolder);

    var storedFileName =
        Guid.NewGuid().ToString("N") + extension;

    var filePath = Path.Combine(
        uploadFolder, storedFileName);

    try
    {
        await using (var stream = new FileStream(
            filePath, FileMode.CreateNew,
            FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(
                stream, cancellationToken);
        }

        // Luu thong tin tep vao PostgreSQL
        var attachment = new DocumentAttachment
        {
            DocumentId = id,
            OriginalFileName = originalName,
            StoredFileName = storedFileName,
            ContentType = contentType,
            FileSize = file.Length,
            UploadedById = userId,
            UploadedAt = DateTime.UtcNow
        };

        db.DocumentAttachments.Add(attachment);

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created(
            $"/documents/{id}/attachments/{attachment.Id}",
            new
            {
                attachment.Id,
                attachment.DocumentId,
                attachment.OriginalFileName,
                attachment.FileSize
            });
    }
    catch
    {
        // Khong de lai file rac neu luu that bai
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        throw;
    }
})
.RequireAuthorization("EmployeeOnly")
.DisableAntiforgery();

 // API LAY DANH SACH FILE DINH KEM
 // GET /documents/{id}/attachments

app.MapGet("/documents/{id:int}/attachments", async (
    int id,
    AppDbContext db,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    // Lay thong tin tai khoan tu JWT
    if (!int.TryParse(
        context.User.FindFirst("sub")?.Value,
        out var userId))
    {
        return Results.Forbid();
    }

    var role = context.User.FindFirst("role")?.Value;

    if (role != "Employee" && role != "Manager")
    {
        return Results.Forbid();
    }

    // Kiem tra quyen xem tai lieu
    var hasAccess = await db.Documents
        .AsNoTracking()
        .AnyAsync(d =>
            d.Id == id &&
            (
                (role == "Employee" && d.CreatedById == userId) ||
                (role == "Manager" && d.ApproverId == userId)
            ),
            cancellationToken);

    if (!hasAccess)
    {
        return Results.NotFound(new
        {
            Message = "Khong tim thay tai lieu hoac khong co quyen truy cap."
        });
    }

    // Lay danh sach file tu PostgreSQL
    var attachments = await db.DocumentAttachments
        .AsNoTracking()
        .Where(a => a.DocumentId == id)
        .OrderByDescending(a => a.UploadedAt)
        .Select(a => new
        {
            a.Id,
            a.DocumentId,
            a.OriginalFileName,
            a.ContentType,
            a.FileSize,
            a.UploadedAt
        })
        .ToListAsync(cancellationToken);

    return Results.Ok(attachments);
})
.RequireAuthorization();

 // API TAI FILE DINH KEM
 // GET /documents/{id}/attachments/{attachmentId}

app.MapGet("/documents/{id:int}/attachments/{attachmentId:int}", async (
    int id,
    int attachmentId,
    AppDbContext db,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    // Lay danh tinh nguoi dang nhap tu JWT
    if (!int.TryParse(
        context.User.FindFirst("sub")?.Value,
        out var userId))
    {
        return Results.Forbid();
    }

    var role = context.User.FindFirst("role")?.Value;

    // Kiem tra quyen xem tai lieu
    var hasAccess = await db.Documents
        .AsNoTracking()
        .AnyAsync(d =>
            d.Id == id &&
            (
                (role == "Employee" && d.CreatedById == userId) ||
                (role == "Manager" && d.ApproverId == userId)
            ),
            cancellationToken);

    if (!hasAccess)
    {
        return Results.NotFound(new
        {
            Message = "Khong tim thay tai lieu hoac khong co quyen."
        });
    }

    // Tim file dinh kem trong PostgreSQL
    var attachment = await db.DocumentAttachments
        .AsNoTracking()
        .FirstOrDefaultAsync(
            a => a.Id == attachmentId &&
                 a.DocumentId == id,
            cancellationToken);

    if (attachment is null)
    {
        return Results.NotFound(new
        {
            Message = "Khong tim thay file dinh kem."
        });
    }

    // Lay file tu Docker Volume
    var uploadFolder = Path.Combine(
        app.Environment.ContentRootPath, "uploads");

    var storedName = Path.GetFileName(
        attachment.StoredFileName);

    var filePath = Path.Combine(uploadFolder, storedName);

    if (!File.Exists(filePath))
    {
        return Results.NotFound(new
        {
            Message = "File khong ton tai tren may chu."
        });
    }

    // Xac dinh kieu file tu phan mo rong da cho phep
    var extension = Path.GetExtension(storedName)
        .ToLowerInvariant();

    var contentType = extension switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".pdf" => "application/pdf",
        ".doc" => "application/msword",
        ".docx" =>
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        _ => "application/octet-stream"
    };

    return Results.File(
        filePath,
        contentType: contentType,
        fileDownloadName: attachment.OriginalFileName,
        enableRangeProcessing: true);
})
.RequireAuthorization();

// ========================================
// API 4: GỬI TÀI LIỆU PHÊ DUYỆT
// POST /documents/{id}/submit
// TUẦN 3
// ========================================

app.MapPost("/documents/{id:int}/submit", async (
    int id,
    SubmitDocumentRequest request,
    AppDbContext db,
    RabbitMqPublisher publisher,
    HttpContext httpContext) =>

{

    // Kiem tra nguoi gui theo JWT
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != request.ActorId)
    {
        return Results.Forbid();
    }

    // Bước 1: Tìm tài liệu
    var document = await db.Documents
        .AsNoTracking()
        .FirstOrDefaultAsync(d => d.Id == id);

    if (document == null)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy tài liệu."
        });
    }

    // Bước 2: Kiểm tra người gửi
    if (document.CreatedById != request.ActorId)
    {
        return Results.Json(new
        {
            Message = "Chỉ người tạo mới được gửi tài liệu."
        }, statusCode: 403);
    }

    // Bước 3: Kiểm tra trạng thái
    if (document.Status != "Draft")
    {
        return Results.Conflict(new
        {
            Message = "Chỉ tài liệu Draft mới được gửi."
        });
    }

    // Bước 4: Bat dau transaction
    await using var transaction =
        await db.Database.BeginTransactionAsync();

    // Khoa theo truong phong duoc giao phe duyet
    // Dong bo voi API Approve va Reject
    await db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(824061, {document.ApproverId})");

    // Lay thoi diem gui sau khi da giu khoa
    var now = DateTime.UtcNow;

    
    // Bước 5: Chuyển Draft -> Submitted
    // Chỉ cập nhật khi trạng thái vẫn là Draft
    var updated = await db.Documents
        .Where(d =>
            d.Id == id &&
            d.Status == "Draft")
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(d => d.Status, "Submitted")
            .SetProperty(d => d.UpdatedAt, now)
            .SetProperty(d => d.SubmittedAt, now));

    // Bước 6: Ghi lịch sử xử lý
    var history = new DocumentHistory
    {
        DocumentId = id,
        PerformedById = request.ActorId,
        Action = "Submitted",
        Comment = "Gửi tài liệu phê duyệt",
        CreatedAt = now
    };

    db.DocumentHistories.Add(history);

    // Bước 7: Lưu lịch sử và hoàn tất transaction
   
await db.SaveChangesAsync();
await transaction.CommitAsync();

// ========================================
// GỬI SỰ KIỆN LÊN RABBITMQ
// ========================================

bool publishSucceeded = false;

try
{
    // Tạo sự kiện khi tài liệu được gửi
    var submittedEvent = new DocumentSubmittedEvent(
        Guid.NewGuid(),
        document.Id,
        document.Title,
        document.CreatedById,
        document.ApproverId,
        now
    );

    // Gửi sự kiện lên RabbitMQ
    await publisher.PublishAsync(submittedEvent);

    publishSucceeded = true;

    app.Logger.LogInformation(
        "Đã gửi sự kiện DocumentSubmitted cho tài liệu {DocumentId}",
        id
    );
}
catch (Exception ex)
{
    app.Logger.LogError(
        ex,
        "Không thể gửi sự kiện RabbitMQ cho tài liệu {DocumentId}",
        id
    );
}

// Trả về kết quả
return Results.Ok(new
{
    DocumentId = id,
    Status = "Submitted",
    RabbitMqPublishAttemptSucceeded = publishSucceeded,
    Message = publishSucceeded
        ? "Gửi tài liệu và phát sự kiện thành công."
        : "Đã gửi tài liệu nhưng chưa phát được sự kiện RabbitMQ."
});

}).RequireAuthorization("EmployeeOnly");

// ========================================
// API 5: XEM LỊCH SỬ XỬ LÝ TÀI LIỆU
// GET /documents/{id}/history
// TUẦN 3
// ========================================

app.MapGet("/documents/{id:int}/history", async (
    int id,
    AppDbContext db,
    HttpContext httpContext) =>
{

    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId))
    {
        return Results.Forbid();
    }

    var role = httpContext.User.FindFirst("role")?.Value;

    if (role != "Employee" && role != "Manager")
    {
        return Results.Forbid();
    }

    // 1. Kiểm tra tài liệu có tồn tại
    var documentExists = await db.Documents
        .AsNoTracking()
        .AnyAsync(d =>
            d.Id == id &&
            (role == "Manager" ||
             d.CreatedById == currentUserId));

    if (!documentExists)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy tài liệu."
        });
    }

    // 2. Lấy lịch sử xử lý theo thời gian
    var histories = await db.DocumentHistories
        .AsNoTracking()
        .Where(h => h.DocumentId == id)
        .OrderBy(h => h.CreatedAt)
        .ThenBy(h => h.Id)
        .ToListAsync();

    // 3. Trả về danh sách lịch sử
    return Results.Ok(histories);
}).RequireAuthorization();

 // ========================================
 // API 6: PHÊ DUYỆT TÀI LIỆU
 // POST /documents/{id}/approve
 // ========================================

app.MapPost("/documents/{id:int}/approve", async (
    int id,
    ApproveDocumentRequest request,
    AppDbContext db,
    RabbitMqPublisher publisher,
    HttpContext httpContext) =>
{

    // Kiem tra ActorId co trung voi JWT khong
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != request.ActorId)
    {
        return Results.Forbid();
    }

    // 1. Tìm tài liệu
    var document = await db.Documents
        .AsNoTracking()
        .FirstOrDefaultAsync(d => d.Id == id);

    if (document == null)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy tài liệu."
        });
    }

    // 2. Kiểm tra người được chỉ định phê duyệt
    if (document.ApproverId != request.ActorId)
    {
        return Results.Json(new
        {
            Message = "Bạn không phải người được chỉ định phê duyệt."
        }, statusCode: 403);
    }

    // 3. Kiểm tra vai trò trưởng phòng
    var isManager = await db.Users.AnyAsync(u =>
        u.Id == request.ActorId &&
        u.Role == "Manager");

    if (!isManager)
    {
        return Results.Json(new
        {
            Message = "Chỉ trưởng phòng mới được phê duyệt."
        }, statusCode: 403);
    }

    // 4. Kiểm tra trạng thái
    if (document.Status != "Submitted")
    {
        return Results.Conflict(new
        {
            Message = "Chỉ tài liệu Submitted mới được phê duyệt."
        });
    }

    
    // 6. Bat dau transaction truoc khi kiem tra FIFO
    await using var transaction =
        await db.Database.BeginTransactionAsync();

    // Dung cung khoa voi chuc nang phe duyet
    await db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(824061, {request.ActorId})");

    // Kiem tra FIFO sau khi giu khoa
    var firstDocumentId = await db.Documents
        .AsNoTracking()
        .Where(d =>
            d.Status == "Submitted" &&
            d.ApproverId == request.ActorId)
        .OrderBy(d => d.SubmittedAt ?? d.UpdatedAt)
        .ThenBy(d => d.Id)
        .Select(d => d.Id)
        .FirstOrDefaultAsync();

    if (firstDocumentId != id)
    {
        return Results.Conflict(new
        {
            message = "Tài liệu chưa đến lượt xử lý.",
            firstDocumentId
        });
    }

    var now = DateTime.UtcNow;

    // 6. Chuyển Submitted -> Approved
    var updated = await db.Documents
        .Where(d =>
            d.Id == id &&
            d.Status == "Submitted" &&
            d.ApproverId == request.ActorId)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(d => d.Status, "Approved")
            .SetProperty(d => d.UpdatedAt, now));

    if (updated == 0)
    {
        return Results.Conflict(new
        {
            Message = "Trạng thái tài liệu đã thay đổi."
        });
    }

    // 7. Ghi lịch sử phê duyệt
    db.DocumentHistories.Add(new DocumentHistory
    {
        DocumentId = id,
        PerformedById = request.ActorId,
        Action = "Approved",
        Comment = "Trưởng phòng đã phê duyệt tài liệu",
        CreatedAt = now
    });

await db.SaveChangesAsync();
await transaction.CommitAsync();

// Phát sự kiện DocumentApproved lên RabbitMQ
bool publishSucceeded = false;

try
{
    var approvedEvent = new DocumentApprovedEvent(
        Guid.NewGuid(),
        document.Id,
        document.Title,
        document.CreatedById,
        document.ApproverId,
        now
    );

    await publisher.PublishAsync(approvedEvent);
    publishSucceeded = true;

    app.Logger.LogInformation(
        "Đã gửi sự kiện DocumentApproved cho tài liệu {DocumentId}",
        id
    );
}
catch (Exception ex)
{
    app.Logger.LogError(
        ex,
        "Lỗi gửi sự kiện Approved cho tài liệu {DocumentId}",
        id
    );
}

return Results.Ok(new
{
    DocumentId = id,
    Status = "Approved",
    RabbitMqPublishAttemptSucceeded = publishSucceeded,
    Message = publishSucceeded
        ? "Phê duyệt và phát sự kiện thành công."
        : "Đã phê duyệt nhưng phát sự kiện RabbitMQ thất bại."
});

}).RequireAuthorization("ManagerOnly");

// ========================================
// API 7: TỪ CHỐI TÀI LIỆU
// POST /documents/{id}/reject
// TUẦN 3
// ========================================

app.MapPost("/documents/{id:int}/reject", async (
    int id,
    RejectDocumentRequest request,
    AppDbContext db,
    RabbitMqPublisher publisher,
    HttpContext httpContext) =>
{

    // Kiem tra ActorId theo JWT
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != request.ActorId)
    {
        return Results.Forbid();
    }

    // 1. Tìm tài liệu
    var document = await db.Documents
        .AsNoTracking()
        .FirstOrDefaultAsync(d => d.Id == id);

    if (document == null)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy tài liệu."
        });
    }

    // 2. Kiểm tra người được chỉ định xử lý
    if (document.ApproverId != request.ActorId)
    {
        return Results.Json(new
        {
            Message = "Bạn không phải người được chỉ định xử lý."
        }, statusCode: 403);
    }

    // 3. Kiểm tra vai trò Manager
    var isManager = await db.Users.AnyAsync(u =>
        u.Id == request.ActorId &&
        u.Role == "Manager");

    if (!isManager)
    {
        return Results.Json(new
        {
            Message = "Chỉ trưởng phòng mới được từ chối tài liệu."
        }, statusCode: 403);
    }

    // 4. Chỉ tài liệu Submitted mới được từ chối
    if (document.Status != "Submitted")
    {
        return Results.Conflict(new
        {
            Message = "Chỉ tài liệu Submitted mới được từ chối."
        });
    }

    // 5. Bắt buộc nhập lý do từ chối
    if (string.IsNullOrWhiteSpace(request.Reason) ||
        request.Reason.Length > 200)
    {
        return Results.BadRequest(new
        {
            Message = "Lý do từ chối phải có nội dung và tối đa 200 ký tự."
        });
    }

    
    // 6. Bat dau transaction truoc khi kiem tra FIFO
    await using var transaction =
        await db.Database.BeginTransactionAsync();

    // Khoa xu ly theo tung truong phong
    // Hai yeu cau cua cung truong phong phai cho nhau
    await db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(824061, {request.ActorId})");

    // Kiem tra FIFO sau khi da giu khoa
    var firstDocumentId = await db.Documents
        .AsNoTracking()
        .Where(d =>
            d.Status == "Submitted" &&
            d.ApproverId == request.ActorId)
        .OrderBy(d => d.SubmittedAt ?? d.UpdatedAt)
        .ThenBy(d => d.Id)
        .Select(d => d.Id)
        .FirstOrDefaultAsync();

    if (firstDocumentId != id)
    {
        return Results.Conflict(new
        {
            message = "Tài liệu chưa đến lượt phê duyệt.",
            firstDocumentId
        });
    }

    var now = DateTime.UtcNow;

    // 7. Chuyển Submitted -> Rejected
    var updated = await db.Documents
        .Where(d =>
            d.Id == id &&
            d.Status == "Submitted" &&
            d.ApproverId == request.ActorId)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(d => d.Status, "Rejected")
            .SetProperty(d => d.UpdatedAt, now));

    if (updated == 0)
    {
        return Results.Conflict(new
        {
            Message = "Trạng thái tài liệu đã thay đổi."
        });
    }

    // 8. Ghi lịch sử từ chối
    db.DocumentHistories.Add(new DocumentHistory
    {
        DocumentId = id,
        PerformedById = request.ActorId,
        Action = "Rejected",
        Comment = request.Reason.Trim(),
        CreatedAt = now
    });

    // 9. Lưu lịch sử và hoàn tất transaction
    await db.SaveChangesAsync();
    await transaction.CommitAsync();

    // Phát sự kiện DocumentRejected lên RabbitMQ
    bool publishSucceeded = false;

    try
    {
    var rejectedEvent = new DocumentRejectedEvent(
        Guid.NewGuid(),
        document.Id,
        document.Title,
        document.CreatedById,
        document.ApproverId,
        request.Reason!.Trim(),
        now
    );
    
    await publisher.PublishAsync(rejectedEvent);
        publishSucceeded = true;

        app.Logger.LogInformation(
        "Đã gửi sự kiện DocumentRejected cho tài liệu {DocumentId}",
        id
    );
    }
catch (Exception ex)
{
    app.Logger.LogError(
        ex,
        "Lỗi gửi sự kiện Rejected cho tài liệu {DocumentId}",
        id
    );
}

return Results.Ok(new
{
    DocumentId = id,
    Status = "Rejected",
    Reason = request.Reason!.Trim(),
    RabbitMqPublishAttemptSucceeded = publishSucceeded,
    Message = publishSucceeded
        ? "Từ chối và phát sự kiện thành công."
        : "Đã từ chối nhưng phát sự kiện RabbitMQ thất bại."
});

}).RequireAuthorization("ManagerOnly");

 // ========================================
 // TUẦN 5: API XEM THÔNG BÁO
 // GET /notifications?userId=2
 // ========================================

app.MapGet("/notifications", async (
    int userId,
    AppDbContext db,
    HttpContext httpContext) =>
{

    // Chi cho phep xem thong bao cua chinh minh
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != userId)
    {
        return Results.Forbid();
    }

    // Kiểm tra mã người dùng
    if (userId <= 0)
    {
        return Results.BadRequest(new
        {
            Message = "Mã người dùng không hợp lệ."
        });
    }

    // Kiểm tra người dùng có tồn tại
    var userExists = await db.Users
        .AnyAsync(u => u.Id == userId);

    if (!userExists)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy người dùng."
        });
    }

    // Lấy thông báo từ PostgreSQL
    var notifications = await db.Notifications
        .AsNoTracking()
        .Where(n => n.UserId == userId)
        .OrderByDescending(n => n.CreatedAt)
        .Select(n => new
        {
            n.Id,
            n.UserId,
            n.DocumentId,
            n.Message,
            n.IsRead,
            n.CreatedAt
        })
        .ToListAsync();

    return Results.Ok(notifications);
}).RequireAuthorization();

 // ========================================
 // TUẦN 5: ĐÁNH DẤU THÔNG BÁO ĐÃ ĐỌC
 // POST /notifications/{id}/read?userId=2
 // ========================================

app.MapPost("/notifications/{id:int}/read", async (
    int id,
    int userId,
    AppDbContext db,
    HttpContext httpContext) =>
{

    // Chi cho phep danh dau thong bao cua chinh minh
    if (!int.TryParse(
            httpContext.User.FindFirst("sub")?.Value,
            out var currentUserId) ||
        currentUserId != userId)
    {
        return Results.Forbid();
    }

    // Kiểm tra dữ liệu đầu vào
    if (id <= 0 || userId <= 0)
    {
        return Results.BadRequest(new
        {
            Message = "Mã thông báo hoặc người dùng không hợp lệ."
        });
    }

    // Tìm thông báo thuộc về người dùng
    var notification = await db.Notifications
        .FirstOrDefaultAsync(n =>
            n.Id == id &&
            n.UserId == userId);

    if (notification == null)
    {
        return Results.NotFound(new
        {
            Message = "Không tìm thấy thông báo của người dùng."
        });
    }

    // Chỉ cập nhật nếu chưa đọc
    if (!notification.IsRead)
    {
        notification.IsRead = true;
        await db.SaveChangesAsync();
    }

    return Results.Ok(new
    {
        NotificationId = notification.Id,
        UserId = notification.UserId,
        IsRead = notification.IsRead,
        Message = "Đã đánh dấu thông báo là đã đọc."
    });
}).RequireAuthorization();  

app.Run();

// ========================================
// CÁC REQUEST DTO
// ========================================

// Request tạo tài liệu (tuần 2)
public record CreateDocumentRequest(
    string? Title,
    string? DocumentType,
    string? Content,
    int CreatedById
);

// Request gửi tài liệu phê duyệt (tuần 3)
public record SubmitDocumentRequest(
    int ActorId
);

public record ApproveDocumentRequest(
    int ActorId
);

// Request từ chối tài liệu
public record RejectDocumentRequest(
    int ActorId,
    string? Reason
);
