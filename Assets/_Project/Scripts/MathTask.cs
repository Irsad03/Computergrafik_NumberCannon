using System.Collections.Generic;
using UnityEngine;

// Task on a brick, e.g. "7 × 8"
public class MathTask
{
    public string text;
    public int result;         // number that breaks the brick
    public string fact;        // "7 × 8 = 56", shown after a hit
    public string table;       // label for teacher report
    public float weight = 1f;  // frequency in its world

    public MathTask(string text, int result, string table, float weight = 1f)
    {
        this.text = text;
        this.result = result;
        this.fact = text + " = " + result;
        this.table = table;
        this.weight = weight;
    }
}

// Builds a wall's tasks: each result on 2+ bricks, missed tasks more often
public static class TaskGenerator
{
    // level: wall 0-4, only used by plus/minus worlds
    public static List<MathTask> BuildWall(MathWorld world, int count, int level = -1)
    {
        // 1. Group tasks by result
        Dictionary<int, List<MathTask>> groups = new Dictionary<int, List<MathTask>>();
        foreach (MathTask task in world.BuildPool(level))
        {
            if (!groups.TryGetValue(task.result, out List<MathTask> list))
            {
                list = new List<MathTask>();
                groups.Add(task.result, list);
            }

            // No duplicate text per group
            if (!list.Exists(t => t.text == task.text))
                list.Add(task);
        }

        // 2. Only groups with 2+ tasks
        List<List<MathTask>> usable = new List<List<MathTask>>();
        foreach (List<MathTask> list in groups.Values)
            if (list.Count >= 2)
                usable.Add(list);

        List<MathTask> wall = new List<MathTask>();
        int safety = 0;

        while (wall.Count < count && usable.Count > 0 && safety++ < 500)
        {
            int missing = count - wall.Count;

            // Odd brick count: one group of three
            int take = (missing == 3 || missing == 1) ? 3 : 2;

            List<MathTask> group = PickGroup(usable, take);
            if (group == null)
            {
                take = 2;
                group = PickGroup(usable, take);
            }

            if (group == null)
                break;

            usable.Remove(group);

            Shuffle(group);
            // Missed tasks first
            group.Sort((a, b) => TeacherLog.MissCount(b.text).CompareTo(TeacherLog.MissCount(a.text)));

            for (int i = 0; i < take && i < group.Count && wall.Count < count; i++)
                wall.Add(group[i]);
        }

        Shuffle(wall);
        return wall;
    }

    // Weighted random group
    static List<MathTask> PickGroup(List<List<MathTask>> groups, int minSize)
    {
        float total = 0f;
        foreach (List<MathTask> g in groups)
            if (g.Count >= minSize)
                total += GroupWeight(g);

        if (total <= 0f)
            return null;

        float roll = Random.value * total;
        foreach (List<MathTask> g in groups)
        {
            if (g.Count < minSize)
                continue;

            roll -= GroupWeight(g);
            if (roll <= 0f)
                return g;
        }

        return groups[groups.Count - 1];
    }

    static float GroupWeight(List<MathTask> group)
    {
        float weight = 0f;
        int misses = 0;

        foreach (MathTask t in group)
        {
            weight = Mathf.Max(weight, t.weight);
            misses += TeacherLog.MissCount(t.text);
        }

        // Missed tasks come back more often
        return weight * (1f + Mathf.Min(misses, 4));
    }

    public static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }
}
