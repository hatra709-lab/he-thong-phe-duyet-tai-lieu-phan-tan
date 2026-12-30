
using Microsoft.AspNetCore.Identity;

namespace Document.Api.Auth;

public static class PasswordService
{
    private static readonly PasswordHasher<object> Hasher = new();

    // Bam mat khau truoc khi luu vao database
    public static string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return Hasher.HashPassword(
            new object(),
            password
        );
    }

    // Kiem tra mat khau khi dang nhap
    public static bool VerifyPassword(
        string password,
        string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        var result = Hasher.VerifyHashedPassword(
            new object(),
            passwordHash,
            password
        );

        return result != PasswordVerificationResult.Failed;
    }
}
