namespace FamilyTree.Core.Models;

/// <summary>Someone else in a story, besides the person it is about (<see cref="Story.PersonId"/>).
/// Unlike <see cref="MediumPerson"/>, the story's own person has no row here: who may see a story is
/// still decided by that one person's family, and no existing story needed changing.</summary>
public class StoryPerson
{
    public Guid StoryId { get; set; }
    public Guid PersonId { get; set; }

    public virtual Story Story { get; set; } = null!;
    public virtual Person Person { get; set; } = null!;
}
