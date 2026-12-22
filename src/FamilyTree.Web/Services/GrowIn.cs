using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>When each person on the tree appears during the once-a-day grow-in: the focus person
/// first, then outward, nearest generation first and, within one, nearest across. Spaced so the
/// last person has landed within <see cref="TotalSeconds"/> of the first. Pure, so it is tested
/// without a browser; the animation itself is CSS (<c>.ft-leaf-intro</c> in app.css).</summary>
public static class GrowIn
{
    public const double TotalSeconds = 4.0;
    /// <summary>How long one person takes to grow, matching <c>ft-grow-in</c> in app.css.</summary>
    public const double EachSeconds = 1.2;
    private const double MaxStepSeconds = 0.15;

    public static Dictionary<Guid, double> Delays(IReadOnlyList<LayoutNode> nodes)
    {
        var result = new Dictionary<Guid, double>();
        if (nodes.Count == 0) return result;

        var focus = nodes.FirstOrDefault(n => n.IsFocus) ?? nodes[0];
        var step = nodes.Count > 1
            ? Math.Min(MaxStepSeconds, (TotalSeconds - EachSeconds) / (nodes.Count - 1))
            : 0;

        var i = 0;
        foreach (var n in nodes
                     .OrderBy(n => n.IsFocus ? 0 : 1)
                     .ThenBy(n => Math.Abs(n.Depth - focus.Depth))
                     .ThenBy(n => Math.Abs(n.X - focus.X))
                     .ThenBy(n => n.Person.Id))
            result[n.Person.Id] = Math.Round(i++ * step, 2);
        return result;
    }
}
