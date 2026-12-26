using FamilyTree.Shared.DTOs.Medium;

namespace FamilyTree.Web.Modules.Components;

/// <summary>A photo as a page shows it, updated in place as it is changed.</summary>
public class PhotoModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? Caption { get; set; }
    /// <summary>Set by the img's onerror; swaps the picture for a "couldn't be loaded" tile.</summary>
    public bool Broken { get; set; }
    public bool CanDelete { get; set; }
    public bool IsEdited { get; set; }
    public DateTime? CreatedAt { get; set; }
    public List<Guid> PersonIds { get; set; } = [];

    /// <summary>A small copy, for showing many at once. Only the app's own photos have one.</summary>
    public string SmallUrl => Url.StartsWith("/media/", StringComparison.Ordinal) ? $"{Url}?size=small" : Url;

    /// <summary>The caption, else the file name: what a screen reader calls it.</summary>
    public string Name => string.IsNullOrWhiteSpace(Caption) ? FileName : Caption;

    public static PhotoModel From(MediumDto m) => new()
    {
        Id = m.Id,
        Url = m.Url,
        FileName = m.FileName,
        Caption = m.Caption,
        CanDelete = m.CanDelete,
        IsEdited = m.IsEdited,
        CreatedAt = m.CreatedAt,
        PersonIds = m.PersonIds,
    };
}
