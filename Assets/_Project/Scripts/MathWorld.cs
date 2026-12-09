using System.Collections.Generic;

/// <summary>
/// The five math worlds of Number Cannon.
///
///   1  Sandstone Gate   2, 5 and 10 times tables
///   2  Brick Keep       3, 4 and 6 to 9 times tables
///   3  Division Docks   division, in both directions
///   4  Big Gun Bay      up to 12 × 12
///   5  Term Tower       short terms like 3 × 4 + 2
///
/// Every world has its own brick textures, so a child sees the progress:
/// from light and warm (sandstone) to dark and hot (basalt with ember veins).
///
/// brickStyles are indices into the brick material list on the LevelBuilder:
///   0 Sandstone (Irsad)   1 Brick wall (Esma)   2 Dock wood (Irsad)
///   3 Wood planks (Esma)  4 Field stone (Esma)  5 Basalt ember (Irsad)
/// </summary>
public class MathWorld
{
    public string name;
    public string subtitle;
    public int[] brickStyles;
    public int kind;
    /// <summary>Material of the bricks, for their sound: Audio/brick_burst_&lt;sound&gt;_1, _2.</summary>
    public string sound;

    public static readonly MathWorld[] All =
    {
        new MathWorld { name = "Sandstone Gate", subtitle = "2, 5 and 10 times tables", brickStyles = new[] { 0 }, kind = 0, sound = "sandstone" },
        new MathWorld { name = "Brick Keep", subtitle = "3, 4 and 6 to 9 times tables", brickStyles = new[] { 1 }, kind = 1, sound = "brick" },
        new MathWorld { name = "Division Docks", subtitle = "Division in both directions", brickStyles = new[] { 2, 3 }, kind = 2, sound = "wood" },
        new MathWorld { name = "Big Gun Bay", subtitle = "Up to 12 × 12", brickStyles = new[] { 4 }, kind = 3, sound = "fieldstone" },
        new MathWorld { name = "Term Tower", subtitle = "Short terms like 3 × 4 + 2", brickStyles = new[] { 5 }, kind = 4, sound = "basalt" },
    };

    /// <summary>Every task that may appear in this world.</summary>
    public List<MathTask> BuildPool()
    {
        List<MathTask> pool = new List<MathTask>();

        switch (kind)
        {
            case 0:
                AddTables(pool, new[] { 2, 5, 10 }, 2, 10, 1f);
                break;

            case 1:
                AddTables(pool, new[] { 3, 4, 6, 7, 8, 9 }, 2, 10, 1f);
                break;

            case 2:
                // Division: 56 ÷ 7 = 8. The results are small numbers, so
                // many different tasks share one result.
                for (int a = 2; a <= 10; a++)
                    for (int b = 2; b <= 10; b++)
                        pool.Add(new MathTask((a * b) + " ÷ " + a, b, "÷ " + a, 6f));

                // ... and the other direction, so both are practised.
                AddTables(pool, new[] { 3, 4, 6, 7, 8, 9 }, 2, 10, 1f);
                break;

            case 3:
                AddTables(pool, new[] { 11, 12 }, 2, 12, 3f);
                AddTables(pool, new[] { 6, 7, 8, 9 }, 6, 9, 1f);
                break;

            case 4:
                // Short terms: a × b + c  and  a × b - c.
                for (int a = 2; a <= 9; a++)
                {
                    for (int b = 2; b <= 9; b++)
                    {
                        for (int c = 1; c <= 9; c++)
                        {
                            pool.Add(new MathTask(a + " × " + b + " + " + c, a * b + c, "Terms +"));

                            if (a * b - c >= 2)
                                pool.Add(new MathTask(a + " × " + b + " - " + c, a * b - c, "Terms -"));
                        }
                    }
                }
                break;
        }

        return pool;
    }

    /// <summary>Adds "t × n" and "n × t" for every table t and every n in the range.</summary>
    static void AddTables(List<MathTask> pool, int[] tables, int from, int to, float weight)
    {
        foreach (int t in tables)
        {
            for (int n = from; n <= to; n++)
            {
                string label = t + "× table";
                pool.Add(new MathTask(t + " × " + n, t * n, label, weight));
                pool.Add(new MathTask(n + " × " + t, t * n, label, weight));
            }
        }
    }
}
