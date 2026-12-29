using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Enums;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// Wedding dates on the person form (2026-12-24): saved on their own after the person.
public class WeddingDateFormTests : ComponentTestBase
{
    private readonly Recorder _links = new();
    private readonly List<PersonUpsertDto> _submitted = [];
    private readonly PersonDto _sue = new() { Id = Guid.NewGuid(), FirstName = "Sue", LastName = "Small", BirthDate = new(1950, 5, 5), DeathDate = new(2000, 5, 5) };
    private readonly PersonDto _ann = new() { Id = Guid.NewGuid(), FirstName = "Ann", LastName = "Ames" };

    public WeddingDateFormTests()
    {
        Services.AddSingleton<IMediumService>(new NoPhotosMediumService());
        Services.AddSingleton<IRelationshipService>(_links);
        RenderComponent<MudPopoverProvider>();
    }

    private IRenderedComponent<PersonForm> Render() =>
        RenderComponent<PersonForm>(p => p
            .Add(x => x.Initial, new PersonUpsertDto { FirstName = "Bob", LastName = "Small", BirthDate = new(1948, 2, 2), SpouseIds = [_sue.Id], FormerSpouseIds = [_ann.Id] })
            .Add(x => x.EditingId, Guid.NewGuid())
            .Add(x => x.Marriages, [new(_sue.Id, new(new(1975, 1, 1), DatePrecision.Year), false), new(_ann.Id, null, true)])
            .Add(x => x.AllPeople, [_sue, _ann])
            .Add(x => x.OnSubmit, EventCallback.Factory.Create<PersonUpsertDto>(this, d => _submitted.Add(d))));

    private static AngleSharp.Dom.IElement Box(IRenderedComponent<PersonForm> cut, string name) =>
        cut.Find($"input[aria-label='Wedding date with {name}']");

    [Fact]
    public async Task OnlyAChangedDateIsSaved_ForCurrentAndFormerSpouses()
    {
        var cut = Render();
        Box(cut, "Sue Small").GetAttribute("value").Should().Be("1975");
        (await cut.InvokeAsync(() => cut.Instance.SaveWeddingDatesAsync(Guid.NewGuid()))).Should().BeEmpty();
        _links.Set.Should().BeEmpty("nothing was changed");

        await ChangeAsync(Box(cut, "Ann Ames"), "June 1970");
        await cut.InvokeAsync(() => cut.Instance.SaveWeddingDatesAsync(Guid.NewGuid()));

        _links.Set.Should().ContainSingle().Which.Should().Be((_ann.Id, new KnownDate(new(1970, 6, 1), DatePrecision.Month)));
    }

    [Theory]
    [InlineData("2005", "is after Sue Small died")]
    [InlineData("1949", "is before Sue Small was born")]
    [InlineData("2999", "future")]
    public async Task AnImpossibleDate_BlocksTheSave(string typed, string message)
    {
        var cut = Render();
        await ChangeAsync(Box(cut, "Sue Small"), typed);
        await ClickAsync(cut.FindAll("button").First(b => b.TextContent.Trim() == "Save"));

        _submitted.Should().BeEmpty();
        cut.Find(".ft-plausibility-errors").TextContent.Should().Contain(message);
    }

    [Fact]
    public async Task SomethingUnreadable_BlocksTheSave()
    {
        var cut = Render();
        await ChangeAsync(Box(cut, "Ann Ames"), "a Tuesday");
        await ClickAsync(cut.FindAll("button").First(b => b.TextContent.Trim() == "Save"));

        _submitted.Should().BeEmpty();
    }

    private sealed class Recorder : IRelationshipService
    {
        public List<(Guid Spouse, KnownDate? On)> Set { get; } = [];

        public Task<ServiceResponse> SetMarriageDateAsync(Guid personId, Guid spouseId, KnownDate? married, CancellationToken ct = default)
        {
            Set.Add((spouseId, married));
            return Task.FromResult(ServiceResponse.Ok());
        }

        public Task<ServiceResponse<List<RelationshipDto>>> GetAllAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<List<RelationshipDto>>> GetForPersonAsync(Guid personId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<RelationshipDto>> CreateAsync(RelationshipUpsertDto dto, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<RelationshipDto>> UpdateAsync(Guid id, RelationshipUpsertDto request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    }
}
