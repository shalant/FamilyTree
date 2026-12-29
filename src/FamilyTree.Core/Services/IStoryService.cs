using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Story;

namespace FamilyTree.Core.Services;

public interface IStoryService
{
    Task<ServiceResponse<List<StoryDto>>> GetByPersonAsync(Guid personId, CancellationToken ct = default);
    Task<ServiceResponse<List<StoryDto>>> GetAllApprovedAsync(CancellationToken ct = default);
    /// <summary>One story to read, by the same rules as the list.</summary>
    Task<ServiceResponse<StoryDto>> GetApprovedAsync(Guid id, CancellationToken ct = default);
    /// <summary>Who in the caller's family has a story to read, for the marks on the tree.</summary>
    Task<ServiceResponse<List<Guid>>> GetPersonIdsWithStoriesAsync(CancellationToken ct = default);
    Task<ServiceResponse<List<StoryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ServiceResponse<StoryDto>> CreateAsync(StoryUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse<StoryDto>> UpdateAsync(Guid id, StoryUpsertDto dto, CancellationToken ct = default);
    Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResponse<List<StoryDto>>> GetUnlinkedAsync(CancellationToken ct = default);
    Task<ServiceResponse<List<StoryDto>>> GetByAuthorEmailAsync(string email, CancellationToken ct = default);

    /// <summary>
    /// Finds the most recent anonymous invite-response story (never a self-authored one)
    /// that is still waiting for its subject to be added to the tree — used to drive the
    /// "subject-first" tree-linking flow. Returns null if there's nothing pending.
    /// </summary>
    Task<ServiceResponse<StoryDto?>> GetPendingLinkingSubjectAsync(string email, CancellationToken ct = default);
    Task<ServiceResponse<StoryDto>> LinkToPersonAsync(Guid storyId, Guid personId, CancellationToken ct = default);
    Task<ServiceResponse<StoryDto>> ApproveAsync(Guid storyId, CancellationToken ct = default);
    Task<ServiceResponse<StoryDto>> SetHiddenAsync(Guid storyId, bool hidden, CancellationToken ct = default);
    Task<ServiceResponse> MoveAsync(Guid storyId, int direction, CancellationToken ct = default);
}
