using FamilyTree.Shared.Enums;
using System.Text.Json.Serialization;

namespace FamilyTree.Shared.DTOs.Person;

public class PersonDto
{
    public Guid Id { get; set; }

    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public string LastName { get; set; } = "";
    public string? MaidenName { get; set; }

    public DateOnly? BirthDate { get; set; }
    public string? BirthPlace { get; set; }

    public DateOnly? DeathDate { get; set; }
    public string? DeathPlace { get; set; }

    /// <summary>Someone with no death date, born longer ago than this, is taken to have died and
    /// their age stops here (2026-12-23). Display only: no death date is ever stored.</summary>
    public const int AssumedLifespan = 100;

    public const string AssumedLifespanNote = "A 100 year age span was automagically applied.";

    public bool IsPresumedDeceased => DeathDate is null && BirthDate is { } born
        && CalculateAge(born, null) > AssumedLifespan;

    public int? Age => BirthDate is not { } birth ? null
        : IsPresumedDeceased ? AssumedLifespan
        : CalculateAge(birth, DeathDate);

    public bool IsDeceased => DeathDate.HasValue || IsPresumedDeceased;

    /// <summary>A birth or death date as shown to a reader. 1 January is how a year-only date has
    /// been typed in, so only the year is shown (2026-12-24). Someone really born that day loses
    /// the day until dates can record their own precision. Display only.</summary>
    public static string FormatDate(DateOnly date) => date is { Month: 1, Day: 1 }
        ? date.ToString("yyyy")
        : date.ToString("d MMM yyyy");

    public string? BiographyNotes { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? Email { get; set; }

    public Gender? Gender { get; set; }

    public string FullName => string.IsNullOrWhiteSpace(MiddleName)
        ? $"{FirstName} {LastName}".Trim()
        : $"{FirstName} {MiddleName} {LastName}".Trim();

    // Needed by the tree
    public List<Guid>? ParentIds { get; set; }
    public List<Guid>? ChildIds { get; set; }
    public List<Guid>? SpouseIds { get; set; }
    public List<Guid>? FormerSpouseIds { get; set; }
    public List<Guid>? SiblingIds { get; set; }

    // Set at render time by FamilyTreeCanvas — not persisted
    [JsonIgnore]
    public int GenerationDepth { get; set; }
    public byte[]? RowVersion { get; set; }
    public DateTime? DeletedAt { get; set; }

    private static int CalculateAge(DateOnly birth, DateOnly? death)
    {
        var end = death ?? DateOnly.FromDateTime(DateTime.Today);
        var age = end.Year - birth.Year;
        if (end < birth.AddYears(age)) age--;
        return age;
    }
}