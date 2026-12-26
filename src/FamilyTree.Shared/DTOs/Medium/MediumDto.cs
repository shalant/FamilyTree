namespace FamilyTree.Shared.DTOs.Medium;

public class MediumDto
{
    public Guid Id { get; set; }
    /// <summary>The owner: who it was uploaded for.</summary>
    public Guid PersonId { get; set; }
    /// <summary>Everyone in the photo, owner included.</summary>
    public List<Guid> PersonIds { get; set; } = new();
    public string Url { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? Caption { get; set; }
    public string? MimeType { get; set; }
    public string? Type { get; set; }
    public DateTime? CreatedAt { get; set; }
    public byte[]? RowVersion { get; set; }
    /// <summary>Whether the caller may delete it; the service checks again.</summary>
    public bool CanDelete { get; set; }
    /// <summary>Edited since upload, so it can be put back.</summary>
    public bool IsEdited { get; set; }
}
