using FamilyTree.Web.Tests;
using FamilyTree.Web.Tests.ComponentTests;
using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared.DTOs.StoryInvite;
using FamilyTree.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

public abstract class ComponentTestBase : TestContext
{
    protected FakeLifeEventService LifeEvents { get; } = new();
    protected FakePlacementService Placement { get; } = new();
    // A signed-in family member by default; set IsSuperUser before rendering to test
    // super-user-only UI (e.g. the layout engine picker).
    protected FakeCurrentUserService CurrentUser { get; } = new();

    protected FakeUploadFailureReporter UploadFailures { get; } = new();

    protected ComponentTestBase()
    {
        // App services
        Services.AddSingleton<ToastService>();
        Services.AddSingleton<IPersonService>(new FamilyTree.Web.Tests.ComponentTests.FakePersonService());   // a test that needs its own registers it after this
        Services.AddSingleton<IRelationshipService, UnusedRelationshipService>();
        Services.AddSingleton<ILifeEventService>(LifeEvents);
        Services.AddSingleton<IPlacementService>(Placement);
        Services.AddSingleton<IUploadFailureReporter>(UploadFailures);
        Services.AddSingleton<IFamilyTreeLayoutEngine, FamilyTreeLayoutEngine>();
        Services.AddSingleton<ICurrentUserService>(CurrentUser);
        Services.AddSingleton(new LayoutEngineSelector(
            new FamilyTreeLayoutEngine(), new BestTimelineLayoutEngine(), new TimelineLayoutEngine(),
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(), CurrentUser));
        Services.AddSingleton<TreeContextService>();
        Services.AddSingleton<ThemeService>();
        Services.AddSingleton<ViewPreferences>();
        Services.AddSingleton<ProblemQueue>();
        Services.AddSingleton<LayoutWatch>();
        Services.AddSingleton<FoldAdvisor>();

        // MudBlazor services
        Services.AddMudServices();
        Services.AddSingleton<IDialogService, DialogService>();

        // TimeProvider for MudTextField
        Services.AddSingleton(TimeProvider.System);

        // Never started, so it only holds what the Dashboard shows and asks.
        Services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        Services.AddSingleton<TreeChangeSignal>();
        Services.AddSingleton<SiteActivity>();
        Services.AddSingleton<LayoutImprover>();
        Services.AddSingleton<FamilyTree.Core.Services.IFamilyFileImportService>(new FamilyTree.Core.Services.FamilyFileImportService(
            null!, CurrentUser, null!, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance)); // refuses all but the super-user before touching the database

        // Mock StoryInviteService
        //Services.AddSingleton<IStoryInviteService, FakeStoryInviteService>();

        // Loose: JS calls with no explicit setup return a default value instead of
        // throwing — needed because MudBlazor components (MudTooltip, MudMenu, ...)
        // drive a large, version-specific surface of internal JS interop calls
        // (mudPopover.*, mudpopoverHelper.*, ...) that aren't worth mocking individually.
        JSInterop.Mode = JSRuntimeMode.Loose;

        // JSInterop modules
        JSInterop.SetupModule("/js/canvas-interaction.js?v=2");

        // Mock all unhandled JSInterop calls
        JSInterop.SetupVoid("focusElement", _ => true);
        JSInterop.SetupVoid("setInputText", _ => true);
        JSInterop.SetupVoid("applyDragStyle", _ => true);
        JSInterop.SetupVoid("mudElementRef.addOnBlurEvent", _ => true);
        JSInterop.SetupVoid("mudElementRef.addOnFocusEvent", _ => true);
        JSInterop.Setup<dynamic>("mudElementRef.getBoundingClientRect", _ => true)
            .SetResult(new { width = 0, height = 0, left = 0, top = 0, bottom = 0, right = 0, x = 0, y = 0 });
    }

    // Use these, not bUnit's synchronous Change()/Click(), when a later step depends on the
    // handler having finished. The synchronous versions discard the handler's Task, and
    // MudTextField pushes its value to @bind-Value through async code, so a Save clicked
    // right after Change() could still see blank names. Found as a CI flake 2026-10-17:
    // PersonFormTests.Submit_InvokesOnSubmit_WhenRequiredFieldsAreFilled failed on one run
    // of a commit that passed on the next.
    protected static Task ChangeAsync(AngleSharp.Dom.IElement element, string value) =>
        element.ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = value });

    protected static Task ClickAsync(AngleSharp.Dom.IElement element) =>
        element.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
}

//// Example fake service
//public class FakeStoryInviteService : IStoryInviteService
//{
//    public Task<StoryInviteValidationDto> ValidateInviteAsync(string token)
//        => Task.FromResult(new StoryInviteValidationDto { IsValid = true });
//}