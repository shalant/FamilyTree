using Microsoft.AspNetCore.Components.Server.Circuits;

namespace FamilyTree.Web.Services;

/// <summary>When someone last did anything on the site: opened a page, clicked or typed. Kept in
/// memory and only as a time, not who. An open tab nobody touches doesn't count as someone here,
/// or one forgotten overnight would stop the background search for good.</summary>
public sealed class SiteActivity(TimeProvider time) : CircuitHandler
{
    private long _last = time.GetTimestamp();

    public TimeSpan Quiet => time.GetElapsedTime(Interlocked.Read(ref _last));

    public void Note() => Interlocked.Exchange(ref _last, time.GetTimestamp());

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken ct)
    {
        Note();
        return Task.CompletedTask;
    }

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        context =>
        {
            Note();
            return next(context);
        };
}
