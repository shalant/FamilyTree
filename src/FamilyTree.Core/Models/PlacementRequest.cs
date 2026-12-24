namespace FamilyTree.Core.Models;

/// <summary>A newcomer's own words for how they, or the person their story is about, fit in, when it
/// isn't parent, child, spouse or sibling (2026-12-24). Nothing is on the tree until the site owner
/// has read it: the people in between are usually missing.</summary>
public class PlacementRequest
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid FamilyId { get; set; }
    /// <summary>The person their story is about, or null when it is the account holder.</summary>
    public string? SubjectName { get; set; }
    /// <summary>Who they know best on the tree.</summary>
    public Guid AnchorPersonId { get; set; }
    public string Words { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public virtual AppUser User { get; set; } = null!;
    public virtual Person AnchorPerson { get; set; } = null!;
}
