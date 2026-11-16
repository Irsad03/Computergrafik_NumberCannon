using UnityEngine;

/// <summary>
/// One entry in the level's brick list.
///
/// A "brick type" is a prefab plus the rules for that brick. Because every
/// type has its own prefab, every type can look completely different - a
/// crate, a crystal, a book, a cake, your own Blender model.
///
/// Students: to add a new brick, make a prefab (see BLENDER_TO_UNITY.md),
/// then add one entry here in the LevelBuilder list and paint it into the
/// level grid with its number.
/// </summary>
[System.Serializable]
public class BrickType
{
    [Tooltip("Name for you, shown in the Inspector. Not used by the game.")]
    public string label = "Brick";

    [Tooltip("The prefab that gets spawned for this brick type.")]
    public GameObject prefab;

    [Tooltip("How many hits this brick survives before it breaks.")]
    public int hitPoints = 1;

    [Tooltip("Points awarded when this brick breaks. Usually hitPoints * 10.")]
    public int points = 10;
}
