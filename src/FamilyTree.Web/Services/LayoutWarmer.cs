using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FamilyTree.Web.Services;

/// <summary>Raised when people or relationships are saved. Several saves before anyone listens
/// count as one.</summary>
public sealed class TreeChangeSignal : SaveChangesInterceptor
{
    private readonly System.Threading.Channels.Channel<bool> _changes =
        System.Threading.Channels.Channel.CreateBounded<bool>(1);

    public System.Threading.Channels.ChannelReader<bool> Changes => _changes.Reader;

    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Note(data.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Note(data.Context);
        return ValueTask.FromResult(result);
    }

    // Before the save, since afterwards nothing still says it changed. The listener waits a little.
    private void Note(DbContext? context)
    {
        if (context?.ChangeTracker.Entries().Any(e => e.Entity is Person or Relationship
                && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted) == true)
            _changes.Writer.TryWrite(true);
    }
}

/// <summary>
/// Works out the tree's arrangement before anyone asks for it (2026-12-25): when the site starts and
/// after people or relationships are saved. The search takes seconds and its result is remembered
/// for everyone, so the first visitor no longer waits for it. It runs only on those two events,
/// never on a timer: polling would keep the serverless database awake, which costs money.
/// </summary>
public sealed class LayoutWarmer(
    IServiceScopeFactory scopes, TreeChangeSignal signal, ILogger<LayoutWarmer> logger) : BackgroundService
{
    // Long enough for a form that saves several things to finish.
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await Task.Yield();   // never hold up startup
        try
        {
            do
            {
                while (signal.Changes.TryRead(out _)) { }
                await WarmAsync(stopping);
                await signal.Changes.WaitToReadAsync(stopping);
                await Task.Delay(Settle, stopping);
            }
            while (!stopping.IsCancellationRequested);
        }
        catch (OperationCanceledException) { }
    }

    internal async Task WarmAsync(CancellationToken ct)
    {
        try
        {
            var took = System.Diagnostics.Stopwatch.StartNew();
            using var scope = scopes.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            List<Guid?> families;
            await using (var db = await factory.CreateDbContextAsync(ct))
                families = await db.People.Select(p => p.FamilyId).Where(f => f != null).Distinct().ToListAsync(ct);

            // Each family as its members see it, then everything, as the super-user does.
            foreach (var viewer in families.Select(f => new BackgroundViewer(f)).Append(new BackgroundViewer(null)))
            {
                var engine = ActivatorUtilities.CreateInstance<LayoutEngineSelector>(scope.ServiceProvider, viewer).Default.Engine;
                var people = await ActivatorUtilities.CreateInstance<PersonService>(scope.ServiceProvider, viewer).GetAllAsync(ct);
                if (people.Success)
                    LayoutGate.Run(engine, people.Data!, CoupleHelper.Derive(people.Data!), null, null);
            }
            logger.LogInformation("Tree layout worked out ahead of time in {Milliseconds} ms", took.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only speed is lost, so no error report: the visitor's own request does the work.
            logger.LogWarning(ex, "Could not work out the tree layout ahead of time");
        }
    }

    private sealed record BackgroundViewer(Guid? Family) : ICurrentUserService
    {
        public Guid? UserId => null;
        public Guid? FamilyId => Family;
        public string? Email => null;
        public bool IsSuperUser => Family is null;
        public bool IsAdmin => false;
        public bool IsEditor => false;
    }
}
