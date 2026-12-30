using Microsoft.JSInterop;

namespace FamilyTree.Web.Services;

/// <summary>How loudly the tree's decade labels (1950, 1960 ...) are drawn down its left edge.</summary>
public enum YearLabels
{
    /// <summary>Not drawn at all.</summary>
    Hidden,
    /// <summary>Small and pale: there if you look, out of the way if you don't. The default.</summary>
    Faint,
    /// <summary>Full size and colour, as the app drew them until 2026-12-21.</summary>
    Clear,
}

/// <summary>
/// The viewer's own choices about how the tree looks (2026-12-21): leaves or plain circles (with the
/// breeze, daily grow-in and birthday bird that go with the leaves) and how loud the decade labels are.
/// Kept in this browser's localStorage, like dark mode, and applied as <c>data-leaves</c> and
/// <c>data-years</c> and <c>data-motion</c> on &lt;html&gt;, which app.css and ftUtils.js read. <c>leaf-intro.js</c> sets the same
/// attributes in &lt;head&gt; before first paint, so a saved choice never flashes the other look.
/// </summary>
public sealed class ViewPreferences
{
    public const string LeavesKey = "ft-leaves";
    public const string YearsKey = "ft-years";
    public const string MotionKey = "ft-motion";
    public const string EveryoneKey = "ft-everyone";

    private readonly IJSRuntime _js;

    public ViewPreferences(IJSRuntime js) => _js = js;

    /// <summary>True (the default): photoless people are leaves, with the breeze, grow-in and bird.</summary>
    public bool Leaves { get; private set; } = true;

    public YearLabels Years { get; private set; } = YearLabels.Faint;

    /// <summary>True (the default): the breeze, the daily grow-in and the loading animation play. Off keeps the
    /// tree still (a "Calm" choice that, unlike the OS reduced-motion setting, the person can make in the app).</summary>
    public bool Motion { get; private set; } = true;

    /// <summary>False (the default): branches that would make lines cross start folded.</summary>
    public bool ShowEveryone { get; private set; }

    public event Action? OnChange;

    public static string YearsValue(YearLabels years) => years switch
    {
        YearLabels.Hidden => "off",
        YearLabels.Clear => "clear",
        _ => "faint",
    };

    public static YearLabels ParseYears(string? value) => value switch
    {
        "off" => YearLabels.Hidden,
        "clear" => YearLabels.Clear,
        _ => YearLabels.Faint,
    };

    /// <summary>Reads the saved choices. Safe to call more than once; does nothing before the circuit has JS.</summary>
    public async Task InitAsync()
    {
        try
        {
            Leaves = await _js.InvokeAsync<string?>("localStorage.getItem", LeavesKey) != "off";
            Years = ParseYears(await _js.InvokeAsync<string?>("localStorage.getItem", YearsKey));
            Motion = await _js.InvokeAsync<string?>("localStorage.getItem", MotionKey) != "off";
            ShowEveryone = await _js.InvokeAsync<string?>("localStorage.getItem", EveryoneKey) == "on";
        }
        catch
        {
            // No JS yet: keep the defaults.
        }
        OnChange?.Invoke();
    }

    public async Task SetLeavesAsync(bool leaves)
    {
        Leaves = leaves;
        await SaveAsync();
    }

    public async Task SetMotionAsync(bool motion)
    {
        Motion = motion;
        await SaveAsync();
    }

    public async Task SetYearsAsync(YearLabels years)
    {
        Years = years;
        await SaveAsync();
    }

    public async Task SetShowEveryoneAsync(bool everyone)
    {
        ShowEveryone = everyone;
        try { await _js.InvokeVoidAsync("localStorage.setItem", EveryoneKey, everyone ? "on" : "off"); }
        catch { /* Storage blocked or no circuit: the choice lasts until the page is left. */ }
        OnChange?.Invoke();
    }

    private async Task SaveAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", LeavesKey, Leaves ? "on" : "off");
            await _js.InvokeVoidAsync("localStorage.setItem", YearsKey, YearsValue(Years));
            await _js.InvokeVoidAsync("localStorage.setItem", MotionKey, Motion ? "on" : "off");
            await _js.InvokeVoidAsync("ftSetViewPrefs", Leaves ? "on" : "off", YearsValue(Years), Motion ? "on" : "off");
        }
        catch
        {
            // Storage blocked or no circuit: the choice lasts until the page is left.
        }
        OnChange?.Invoke();
    }
}
