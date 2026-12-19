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

    /// <summary>A couple's line, with its step (if any) rounded.</summary>
    public static string Couple(CoupleArc arc, double offsetY = 0)
    {
        var s = arc.Segments;
        if (s.Count == 0) return "";
        return Polyline([(s[0].X1, s[0].Y1 + offsetY), .. s.Select(p => (p.X2, p.Y2 + offsetY))]);
    }

    /// <summary>A family's stem, bar and drops as one path.</summary>
    public static string Family(FamilyUnit f, double offsetY = 0)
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
        if (right > left) { Move(left, bar); To(right, bar); }
        return sb.ToString().TrimEnd();
    }

    private static string Polyline(List<(double X, double Y)> p)
    {
        var sb = new StringBuilder($"M {F(p[0].X)} {F(p[0].Y)}");
        for (var i = 1; i < p.Count; i++)
        {
            if (i == p.Count - 1) { sb.Append($" L {F(p[i].X)} {F(p[i].Y)}"); break; }
            var (a, b, c) = (p[i - 1], p[i], p[i + 1]);
            var (before, after) = (Length(a, b), Length(b, c));
            var r = Math.Min(Radius, Math.Min(before, after) / 2);
            if (r < 0.5) { sb.Append($" L {F(b.X)} {F(b.Y)}"); continue; }
            var (from, to) = (Along(b, a, r / before), Along(b, c, r / after));
            sb.Append($" L {F(from.X)} {F(from.Y)} Q {F(b.X)} {F(b.Y)} {F(to.X)} {F(to.Y)}");
        }
        return sb.ToString();

        static double Length((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        static (double X, double Y) Along((double X, double Y) a, (double X, double Y) b, double t) => (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }
}
