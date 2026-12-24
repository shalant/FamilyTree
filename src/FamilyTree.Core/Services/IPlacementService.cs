using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Admin;

namespace FamilyTree.Core.Services;

public interface IPlacementService
{
    /// <summary>Saves how someone fits in, in their own words, for the site owner. Takes the user ID
    /// because sign-up asks before the browser is signed in. Asking again replaces what they said.</summary>
    /// <param name="subjectName">Who their story is about, or null for themselves.</param>
    Task<ServiceResponse> RequestAsync(Guid userId, Guid anchorPersonId, string words, string? subjectName = null, CancellationToken ct = default);

    /// <summary>True while the signed-in user is waiting to be placed.</summary>
    Task<ServiceResponse<bool>> AmIWaitingAsync(CancellationToken ct = default);

    /// <summary>Super-user only.</summary>
    Task<ServiceResponse<List<PlacementRequestDto>>> GetWaitingAsync(CancellationToken ct = default);

    /// <summary>Super-user only. Linking an account to a person does this by itself.</summary>
    Task<ServiceResponse> ResolveAsync(Guid id, CancellationToken ct = default);
}
