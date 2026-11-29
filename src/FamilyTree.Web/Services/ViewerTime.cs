using Microsoft.JSInterop;

namespace FamilyTree.Web.Services;

/// <summary>
/// The viewer's own time zone, asked of the browser. The server runs on UTC, so
/// <c>DateTime.ToLocalTime()</c> there shows UTC while looking like local time.
/// Falls back to UTC when the browser can't say.
/// </summary>
public sealed record ViewerTime(TimeZoneInfo Zone, bool IsBrowserZone)
{
    public static ViewerTime Utc { get; } = new(TimeZoneInfo.Utc, false);

    /// <summary>For the screen's own "Times are …" note.</summary>
    public string Label => IsBrowserZone ? "your local time" : "UTC";

    public static async Task<ViewerTime> ReadAsync(IJSRuntime js)
    {
        try
        {
            var id = await js.InvokeAsync<string?>("ftTimeZone");
            if (id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
                return new(zone, true);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Stays labelled UTC.
        }
        return Utc;
    }

    public DateTime Local(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
}
