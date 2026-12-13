using System.Collections.Generic;

/// <summary>
/// The math worlds of Number Cannon.
///
///   1  Sandstone Gate   2, 5 and 10 times tables
///   2  Brick Keep       3, 4 and 6 to 9 times tables
///   3  Division Docks   division, in both directions
///   4  Big Gun Bay      up to 12 × 12
///   5  Term Tower       short terms like 3 × 4 + 2
///
///   6  Plus Palisade    addition up to 100
///   7  Minus Mine       subtraction up to 100
///   8  Mixed Citadel    plus and minus mixed, up to 100
///
/// Worlds 6 to 8 are an own path for adding and subtracting: Plus Palisade
/// is open from the start (like Sandstone Gate), the two after it open with
/// 10 stars in the world before. They were added at the END of the list, so
/// the stars, best scores and teacher logs of worlds 1 to 5 keep their index.
///
/// In these three worlds the walls get harder one by one (see AddPlusMinus):
///   wall 1  up to 20
///   wall 2  whole tens            (30 + 40, 54 + 20, 70 - 30)
///   wall 3  no carrying           (34 + 25, 59 - 25)
///   wall 4  carrying / borrowing  (38 + 27, 65 - 27)
///   wall 5  everything mixed
/// No result is ever below 1 and no number is above 100.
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
    /// <summary>Open without stars from another world (the first world of a path).</summary>
    public bool openFromStart;

    /// <summary>True for the worlds 6 to 8 (adding and subtracting up to 100).</summary>
    public bool IsPlusMinus
    {
        get { return kind >= 5; }
    }

    public static readonly MathWorld[] All =
    {
        new MathWorld { name = "Sandstone Gate", subtitle = "2, 5 and 10 times tables", brickStyles = new[] { 0 }, kind = 0, sound = "sandstone" },
        new MathWorld { name = "Brick Keep", subtitle = "3, 4 and 6 to 9 times tables", brickStyles = new[] { 1 }, kind = 1, sound = "brick" },
        new MathWorld { name = "Division Docks", subtitle = "Division in both directions", brickStyles = new[] { 2, 3 }, kind = 2, sound = "wood" },
        new MathWorld { name = "Big Gun Bay", subtitle = "Up to 12 × 12", brickStyles = new[] { 4 }, kind = 3, sound = "fieldstone" },
        new MathWorld { name = "Term Tower", subtitle = "Short terms like 3 × 4 + 2", brickStyles = new[] { 5 }, kind = 4, sound = "basalt" },

        // Adding and subtracting up to 100 - an own path, open from the start.
        new MathWorld { name = "Plus Palisade", subtitle = "Addition up to 100", brickStyles = new[] { 3 }, kind = 5, sound = "wood", openFromStart = true },
        new MathWorld { name = "Minus Mine", subtitle = "Subtraction up to 100", brickStyles = new[] { 4, 5 }, kind = 6, sound = "fieldstone" },
        new MathWorld { name = "Mixed Citadel", subtitle = "Plus and minus up to 100", brickStyles = new[] { 0, 1 }, kind = 7, sound = "brick" },
    };

    /// <summary>
    /// Every task that may appear in this world. level is the wall (0 - 4);
    /// only the plus / minus worlds use it, -1 means "everything".
    /// </summary>
    public List<MathTask> BuildPool(int level = -1)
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

            case 5:
                AddPlusMinus(pool, level, true, false);
                break;

            case 6:
                AddPlusMinus(pool, level, false, true);
                break;

            case 7:
                AddPlusMinus(pool, level, true, true);
                break;
        }

        return pool;
    }

    // ---- adding and subtracting up to 100 ---------------------------------

    const int Within20 = 0, WholeTens = 1, NoCarry = 2, Carry = 3;

    static readonly string[] PlusLabels = { "+ up to 20", "+ whole tens", "+ no carrying", "+ carrying" };
    static readonly string[] MinusLabels = { "- up to 20", "- whole tens", "- no borrowing", "- borrowing" };

    /// <summary>How often each kind appears on wall 5, where everything is mixed.</summary>
    static readonly float[] MixedWeights = { 0.5f, 1f, 1f, 2f };

    /// <summary>
    /// The pools up to 100 have thousands of tasks; a wall needs at most 18.
    /// A random part of each kind is enough (and keeps building the wall fast).
    /// Tasks the child got wrong before are always kept, so they come back.
    /// </summary>
    const int MaxPerKind = 300;

    /// <summary>
    /// Adds the plus and / or minus tasks for one wall.
    ///
    /// Every task is made from an addition a + b = s (a, b at least 1, s at
    /// most 100). The subtraction is the same fact backwards: s - b = a. So a
    /// result is never below 1 and no number is above 100, and "carrying" in
    /// a + b is exactly "borrowing" in s - b.
    /// </summary>
    static void AddPlusMinus(List<MathTask> pool, int level, bool plus, bool minus)
    {
        int[] kinds;
        switch (level)
        {
            case 0: kinds = new[] { Within20 }; break;
            case 1: kinds = new[] { WholeTens }; break;
            case 2: kinds = new[] { NoCarry }; break;
            case 3: kinds = new[] { Carry }; break;
            default: kinds = new[] { Within20, WholeTens, NoCarry, Carry }; break;
        }

        bool mixedWall = kinds.Length > 1;

        foreach (int kind in kinds)
        {
            float weight = mixedWall ? MixedWeights[kind] : 1f;
            List<int[]> facts = Additions(kind);

            if (plus)
            {
                List<MathTask> tasks = new List<MathTask>();
                foreach (int[] f in facts)
                    tasks.Add(new MathTask(f[0] + " + " + f[1], f[0] + f[1], PlusLabels[kind], weight));
                AddSample(pool, tasks, MaxPerKind);
            }

            if (minus)
            {
                List<MathTask> tasks = new List<MathTask>();
                foreach (int[] f in facts)
                    tasks.Add(new MathTask((f[0] + f[1]) + " - " + f[1], f[0], MinusLabels[kind], weight));
                AddSample(pool, tasks, MaxPerKind);
            }
        }
    }

    /// <summary>All additions a + b of one kind, as {a, b}. Both orders are in the list.</summary>
    static List<int[]> Additions(int kind)
    {
        List<int[]> list = new List<int[]>();

        for (int a = 1; a <= 99; a++)
        {
            for (int b = 1; a + b <= 100; b++)
            {
                if (KindOf(a, b) == kind)
                    list.Add(new[] { a, b });
            }
        }

        return list;
    }

    /// <summary>Which kind of task a + b is, or -1 when it is too easy for every wall (like 1 + 1).</summary>
    static int KindOf(int a, int b)
    {
        int sum = a + b;

        // up to 20: both numbers at least 2 ("1 + 1" and "5 - 1" are too easy)
        if (sum <= 20)
            return (a >= 2 && b >= 2) ? Within20 : -1;

        bool aTens = a % 10 == 0, bTens = b % 10 == 0;

        // whole tens: 30 + 40, 54 + 20, 20 + 54   (in minus: 70 - 30, 74 - 20, 74 - 54)
        if (aTens || bTens)
            return WholeTens;

        // carrying: the ones make a new ten   (38 + 27, 37 + 5   /   65 - 27, 42 - 5)
        if (a % 10 + b % 10 >= 10)
            return Carry;

        // no carrying: 34 + 25, 34 + 5   (59 - 25, 39 - 5)
        return NoCarry;
    }

    /// <summary>Adds at most max tasks in random order - plus every task the child missed before.</summary>
    static void AddSample(List<MathTask> pool, List<MathTask> tasks, int max)
    {
        TaskGenerator.Shuffle(tasks);

        for (int i = 0; i < tasks.Count; i++)
            if (i < max || TeacherLog.MissCount(tasks[i].text) > 0)
                pool.Add(tasks[i]);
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
