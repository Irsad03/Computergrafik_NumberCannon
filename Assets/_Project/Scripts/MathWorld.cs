using System.Collections.Generic;

// 8 worlds: 1-5 times tables / division / terms, 6-8 plus/minus up to 100
public class MathWorld
{
    public string name;
    public string subtitle;
    public int[] brickStyles;  // 0 Sandstone, 1 Brick, 2 Dock wood, 3 Planks, 4 Field stone, 5 Basalt
    public int kind;
    // brick sound: Audio/brick_burst_<sound>_1, _2
    public string sound;
    // first world of a path, open without stars
    public bool openFromStart;

    // Worlds 6-8 (plus/minus)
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

        // Plus/minus path, open from start
        new MathWorld { name = "Plus Palisade", subtitle = "Addition up to 100", brickStyles = new[] { 3 }, kind = 5, sound = "wood", openFromStart = true },
        new MathWorld { name = "Minus Mine", subtitle = "Subtraction up to 100", brickStyles = new[] { 4, 5 }, kind = 6, sound = "fieldstone" },
        new MathWorld { name = "Mixed Citadel", subtitle = "Plus and minus up to 100", brickStyles = new[] { 0, 1 }, kind = 7, sound = "brick" },
    };

    // All tasks of this world; level = wall 0-4 (plus/minus only), -1 = all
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
                // Division: small results, many tasks share one
                for (int a = 2; a <= 10; a++)
                    for (int b = 2; b <= 10; b++)
                        pool.Add(new MathTask((a * b) + " ÷ " + a, b, "÷ " + a, 6f));

                // ... and reversed
                AddTables(pool, new[] { 3, 4, 6, 7, 8, 9 }, 2, 10, 1f);
                break;

            case 3:
                AddTables(pool, new[] { 11, 12 }, 2, 12, 3f);
                AddTables(pool, new[] { 6, 7, 8, 9 }, 6, 9, 1f);
                break;

            case 4:
                // Terms: a × b ± c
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

    // --- Plus / minus up to 100 ---

    const int Within20 = 0, WholeTens = 1, NoCarry = 2, Carry = 3;

    static readonly string[] PlusLabels = { "+ up to 20", "+ whole tens", "+ no carrying", "+ carrying" };
    static readonly string[] MinusLabels = { "- up to 20", "- whole tens", "- no borrowing", "- borrowing" };

    // Kind weights on wall 5 (mixed)
    static readonly float[] MixedWeights = { 0.5f, 1f, 1f, 2f };

    // Random sample per kind, missed tasks always kept
    const int MaxPerKind = 300;

    // Plus/minus tasks per wall: a + b = s and s - b = a, results 1-100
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

    // All a + b of one kind, both orders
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

    // Kind of a + b, -1 = too easy
    static int KindOf(int a, int b)
    {
        int sum = a + b;

        // Up to 20, both numbers >= 2
        if (sum <= 20)
            return (a >= 2 && b >= 2) ? Within20 : -1;

        bool aTens = a % 10 == 0, bTens = b % 10 == 0;

        // Whole tens: 30 + 40, 54 + 20
        if (aTens || bTens)
            return WholeTens;

        // Carry: 38 + 27
        if (a % 10 + b % 10 >= 10)
            return Carry;

        // No carry: 34 + 25
        return NoCarry;
    }

    // Random max tasks + all missed ones
    static void AddSample(List<MathTask> pool, List<MathTask> tasks, int max)
    {
        TaskGenerator.Shuffle(tasks);

        for (int i = 0; i < tasks.Count; i++)
            if (i < max || TeacherLog.MissCount(tasks[i].text) > 0)
                pool.Add(tasks[i]);
    }

    // "t × n" and "n × t" per table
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
