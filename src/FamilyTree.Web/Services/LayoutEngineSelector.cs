using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;

namespace FamilyTree.Web.Services;

/// <summary>One layout engine a viewer can pick. <c>SuperUserOnly</c> limits who may pick it,
/// not who sees it: an engine set as the site default (<c>Layout:Engine</c>) draws for everyone.</summary>
public sealed record LayoutEngineOption(string Key, string Name, IFamilyTreeLayoutEngine Engine, bool SuperUserOnly);

/// <summary>
/// Which layout engine draws the tree for the current viewer (scoped: one per circuit).
/// Everyone starts on the site default from <c>Layout:Engine</c> (<c>Legacy</c> unless set);
/// a viewer with more than one option available can switch for themselves. Since 2026-10-24
/// the Timeline prototype is available to the super-user only, so Doug can try it on live data
/// while the family keeps the archived engine (ADR 004). Opening an engine to everyone is a
/// matter of clearing its <c>SuperUserOnly</c> flag. Since 2026-10-25 there are three: the
/// archived engine, the best Timeline version so far (a frozen copy) and the newest Timeline
/// code, so a new version can be compared with both on live data
/// (docs/Testing/layout-versions.md).
/// </summary>
public sealed class LayoutEngineSelector
{
    public const string LegacyKey = "Legacy";
    public const string TimelineKey = "Timeline";
    public const string BestKey = "TimelineBest";
    public const string KeptKey = "Kept";
    public const string HourglassKey = "Hourglass";

    private readonly ICurrentUserService _currentUser;
    private readonly TimelineLayoutEngine _timeline;

    public LayoutEngineSelector(
        FamilyTreeLayoutEngine legacy,
        BestTimelineLayoutEngine best,
        TimelineLayoutEngine timeline,
        IConfiguration configuration,
        ICurrentUserService currentUser)
    {
        (_currentUser, _timeline) = (currentUser, timeline);
        All =
        [
            new(LegacyKey, "Current layout", legacy, SuperUserOnly: false),
            new(BestKey, $"Best so far ({BestTimelineLayoutEngine.Version})", best, SuperUserOnly: true),
            new(TimelineKey, $"Newest: {TimelineLayoutEngine.Version} ({TimelineLayoutEngine.VersionDate})", timeline, SuperUserOnly: true),
            // Layout:Hourglass=Everyone opens it to the whole site, e.g. on a trial copy.
            new(HourglassKey, "Close family (trial)", new HourglassLayoutEngine(rows: true),
                SuperUserOnly: !string.Equals(configuration["Layout:Hourglass"], "Everyone", StringComparison.OrdinalIgnoreCase)),
        ];
        Default = Find(configuration["Layout:Engine"]) ?? All[0];
        Current = Default;
    }

    public IReadOnlyList<LayoutEngineOption> All { get; }
    public LayoutEngineOption Default { get; }
    public LayoutEngineOption Current { get; private set; }

    /// <summary>The better drawing this viewer said yes to (<see cref="LayoutImprover"/>), and the
    /// option that draws it. Anyone may switch back to the site default.</summary>
    public Guid? KeptId { get; private set; }
    private LayoutEngineOption? _kept;

    /// <summary>With <paramref name="show"/> false it is only listed, for someone who went back to another layout.</summary>
    public void UseKept(SavedLayoutDto layout, bool show = true)
    {
        KeptId = layout.Id;
        var engine = new KeptLayoutEngine(_timeline, new TimelineLayoutEngine.Kept(layout.Id.ToString("N"), layout.Places));
        _kept = new(KeptKey, $"Improved {layout.CreatedAt:d MMM}", engine, SuperUserOnly: false);
        if (!show) return;
        Current = _kept;
        Changed?.Invoke();
    }

    /// <summary>The engines this viewer may pick: the site default, plus any open to them.</summary>
    public IReadOnlyList<LayoutEngineOption> Available =>
        [.. All.Where(o => o == Default || (_currentUser.IsSuperUser || !o.SuperUserOnly)), .. _kept is null ? [] : new[] { _kept }];

    public bool IsSuperUser => _currentUser.IsSuperUser;

    public event Action? Changed;

    /// <summary>Switches to the engine with this key. Returns false, and changes nothing, for an
    /// unknown key or one this viewer may not pick (e.g. a family member's browser holding the
    /// super-user's saved choice).</summary>
    public bool TrySelect(string? key)
    {
        var option = Find(key);
        if (option is null || !Available.Contains(option))
            return false;
        if (option != Current)
        {
            Current = option;
            Changed?.Invoke();
        }
        return true;
    }

    private LayoutEngineOption? Find(string? key) =>
        (_kept is null ? All : [.. All, _kept]).FirstOrDefault(o => string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Draws the tree as the background search left it, with anyone added since fitted in.</summary>
public sealed class KeptLayoutEngine(TimelineLayoutEngine engine, TimelineLayoutEngine.Kept kept) : IFamilyTreeLayoutEngine
{
    public string Id => kept.Id;

    public FamilyTreeLayout ComputeLayout(
        List<PersonDto> people, List<CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId = null) =>
        engine.ComputeKept(people, couples, focusPersonId, anchorPersonId, kept);
}

/// <summary>The <see cref="IFamilyTreeLayoutEngine"/> the canvas and SVG export get: forwards
/// to whichever engine the viewer's <see cref="LayoutEngineSelector"/> has selected.</summary>
public sealed class SelectedLayoutEngine(LayoutEngineSelector selector) : IFamilyTreeLayoutEngine
{
    /// <summary>The engine selected right now, for work that goes on after the viewer's request.</summary>
    public IFamilyTreeLayoutEngine Target => selector.Current.Engine;

    public FamilyTreeLayout ComputeLayout(
        List<PersonDto> people,
        List<CoupleDto> couples,
        Guid? focusPersonId,
        Guid? anchorPersonId = null) =>
        LayoutGate.Run(selector.Current.Engine, people, couples, focusPersonId, anchorPersonId);
}

/// <summary>One layout at a time, across everyone. A remembered arrangement takes milliseconds, and
/// whoever arrives while one is being searched for gets that result instead of searching again.</summary>
internal static class LayoutGate
{
    private static readonly Lock Turn = new();

    public static FamilyTreeLayout Run(
        IFamilyTreeLayoutEngine engine, List<PersonDto> people, List<CoupleDto> couples,
        Guid? focusPersonId, Guid? anchorPersonId)
    {
        lock (Turn) return engine.ComputeLayout(people, couples, focusPersonId, anchorPersonId);
    }
}
