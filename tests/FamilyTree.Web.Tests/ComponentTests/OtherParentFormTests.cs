using Bunit;
using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Person;
using FamilyTree.Shared.DTOs.Relationship;
using FamilyTree.Shared.Dates;
using FamilyTree.Web.Modules.Components;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using Xunit;

namespace FamilyTree.Web.Tests.ComponentTests;

// "Is also their child" on a parent's form (2026-12-24).
public class OtherParentFormTests : ComponentTestBase
{
    private readonly Recorder _links = new();
    private static readonly PersonDto Tom = new() { Id = Guid.NewGuid(), FirstName = "Tom", LastName = "Bloom" };

    public OtherParentFormTests()
    {
        Services.AddSingleton<IMediumService>(new NoPhotosMediumService());
        Services.AddSingleton<IRelationshipService>(_links);
        RenderComponent<MudPopoverProvider>();
    }

    private async Task<IRenderedComponent<PersonForm>> WithChildAsync(PersonDto child)
    {
        var cut = RenderComponent<PersonForm>(p => p
            .Add(f => f.Initial, new PersonUpsertDto { FirstName = "Clara", LastName = "Bloom", SpouseIds = [Tom.Id] })
            .Add(f => f.AllPeople, [Tom, child]));
        var picker = cut.FindComponents<PersonPicker>().Single(p => p.Instance.Label == "Children");
        await cut.InvokeAsync(() => picker.Instance.OnPicked.InvokeAsync(child));
        cut.Render();
        return cut;
    }

    [Fact]
    public async Task NothingIsLinkedUnlessTicked()
    {
        var cut = await WithChildAsync(new() { Id = Guid.NewGuid(), FirstName = "Noah", LastName = "Bloom" });

        (await cut.Instance.SaveOtherParentsAsync()).Should().BeEmpty();
        _links.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task ATick_LinksThePartnerAsParent()
    {
        var noah = new PersonDto { Id = Guid.NewGuid(), FirstName = "Noah", LastName = "Bloom" };
        var cut = await WithChildAsync(noah);

        await cut.InvokeAsync(() => OtherParentBoxes(cut).Single().Instance.ValueChanged.InvokeAsync(true));
        await cut.InvokeAsync(() => cut.Instance.SaveOtherParentsAsync());

        _links.Created.Should().ContainSingle().Which.Should().Match<RelationshipUpsertDto>(
            r => r.PersonAId == Tom.Id && r.PersonBId == noah.Id && r.Type == Shared.Enums.RelationshipType.Parent);
    }

    [Fact]
    public async Task AChildWithAnotherParent_IsNotOffered()
    {
        var cut = await WithChildAsync(new() { Id = Guid.NewGuid(), FirstName = "Ida", LastName = "Bloom", ParentIds = [Guid.NewGuid()] });

        OtherParentBoxes(cut).Should().BeEmpty();
    }

    private sealed class Recorder : IRelationshipService
    {
        public List<RelationshipUpsertDto> Created { get; } = [];

        public Task<ServiceResponse<RelationshipDto>> CreateAsync(RelationshipUpsertDto dto, CancellationToken ct = default)
        {
            Created.Add(dto);
            return Task.FromResult(ServiceResponse<RelationshipDto>.Ok(new RelationshipDto()));
        }

        public Task<ServiceResponse> SetMarriageDateAsync(Guid personId, Guid spouseId, KnownDate? married, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<List<RelationshipDto>>> GetAllAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<List<RelationshipDto>>> GetForPersonAsync(Guid personId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse<RelationshipDto>> UpdateAsync(Guid id, RelationshipUpsertDto request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
    }

    // Not the "Has died" box, which the form also has.
    private static IEnumerable<IRenderedComponent<MudCheckBox<bool>>> OtherParentBoxes(IRenderedFragment cut) =>
        cut.FindComponents<MudCheckBox<bool>>().Where(b => b.Instance.Label?.Contains("is also") == true);
}
