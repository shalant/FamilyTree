using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Core.Tests.Helpers;
using FamilyTree.Shared.DTOs.Story;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// A story can name others besides the person it is about (2026-12-24).
public class StoryPeopleTests
{
    private static readonly Guid Family = Guid.NewGuid();
    private readonly TestDbContextFactory _factory = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid(), FamilyId = Family };

    private StoryService Service => new(_factory, NullLogger<StoryService>.Instance, new FakeAuditLogService(), _user);

    private async Task<Guid> PersonAsync(string name, Guid? family = null)
    {
        await using var ctx = _factory.CreateDbContext();
        var person = new Person { Id = Guid.NewGuid(), FirstName = name, LastName = "Small", FamilyId = family ?? Family, CreatedAt = DateTime.UtcNow };
        ctx.People.Add(person);
        await ctx.SaveChangesAsync();
        return person.Id;
    }

    private static StoryUpsertDto About(Guid person, params Guid[] others) =>
        new() { PersonId = person, Title = "t", Body = "b", AlsoAboutIds = [.. others] };

    [Fact]
    public async Task TheStory_ShowsForEveryoneInIt()
    {
        var (rose, max) = (await PersonAsync("Rose"), await PersonAsync("Max"));

        var made = await Service.CreateAsync(About(rose, max, rose, max));

        made.Success.Should().BeTrue(made.Message);
        made.Data!.AlsoAboutIds.Should().Equal(max);
        (await Service.GetByPersonAsync(max)).Data.Should().ContainSingle().Which.PersonId.Should().Be(rose);
        (await Service.GetPersonIdsWithStoriesAsync()).Data.Should().BeEquivalentTo([rose, max]);
    }

    [Fact]
    public async Task SomeoneFromAnotherFamily_CannotBeAdded_EvenByTheSuperUser()
    {
        var rose = await PersonAsync("Rose");
        var stranger = await PersonAsync("Sam", Guid.NewGuid());

        (await Service.CreateAsync(About(rose, stranger))).Success.Should().BeFalse();
        _user.IsSuperUser = true;
        (await Service.CreateAsync(About(rose, stranger))).Success.Should().BeFalse();
        (await Service.GetByPersonAsync(stranger)).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task Editing_ReplacesTheOthers_AndNullLeavesThemAlone()
    {
        var (rose, max, ida) = (await PersonAsync("Rose"), await PersonAsync("Max"), await PersonAsync("Ida"));
        var id = (await Service.CreateAsync(About(rose, max))).Data!.Id;

        var keep = await Service.UpdateAsync(id, new() { Title = "t2", Body = "b" });
        keep.Data!.AlsoAboutIds.Should().Equal(max);

        var swap = await Service.UpdateAsync(id, new() { Title = "t2", Body = "b", AlsoAboutIds = [ida] });
        swap.Data!.AlsoAboutIds.Should().Equal(ida);
        (await Service.GetByPersonAsync(max)).Data.Should().BeEmpty();
    }
}
