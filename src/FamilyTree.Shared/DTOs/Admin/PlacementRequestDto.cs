namespace FamilyTree.Shared.DTOs.Admin;

public class PlacementRequestDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string? SubjectName { get; set; }
    public Guid AnchorPersonId { get; set; }
    public string AnchorName { get; set; } = "";
    public string Words { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
