using FamilyTree.Shared.Enums;

namespace FamilyTree.Core.Models;

public partial class Person
{
    public Guid Id { get; set; }

    public string FirstName { get; set; } = null!;
    public string? MiddleName { get; set; }
    public string LastName { get; set; } = null!;
    public string? MaidenName { get; set; }

    public DateOnly? BirthDate { get; set; }
    public DatePrecision BirthDatePrecision { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? DeathDate { get; set; }
    public DatePrecision DeathDatePrecision { get; set; }
    // Known to have died, date unknown. Without it they counted as living.
    public bool HasDied { get; set; }
    public string? DeathPlace { get; set; }

    public string? BiographyNotes { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public Gender? Gender { get; set; }

    // Contact info only — not the login email, and not wired into any invite/story
    // email-matching logic. A linked AppUser's login email can differ from this.
    public string? Email { get; set; }

    public Guid? FamilyId { get; set; }
    public virtual Family? Family { get; set; }

    public Guid? ImportBatchId { get; set; }
    public virtual ImportBatch? ImportBatch { get; set; }

    public DateTime? CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public byte[]? RowVersion { get; set; }

    // null = derive from BirthDate; true = force minor; false = force adult
    public bool? IsMinorOverride { get; set; }

    // CORRECT: One-to-many
    public virtual ICollection<Medium> Media { get; set; } = new List<Medium>();
    public virtual ICollection<MediumPerson> MediumTags { get; set; } = new List<MediumPerson>();

    public virtual ICollection<Relationship> RelationshipPersonAs { get; set; } = new List<Relationship>();
    public virtual ICollection<Relationship> RelationshipPersonBs { get; set; } = new List<Relationship>();
}