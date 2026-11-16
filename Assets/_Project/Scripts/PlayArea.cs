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
    // How wide and how tall the play field is, measured in Unity units
    // (1 unit is roughly the size of one brick).
    public const float Width = 16f;
    public const float Height = 9f;

    // Half of the width / height. Handy because the field is centred on
    // x = 0 and y = 0, so the left wall is at -8 and the right wall at +8.
    public const float HalfWidth = Width * 0.5f;    //  8
    public const float HalfHeight = Height * 0.5f;  //  4.5

    // How thick the left, right and top walls are.
    public const float WallThickness = 0.5f;

    // The height at which the paddle floats. A negative y means "lower half
    // of the screen".
    public const float PaddleY = -3.55f;

    // The ball waits just above the paddle before it is launched.
    public const float BallRestY = PaddleY + 0.5f;

    // If the ball falls below this line it counts as lost. This is a little
    // below the bottom edge of the camera view, so the ball disappears just
    // off-screen before it is reset.
    public const float KillY = -5.4f;
}
