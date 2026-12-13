using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One task that is written on a brick, for example "7 × 8".
///
/// result ... the number a cannonball must carry to break the brick (56)
/// fact ..... the full sentence that is shown after a hit ("7 × 8 = 56")
/// table .... a label for the teacher report ("7× table", "÷ 7", "Terms")
/// weight ... how often this kind of task should appear in its world
/// </summary>
public class MathTask
{
    public string text;
    public int result;
    public string fact;
    public string table;
    public float weight = 1f;

    public MathTask(string text, int result, string table, float weight = 1f)
    {
        this.text = text;
        this.result = result;
        this.fact = text + " = " + result;
        this.table = table;
        this.weight = weight;
    }
}

/// <summary>
/// Builds the tasks for one wall.
///
/// The important rule from the concept: a number must never fit only one
/// brick. So tasks are always picked in GROUPS that share the same result
/// (7 × 8 and 8 × 7, or 56 ÷ 7 and 72 ÷ 9), at least two per group.
/// Tasks a child got wrong before are picked more often.
/// </summary>
public static class TaskGenerator
{
    /// <param name="level">The wall (0 - 4). Only the plus / minus worlds use it.</param>
    public static List<MathTask> BuildWall(MathWorld world, int count, int level = -1)
    {
        // 1. Sort the world's tasks into groups with the same result.
        Dictionary<int, List<MathTask>> groups = new Dictionary<int, List<MathTask>>();
        foreach (MathTask task in world.BuildPool(level))
        {
            if (!groups.TryGetValue(task.result, out List<MathTask> list))
            {
                list = new List<MathTask>();
                groups.Add(task.result, list);
            }

            // Never the same text twice in one group.
            if (!list.Exists(t => t.text == task.text))
                list.Add(task);
        }

        // 2. Only groups with at least two different tasks are fair.
        List<List<MathTask>> usable = new List<List<MathTask>>();
        foreach (List<MathTask> list in groups.Values)
            if (list.Count >= 2)
                usable.Add(list);

        List<MathTask> wall = new List<MathTask>();
        int safety = 0;

        while (wall.Count < count && usable.Count > 0 && safety++ < 500)
        {
            int missing = count - wall.Count;

            // An odd number of bricks is solved with one group of three.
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
            // Tasks that were missed before come first.
            group.Sort((a, b) => TeacherLog.MissCount(b.text).CompareTo(TeacherLog.MissCount(a.text)));

            for (int i = 0; i < take && i < group.Count && wall.Count < count; i++)
                wall.Add(group[i]);
        }

        Shuffle(wall);
        return wall;
    }

    /// <summary>Weighted random choice between the groups.</summary>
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

        // "Tasks a child misses come back more often."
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
