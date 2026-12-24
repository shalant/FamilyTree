using FamilyTree.Shared.Enums;

namespace FamilyTree.Core.Models;

/// <summary>Something that happened in one or more people's lives, other than a birth, death or
/// marriage. Its family is stored on it, so who may see it never depends on who is in it.</summary>
public class LifeEvent
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public LifeEventType Type { get; set; }
    public string? Title { get; set; }
    public DateOnly? Date { get; set; }
    public DatePrecision DatePrecision { get; set; }
    public DateOnly? EndDate { get; set; }
    public DatePrecision EndDatePrecision { get; set; }
    public string? Place { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public virtual Family Family { get; set; } = null!;
    public virtual ICollection<LifeEventPerson> People { get; set; } = [];
}

public class LifeEventPerson
{
    public Guid LifeEventId { get; set; }
    public Guid PersonId { get; set; }

    public virtual LifeEvent LifeEvent { get; set; } = null!;
    public virtual Person Person { get; set; } = null!;
}
