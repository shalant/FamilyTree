using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FamilyTree.Web.Services;

/// <summary>Raised when a photo, or whose picture it is, is saved.</summary>
public sealed class PhotoChangeSignal : SaveChangesInterceptor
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

    private void Note(DbContext? context)
    {
        if (context?.ChangeTracker.Entries().Any(e => e.Entity is Medium or Person
                && e.State is EntityState.Added or EntityState.Modified) == true)
            _changes.Writer.TryWrite(true);
    }
}

/// <summary>
/// Makes small copies of photos in the background (2026-12-25): when the site starts and after a
/// photo is saved, never on a timer (see <see cref="LayoutWarmer"/>).
/// </summary>
public sealed class PhotoThumbnailer(
    IServiceScopeFactory scopes, PhotoChangeSignal signal, ILogger<PhotoThumbnailer> logger) : BackgroundService
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(3);
    private readonly HashSet<string> _done = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await Task.Yield();   // never hold up startup
        try
        {
            do
            {
                while (signal.Changes.TryRead(out _)) { }
                await RunAsync(stopping);
                await signal.Changes.WaitToReadAsync(stopping);
                await Task.Delay(Settle, stopping);
            }
            while (!stopping.IsCancellationRequested);
        }
        catch (OperationCanceledException) { }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var made = await ThumbnailBackfill.RunAsync(
                scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>(),
                scope.ServiceProvider.GetRequiredService<IBlobStorageService>(), _done, logger, ct);
            if (made > 0) logger.LogInformation("Made {Count} small photo copies", made);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only speed is lost: a missing copy is still made when someone asks for it.
            logger.LogWarning(ex, "Could not make small photo copies ahead of time");
        }
    }
}
