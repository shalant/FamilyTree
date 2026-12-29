using FamilyTree.Shared.Dates;

namespace FamilyTree.Shared.DTOs.Person;

/// <summary>One of a person's marriages, current or ended, and when it began if anyone has said.</summary>
public sealed record MarriageDto(Guid SpouseId, KnownDate? Married, bool Ended);
