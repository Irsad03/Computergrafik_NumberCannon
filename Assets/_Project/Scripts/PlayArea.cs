using UnityEngine;

/// <summary>
/// One single place that stores the size of the play field.
///
/// Every other script reads these numbers instead of hard-coding its own,
/// so if you ever want a bigger or smaller field you only change it here.
/// The values are "const", which means they can never be changed while the
/// game is running - they are fixed rules of the game world.
/// </summary>
public static class PlayArea
{
    // How wide and how tall the play field is, measured in Unity units.
    public const float Width = 16f;
    public const float Height = 9f;

    // Half of the width / height. Handy because the field is centred on
    // x = 0 and y = 0, so the left wall is at -8 and the right wall at +8.
    public const float HalfWidth = Width * 0.5f;    //  8
    public const float HalfHeight = Height * 0.5f;  //  4.5

    // How thick the left, right and top walls are.
    public const float WallThickness = 0.5f;

    // The height of the middle of the cannon carriage. A negative y means
    // "lower half of the screen".
    public const float PaddleY = -3.55f;

    // The top of the parapet the cannon rolls on (bottom of its wheels).
    public const float FloorY = PaddleY - 0.5f;

    // If the ball falls below this line it counts as lost: as soon as it
    // touches the top of the parapet next to the cannon. (The tilted 3D
    // camera looks onto the parapet, so the ball must not sink into it.)
    // Falling crates disappear at the same line.
    public const float KillY = FloorY + 0.1f;

    // The cannonball.
    public const float BallRadius = 0.26f;

    // The task bricks. The Blender brick is 2.0 x 0.9 x 1.0; it is used a
    // little smaller so seven of them fit next to each other.
    public const float BrickScale = 0.95f;
    public const float BrickWidth = 2.0f * BrickScale;
    public const float BrickHeight = 0.9f * BrickScale;
    public const float BrickGapX = 0.1f;
    public const float BrickGapY = 0.1f;
    public const float BrickTopY = 3.35f;
    public const int MaxColumns = 7;
}
