using FamilyTree.Core.Models;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.Enums;

using FamilyTree.Core.Services;

namespace FamilyTree.Core.Mappers;

public static class PersonMapper
{
    /// <summary>
    /// The edit form's starting point: everything about the person as loaded, so a save
    /// that changes one thing keeps the rest. UpdateAsync replaces every field and every
    /// link with what it is sent, so a field left out here is wiped. Until 2026-10-25 each
    /// page built this by hand: PersonEdit left out Email (saving any edit cleared it), and
    /// PersonMedia's set-photo and delete-photo also left out FormerSpouseIds and SiblingIds,
    /// so choosing a profile photo deleted the person's former marriages and sibling links.
    /// PersonMapperTests checks every PersonUpsertDto property is copied.
    /// </summary>
    public static PersonUpsertDto ToUpsertDto(PersonDto person) => new()
    {
        FirstName = person.FirstName,
        LastName = person.LastName,
        MiddleName = person.MiddleName,
        MaidenName = person.MaidenName,
        BirthDate = person.BirthDate,
        BirthDatePrecision = person.BirthDatePrecision,
        BirthPlace = person.BirthPlace,
        DeathDate = person.DeathDate,
        DeathDatePrecision = person.DeathDatePrecision,
        HasDied = person.HasDied,
        DeathPlace = person.DeathPlace,
        BiographyNotes = person.BiographyNotes,
        ProfilePhotoUrl = person.ProfilePhotoUrl,
        Email = person.Email,
        Gender = person.Gender,
        ParentIds = [.. person.ParentIds ?? []],
        SpouseIds = [.. person.SpouseIds ?? []],
        FormerSpouseIds = [.. person.FormerSpouseIds ?? []],
        ChildIds = [.. person.ChildIds ?? []],
        SiblingIds = [.. person.SiblingIds ?? []],
    };

    public static PersonDto MapPersonToDto(Person person, IEnumerable<Relationship> relationships)
    {
        var rels = relationships.ToList();

        // ─────────────────────────────────────────────────────────────
        // PARENTS (A = parent, B = child)
        // ─────────────────────────────────────────────────────────────
        var parentIds = rels
            .Where(r => r.Type == RelationshipType.Parent &&
                        r.PersonBId == person.Id)
            .Select(r => r.PersonAId)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // CHILDREN (A = parent, B = child)
        // ─────────────────────────────────────────────────────────────
        var childIds = rels
            .Where(r => r.Type == RelationshipType.Parent &&
                        r.PersonAId == person.Id)
            .Select(r => r.PersonBId)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // SPOUSES — active, and former (IsEnded or an EndDate set)
        // ─────────────────────────────────────────────────────────────
        var spouseRels = rels
            .Where(r => r.Type == RelationshipType.Spouse &&
                       (r.PersonAId == person.Id || r.PersonBId == person.Id));

        var spouseIds = spouseRels
            .Where(r => !r.IsEnded && r.EndDate == null)
            .Select(r => r.PersonAId == person.Id ? r.PersonBId : r.PersonAId)
            .Distinct()
            .ToList();

        var formerSpouseIds = spouseRels
            .Where(r => r.IsEnded || r.EndDate != null)
            .Select(r => r.PersonAId == person.Id ? r.PersonBId : r.PersonAId)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // SIBLINGS — EXPLICIT (RelationshipType.Sibling)
        // ─────────────────────────────────────────────────────────────
        var directSiblingIds = rels
            .Where(r => r.Type == RelationshipType.Sibling &&
                       (r.PersonAId == person.Id || r.PersonBId == person.Id))
            .Select(r => r.PersonAId == person.Id ? r.PersonBId : r.PersonAId)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // SIBLINGS — INFERRED (children of the same parents)
        // ─────────────────────────────────────────────────────────────
        var inferredSiblingIds = parentIds
            .SelectMany(pid =>
                rels.Where(r => r.Type == RelationshipType.Parent &&
                                r.PersonAId == pid)
                    .Select(r => r.PersonBId))
            .Where(id => id != person.Id)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // MERGE EXPLICIT + INFERRED
        // ─────────────────────────────────────────────────────────────
        var siblingIds = directSiblingIds
            .Concat(inferredSiblingIds)
            .Distinct()
            .ToList();

        // ─────────────────────────────────────────────────────────────
        // BUILD DTO
        // ─────────────────────────────────────────────────────────────
        return new PersonDto
        {
            Id = person.Id,
            FirstName = person.FirstName,
            MiddleName = person.MiddleName,
            LastName = person.LastName,
            MaidenName = person.MaidenName,

            BirthDate = person.BirthDate,
            BirthDatePrecision = person.BirthDatePrecision,
            BirthPlace = person.BirthPlace,
            DeathDate = person.DeathDate,
            DeathDatePrecision = person.DeathDatePrecision,
            HasDied = person.HasDied,
            DeathPlace = person.DeathPlace,

            BiographyNotes = person.BiographyNotes,
            // Served through the app, never the blob URL (S8): MediaPaths.
            ProfilePhotoUrl = MediaPaths.ToAppPath(person.ProfilePhotoUrl),
            Email = person.Email,

            Gender = person.Gender,
            RowVersion = person.RowVersion,
            DeletedAt = person.DeletedAt,

            ParentIds = parentIds,
            ChildIds = childIds,
            SpouseIds = spouseIds,
            FormerSpouseIds = formerSpouseIds,
            SiblingIds = siblingIds,
            Marriages = [.. spouseRels.Select(r => new MarriageDto(
                r.PersonAId == person.Id ? r.PersonBId : r.PersonAId,
                KnownDate.Of(r.StartDate, r.StartDatePrecision),
                r.IsEnded || r.EndDate != null))],
        };
    }
}