
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Document.Api.Auth;

public sealed class JwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public LoginResponse CreateToken(
        int userId,
        string fullName,
        string role)
    {
        // Doc cau hinh JWT
        var issuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException(
                "Thieu Jwt:Issuer");

        var audience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException(
                "Thieu Jwt:Audience");

        var secret = _configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException(
                "Thieu Jwt:SigningKey");

        var expirationText =
            _configuration["Jwt:ExpirationMinutes"];

        if (!int.TryParse(expirationText, out var minutes)
            || minutes <= 0)
        {
            throw new InvalidOperationException(
                "Jwt:ExpirationMinutes khong hop le");
        }

        // Khoa JWT duoc luu duoi dang Base64
        var keyBytes = Convert.FromBase64String(secret);

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "Khoa JWT phai co it nhat 32 byte");
        }

        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(minutes);

        // Thong tin nguoi dung trong token
        var claims = new ClaimsIdentity(new[]
        {
            new Claim("sub", userId.ToString()),
            new Claim("name", fullName),
            new Claim("role", role),
            new Claim("jti", Guid.NewGuid().ToString("N"))
        });

        // Ky token bang khoa bi mat
        var signingKey = new SymmetricSecurityKey(keyBytes);

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            SigningCredentials = credentials
        };

        var handler = new JsonWebTokenHandler();
        var accessToken = handler.CreateToken(descriptor);

        return new LoginResponse(
            accessToken,
            expiresAt,
            userId,
            fullName,
            role
        );
    }
}
