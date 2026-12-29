using System.Diagnostics;
using FamilyTree.Core.Data;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using Microsoft.EntityFrameworkCore;

namespace FamilyTree.Web.Services;

/// <summary>
/// Looks for a better drawing of the tree while nobody is waiting for one (2026-12-27). By default at
/// night, once the site has been quiet for a while and only if the tree has changed; sooner, and for
/// about a minute, when several people have just been added or the super-user asks. A clearly better
/// drawing is saved and offered to viewers, never swapped in under them.
/// It wakes every half minute to look at the clock and its own counters, never at the database, which
/// would cost money by keeping it awake.
/// </summary>
public sealed class LayoutImprover(
    IServiceScopeFactory scopes, TreeChangeSignal signal, SiteActivity activity, IConfiguration configuration,
    TimeProvider time, ILogger<LayoutImprover> logger) : BackgroundService
{
    internal enum Why { No, ManyAdded, Night, Asked }

    /// <summary>This many new people are worth a look straight away.</summary>
    internal const int ManyAdded = 5;
    private static readonly TimeSpan Settled = TimeSpan.FromSeconds(30); // since the last save
    private static readonly TimeSpan Empty = TimeSpan.FromMinutes(15);   // nobody has touched the site for
    private static readonly TimeSpan SoonLength = TimeSpan.FromMinutes(1.5), NightLength = TimeSpan.FromMinutes(40);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    private long _changesSearched = -1, _addedSeen; // -1: a restart forgets, so look once that night
    private volatile bool _asked;

    /// <summary>A better drawing was saved. Raised on a background thread.</summary>
    public event Action? FoundBetter;

    public bool Looking { get; private set; }
    /// <summary>How the last look went, for the super-user.</summary>
    public (DateTime At, double Gain)? Last { get; private set; }

    /// <summary>Look now instead of tonight.</summary>
    public void Ask() => _asked = true;

    internal Why Decide()
    {
        if (_asked) return Why.Asked;
        if (signal.SinceLast < Settled) return Why.No;
        if (signal.PeopleAdded - _addedSeen >= ManyAdded) return Why.ManyAdded;
        var hour = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone).Hour;
        var night = hour >= configuration.GetValue("Layout:NightStart", 1) && hour < configuration.GetValue("Layout:NightEnd", 5);
        return night && signal.Count != _changesSearched && activity.Quiet >= Empty ? Why.Night : Why.No;
    }

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var clock = new PeriodicTimer(TimeSpan.FromSeconds(30), time);
        try
        {
            while (await clock.WaitForNextTickAsync(stopping))
                if (Decide() is var why and not Why.No) await LookAsync(why, stopping);
        }
        catch (OperationCanceledException) { }
    }

    internal async Task LookAsync(Why why, CancellationToken ct)
    {
        var (changes, added) = (signal.Count, signal.PeopleAdded);
        Looking = true;
        try
        {
            using var scope = scopes.CreateScope();
            var services = scope.ServiceProvider;
            List<Guid?> families;
            await using (var db = await services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync(ct))
                families = await db.People.Select(p => p.FamilyId).Where(f => f != null).Distinct().ToListAsync(ct);

            double best = 0;
            foreach (var viewer in families.Select(f => new BackgroundViewer(f)).Append(new BackgroundViewer(null)))
            {
                var people = await ActivatorUtilities.CreateInstance<PersonService>(services, viewer).GetAllAsync(ct);
                if (!people.Success || people.Data!.Count < 3) continue;
                var saved = ActivatorUtilities.CreateInstance<SavedLayoutService>(services, viewer);
                var latest = await saved.GetLatestAsync(ct);
                var engine = ActivatorUtilities.CreateInstance<LayoutEngineSelector>(services, viewer).Default.Engine;

                var found = await OnItsOwnThread(() => Search(engine, people.Data!, latest.Data?.Places, why, ct));
                var gain = found.ShownScore > 0 ? 1 - found.Score / found.ShownScore : 0;
                logger.LogInformation("Looked for a better layout of {People} people ({Why}): {Shown:0} to {Found:0}",
                    people.Data!.Count, why, found.ShownScore, found.Score);
                if (found.Score >= found.ShownScore * TimelineLayoutEngine.MuchBetter) continue;
                if ((await saved.SaveAsync(found.Places, found.Score, found.ShownScore, ct)).Success) best = Math.Max(best, gain);
            }
            Last = (time.GetUtcNow().UtcDateTime, best);
            if (best > 0) FoundBetter?.Invoke();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nobody asked to wait for this, and the tree is drawn as before.
            logger.LogWarning(ex, "Could not look for a better layout");
        }
        finally
        {
            Looking = false;
            _asked = false;
            _addedSeen = added;
            // The short look doesn't stand in for the long one at night.
            if (why == Why.Night) _changesSearched = changes;
        }
    }

    private TimelineLayoutEngine.Found Search(
        IFamilyTreeLayoutEngine shownBy, List<PersonDto> people, IReadOnlyDictionary<Guid, double>? kept, Why why, CancellationToken ct)
    {
        var couples = CoupleHelper.Derive(people);
        List<IReadOnlyDictionary<Guid, double>> shown =
            [LayoutGate.Run(shownBy, people, couples, null, null).Nodes.ToDictionary(n => n.Person.Id, n => (double)n.X)];
        if (kept is not null) shown.Add(kept);

        var engine = new TimelineLayoutEngine();
        var worked = Stopwatch.StartNew();
        // The server has one processor. At night the search stops while anyone is about; by day it
        // rests as long as it works, so pages still answer.
        var turn = Stopwatch.StartNew();
        void Tick()
        {
            ct.ThrowIfCancellationRequested();
            if (turn.ElapsedMilliseconds < 20) return;
            worked.Stop();
            if (why != Why.Night) ct.WaitHandle.WaitOne(20);
            else while (activity.Quiet < TimeSpan.FromMinutes(2)) if (ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(10))) break;
            worked.Start();
            turn.Restart();
        }

        // A different seed each day, so a second night tries something new.
        var seed = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone).DayOfYear * 1000;
        var (length, rounds) = why == Why.Night ? (NightLength, 90) : (SoonLength, 18);
        return Search(engine, people, couples, shown, rounds, seed, () => worked.Elapsed < length, Tick);
    }

    // Each round goes on from the best few drawings of the rounds before, since the search makes new
    // ones by combining them (2026-12-27). Now and then it starts again from what is shown: after this
    // many rounds the best few are mostly the same arrangement, and a fresh start can reach a better one.
    internal const int RoundsInARow = 30;

    internal static TimelineLayoutEngine.Found Search(
        TimelineLayoutEngine engine, List<PersonDto> people, List<CoupleDto> couples,
        IReadOnlyList<IReadOnlyDictionary<Guid, double>> shown, int rounds, int seed, Func<bool> goOn, Action? tick)
    {
        var best = engine.FindBetter(people, couples, shown, 1, seed, tick);
        var (shownScore, shownTangles) = (best.ShownScore, best.ShownTangles);
        var last = best;
        // Never more tangled than what people have, whatever the score says: once on the real tree
        // (2026-12-27) a drawing scored 6% better with 3 crossings where there had been 1.
        bool Clear(TimelineLayoutEngine.Found f) => f.Tangles <= shownTangles;
        for (var round = 1; round < rounds && goOn(); round++)
        {
            last = engine.FindBetter(people, couples, round % RoundsInARow == 0 ? shown : last.Pool, 1, seed + round, tick);
            if (Clear(last) && (last.Score < best.Score || !Clear(best))) best = last;
        }
        // Nothing clear enough: as if nothing was found.
        return Clear(best) ? best with { ShownScore = shownScore, ShownTangles = shownTangles }
            : new(shown[0], shownScore, shownScore, shownTangles, shownTangles);
    }

    // Below normal priority, and not holding up the shared threads that answer visitors.
    private static Task<T> OnItsOwnThread<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (OperationCanceledException) { done.SetCanceled(); }
            catch (Exception ex) { done.SetException(ex); }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Layout search" }.Start();
        return done.Task;
    }
}
