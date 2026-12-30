namespace FamilyTree.Core.Models;

/// <summary>Which branches start folded for one person under one layout (2026-12-29). Choosing them
/// takes a layout search per try, so the answer is kept until the tree or the app changes.</summary>
public class SavedFold
{
    /// <summary>The viewer's own person.</summary>
    public Guid PersonId { get; set; }
    public string Layout { get; set; } = "";
    /// <summary>A hash of everything the choice was made from; a different one means choose again.</summary>
    public string TreeKey { get; set; } = "";
    /// <summary>The ids of the people whose descendants are folded, comma separated. No names.</summary>
    public string Heads { get; set; } = "";
}
