using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>
/// People typed into a dropdown's "Add someone new" while filling in something else (2026-12-24).
/// They are held here under a temporary id and only reach the tree when that form is saved, so
/// cancelling it, or taking their name off again, leaves nobody behind.
/// </summary>
public sealed class PersonDrafts
{
    private readonly Dictionary<Guid, PersonUpsertDto> _unsaved = [];

    /// <summary>Everyone added so far, saved or not, to list and look up beside the people on the tree.</summary>
    public List<PersonDto> People { get; } = [];

    public bool IsUnsaved(Guid id) => _unsaved.ContainsKey(id);

    public PersonDto Add(PersonUpsertDto dto)
    {
        var person = new PersonDto
        {
            Id = Guid.NewGuid(),
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            BirthDate = dto.BirthDate,
            BirthDatePrecision = dto.BirthDatePrecision,
            ParentIds = dto.ParentIds, SpouseIds = dto.SpouseIds, ChildIds = dto.ChildIds, SiblingIds = dto.SiblingIds,
        };
        _unsaved[person.Id] = dto;
        People.Add(person);
        return person;
    }

    /// <summary>
    /// Puts those still named in the form on the tree. <paramref name="replace"/> is told each
    /// temporary id and the real one as it goes, so a second press after a failure adds nobody twice.
    /// Returns what went wrong, or null.
    /// </summary>
    public async Task<string?> SaveAsync(IPersonService people, IEnumerable<Guid> used, Action<Guid, Guid> replace)
    {
        foreach (var id in used.Distinct().Where(IsUnsaved).ToList())
        {
            var dto = _unsaved[id];
            var saved = await people.CreateAsync(dto);
            if (!saved.Success)
                return $"{dto.FirstName} {dto.LastName} couldn't be added. {saved.Message}";

            _unsaved.Remove(id);
            People[People.FindIndex(p => p.Id == id)] = saved.Data!;
            replace(id, saved.Data!.Id);
        }
        return null;
    }
}
