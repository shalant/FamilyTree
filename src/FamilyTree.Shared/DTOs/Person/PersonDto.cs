using FamilyTree.Shared.Dates;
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
    public DatePrecision BirthDatePrecision { get; set; }
    public string? BirthPlace { get; set; }

    public DateOnly? DeathDate { get; set; }
    public DatePrecision DeathDatePrecision { get; set; }
    public string? DeathPlace { get; set; }
    /// <summary>Known to have died, date unknown (2026-12-25). Ask <see cref="IsDeceased"/>.</summary>
    public bool HasDied { get; set; }

    /// <summary>Someone with no death date, born longer ago than this, is taken to have died and
    /// their age stops here (2026-12-23). Display only: no death date is ever stored.</summary>
    public const int AssumedLifespan = 100;

    public const string AssumedLifespanNote = "A 100 year age span was automagically applied.";

    public bool IsPresumedDeceased => DeathDate is null && BirthDate is { } born
        && CalculateAge(born, null) > AssumedLifespan;

    public int? Age => BirthDate is not { } birth ? null
        : IsPresumedDeceased ? AssumedLifespan
        : HasDied && DeathDate is null ? null
        : CalculateAge(birth, DeathDate);

    public bool IsDeceased => DeathDate.HasValue || HasDied || IsPresumedDeceased;

    /// <summary>The dates with how exactly they are known. Show and compare these, never
    /// <see cref="BirthDate"/> itself, except for its year.</summary>
    [JsonIgnore]
    public KnownDate? Born => KnownDate.Of(BirthDate, BirthDatePrecision);
    [JsonIgnore]
    public KnownDate? Died => KnownDate.Of(DeathDate, DeathDatePrecision);

    /// <summary>"78", "less than a year" for someone who died as a baby, or "about 78" when a date it is worked out from isn't known to the day.</summary>
    [JsonIgnore]
    public string AgeText => Age is not { } age ? ""
        : age == 0 && Died is { } died ? (died.IsExact && Born == died ? "less than a day" : "less than a year")
        : !IsPresumedDeceased && (Born is { IsExact: false } || Died is { IsExact: false }) ? $"about {age}"
        : age.ToString();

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

    /// <summary>The same marriages as <see cref="SpouseIds"/> and <see cref="FormerSpouseIds"/>, with
    /// their dates. Read only: a date is changed with IRelationshipService.SetMarriageDateAsync, so
    /// saving a person can never wipe one.</summary>
    [JsonIgnore]
    public List<MarriageDto> Marriages { get; set; } = [];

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