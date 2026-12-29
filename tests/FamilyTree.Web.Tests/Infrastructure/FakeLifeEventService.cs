using FamilyTree.Core.Services;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.LifeEvent;

namespace FamilyTree.Web.Tests;

/// <summary>Holds whatever a test puts in it and records what is saved.</summary>
public class FakeLifeEventService : ILifeEventService
{
    public List<LifeEventDto> Events { get; } = [];
    public List<(Guid? Id, LifeEventUpsertDto Dto)> Saved { get; } = [];
    public List<Guid> Deleted { get; } = [];

    public Task<ServiceResponse<List<LifeEventDto>>> GetForPersonAsync(Guid personId, CancellationToken ct = default) =>
        Task.FromResult(ServiceResponse<List<LifeEventDto>>.Ok([.. Events.Where(e => e.PersonIds.Contains(personId))]));

    public Task<ServiceResponse<List<LifeEventDto>>> GetAnniversariesAsync(CancellationToken ct = default) =>
        Task.FromResult(ServiceResponse<List<LifeEventDto>>.Ok([.. Events]));

    public Task<ServiceResponse<LifeEventDto>> CreateAsync(LifeEventUpsertDto dto, CancellationToken ct = default) => Save(null, dto);
    public Task<ServiceResponse<LifeEventDto>> UpdateAsync(Guid id, LifeEventUpsertDto dto, CancellationToken ct = default) => Save(id, dto);

    private Task<ServiceResponse<LifeEventDto>> Save(Guid? id, LifeEventUpsertDto dto)
    {
        Saved.Add((id, dto));
        return Task.FromResult(ServiceResponse<LifeEventDto>.Ok(new() { Id = id ?? Guid.NewGuid() }));
    }

    public Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        Deleted.Add(id);
        return Task.FromResult(ServiceResponse.Ok());
    }
}
