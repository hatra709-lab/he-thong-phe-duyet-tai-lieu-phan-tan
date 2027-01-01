
namespace Document.Api.Models;

public class DocumentAttachment
{
    public int Id { get; set; }

    public int DocumentId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public int UploadedById { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
