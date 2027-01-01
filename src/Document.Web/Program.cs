using Document.Web.Components;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login?error=forbidden";

        options.Cookie.Name = "DocumentFlow.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // Cho phep HTTP localhost khi phat trien.
        // Khi trien khai thuc te can dung HTTPS.
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        options.ExpireTimeSpan = TimeSpan.FromHours(1);
        options.SlidingExpiration = false;
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

 // ========================================
 // TUAN 6: KET NOI DOCUMENT.WEB VOI API
 // ========================================

builder.Services.AddHttpClient("DocumentApi", client =>
{
    var baseUrl = builder.Configuration["DocumentApi:BaseUrl"]
        ?? throw new InvalidOperationException(
            "Chua cau hinh DocumentApi:BaseUrl.");

    client.BaseAddress = new Uri(
        baseUrl.TrimEnd('/') + "/");
});

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();

app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method) &&
        context.Request.Path == "/")
    {
        var user = context.User;

        if (user.Identity?.IsAuthenticated != true)
        {
            context.Response.Redirect("/login");
            return;
        }

        if (user.IsInRole("Manager"))
        {
            context.Response.Redirect("/manager/dashboard");
            return;
        }

        if (user.IsInRole("Employee"))
        {
            context.Response.Redirect("/employee/dashboard");
            return;
        }

        context.Response.Redirect("/login?error=forbidden");
        return;
    }

    await next(context);
});

// Kiem tra vai tro theo duong dan truy cap
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method))
    {
        string? requiredRole = null;

        if (context.Request.Path.StartsWithSegments("/manager"))
        {
            requiredRole = "Manager";
        }
        else if (context.Request.Path.StartsWithSegments("/employee"))
        {
            requiredRole = "Employee";
        }

        if (requiredRole != null)
        {
            var user = context.User;

            // Chua dang nhap
            if (user.Identity?.IsAuthenticated != true)
            {
                context.Response.Redirect("/login");
                return;
            }

            // Dang nhap nhung sai vai tro
            if (!user.IsInRole(requiredRole))
            {
                string destination;

                if (user.IsInRole("Manager"))
                {
                    destination = "/manager/dashboard";
                }
                else if (user.IsInRole("Employee"))
                {
                    destination = "/employee/dashboard";
                }
                else
                {
                    destination = "/login?error=forbidden";
                }

                context.Response.Redirect(destination);
                return;
            }
        }
    }

    await next(context);
});

app.UseAuthorization();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();


app.MapPost("/account/login", async (
    [FromForm] string username,
    [FromForm] string password,
    HttpContext context,
    IHttpClientFactory httpClientFactory) =>
{
    if (string.IsNullOrWhiteSpace(username) ||
        string.IsNullOrWhiteSpace(password))
    {
        return Results.Redirect("/login?error=invalid");
    }

    // Goi API dang nhap
    var api = httpClientFactory.CreateClient("DocumentApi");

    HttpResponseMessage response;

    try
    {
        response = await api.PostAsJsonAsync(
            "auth/login",
            new
            {
                Username = username.Trim(),
                Password = password
            });
    }
    catch (HttpRequestException)
    {
        return Results.Redirect("/login?error=server");
    }
    catch (TaskCanceledException)
    {
        return Results.Redirect("/login?error=server");
    }

    using (response)
    {
        if (!response.IsSuccessStatusCode)
        {
            return Results.Redirect("/login?error=invalid");
        }

        var login = await response.Content
            .ReadFromJsonAsync<WebLoginResponse>();

        if (login == null ||
            string.IsNullOrWhiteSpace(login.AccessToken) ||
            (login.Role != "Employee" &&
             login.Role != "Manager"))
        {
            return Results.Redirect("/login?error=invalid");
        }

        // Tao danh tinh cho phien Cookie
        var claims = new List<Claim>
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                login.UserId.ToString()),

            new Claim(
                ClaimTypes.Name,
                login.FullName),

            new Claim(
                ClaimTypes.Role,
                login.Role),

            new Claim("api_access_token", login.AccessToken)
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);

        var properties = new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = new DateTimeOffset(
                login.ExpiresAtUtc.ToUniversalTime())
        };

        // Luu JWT trong ticket Cookie duoc bao ve
        properties.StoreTokens(new[]
        {
            new AuthenticationToken
            {
                Name = "access_token",
                Value = login.AccessToken
            }
        });

        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties);

        // Chuyen trang theo vai tro
        var destination = login.Role == "Manager"
            ? "/manager/dashboard"
            : "/employee/dashboard";

        return Results.Redirect(destination);
    }
});

app.MapPost("/account/logout", async (
    HttpContext context,
    IAntiforgery antiforgery) =>
{
    if (!await antiforgery.IsRequestValidAsync(context))
    {
        return Results.BadRequest(
            "Yeu cau dang xuat khong hop le.");
    }

    await context.SignOutAsync(
        CookieAuthenticationDefaults.AuthenticationScheme);

    return Results.Redirect("/login");
});

app.Run();

public sealed record WebLoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    int UserId,
    string FullName,
    string Role
);

