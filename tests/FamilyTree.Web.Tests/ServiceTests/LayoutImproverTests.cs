using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Why = FamilyTree.Web.Services.LayoutImprover.Why;

namespace FamilyTree.Web.Tests.ServiceTests;

// When the background search runs, and what it leaves behind (2026-12-27).
public class LayoutImproverTests
{
    private readonly Clock _clock = new();
    private readonly TreeChangeSignal _signal;
    private readonly SiteActivity _activity;
    private readonly ServiceProvider _services;
    private readonly LayoutImprover _improver;

    public LayoutImproverTests()
    {
        _signal = new TreeChangeSignal(_clock);
        _activity = new SiteActivity(_clock);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(_signal).Options;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Layout:Engine"] = "TimelineBest" }).Build();
        _services = new ServiceCollection()
            .AddSingleton<IDbContextFactory<AppDbContext>>(new Factory(options))
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton((IAuditLogService)new NoAudit())
            .AddSingleton<IConfiguration>(configuration)
            .AddScoped<FamilyTreeLayoutEngine>().AddScoped<TimelineLayoutEngine>().AddScoped<BestTimelineLayoutEngine>()
            .BuildServiceProvider();
        _improver = new LayoutImprover(_services.GetRequiredService<IServiceScopeFactory>(), _signal, _activity,
            configuration, _clock, NullLogger<LayoutImprover>.Instance);
    }

    private async Task AddAsync(int people)
    {
        await using var db = _services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();
        var family = Guid.NewGuid();
        var added = Enumerable.Range(0, people).Select(i => new Person
            { Id = Guid.NewGuid(), FirstName = $"P{i}", LastName = "Test", FamilyId = family, CreatedAt = DateTime.UtcNow }).ToList();
        db.People.AddRange(added);
        for (var i = 1; i < people; i++)
            db.Relationships.Add(new Relationship { Id = Guid.NewGuid(), PersonAId = added[0].Id, PersonBId = added[i].Id, Type = RelationshipType.Parent, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AtNight_ItWaitsForTheSiteToBeQuiet()
    {
        await AddAsync(1);
        _clock.To(2);
        _activity.Note();
        _improver.Decide().Should().Be(Why.No, "someone is on the site");
        _clock.Pass(TimeSpan.FromMinutes(16));
        _improver.Decide().Should().Be(Why.Night);
    }

    [Fact]
    public async Task ByDay_AFewNewPeople_WaitForTheNight()
    {
        _clock.To(14);
        await AddAsync(4);
        _clock.Pass(TimeSpan.FromHours(1));
        _improver.Decide().Should().Be(Why.No);
    }

    [Fact]
    public async Task FiveNewPeople_AreWorthALookStraightAway_OnceTheSavingStops()
    {
        _clock.To(14);
        await AddAsync(3);
        await AddAsync(2);
        _improver.Decide().Should().Be(Why.No, "they may still be adding");
        _clock.Pass(TimeSpan.FromMinutes(1));
        _improver.Decide().Should().Be(Why.ManyAdded);
    }

    [Fact]
    public async Task OneNight_OneLook_UnlessTheTreeChanges()
    {
        await AddAsync(3);
        _clock.To(2);
        _clock.Pass(TimeSpan.FromMinutes(20));
        await _improver.LookAsync(Why.Night, default);
        _improver.Decide().Should().Be(Why.No);

        await AddAsync(1);
        _clock.Pass(TimeSpan.FromMinutes(20));
        _improver.Decide().Should().Be(Why.Night);
    }

    [Fact]
    public async Task ADrawingThatIsFineAlready_LeavesNothingToOffer()
    {
        await AddAsync(4);
        var offered = false;
        _improver.FoundBetter += () => offered = true;

        await _improver.LookAsync(Why.Asked, default);

        offered.Should().BeFalse();
        _improver.Last!.Value.Gain.Should().Be(0);
        await using var db = _services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();
        (await db.SavedLayouts.CountAsync()).Should().Be(0);
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
        public void To(int hourInChicago) => _now = new(2026, 12, 29, hourInChicago + 6, 0, 0, TimeSpan.Zero);
        public void Pass(TimeSpan by) => _now += by;
        public override DateTimeOffset GetUtcNow() => _now;
        public override long GetTimestamp() => _now.Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    private sealed class NoAudit : IAuditLogService
    {
        public Task LogAsync(string action, string entityType, Guid? entityId, string? oldValue = null,
            string? newValue = null, Guid? userId = null, string? ipAddress = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class Factory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
