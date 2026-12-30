namespace Document.Api.Auth;

// Du lieu nguoi dung gui khi dang nhap
public sealed record LoginRequest(
    string Username,
    string Password
);

// Du lieu API tra ve khi dang nhap thanh cong
public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    int UserId,
    string FullName,
    string Role
);
