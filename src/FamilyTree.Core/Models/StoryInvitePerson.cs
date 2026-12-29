namespace FamilyTree.Core.Models;

/// <summary>Someone else an invite asks about, besides <see cref="StoryInvite.PersonId"/>. The story
/// written in reply gets them as its <see cref="Story.AlsoAbout"/>.</summary>
public class StoryInvitePerson
{
    public Guid StoryInviteId { get; set; }
    public Guid PersonId { get; set; }

    public virtual StoryInvite StoryInvite { get; set; } = null!;
    public virtual Person Person { get; set; } = null!;
}
