using System.ComponentModel.DataAnnotations;

namespace FamilyTree.Shared.DTOs.Story;

public class StoryUpsertDto
{
    /// <summary>Who it is about. An update uses it only for a story not yet about anyone on the tree.</summary>
    public Guid? PersonId { get; set; }

    [StringLength(200, ErrorMessage = "Unlinked person name cannot exceed 200 characters.")]
    public string? UnlinkedPersonName { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(300, ErrorMessage = "Title cannot exceed 300 characters.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Body is required.")]
    [StringLength(10000, ErrorMessage = "Body cannot exceed 10000 characters.")]
    public string Body { get; set; } = "";

    /// <summary>Everyone else in the story. Null leaves them as they are.</summary>
    public List<Guid>? AlsoAboutIds { get; set; }

    public Guid? EventId { get; set; }
}
