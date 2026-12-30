namespace Document.Api.Models;

public class User
{
    public int Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Role { get; set; } = "Employee";

    public int DepartmentId { get; set; }

    public string? Username { get; set; }

    public string? PasswordHash { get; set; }

}
