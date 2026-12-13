using System.Collections.Generic;
using UnityEngine;

// Builds one wall: new tasks + layout each round, 8 to 18 bricks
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

    // Bricks still standing
    public readonly List<Brick> Bricks = new List<Brick>();

    public int Remaining
    {
        get { return Bricks.Count; }
    }

    // Build wall for world + level (0-4)
    public void Build(MathWorld world, int level)
    {
        Clear();

        level = Mathf.Clamp(level, 0, rows.Length - 1);
        int rowCount = rows[level];
        int columnCount = Mathf.Min(columns[level], PlayArea.MaxColumns);

        List<MathTask> tasks = TaskGenerator.BuildWall(world, rowCount * columnCount, level);

        float pitchX = PlayArea.BrickWidth + PlayArea.BrickGapX;
        float pitchY = PlayArea.BrickHeight + PlayArea.BrickGapY;

        // Row stagger by half a brick, random per round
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

                // Centre columns at x = 0
                float x = (column - (columnCount - 1) * 0.5f) * pitchX + rowShift;
                float y = PlayArea.BrickTopY - row * pitchY;

                GameObject go = Instantiate(brickPrefab, new Vector3(x, y, 0f), Quaternion.identity, parent);
                MathTask task = tasks[taskIndex++];
                go.name = "Brick " + task.text;

                // Alternate textures per row
                int style = world.brickStyles[row % world.brickStyles.Length];
                Material material = (brickMaterials != null && style < brickMaterials.Length) ? brickMaterials[style] : null;

                Brick brick = go.GetComponent<Brick>();
                brick.Setup(task, material);
                Bricks.Add(brick);

                // Drop order: bottom row first, left to right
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

    // Called by GameManager on solve
    public void Remove(Brick brick)
    {
        Bricks.Remove(brick);
    }

    // Bricks left per result, e.g. 56 -> 2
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

    // Closest brick with this result (demo mode)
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
