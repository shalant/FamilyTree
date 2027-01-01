using System.Text.Json;
using FamilyTree.Web.Services;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Draws one family with one engine and writes the drawing as JSON, for scripts/compare-layouts.py
// (2026-12-30). The script copies this file into older versions of the code, so it may only use
// what every layout-vN tag already has. Does nothing unless the environment asks.
public class LayoutSnapshotTests
{
    [Fact]
    public void Snapshot()
    {
        var file = Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_FILE");
        if (string.IsNullOrEmpty(file)) return;

        var people = LayoutFixture.Load(file).MapPeople();
        var couples = CoupleHelper.Derive(people);
        var me = people.First(p => p.FirstName == Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_ME"));
        IFamilyTreeLayoutEngine engine = Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_ENGINE") == "Legacy"
            ? new FamilyTreeLayoutEngine()
            : new TimelineLayoutEngine();
        var layout = engine.ComputeLayout(people, couples, me.Id, me.Id);
        var report = LayoutQualityMetrics.Compute(layout, people, couples);

        File.WriteAllText(Environment.GetEnvironmentVariable("FAMILYTREE_SNAPSHOT_OUT")!, JsonSerializer.Serialize(new
        {
            me = me.Id,
            svg = LayoutGallery.Svg(layout),
            crossings = report.Crossings,
            throughPeople = report.LinesThroughNodes,
            width = report.Width,
            nodes = layout.Nodes.Select(n => new { id = n.Person.Id, x = n.X, parents = n.Person.ParentIds }),
        }));
    }
}
