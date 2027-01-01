using System.Text.Json;
using FamilyTree.Web.Services;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// The hourglass prototype for scripts/compare-layouts.py (2026-12-30), with a "+N" by everyone
// who has hidden relatives behind them. Does nothing unless the environment asks.
public class HourglassSnapshotTests
{
    [Fact]
    public void Snapshot()
    {
        var file = Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_FILE");
        if (string.IsNullOrEmpty(file)) return;

        var people = LayoutFixture.Load(file).MapPeople();
        var couples = CoupleHelper.Derive(people);
        var me = people.First(p => p.FirstName == Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_ME"));
        // Names in the order they are opened; of two people with one name, the one related to somebody already opened.
        var opened = new List<Guid>();
        foreach (var name in (Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_OPEN") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            opened.Add(people.Where(p => p.FirstName == name)
                .OrderByDescending(p => (p.SiblingIds ?? []).Concat(p.ParentIds ?? []).Concat(p.SpouseIds ?? []).Any(opened.Contains)).First().Id);
        var layout = new HourglassLayoutEngine(Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_ENGINE") == "HourglassRows")
            .Draw(people, couples, me.Id, me.Id, opened, []).Layout;
        var shown = layout.Nodes.Select(n => n.Person.Id).ToHashSet();
        var report = LayoutQualityMetrics.Compute(layout, [.. people.Where(p => shown.Contains(p.Id))],
            [.. couples.Where(c => shown.Contains(c.PersonAId) && shown.Contains(c.PersonBId))]);
        var behind = CloseFamily.Behind(people, shown);
        var badges = string.Concat(layout.Nodes.Where(n => behind.ContainsKey(n.Person.Id)).Select(n =>
            $"<g><rect x=\"{n.X + 14}\" y=\"{n.Y - 42}\" width=\"34\" height=\"18\" rx=\"9\" fill=\"#2e7d4f\"/>" +
            $"<text x=\"{n.X + 31}\" y=\"{n.Y - 29}\" text-anchor=\"middle\" font-size=\"11\" fill=\"#fff\">+{behind[n.Person.Id]}</text></g>"));

        File.WriteAllText(Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_OUT")!, JsonSerializer.Serialize(new
        {
            me = me.Id,
            svg = LayoutGallery.Svg(layout).Replace("</svg>", badges + "</svg>"),
            crossings = report.Crossings,
            throughPeople = report.LinesThroughNodes,
            width = report.Width,
            nodes = layout.Nodes.Select(n => new { id = n.Person.Id, x = n.X, parents = n.Person.ParentIds }),
            summary = report.Summary(),
        }));
    }
}
