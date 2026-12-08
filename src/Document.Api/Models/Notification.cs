
namespace Document.Api.Models;

public class Notification
{
    public int Id { get; set; }

    // Mã sự kiện RabbitMQ, dùng để chống trùng lặp
    public Guid? EventId { get; set; }

    public int UserId { get; set; }

    public int DocumentId { get; set; }

    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
