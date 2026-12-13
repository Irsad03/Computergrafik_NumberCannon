using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the fortress wall of one level.
///
/// Every round creates NEW tasks and a new layout, so children cannot
/// memorise positions - they have to calculate. The tasks come from the
/// TaskGenerator (which guarantees that every result is on at least two
/// bricks), the look comes from the world (sandstone, wood, basalt ...).
///
/// The five walls of a world grow from 8 to 18 bricks:
///
///     wall 1:  2 rows x 4      wall 4:  3 rows x 5
///     wall 2:  2 rows x 5      wall 5:  3 rows x 6
///     wall 3:  3 rows x 4
/// </summary>
public class LevelBuilder : MonoBehaviour
{
    [Header("Bricks")]
    [Tooltip("The brick prefab (Blender model with plaque).")]
    public GameObject brickPrefab;

    [Tooltip("The six brick textures: Sandstone, Brick wall, Dock wood, Wood planks, Field stone, Basalt ember.")]
    public Material[] brickMaterials;

    [Tooltip("Empty GameObject that keeps the spawned bricks tidy in the Hierarchy.")]
    public Transform brickParent;

    [Header("Layout per wall")]
    public int[] rows = { 2, 2, 3, 3, 3 };
    public int[] columns = { 4, 5, 4, 5, 6 };

    [Header("Build-up (Blender clip \"Drop\")")]
    [Tooltip("Seconds between two rows. The bottom row falls first.")]
    public float dropRowDelay = 0.3f;

    [Tooltip("Seconds between two bricks of a row, from left to right.")]
    public float dropColumnDelay = 0.075f;

    /// <summary>Every brick that is still standing.</summary>
    public readonly List<Brick> Bricks = new List<Brick>();

    public int Remaining
    {
        get { return Bricks.Count; }
    }

    /// <summary>Creates the wall for a world and a wall number (0 - 4).</summary>
    public void Build(MathWorld world, int level)
    {
        Clear();

        level = Mathf.Clamp(level, 0, rows.Length - 1);
        int rowCount = rows[level];
        int columnCount = Mathf.Min(columns[level], PlayArea.MaxColumns);

        List<MathTask> tasks = TaskGenerator.BuildWall(world, rowCount * columnCount, level);

        float pitchX = PlayArea.BrickWidth + PlayArea.BrickGapX;
        float pitchY = PlayArea.BrickHeight + PlayArea.BrickGapY;

        // Every second row may be shifted by half a brick, like real masonry.
        // The direction changes from round to round.
        float stagger = 0f;
        if (columnCount < PlayArea.MaxColumns)
            stagger = Random.Range(-1, 2) * pitchX * 0.5f;   // -half, 0 or +half

        Transform parent = brickParent != null ? brickParent : transform;
        int taskIndex = 0;

        for (int row = 0; row < rowCount; row++)
        {
            float rowShift = (row % 2 == 1) ? stagger : 0f;

            for (int column = 0; column < columnCount; column++)
            {
                if (taskIndex >= tasks.Count)
                    break;

                // Centre the columns around x = 0.
                float x = (column - (columnCount - 1) * 0.5f) * pitchX + rowShift;
                float y = PlayArea.BrickTopY - row * pitchY;

                GameObject go = Instantiate(brickPrefab, new Vector3(x, y, 0f), Quaternion.identity, parent);
                MathTask task = tasks[taskIndex++];
                go.name = "Brick " + task.text;

                // Worlds with two textures alternate them row by row.
                int style = world.brickStyles[row % world.brickStyles.Length];
                Material material = (brickMaterials != null && style < brickMaterials.Length) ? brickMaterials[style] : null;

                Brick brick = go.GetComponent<Brick>();
                brick.Setup(task, material);
                Bricks.Add(brick);

                // The wall builds itself like masonry: bottom row first, left to right.
                brick.DropIn((rowCount - 1 - row) * dropRowDelay + column * dropColumnDelay);
            }
        }
    }

    public void Clear()
    {
        foreach (Brick brick in Bricks)
            if (brick != null)
                Destroy(brick.gameObject);

        Bricks.Clear();
    }

    /// <summary>Called by the GameManager when a brick was solved.</summary>
    public void Remove(Brick brick)
    {
        Bricks.Remove(brick);
    }

    /// <summary>How many bricks are left for every result: 56 -> 2, 54 -> 1 ...</summary>
    public Dictionary<int, int> ResultCounts()
    {
        Dictionary<int, int> counts = new Dictionary<int, int>();

        foreach (Brick brick in Bricks)
        {
            if (brick == null)
                continue;

            counts.TryGetValue(brick.Task.result, out int n);
            counts[brick.Task.result] = n + 1;
        }

        return counts;
    }

    /// <summary>The brick closest to "from" whose task gives "number". Used by the demo mode.</summary>
    public Brick FindMatching(int number, Vector3 from)
    {
        Brick best = null;
        float bestDistance = float.MaxValue;

        foreach (Brick brick in Bricks)
        {
            if (brick == null || brick.Task.result != number)
                continue;

            float d = (brick.transform.position - from).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = brick;
            }
        }

        return best;
    }
}
