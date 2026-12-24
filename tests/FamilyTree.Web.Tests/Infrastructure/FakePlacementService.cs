using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Admin;

namespace FamilyTree.Web.Tests;

public class FakePlacementService : IPlacementService
{
    public List<(Guid User, Guid Anchor, string Words, string? Subject)> Asked { get; } = [];
    public List<PlacementRequestDto> Waiting { get; } = [];

    public Task<ServiceResponse> RequestAsync(Guid userId, Guid anchorPersonId, string words, string? subjectName = null, CancellationToken ct = default)
    {
        Asked.Add((userId, anchorPersonId, words, subjectName));
        return Task.FromResult(ServiceResponse.Ok());
    }

    public Task<ServiceResponse<bool>> AmIWaitingAsync(CancellationToken ct = default) => Task.FromResult(ServiceResponse<bool>.Ok(false));
    public Task<ServiceResponse<List<PlacementRequestDto>>> GetWaitingAsync(CancellationToken ct = default) =>
        Task.FromResult(ServiceResponse<List<PlacementRequestDto>>.Ok([.. Waiting]));

    public Task<ServiceResponse> ResolveAsync(Guid id, CancellationToken ct = default)
    {
        Waiting.RemoveAll(w => w.Id == id);
        return Task.FromResult(ServiceResponse.Ok());
    }
}
