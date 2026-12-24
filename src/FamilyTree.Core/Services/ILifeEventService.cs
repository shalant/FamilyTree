using FamilyTree.Shared;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.LifeEvent;

namespace FamilyTree.Core.Services;

public interface ILifeEventService
{
    Task<ServiceResponse<List<LifeEventDto>>> GetForPersonAsync(Guid personId, CancellationToken ct = default);

    /// <summary>Events "On this day" may mention: graduations and bar or bat mitzvahs known to the day.</summary>
    Task<ServiceResponse<List<LifeEventDto>>> GetAnniversariesAsync(CancellationToken ct = default);

    Task<ServiceResponse<LifeEventDto>> CreateAsync(LifeEventUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse<LifeEventDto>> UpdateAsync(Guid id, LifeEventUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default);
}
