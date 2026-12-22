using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using FamilyTree.Core.Models;
using FamilyTree.Shared.DTOs;
using static FamilyTree.Web.Services.FamilyTreeLayoutEngine;

namespace FamilyTree.Web.Services;

/// <summary>One thing wrong with a drawn tree. <see cref="Text"/> names people, so it is stored for the site
/// owner (Admin > Problems) and never put in an email.</summary>
public sealed record LayoutFault(string Kind, string Text);

/// <summary>
/// Hard faults in a finished layout, the ones anyone looking at the tree sees as "broken" (2026-12-21,
/// Doug asked for a warning when a placing problem makes the tree janky): two people drawn on top of
/// each other, and a person standing between the partners of a couple. They are the same two rules the
/// layout tests call "sound", so a tree that passes the tests' own checks never fires this. Softer
/// quality scores (crossings, long lines) are not faults and are not checked here.
/// </summary>
public static class LayoutHealth
{
    // Mirror of the engine's private SpouseSpacingX: a person is only "between" partners placed no
    // further than a couple normally is, otherwise a far-apart remarriage would flag everyone in it.
    private const int MaxCoupleWidth = 200;

    public static List<LayoutFault> Check(FamilyTreeLayout layout, IReadOnlyList<CoupleDto> couples)
    {
        var faults = new List<LayoutFault>();
        var nodes = layout.Nodes;

        for (var i = 0; i < nodes.Count; i++)
            for (var j = i + 1; j < nodes.Count; j++)
            {
                var (a, b) = (nodes[i], nodes[j]);
                var dx = a.X - b.X;
                var dy = a.Y - b.Y;
                if (Math.Sqrt((double)dx * dx + (double)dy * dy) < (a.Size + b.Size) / 2.0)
                    faults.Add(new LayoutFault("Overlap", $"{a.Person.FullName} and {b.Person.FullName} are drawn on top of each other"));
            }

        var byId = nodes.GroupBy(n => n.Person.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var c in couples)
        {
            if (!byId.TryGetValue(c.PersonAId, out var a) || !byId.TryGetValue(c.PersonBId, out var b)) continue;
            if (Math.Abs(a.X - b.X) > MaxCoupleWidth) continue;
            var (left, right) = a.X < b.X ? (a, b) : (b, a);
            var top = Math.Min(a.Y, b.Y) - a.Size / 2;
            var bottom = Math.Max(a.Y, b.Y) + a.Size / 2;
            foreach (var n in nodes.Where(n => n.X > left.X && n.X < right.X && n.Y >= top && n.Y <= bottom))
                faults.Add(new LayoutFault("BetweenPartners",
                    $"{n.Person.FullName} is drawn between partners {left.Person.FullName} and {right.Person.FullName}"));
        }
        return faults;
    }

    /// <summary>The same faults, as a short stable code, so the same problem is not reported on every page load.</summary>
    public static string Signature(IEnumerable<LayoutFault> faults)
    {
        var text = string.Join("\n", faults.Select(f => f.Text).OrderBy(t => t, StringComparer.Ordinal));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }
}

/// <summary>
/// Reports a janky layout once per distinct problem per day (the same tree is drawn on every visit), as a
/// row in Admin > Problems and an email to the site owner, which is the "extra warning" Doug asked for.
/// Singleton; never throws, so the tree draws whatever happens.
/// </summary>
public sealed class LayoutWatch(ProblemQueue queue, ILogger<LayoutWatch> logger)
{
    public const string Source = "LayoutWatch";
    public static readonly TimeSpan Quiet = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<string, DateTime> _reported = new();

    /// <returns>true when a report was queued.</returns>
    public bool Report(IReadOnlyList<LayoutFault> faults, string engine, string? page, DateTime utcNow)
    {
        try
        {
            if (faults.Count == 0) return false;
            var key = LayoutHealth.Signature(faults);
            if (_reported.TryGetValue(key, out var last) && utcNow - last < Quiet) return false;
            _reported[key] = utcNow;

            var shown = faults.Take(10).Select(f => "• " + f.Text);
            var more = faults.Count > 10 ? $"\n…and {faults.Count - 10} more" : "";
            queue.Add(new Problem
            {
                Kind = Problem.Unexpected,
                Source = Source,
                Page = page,
                Message = $"The tree layout looks wrong: {faults.Count} placing problem(s) ({engine} layout engine)",
                Detail = string.Join("\n", shown) + more,
            }, email: true);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not report a layout problem");
            return false;
        }
    }
}
