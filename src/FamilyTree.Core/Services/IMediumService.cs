using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Medium;

namespace FamilyTree.Core.Services;

public interface IMediumService
{
    Task<ServiceResponse<List<MediumDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResponse<List<MediumDto>>> GetByPersonIdAsync(Guid personId, CancellationToken ct = default);
    /// <summary>One page of the family's photos, filtered and sorted.</summary>
    Task<ServiceResponse<PhotoPage>> GetPhotosAsync(PhotoQuery query, CancellationToken ct = default);
    Task<ServiceResponse<MediumDto>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResponse<MediumDto>> CreateAsync(MediumUpsertDto dto, Stream fileStream, CancellationToken ct = default);
    Task<ServiceResponse<MediumDto>> UpdateAsync(Guid id, MediumUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse<MediumDto>> SetPeopleAsync(Guid id, IReadOnlyCollection<Guid> personIds, CancellationToken ct = default);
    /// <summary>Turns, mirrors, crops or re-tones a photo. The picture as uploaded is kept.</summary>
    Task<ServiceResponse<MediumDto>> EditAsync(Guid id, PhotoEdit edit, CancellationToken ct = default);
    /// <summary>Puts an edited photo back to how it was uploaded.</summary>
    Task<ServiceResponse<MediumDto>> RevertAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default);
}
