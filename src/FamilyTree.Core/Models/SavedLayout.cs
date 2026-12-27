namespace FamilyTree.Core.Models;

/// <summary>A drawing of one family's tree that the background search found and that scored clearly
/// better than what people were seeing (2026-12-27). Each viewer chooses whether to use it.</summary>
public class SavedLayout
{
    public Guid Id { get; set; }
    /// <summary>Null for the super-user's tree, which spans every family.</summary>
    public Guid? FamilyId { get; set; }
    /// <summary>JSON: a place across the tree for each person's id. No names.</summary>
    public string Places { get; set; } = "";
    /// <summary>The engine's penalty for this drawing, and for the best one people had. Lower is better.</summary>
    public double Score { get; set; }
    public double ShownScore { get; set; }
    public DateTime CreatedAt { get; set; }
}
