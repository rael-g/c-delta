using CDelta.Ir;

namespace CDelta.Core;

internal sealed record Loop(int Header, HashSet<int> Blocks);

internal static class LoopForest
{
    public static List<Loop> Find(Body body)
    {
        List<int> order = ReversePostorder(body);
        var predecessors = new List<int>[body.Blocks.Count];
        for (int i = 0; i < predecessors.Length; i++)
        {
            predecessors[i] = [];
        }

        foreach (int block in order)
        {
            foreach (BlockId target in Successors(body, block))
            {
                predecessors[target.Index].Add(block);
            }
        }

        Dictionary<int, HashSet<int>> dominators = Dominators(order, predecessors);
        var loops = new Dictionary<int, HashSet<int>>();
        foreach (int block in order)
        {
            foreach (BlockId target in Successors(body, block))
            {
                if (!dominators[block].Contains(target.Index))
                {
                    continue;
                }

                if (!loops.TryGetValue(target.Index, out HashSet<int>? members))
                {
                    members = [target.Index];
                    loops.Add(target.Index, members);
                }

                var pending = new Stack<int>();
                pending.Push(block);
                while (pending.Count > 0)
                {
                    int next = pending.Pop();
                    if (members.Add(next))
                    {
                        predecessors[next].ForEach(pending.Push);
                    }
                }
            }
        }

        return [.. loops.Select(pair => new Loop(pair.Key, pair.Value)).OrderByDescending(loop => loop.Blocks.Count).ThenBy(loop => loop.Header)];
    }

    private static IEnumerable<BlockId> Successors(Body body, int block) =>
        body.Blocks[block].Terminator is { } terminator ? Folding.Targets(body, terminator) : [];

    private static List<int> ReversePostorder(Body body)
    {
        var seen = new HashSet<int> { 0 };
        var order = new List<int>();
        var pending = new Stack<(int Block, IEnumerator<BlockId> Next)>();
        pending.Push((0, Successors(body, 0).GetEnumerator()));
        while (pending.Count > 0)
        {
            (int block, IEnumerator<BlockId> next) = pending.Peek();
            if (!next.MoveNext())
            {
                pending.Pop();
                order.Add(block);
            }
            else if (seen.Add(next.Current.Index))
            {
                pending.Push((next.Current.Index, Successors(body, next.Current.Index).GetEnumerator()));
            }
        }

        order.Reverse();
        return order;
    }

    private static Dictionary<int, HashSet<int>> Dominators(List<int> order, List<int>[] predecessors)
    {
        var dominators = order.ToDictionary(block => block, block => block == 0 ? [0] : new HashSet<int>(order));
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (int block in order.Skip(1))
            {
                var meet = new HashSet<int>(order);
                predecessors[block].ForEach(previous => meet.IntersectWith(dominators[previous]));
                meet.Add(block);
                if (!meet.SetEquals(dominators[block]))
                {
                    dominators[block] = meet;
                    changed = true;
                }
            }
        }

        return dominators;
    }
}
