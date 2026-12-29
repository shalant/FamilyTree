using Bunit;
using FamilyTree.Web.Services;
using FamilyTree.Core.Models;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Dashboard;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Admin.Components;
using FamilyTree.Web.Tests.ComponentTests;
using FamilyTree.Web.Tests.WritePath;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FamilyTree.Web.Tests.LayoutQuality;

// Admin's "Export tree for layout testing" (2026-12-27) replaces pasting
// scripts/export-layout-fixture.sql into the Azure portal, so its file must load the same way.
public class LayoutExportTests : ComponentTestBase
{
    [Fact]
    public async Task ExportedFile_LoadsAsAFixtureAndDraws()
    {
        var db = new WritePathDbFactory();
        var (family, user) = (Guid.NewGuid(), Guid.NewGuid());
        Person P(string name, int year) => new() { Id = Guid.NewGuid(), FirstName = name, LastName = "Test", FamilyId = family, BirthDate = new DateOnly(year, 1, 1) };
        var (mum, ex, kid) = (P("Mum", 1950), P("Ex", 1948), P("Kid", 1980));
        await using (var ctx = db.CreateDbContext())
        {
            ctx.People.AddRange(mum, ex, kid);
            ctx.Relationships.AddRange(
                new Relationship { Id = Guid.NewGuid(), PersonAId = mum.Id, PersonBId = kid.Id, Type = RelationshipType.Parent },
                new Relationship { Id = Guid.NewGuid(), PersonAId = mum.Id, PersonBId = ex.Id, Type = RelationshipType.Spouse, IsEnded = true });
            ctx.Users.Add(new AppUser { Id = user, UserName = "me", Email = "me@example.com", DisplayName = "Me", PersonId = kid.Id });
            await ctx.SaveChangesAsync();
        }
        var service = new LayoutExportService(db, new FakeCurrentUserService { UserId = user, IsSuperUser = true }, NullLogger<LayoutExportService>.Instance);

        var result = await service.ExportAsync();
        result.Success.Should().BeTrue(result.Message);
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, result.Data);
            var fixture = LayoutFixture.Load(path);

            (fixture.Focus, fixture.Anchor).Should().Be((kid.Id, kid.Id));
            fixture.People.Should().HaveCount(3).And.Contain(p => p.Id == kid.Id && p.BirthDate == new DateOnly(1980, 1, 1));
            fixture.Relationships.Should().Contain(r => r.Type == RelationshipType.Spouse && r.IsEnded);
            fixture.Layout().Layout.Nodes.Should().HaveCount(3);
        }
        finally { File.Delete(path); }
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Button_IsForTheSuperUser_AndDownloadsTheFile(bool superUser)
    {
        Services.AddSingleton<IDashboardService>(new Stats(superUser));
        Services.AddSingleton<ILayoutExportService>(new Export());
        JSInterop.Mode = JSRuntimeMode.Loose;

        RenderComponent<MudBlazor.MudPopoverProvider>(); // the import panel has a dropdown
        var cut = RenderComponent<DashboardTab>();
        cut.WaitForElement(".ft-admin-dashboard-scope");
        cut.FindAll("button.ft-layout-export").Should().HaveCount(superUser ? 1 : 0);
        if (!superUser) return;

        await ClickAsync(cut.Find("button.ft-layout-export"));

        var call = JSInterop.Invocations["ftDownloadFile"].Should().ContainSingle().Subject;
        call.Arguments[0].Should().BeOfType<string>().Which.Should().MatchRegex(@"^live-\d{4}-\d\d-\d\d-\d{4}\.json$");
        call.Arguments[1].Should().Be("{}");
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task LookForABetterLayout_IsForTheSuperUser_AndAsksForOne(bool superUser)
    {
        Services.AddSingleton<IDashboardService>(new Stats(superUser));
        Services.AddSingleton<ILayoutExportService>(new Export());
        RenderComponent<MudBlazor.MudPopoverProvider>(); // the import panel has a dropdown
        var cut = RenderComponent<DashboardTab>();
        cut.WaitForElement(".ft-admin-dashboard-scope");
        cut.FindAll("button.ft-layout-look").Should().HaveCount(superUser ? 1 : 0);
        if (!superUser) return;

        await ClickAsync(cut.Find("button.ft-layout-look"));

        Services.GetRequiredService<LayoutImprover>().Decide().Should().Be(LayoutImprover.Why.Asked);
    }

    // 2026-12-27: these rows looked clickable and did nothing.
    [Theory, InlineData(true), InlineData(false)]
    [Trait("Category", "Regression")]
    public async Task ManageRows_OpenTheirTabs_AndUsersIsForTheSuperUser(bool superUser)
    {
        Services.AddSingleton<IDashboardService>(new Stats(superUser));
        Services.AddSingleton<ILayoutExportService>(new Export());
        RenderComponent<MudBlazor.MudPopoverProvider>(); // the import panel has a dropdown
        var opened = new List<string>();
        var cut = RenderComponent<DashboardTab>(p => p
            .Add(x => x.OnOpenDeleted, () => opened.Add("deleted"))
            .Add(x => x.OnOpenUsers, () => opened.Add("users")));
        cut.WaitForElement(".ft-admin-dashboard-scope");

        await ClickAsync(cut.Find("button.ft-admin-open-deleted"));
        cut.FindAll("button.ft-admin-open-users").Should().HaveCount(superUser ? 1 : 0);
        if (superUser) await ClickAsync(cut.Find("button.ft-admin-open-users"));

        opened.Should().Equal(superUser ? ["deleted", "users"] : ["deleted"]);
    }

    [Fact]
    public async Task ImportingAFile_ShowsWhatItWouldDo_AndAddsOnlyWhenAsked()
    {
        var import = new Import();
        Services.AddSingleton<IDashboardService>(new Stats(true));
        Services.AddSingleton<ILayoutExportService>(new Export());
        Services.AddSingleton<IFamilyFileImportService>(import);
        RenderComponent<MudBlazor.MudPopoverProvider>(); // the import panel has a dropdown
        var cut = RenderComponent<DashboardTab>();
        cut.WaitForElement(".ft-family-import");

        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromText("{}", "family.json"));

        cut.WaitForElement(".ft-import-preview").TextContent.Should().Contain("Cyril Page");
        import.Applied.Should().Be(0);
        await ClickAsync(cut.Find("button.ft-import-apply"));
        import.Applied.Should().Be(1);
        cut.WaitForElement(".ft-import-result").TextContent.Should().Contain("Added 1 people");
    }

    private sealed class Import : IFamilyFileImportService
    {
        public int Applied;
        public Task<ServiceResponse<List<ImportTarget>>> GetTargetsAsync(CancellationToken ct = default) =>
            Task.FromResult(ServiceResponse<List<ImportTarget>>.Ok([]));
        public Task<ServiceResponse<FileImportPreview>> PreviewAsync(string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default) =>
            Task.FromResult(ServiceResponse<FileImportPreview>.Ok(new(["Cyril Page"], [], 0, 0, [], [])));
        public Task<ServiceResponse<FileImportResult>> ApplyAsync(string json, Guid? familyId, bool includeUnconfirmed, CancellationToken ct = default)
        {
            Applied++;
            return Task.FromResult(ServiceResponse<FileImportResult>.Ok(new([Guid.NewGuid()], [], [])));
        }
        public Task<ServiceResponse> UndoAsync(FileImportResult added, CancellationToken ct = default) => Task.FromResult(ServiceResponse.Ok());
    }

    private sealed class Export : ILayoutExportService
    {
        public Task<ServiceResponse<string>> ExportAsync(CancellationToken ct = default) => Task.FromResult(ServiceResponse<string>.Ok("{}"));
    }

    private sealed class Stats(bool siteWide) : IDashboardService
    {
        public Task<DashboardStatsDto> GetDashboardStatsAsync(TimeZoneInfo? zone = null) =>
            Task.FromResult(new DashboardStatsDto { IsSiteWide = siteWide });
    }
}
