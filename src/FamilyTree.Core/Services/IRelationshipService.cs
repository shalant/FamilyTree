using FamilyTree.Shared;
using FamilyTree.Shared.Dates;
using FamilyTree.Shared.DTOs;
using FamilyTree.Shared.DTOs.Relationship;

namespace FamilyTree.Core.Services;

public interface IRelationshipService
{
    Task<ServiceResponse<List<RelationshipDto>>> GetAllAsync(
        CancellationToken ct = default);

    Task<ServiceResponse<List<RelationshipDto>>> GetForPersonAsync(
        Guid personId, CancellationToken ct = default);

    Task<ServiceResponse<RelationshipDto>> CreateAsync(
        RelationshipUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse<RelationshipDto>> UpdateAsync(
        Guid id,
        RelationshipUpsertDto request,
        CancellationToken ct = default);

    /// <summary>Sets or clears when two spouses (or former spouses) married, and nothing else.</summary>
    Task<ServiceResponse> SetMarriageDateAsync(
        Guid personId, Guid spouseId, KnownDate? married, CancellationToken ct = default);

    Task<ServiceResponse> DeleteAsync(
        Guid id, CancellationToken ct = default);
}