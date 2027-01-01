using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Web.Modules.Components;
using FamilyTree.Web.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// 2026-12-29: a small branch far from the viewer can be folded away when that removes a crossing.
public class BranchFoldTests : ComponentTestBase
{
    // Grandpa has Mum and Uncle; Mum has Me; Uncle and Aunt have Cousin, who has a Baby with Partner.
    private static Dictionary<string, PersonDto> People()
    {
        PersonDto P(string name, int year, params PersonDto[] parents) => new()
        {
            Id = Guid.NewGuid(), FirstName = name, LastName = "Test", BirthDate = new DateOnly(year, 1, 1),
            ParentIds = [.. parents.Select(p => p.Id)],
        };
        var grandpa = P("Grandpa", 1920);
        var (mum, uncle, aunt) = (P("Mum", 1950, grandpa), P("Uncle", 1952, grandpa), P("Aunt", 1953));
        var me = P("Me", 1980, mum);
        var (cousin, partner) = (P("Cousin", 1982, uncle, aunt), P("Partner", 1981));
        List<PersonDto> all = [grandpa, mum, uncle, aunt, me, cousin, partner, P("Baby", 2010, cousin, partner)];
        foreach (var p in all) p.ChildIds = [.. all.Where(c => c.ParentIds!.Contains(p.Id)).Select(c => c.Id)];
        foreach (var (a, b) in new[] { (uncle, aunt), (cousin, partner) }) { a.SpouseIds = [b.Id]; b.SpouseIds = [a.Id]; }
        return all.ToDictionary(p => p.FirstName);
    }

    private static string[] Names(Dictionary<string, PersonDto> people, IEnumerable<Guid> ids) =>
        [.. ids.Select(id => people.Values.Single(p => p.Id == id).FirstName).Order()];

    [Fact]
    public void Branches_NeverHoldAnyoneCloseToTheViewer()
    {
        var people = People();
        var branches = BranchFolds.All([.. people.Values], people["Me"].Id);

        Names(people, branches.Keys).Should().Equal("Cousin", "Uncle");
        Names(people, branches[people["Uncle"].Id]).Should().Equal("Baby", "Cousin", "Partner");
        Names(people, branches[people["Cousin"].Id]).Should().Equal("Baby");
    }

    [Fact]
    public void AParentWithNoRecordedMarriage_GoesWithTheBranch()
    {
        var people = People();
        people["Cousin"].SpouseIds = people["Partner"].SpouseIds = [];
        var branches = BranchFolds.All([.. people.Values], people["Me"].Id);
        Names(people, branches[people["Uncle"].Id]).Should().Equal("Baby", "Cousin", "Partner");
    }

    [Fact]
    public void ASiblingLinkBetweenHalfSiblings_DoesNotKeepTheirBranchOpen()
    {
        var people = People();
        people["Cousin"].SiblingIds = [people["Mum"].Id];
        BranchFolds.All([.. people.Values], people["Me"].Id).Should().NotContainKey(people["Uncle"].Id);

        // The same link with a parent in common draws nothing, so it ties nobody.
        people["Mum"].ParentIds = [people["Grandpa"].Id, people["Aunt"].Id];
        BranchFolds.All([.. people.Values], people["Me"].Id).Should().ContainKey(people["Uncle"].Id);
    }

    [Fact]
    public void NoViewer_NothingIsFolded() => BranchFolds.All([.. People().Values], null).Should().BeEmpty();

    [Fact]
    public void SomeoneMarriedIntoAFamilyThatStays_KeepsTheBranchOpen()
    {
        var people = People();
        people["Partner"].ParentIds = [people["Mum"].Id];
        BranchFolds.All([.. people.Values], people["Me"].Id).Should().NotContainKey(people["Uncle"].Id);
    }

    [Fact]
    public void Choose_TakesAPairWhenNeitherBranchHelpsAlone_AndNothingWhenNothingCrosses()
    {
        var people = People();
        var second = People(); // a second, unrelated copy of the family gives two more branches
        List<PersonDto> all = [.. people.Values, .. second.Values];
        Guid[] both = [people["Baby"].Id, second["Baby"].Id];

        var chosen = BranchFolds.Choose(all, [], people["Me"].Id,
            (shown, _) => shown.Any(p => both.Contains(p.Id)) ? 1 : 0);

        chosen.Should().BeEquivalentTo([people["Cousin"].Id, second["Cousin"].Id]);
        BranchFolds.Choose(all, [], people["Me"].Id, (_, _) => 0).Should().BeEmpty();
    }

    [Fact]
    public async Task Toggle_ShowsOnlyOnAChosenBranch_AndOpensIt()
    {
        var people = People();
        List<PersonDto> all = [.. people.Values];
        var couples = CoupleHelper.Derive(all);
        var advisor = Services.GetRequiredService<FoldAdvisor>();
        var engine = Services.GetRequiredService<IFamilyTreeLayoutEngine>();
        // Nothing crosses on this little tree, so the answer is "fold nothing" and no toggle shows.
        await advisor.Ask(engine, all, couples, people["Me"].Id);

        var canvas = RenderComponent<FamilyTreeCanvas>(p => p
            .Add(c => c.People, all).Add(c => c.Couples, couples).Add(c => c.AnchorPersonId, people["Me"].Id));

        canvas.FindAll(".ft-fold").Should().BeEmpty();
        canvas.FindAll(".person-node").Should().HaveCount(all.Count);
    }

    // Two families' lines cross for as long as the baby is on the tree.
    private sealed class CrossedWhileBabyShows : IFamilyTreeLayoutEngine
    {
        public FamilyTreeLayout ComputeLayout(
            List<PersonDto> people, List<FamilyTree.Shared.DTOs.CoupleDto> couples, Guid? focusPersonId, Guid? anchorPersonId = null)
        {
            var layout = new TimelineLayoutEngine().ComputeLayout(people, couples, focusPersonId, anchorPersonId);
            if (!people.Any(p => p.FirstName == "Baby")) return layout with { Connectors = [] };
            static FamilyTreeLayoutEngine.FamilyUnit Family(double x, double top, double bar, double left, double right) => new(
                null, new(x, top, bar), new(left, right, bar), [new(left, bar + 50), new(right, bar + 50)]);
            return layout with { Connectors = [Family(100, 0, 200, 100, 800), Family(600, 100, 250, 600, 700)] };
        }
    }

    [Fact]
    public async Task Toggle_ShowsOnAChosenBranch_OpensItAndSaysIfLinesNowCross()
    {
        var people = People();
        List<PersonDto> all = [.. people.Values];
        var couples = CoupleHelper.Derive(all);
        Services.AddSingleton<IFamilyTreeLayoutEngine, CrossedWhileBabyShows>();
        await Services.GetRequiredService<FoldAdvisor>().Ask(new CrossedWhileBabyShows(), all, couples, people["Me"].Id);
        var toasts = Services.GetRequiredService<ToastService>();

        var canvas = RenderComponent<FamilyTreeCanvas>(p => p
            .Add(c => c.People, all).Add(c => c.Couples, couples).Add(c => c.AnchorPersonId, people["Me"].Id));

        canvas.Find(".ft-fold").TextContent.Should().Be("+1");
        canvas.FindAll(".person-node").Should().HaveCount(all.Count - 1);

        await ClickAsync(canvas.Find(".ft-fold"));

        canvas.FindAll(".person-node").Should().HaveCount(all.Count);
        canvas.Find(".ft-fold").GetAttribute("aria-expanded").Should().Be("true");
        toasts.Toasts.Should().ContainSingle(t => t.Message.Contains("cross"));

        await ClickAsync(canvas.Find(".ft-fold"));
        canvas.FindAll(".person-node").Should().HaveCount(all.Count - 1);
    }

    [Fact]
    public async Task ShowEveryone_OpensEveryBranch_AndTheChoiceIsSavedForNextTime()
    {
        var people = People();
        List<PersonDto> all = [.. people.Values];
        var couples = CoupleHelper.Derive(all);
        var store = new MemoryFolds();
        Services.AddSingleton<ISavedFoldService>(store);
        Services.AddSingleton<IFamilyTreeLayoutEngine, CrossedWhileBabyShows>();
        await Services.GetRequiredService<FoldAdvisor>().Ask(new CrossedWhileBabyShows(), all, couples, people["Me"].Id);

        store.Saved.Values.Should().ContainSingle().Which.Should().Equal(people["Cousin"].Id);

        var canvas = RenderComponent<FamilyTreeCanvas>(p => p
            .Add(c => c.People, all).Add(c => c.Couples, couples).Add(c => c.AnchorPersonId, people["Me"].Id));
        await ClickAsync(canvas.Find(".ft-everyone"));

        canvas.FindAll(".person-node").Should().HaveCount(all.Count);
        canvas.FindAll(".ft-fold").Should().BeEmpty();
        canvas.Find(".ft-everyone").GetAttribute("aria-checked").Should().Be("true");
    }

    [Fact]
    public async Task OpeningABranch_SaysTheTreeIsBeingDrawn_UntilItIs()
    {
        var people = People();
        List<PersonDto> all = [.. people.Values];
        var couples = CoupleHelper.Derive(all);
        Services.AddSingleton<IFamilyTreeLayoutEngine, CrossedWhileBabyShows>();
        await Services.GetRequiredService<FoldAdvisor>().Ask(new CrossedWhileBabyShows(), all, couples, people["Me"].Id);
        var canvas = RenderComponent<FamilyTreeCanvas>(p => p
            .Add(c => c.People, all).Add(c => c.Couples, couples).Add(c => c.AnchorPersonId, people["Me"].Id));

        foreach (var control in new[] { ".ft-fold", ".ft-everyone" })
        {
            var drawing = canvas.Find(control).ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
            canvas.FindAll(".ft-drawing").Should().ContainSingle();
            await drawing;
            canvas.FindAll(".ft-drawing").Should().BeEmpty();
        }
    }

    private sealed class MemoryFolds : ISavedFoldService
    {
        public Dictionary<(Guid, string, string), IReadOnlyList<Guid>> Saved { get; } = [];
        public IReadOnlyList<Guid>? Get(Guid personId, string layout, string treeKey) => Saved.GetValueOrDefault((personId, layout, treeKey));
        public Task SaveAsync(Guid personId, string layout, string treeKey, IReadOnlyList<Guid> heads)
        {
            Saved[(personId, layout, treeKey)] = heads;
            return Task.CompletedTask;
        }
    }
}

