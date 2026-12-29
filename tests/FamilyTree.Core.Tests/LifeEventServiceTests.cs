using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs.LifeEvent;
using FamilyTree.Shared.Enums;
using FamilyTree.Core.Tests.Helpers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Core.Tests;

// Life events (2026-12-24). Other families are covered by CrossTenantMatrixTests.
public class LifeEventServiceTests
{
    private readonly TestDbContextFactory _db = new();
    private readonly Guid _family = Guid.NewGuid();
    private readonly RecordingAudit _audit = new();
    private readonly FakeCurrentUserService _member, _other, _editor;
    private readonly Guid _ann, _bob;

    public LifeEventServiceTests()
    {
        FakeCurrentUserService User(bool editor = false) => new() { UserId = Guid.NewGuid(), FamilyId = _family, IsEditor = editor };
        (_member, _other, _editor) = (User(), User(), User(true));
        using var ctx = _db.CreateDbContext();
        ctx.Families.Add(new Family { Id = _family, Name = "Small", CreatedAt = DateTime.UtcNow });
        Person P(string first, DateOnly? died = null) => new()
        {
            Id = Guid.NewGuid(), FirstName = first, LastName = "Small", FamilyId = _family, CreatedAt = DateTime.UtcNow,
            BirthDate = new(1920, 1, 1), BirthDatePrecision = DatePrecision.AboutYear, DeathDate = died,
        };
        var (ann, bob) = (P("Ann"), P("Bob", new(1990, 5, 5)));
        ctx.People.AddRange(ann, bob);
        ctx.SaveChanges();
        (_ann, _bob) = (ann.Id, bob.Id);
    }

    private LifeEventService As(FakeCurrentUserService u) => new(_db, NullLogger<LifeEventService>.Instance, _audit, u);

    private static KnownDate Year(int y) => new(new(y, 1, 1), DatePrecision.Year);

    private LifeEventUpsertDto Move(params Guid[] people) => new()
    {
        Type = LifeEventType.Move, Title = " Came to America ", When = new(new(1938, 6, 9), DatePrecision.Month), Place = "New York",
        PersonIds = [.. people],
    };

    [Fact]
    public async Task AFamilyMove_ShowsForEveryoneInIt_AsItWasTyped()
    {
        (await As(_member).CreateAsync(Move(_ann, _bob))).Success.Should().BeTrue();

        foreach (var id in new[] { _ann, _bob })
        {
            var e = (await As(_other).GetForPersonAsync(id)).Data!.Should().ContainSingle().Subject;
            e.Title.Should().Be("Came to America");
            e.When.ToString().Should().Be("Jun 1938");
            e.PersonIds.Should().BeEquivalentTo([_ann, _bob]);
            e.CanChange.Should().BeFalse("someone else added it");
        }
    }

    [Fact]
    public async Task OnlyWhoAddedIt_OrAnEditor_MayChangeOrDelete()
    {
        var id = (await As(_member).CreateAsync(Move(_ann))).Data!.Id;

        (await As(_other).UpdateAsync(id, Move(_bob))).Success.Should().BeFalse();
        (await As(_other).DeleteAsync(id)).Success.Should().BeFalse();
        (await As(_member).UpdateAsync(id, Move(_ann, _bob))).Success.Should().BeTrue();
        (await As(_editor).UpdateAsync(id, Move(_bob))).Data!.PersonIds.Should().Equal(_bob);
        (await As(_editor).DeleteAsync(id)).Success.Should().BeTrue();
        (await As(_member).GetForPersonAsync(_bob)).Data.Should().BeEmpty();
    }

    [Fact]
    public async Task TheAuditLog_NamesWhatChanged_AndWhoWasAddedOrDropped()
    {
        var id = (await As(_member).CreateAsync(Move(_ann))).Data!.Id;
        var changed = Move(_bob);
        changed.Place = "Boston";
        await As(_member).UpdateAsync(id, changed);
        await As(_member).DeleteAsync(id);

        _audit.Lines[1].Should().BeEquivalentTo(
            "Event \"Came to America\": Ann Small: in it → (none)",
            "Event \"Came to America\": Bob Small: (none) → in it",
            "Event \"Came to America\": Place: New York → Boston");
        _audit.Lines[2].Should().Equal("Event \"Came to America\": present → deleted");
    }

    [Fact]
    public async Task ADeletedPerson_KeepsTheirPlace_WhenTheEventIsEdited_AndComesBackInIt()
    {
        var id = (await As(_member).CreateAsync(Move(_ann, _bob))).Data!.Id;
        await SetDeletedAsync(_bob, DateTime.UtcNow);

        (await As(_member).GetForPersonAsync(_ann)).Data!.Single().PersonIds.Should().Equal(_ann);
        (await As(_member).GetForPersonAsync(_bob)).Data.Should().BeEmpty();
        (await As(_member).UpdateAsync(id, Move(_ann))).Success.Should().BeTrue();
        await SetDeletedAsync(_bob, null);

        (await As(_member).GetForPersonAsync(_bob)).Data!.Single().PersonIds.Should().BeEquivalentTo([_ann, _bob]);
    }

    [Fact]
    public async Task WhatCannotBeRight_IsRefused()
    {
        async Task Refused(Action<LifeEventUpsertDto> change, string why)
        {
            var dto = Move(_ann);
            change(dto);
            var r = await As(_member).CreateAsync(dto);
            r.Success.Should().BeFalse(why);
            r.Message.Should().Contain(why);
        }

        await Refused(d => d.PersonIds = [], "Choose who");
        await Refused(d => d.PersonIds = [_ann, Guid.NewGuid()], "wasn't found");
        await Refused(d => (d.Type, d.Title) = (LifeEventType.Other, " "), "Say what happened");
        await Refused(d => d.When = Year(1900), "before Ann Small was born");
        await Refused(d => d.When = Year(DateTime.Today.Year + 2), "future");
        await Refused(d => d.Until = Year(1930), "before it starts");
        await Refused(d => d.Title = new string('x', 201), "too long");
        await using var ctx = _db.CreateDbContext();
        (await ctx.LifeEvents.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task DatesThatCouldBeRight_AreAllowed()
    {
        var early = Move(_ann);
        early.When = Year(1917);      // born "about 1920"
        (await As(_member).CreateAsync(early)).Success.Should().BeTrue();
        var medal = Move(_bob);
        medal.When = Year(1995);      // after his death: asked about by the form, not refused
        (await As(_member).CreateAsync(medal)).Success.Should().BeTrue();
        var undated = Move(_ann);
        undated.When = null;
        (await As(_member).CreateAsync(undated)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Anniversaries_AreOnlyExactlyDatedGraduationsAndMitzvahs()
    {
        var day = new KnownDate(new(1938, 6, 9), DatePrecision.Day);
        foreach (var type in Enum.GetValues<LifeEventType>())
            await As(_member).CreateAsync(new() { Type = type, Title = type.ToString(), When = day, PersonIds = [_ann] });
        await As(_member).CreateAsync(new() { Type = LifeEventType.Graduation, When = Year(1938), PersonIds = [_ann] });

        (await As(_other).GetAnniversariesAsync()).Data!.Select(e => e.Type)
            .Should().BeEquivalentTo([LifeEventType.Graduation, LifeEventType.BarBatMitzvah]);
    }

    private async Task SetDeletedAsync(Guid person, DateTime? at)
    {
        await using var ctx = _db.CreateDbContext();
        (await ctx.People.IgnoreQueryFilters().SingleAsync(p => p.Id == person)).DeletedAt = at;
        await ctx.SaveChangesAsync();
    }

    private sealed class RecordingAudit : IAuditLogService
    {
        public List<IReadOnlyList<string>> Lines { get; } = [];

        public Task LogAsync(string action, string entityType, Guid? entityId, string? oldValue = null, string? newValue = null,
            Guid? userId = null, string? ipAddress = null, CancellationToken ct = default)
        {
            Lines.Add(AuditChanges.Lines(oldValue, newValue));
            return Task.CompletedTask;
        }
    }
}
