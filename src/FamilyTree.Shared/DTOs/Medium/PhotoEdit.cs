namespace FamilyTree.Shared.DTOs.Medium;

/// <summary>
/// Changes to a photo, applied in this order: turn, mirror, crop, then the tones. The crop is in
/// fractions (0 to 1) of the picture as it looks after turning and mirroring.
/// </summary>
public sealed record PhotoEdit
{
    /// <summary>Clockwise quarter turns, 0 to 3.</summary>
    public int QuarterTurns { get; init; }
    public bool Mirrored { get; init; }
    public double CropX { get; init; }
    public double CropY { get; init; }
    public double CropWidth { get; init; } = 1;
    public double CropHeight { get; init; } = 1;
    /// <summary>1 leaves it alone; the same scale as CSS brightness().</summary>
    public double Brightness { get; init; } = 1;
    /// <summary>1 leaves it alone; the same scale as CSS contrast().</summary>
    public double Contrast { get; init; } = 1;
    public bool BlackAndWhite { get; init; }

    public bool Crops => CropX > 0 || CropY > 0 || CropWidth < 1 || CropHeight < 1;
    public bool ChangesNothing => this == new PhotoEdit();

    // Turn and mirror act on the picture as it is seen. Turning a mirrored picture clockwise is,
    // underneath, a turn the other way before the mirroring.
    public PhotoEdit TurnRight() => this with { QuarterTurns = (QuarterTurns + (Mirrored ? 3 : 1)) % 4 };
    public PhotoEdit TurnLeft() => this with { QuarterTurns = (QuarterTurns + (Mirrored ? 1 : 3)) % 4 };
    public PhotoEdit Mirror() => this with { Mirrored = !Mirrored };
}
