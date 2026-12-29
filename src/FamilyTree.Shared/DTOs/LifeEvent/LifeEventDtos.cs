using FamilyTree.Shared.Dates;
using FamilyTree.Shared.Enums;

namespace FamilyTree.Shared.DTOs.LifeEvent;

public class LifeEventDto
{
    public Guid Id { get; set; }
    public LifeEventType Type { get; set; }
    public string? Title { get; set; }
    public KnownDate? When { get; set; }
    public KnownDate? Until { get; set; }
    public string? Place { get; set; }
    public string? Notes { get; set; }
    public List<Guid> PersonIds { get; set; } = [];

    /// <summary>The viewer may change or delete it: they added it, or they may edit the tree.</summary>
    public bool CanChange { get; set; }
}

public class LifeEventUpsertDto
{
    public LifeEventType Type { get; set; }
    public string? Title { get; set; }
    public KnownDate? When { get; set; }
    public KnownDate? Until { get; set; }
    public string? Place { get; set; }
    public string? Notes { get; set; }
    public List<Guid> PersonIds { get; set; } = [];
}

public static class LifeEventWords
{
    /// <summary>For the list a person picks from.</summary>
    public static string Label(LifeEventType type) => type switch
    {
        LifeEventType.Move => "Move or immigration",
        LifeEventType.MilitaryService => "Military service",
        LifeEventType.Graduation => "Graduation",
        LifeEventType.BarBatMitzvah => "Bar or bat mitzvah",
        LifeEventType.Work => "Work",
        _ => "Something else",
    };

    /// <summary>What to call one event: its own title, or its kind when it has none.</summary>
    public static string Title(LifeEventType type, string? title, Gender? gender = null) =>
        !string.IsNullOrWhiteSpace(title) ? title.Trim() : type switch
        {
            LifeEventType.Move => "Moved",
            LifeEventType.BarBatMitzvah => Mitzvah(gender),
            _ => Label(type),
        };

    public static string Mitzvah(Gender? gender) => gender switch
    {
        Gender.Male => "Bar mitzvah",
        Gender.Female => "Bat mitzvah",
        _ => "Bar or bat mitzvah",
    };
}
