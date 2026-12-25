using FamilyTree.Core.Mappers;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Person;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Someone known to have died, with no date, counted as living (UX/UI review, B1).
public class HasDiedTests
{
    private readonly TestDbContextFactory _db = new();
    private readonly FakeCurrentUserService _admin = new() { UserId = Guid.NewGuid(), FamilyId = Guid.NewGuid(), IsAdmin = true };

    private PersonService People() => new(_db, NullLogger<PersonService>.Instance, new FakeAuditLogService(), _admin);

    [Theory]
    [InlineData(null)]
    [InlineData(1950)]
    public async Task SomeoneMarkedAsDied_IsNotLiving_AndHasNoAge_AfterSavingAndEditing(int? born)
    {
        var created = await People().CreateAsync(new PersonUpsertDto
        {
            FirstName = "Ada", LastName = "Test", HasDied = true,
            BirthDate = born is { } y ? new DateOnly(y, 1, 1) : null,
        });
        created.Success.Should().BeTrue(created.Message);

        var dto = PersonMapper.ToUpsertDto((await People().GetByIdAsync(created.Data!.Id)).Data!);
        dto.MiddleName = "Mae";
        (await People().UpdateAsync(created.Data.Id, dto)).Success.Should().BeTrue();

        var loaded = (await People().GetAllAsync()).Data!.Single();
        loaded.IsDeceased.Should().BeTrue();
        loaded.Died.Should().BeNull("no date is made up");
        loaded.Age.Should().BeNull("it would be their age today");
    }
}
