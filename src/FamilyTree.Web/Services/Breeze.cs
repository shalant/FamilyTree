using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>The "light breeze": every <see cref="CycleSeconds"/> a gust crosses one generation's
/// photoless leaves, left to right over <see cref="SweepSeconds"/>, each swaying a few degrees on its
/// stem with a soft brightening as it reaches them; the next cycle takes the next generation, round and round.
/// This gives each person their wait within their own generation's sweep. Which generation goes
/// when is JS (<c>ftBreezeStart</c> in ftUtils.js, so the pass is one row at a time however many
/// generations there are); the turn itself is CSS (<c>ft-breeze</c> in app.css). Pure, so the pacing
/// is tested without a browser.</summary>
public static class Breeze
{
    /// <summary>A new generation starts every this many seconds (the JS timer's period).</summary>
    public const double CycleSeconds = 20.0;
    /// <summary>How long the wave takes to cross one generation, first person to last.</summary>
    public const double SweepSeconds = 6.0;

    /// <summary>Seconds each person waits, after their generation's turn starts, before they turn:
    /// 0 for the leftmost in the generation, <see cref="SweepSeconds"/> for the rightmost.</summary>
    public static Dictionary<Guid, double> Delays(IReadOnlyList<LayoutNode> nodes)
    {
        var result = new Dictionary<Guid, double>();
        foreach (var row in nodes.GroupBy(n => n.Depth))
        {
            var minX = row.Min(n => n.X);
            var maxX = row.Max(n => n.X);
            foreach (var n in row)
                result[n.Person.Id] = Math.Round(maxX > minX ? SweepSeconds * (n.X - minX) / (maxX - minX) : 0, 2);
        }
        return result;
    }
}
