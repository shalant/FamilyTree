using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Web.Tests.ServiceTests;

// The first visitor after a restart or a change waited while the arrangement was searched for.
public class LayoutWarmerTests
{
    private readonly TreeChangeSignal _signal = new();
    private readonly ServiceProvider _services;

    public LayoutWarmerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(_signal).Options;
        _services = new ServiceCollection()
            .AddSingleton<IDbContextFactory<AppDbContext>>(new Factory(options))
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton((IAuditLogService)new NoAudit())
            .AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Layout:Engine"] = "TimelineBest" }).Build())
            .AddScoped<FamilyTreeLayoutEngine>().AddScoped<TimelineLayoutEngine>().AddScoped<BestTimelineLayoutEngine>()
            .BuildServiceProvider();
    }

    private AppDbContext Db() => _services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();

    private async Task FamilyAsync()
    {
        await using var db = Db();
        var family = Guid.NewGuid();
        var people = new[] { "Ada", "Ben", "Cal" }.Select(n => new Person
            { Id = Guid.NewGuid(), FirstName = n, LastName = "Warm", FamilyId = family, CreatedAt = DateTime.UtcNow }).ToList();
        db.People.AddRange(people);
        db.Relationships.Add(new Relationship
            { Id = Guid.NewGuid(), PersonAId = people[0].Id, PersonBId = people[2].Id, Type = RelationshipType.Parent, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AfterWarming_AViewersLayoutNeedsNoSearch()
    {
        await FamilyAsync();
        var warmer = new LayoutWarmer(_services.GetRequiredService<IServiceScopeFactory>(), _signal, NullLogger<LayoutWarmer>.Instance);

        await warmer.WarmAsync(default);

        // What a signed-in member's page loads and draws.
        var viewer = new SuperUser();
        var people = (await ActivatorUtilities.CreateInstance<PersonService>(_services, viewer).GetAllAsync()).Data!;
        var engine = new BestTimelineLayoutEngine();
        engine.ComputeLayout(people, CoupleHelper.Derive(people), people[0].Id, people[1].Id);
        engine.Searches.Should().Be(0);
    }

    [Fact]
    public async Task SavingPeople_AsksForAnotherSearch_AndSavingSomethingElseDoesNot()
    {
        await using (var db = Db())
        {
            db.Families.Add(new Family { Id = Guid.NewGuid(), Name = "Warm" });
            await db.SaveChangesAsync();
        }
        _signal.Changes.TryRead(out _).Should().BeFalse();

        await FamilyAsync();

        _signal.Changes.TryRead(out _).Should().BeTrue();
        _signal.Changes.TryRead(out _).Should().BeFalse("one save is one request");
    }

    private sealed class SuperUser : ICurrentUserService
    {
        public Guid? UserId => Guid.NewGuid();
        public Guid? FamilyId => null;
        public string? Email => null;
        public bool IsSuperUser => true;
        public bool IsAdmin => false;
        public bool IsEditor => false;
    }

    private sealed class NoAudit : IAuditLogService
    {
        public Task LogAsync(string action, string entityType, Guid? entityId, string? oldValue = null,
            string? newValue = null, Guid? userId = null, string? ipAddress = null, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class Factory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
