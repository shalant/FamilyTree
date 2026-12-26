namespace FamilyTree.Shared.DTOs.Medium;

/// <summary>Which photos to show, one page at a time: a family may have thousands.</summary>
public sealed record PhotoQuery
{
    public Guid? PersonId { get; init; }
    /// <summary>Words that must each appear in the caption or in the name of someone in the photo.</summary>
    public string? Search { get; init; }
    public bool WithoutCaption { get; init; }
    public bool OldestFirst { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 48;
}

public sealed record PhotoPage(List<MediumDto> Items, int Total);
