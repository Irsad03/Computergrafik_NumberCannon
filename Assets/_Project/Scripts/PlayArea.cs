using UnityEngine;

// Play field dimensions (single source)
public static class PlayArea
{
    // Field size in units
    public const float Width = 16f;
    public const float Height = 9f;

    // Half sizes, field centred at 0
    public const float HalfWidth = Width * 0.5f;    //  8
    public const float HalfHeight = Height * 0.5f;  //  4.5

    // Side + top wall thickness
    public const float WallThickness = 0.5f;

    // Cannon carriage centre y
    public const float PaddleY = -3.55f;

    // Parapet top (wheel bottom)
    public const float FloorY = PaddleY - 0.5f;

    // Below this: ball lost, crates removed
    public const float KillY = FloorY + 0.1f;

    // Cannonball
    public const float BallRadius = 0.26f;

    // Blender brick 2.0 x 0.9 x 1.0, scaled so 7 fit
    public const float BrickScale = 0.95f;
    public const float BrickWidth = 2.0f * BrickScale;
    public const float BrickHeight = 0.9f * BrickScale;
    public const float BrickGapX = 0.1f;
    public const float BrickGapY = 0.1f;
    public const float BrickTopY = 3.35f;
    public const int MaxColumns = 7;
}
