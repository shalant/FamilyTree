using System.Globalization;
using System.Text;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>
/// SVG path data for connectors with softly rounded corners, used by the canvas and the SVG
/// export when <see cref="FamilyTreeLayout.SoftCorners"/> is set (TimelineLayoutEngine,
/// 2026-12-18). Only true corners are rounded: where a line turns, never where one branches
/// off another, so a junction still reads as a junction. The lines run exactly where the
/// square ones do, so the layout scores describe both.
/// </summary>
public static class ConnectorPaths
{
    // An ended marriage's mark: two halves of a small heart, about 10 wide, centred on (0, 0).
    // Drawn rather than the emoji, which is bright red whatever the colour around it, and which
    // iPhones can't grey out inside SVG.
    public const string BrokenHeart =
        "M -0.6 -2 C -1.6 -4.6 -5 -4.2 -5 -1.2 C -5 1.2 -2.4 3 -0.6 4.4 L -1.6 1.8 L 0.4 0.2 Z " +
        "M 0.6 -2 C 1.6 -4.6 5 -4.2 5 -1.2 C 5 1.2 2.4 3 0.6 4.4 L -0.4 1.9 L 1.6 0.3 Z";

    private const double Radius = 10;

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>A couple's line, with its step (if any) rounded, hopping over the lines it crosses.</summary>
    public static string Couple(CoupleArc arc, double offsetY = 0, IReadOnlyList<(double X, double Y)>? hops = null)
    {
        var s = arc.Segments;
        if (s.Count == 0) return "";
        return Polyline([(s[0].X1, s[0].Y1 + offsetY), .. s.Select(p => (p.X2, p.Y2 + offsetY))],
            [.. (hops ?? []).Select(h => (h.X, h.Y + offsetY))]);
    }

    internal const double HopRadius = 7;

    // A level line that hops over each line it crosses, so the two don't read as joined (2026-12-28).
    // Crossings too close together for a hop each share one; one too near the end has no room.
    private static void Level(StringBuilder sb, double from, double to, double y, IEnumerable<double> hops)
    {
        var way = Math.Sign(to - from);
        var spans = new List<(double Start, double End)>(); // in the direction of travel
        foreach (var x in hops.OrderBy(x => x * way))
        {
            var (start, end) = (x - way * HopRadius, x + way * HopRadius);
            if ((start - from) * way < 0 || (to - end) * way < 0) continue;
            if (spans.Count > 0 && (start - spans[^1].End) * way < 2) spans[^1] = (spans[^1].Start, end);
            else spans.Add((start, end));
        }
        foreach (var (start, end) in spans)
            sb.Append($"L {F(start)} {F(y)} A {F(Math.Abs(end - start) / 2)} {F(HopRadius)} 0 0 {(way > 0 ? 1 : 0)} {F(end)} {F(y)} ");
        sb.Append($"L {F(to)} {F(y)} ");
    }

    /// <summary>A family's stem, bar and drops as one path, the bar hopping over the lines it crosses.</summary>
    public static string Family(FamilyUnit f, double offsetY = 0, IReadOnlyList<double>? hops = null)
    {
        var sb = new StringBuilder();
        var (stemX, top, bar) = (f.Stem.X, f.Stem.TopY + offsetY, f.Stem.BotY + offsetY);
        void Move(double x, double y) => sb.Append($"M {F(x)} {F(y)} ");
        void To(double x, double y) => sb.Append($"L {F(x)} {F(y)} ");
        void Turn(double cx, double cy, double x, double y) => sb.Append($"Q {F(cx)} {F(cy)} {F(x)} {F(y)} ");

        if (f.Span is not { } span)
        {
            if (top < bar) { Move(stemX, top); To(stemX, bar); }
            foreach (var d in f.Drops) { Move(d.CenterX, bar); To(d.CenterX, d.BotY + offsetY); }
            return sb.ToString().TrimEnd();
        }

        static bool At(double a, double b) => Math.Abs(a - b) < 0.5;
        var room = Math.Min(Radius, (span.RightX - span.LeftX) / 2);
        var (left, right) = (span.LeftX, span.RightX);

        // Each end of the bar turns up into the stem or down into a child; if it meets both
        // there, the upright line runs straight through and the bar branches off it.
        bool StemEnd(double x) => At(stemX, x) && top < bar && !f.Drops.Any(d => At(d.CenterX, x));
        bool DropEnd(double x) => !At(stemX, x);

        if (top < bar)
        {
            Move(stemX, top);
            if (StemEnd(left) || StemEnd(right))
            {
                var r = Math.Min(room, bar - top);
                var toward = At(stemX, left) ? r : -r;
                To(stemX, bar - r);
                Turn(stemX, bar, stemX + toward, bar);
                if (toward > 0) left += r; else right -= r;
            }
            else To(stemX, bar);
        }
        foreach (var d in f.Drops)
        {
            var bottom = d.BotY + offsetY;
            var (atLeft, atRight) = (At(d.CenterX, span.LeftX), At(d.CenterX, span.RightX));
            if ((atLeft || atRight) && DropEnd(d.CenterX) && bottom > bar)
            {
                var r = Math.Min(room, bottom - bar);
                Move(d.CenterX + (atLeft ? r : -r), bar);
                Turn(d.CenterX, bar, d.CenterX, bar + r);
                To(d.CenterX, bottom);
                if (atLeft) left = Math.Max(left, span.LeftX + r); else right = Math.Min(right, span.RightX - r);
            }
            else { Move(d.CenterX, bar); To(d.CenterX, bottom); }
        }
        if (right > left) { Move(left, bar); Level(sb, left, right, bar, hops ?? []); }
        return sb.ToString().TrimEnd();
    }

    private static string Polyline(List<(double X, double Y)> p, List<(double X, double Y)> hops)
    {
        var sb = new StringBuilder($"M {F(p[0].X)} {F(p[0].Y)} ");
        var at = p[0];
        void To((double X, double Y) to)
        {
            if (Math.Abs(at.Y - to.Y) < 0.5 && Math.Abs(at.X - to.X) > 0.5)
                Level(sb, at.X, to.X, to.Y, hops.Where(h => Math.Abs(h.Y - to.Y) < 0.5).Select(h => h.X));
            else sb.Append($"L {F(to.X)} {F(to.Y)} ");
            at = to;
        }
        for (var i = 1; i < p.Count; i++)
        {
            if (i == p.Count - 1) { To(p[i]); break; }
            var (a, b, c) = (p[i - 1], p[i], p[i + 1]);
            var (before, after) = (Length(a, b), Length(b, c));
            var r = Math.Min(Radius, Math.Min(before, after) / 2);
            if (r < 0.5) { To(b); continue; }
            var (from, to) = (Along(b, a, r / before), Along(b, c, r / after));
            To(from);
            sb.Append($"Q {F(b.X)} {F(b.Y)} {F(to.X)} {F(to.Y)} ");
            at = to;
        }
        return sb.ToString().TrimEnd();

        static double Length((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        static (double X, double Y) Along((double X, double Y) a, (double X, double Y) b, double t) => (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }
}
