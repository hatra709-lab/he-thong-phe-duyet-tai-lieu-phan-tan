
using Document.Api.Auth;

// Hai tai khoan can thiet lap mat khau
var usernames = new[]
{
    "manager1",
    "employee2"
};

foreach (var username in usernames)
{
    Console.WriteLine("------------------------");
    Console.WriteLine($"Tai khoan: {username}");
    Console.Write("Nhap mat khau: ");

    var password = Console.ReadLine();

    // Kiem tra do dai mat khau
    if (string.IsNullOrWhiteSpace(password)
        || password.Length < 12)
    {
        Console.WriteLine(
            "Loi: Mat khau phai co it nhat 12 ky tu."
        );

        return;
    }

    // Bam mat khau
    var passwordHash =
        PasswordService.HashPassword(password);

    // Hien thi ket qua de cap nhat PostgreSQL
    Console.WriteLine();
    Console.WriteLine($"Username: {username}");
    Console.WriteLine($"PasswordHash: {passwordHash}");
    Console.WriteLine();
}

Console.WriteLine(
    "Da tao xong hai chuoi bam mat khau."
);
