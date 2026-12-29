using FamilyTree.Shared.Enums;

namespace FamilyTree.Core.Models;

public partial class Relationship
{
    public Guid Id { get; set; }

    public Guid PersonAId { get; set; }
    public Guid PersonBId { get; set; }

    public RelationshipType Type { get; set; }
    public string? Notes { get; set; }

    public DateOnly? StartDate { get; set; }
    public DatePrecision StartDatePrecision { get; set; }
    public DateOnly? EndDate { get; set; }
    public DatePrecision EndDatePrecision { get; set; }

    // A marriage can have ended without anyone knowing when. A set EndDate also
    // counts as ended, so rows written before this flag existed still read right.
    public bool IsEnded { get; set; }

    public DateTime? CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public byte[]? RowVersion { get; set; }

    public virtual Person PersonA { get; set; } = null!;
    public virtual Person PersonB { get; set; } = null!;
}