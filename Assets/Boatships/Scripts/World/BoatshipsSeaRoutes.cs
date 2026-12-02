using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Sea lanes for the globe world. Open water is a grid of nodes 45 m apart. For each destination a flow field
    /// (one Dijkstra pass from the goal) gives every node its next step home. A ship steers for the furthest node along
    /// that path it can see in a straight line, so it rounds capes and threads straits instead of sliding along a coast
    /// that stands between it and its goal. Fields are cached per destination and built at most a few per frame.</summary>
    public sealed class BoatshipsSeaRoutes
    {
        /// <summary>Distance between neighbouring nodes, in metres.</summary>
        public const float Spacing = 45f;
        private const int MaxFields = 24;
        private const int MaxWalk = 48;
        private const byte Unreached = 255;
        private const byte AtGoal = 254;
        private static readonly int[] DX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] DY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        private readonly int size;
        private readonly float origin;
        private readonly bool[] open;
        private readonly int[] component;
        private readonly int[] cost;
        private readonly int[] queue;
        private int ocean;
        private long[] heap = new long[4096];
        private int heapCount;
        private readonly List<Field> fields = new List<Field>();
        private readonly Dictionary<long, Vector2> waypoints = new Dictionary<long, Vector2>();
        private int clock;
        private int budgetFrame = -1;
        private int builtThisFrame;

        private sealed class Field
        {
            public int Goal;
            public byte[] Toward;
            public int Used;
        }

        /// <summary>How many new flow fields may be built in one frame (each costs a few milliseconds); routes that
        /// would need another fall back to sailing straight for the goal until the next frame.</summary>
        public int FieldsPerFrame { get; set; } = 1;
        /// <summary>Nodes per side.</summary>
        public int Size => size;

        /// <param name="halfExtent">Half the world's side, in metres.</param>
        /// <param name="water">True where a ship may sail through the node centred on (x, z).</param>
        public BoatshipsSeaRoutes(float halfExtent, Func<float, float, bool> water)
        {
            size = Mathf.CeilToInt(halfExtent * 2f / Spacing);
            origin = -size * Spacing * 0.5f + Spacing * 0.5f;
            open = new bool[size * size];
            component = new int[open.Length];
            cost = new int[open.Length];
            queue = new int[open.Length];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
                open[j * size + i] = water(origin + i * Spacing, origin + j * Spacing);
            LabelSeas();
        }

        /// <summary>Closes every node within <paramref name="radius"/> of a point (an island). Call
        /// <see cref="LabelSeas"/> once all are closed.</summary>
        public void Block(Vector2 centre, float radius)
        {
            int reach = Mathf.CeilToInt(radius / Spacing) + 1;
            Vector2Int middle = NodeOf(centre);
            for (int j = middle.y - reach; j <= middle.y + reach; j++)
            for (int i = middle.x - reach; i <= middle.x + reach; i++)
            {
                if (i < 0 || j < 0 || i >= size || j >= size) continue;
                Vector2 node = new Vector2(origin + i * Spacing, origin + j * Spacing);
                if ((node - centre).sqrMagnitude <= radius * radius) open[j * size + i] = false;
            }
            fields.Clear();
            waypoints.Clear();
        }

        /// <summary>Numbers each body of water; the largest is the world ocean (lakes and closed bays are not).</summary>
        public void LabelSeas()
        {
            Array.Clear(component, 0, component.Length);
            int label = 0, biggest = 0;
            for (int startIndex = 0; startIndex < open.Length; startIndex++)
            {
                if (!open[startIndex] || component[startIndex] != 0) continue;
                label++;
                int head = 0, tail = 0, count = 0;
                queue[tail++] = startIndex;
                component[startIndex] = label;
                while (head < tail)
                {
                    int node = queue[head++];
                    count++;
                    for (int d = 0; d < 8; d++)
                    {
                        int next = Step(node, d);
                        if (next < 0 || component[next] != 0) continue;
                        component[next] = label;
                        queue[tail++] = next;
                    }
                }
                if (count > biggest) { biggest = count; ocean = label; }
            }
        }

        /// <summary>True when the point lies on a node of the world ocean.</summary>
        public bool IsOpenSea(Vector2 point)
        {
            Vector2Int node = NodeOf(point);
            if (!Inside(node)) return false;
            int index = node.y * size + node.x;
            return open[index] && component[index] == ocean;
        }

        /// <summary>True when a ship could sail from one point to the other (both reach the same body of water).</summary>
        public bool SameSea(Vector2 a, Vector2 b)
        {
            int from = NearestOpen(NodeOf(a), 2), to = NearestOpen(NodeOf(b), 3);
            return from >= 0 && to >= 0 && component[from] == component[to];
        }

        /// <summary>Where a ship at <paramref name="from"/> should steer next to reach <paramref name="goal"/>: the goal
        /// itself when nothing stands between them, otherwise the furthest visible point along the sea lane.</summary>
        public Vector2 RouteGoal(Vector2 from, Vector2 goal)
        {
            if (Clear(from, goal)) return goal;
            int start = NearestOpen(NodeOf(from), 2);
            Vector2Int goalNode = NodeOf(goal);
            if (start < 0 || !Inside(ClampNode(goalNode))) return goal;
            goalNode = ClampNode(goalNode);
            int target = goalNode.y * size + goalNode.x;
            long key = (long)start * open.Length + target;
            if (waypoints.TryGetValue(key, out Vector2 cached)) return cached;
            Field field = FieldFor(target);
            if (field == null || field.Toward[start] == Unreached) return goal;
            Vector2 best = goal;
            int node = start;
            for (int step = 0; step < MaxWalk; step++)
            {
                byte direction = field.Toward[node];
                if (direction == AtGoal) { best = goal; break; }
                node = Step(node, direction);
                if (node < 0) break;
                Vector2 centre = Centre(node);
                if (step > 0 && !Clear(from, centre)) break;
                best = centre;
            }
            if (waypoints.Count > 8192) waypoints.Clear();
            waypoints[key] = best;
            return best;
        }

        /// <summary>True when the straight line between two points crosses only open water (ignoring the stretches next
        /// to either end, where a ship hugs a coast or a harbour sits on land).</summary>
        public bool Clear(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            const float ends = 40f;
            if (length <= ends * 2f) return true;
            Vector2 direction = delta / length;
            for (float t = ends; t < length - ends; t += Spacing * 0.5f)
            {
                Vector2Int node = NodeOf(a + direction * t);
                if (!Inside(node) || !open[node.y * size + node.x]) return false;
            }
            return true;
        }

        private Field FieldFor(int goal)
        {
            foreach (Field cached in fields)
                if (cached.Goal == goal) { cached.Used = ++clock; return cached; }
            if (Time.frameCount != budgetFrame) { budgetFrame = Time.frameCount; builtThisFrame = 0; }
            if (builtThisFrame >= FieldsPerFrame) return null;
            builtThisFrame++;
            Field field;
            if (fields.Count < MaxFields) { field = new Field { Toward = new byte[open.Length] }; fields.Add(field); }
            else
            {
                field = fields[0];
                foreach (Field candidate in fields) if (candidate.Used < field.Used) field = candidate;
            }
            field.Goal = goal;
            field.Used = ++clock;
            Build(field);
            return field;
        }

        /// <summary>Dijkstra outward from the open nodes around the goal (the goal itself may be ashore, e.g. a harbour).</summary>
        private void Build(Field field)
        {
            byte[] toward = field.Toward;
            for (int i = 0; i < toward.Length; i++) { toward[i] = Unreached; cost[i] = int.MaxValue; }
            heapCount = 0;
            int gx = field.Goal % size, gy = field.Goal / size;
            for (int j = gy - 3; j <= gy + 3; j++)
            for (int i = gx - 3; i <= gx + 3; i++)
            {
                if (i < 0 || j < 0 || i >= size || j >= size || !open[j * size + i]) continue;
                int index = j * size + i;
                int start = Mathf.RoundToInt(Mathf.Sqrt((i - gx) * (i - gx) + (j - gy) * (j - gy)) * 10f);
                cost[index] = start;
                toward[index] = AtGoal;
                Push(start, index);
            }
            while (heapCount > 0)
            {
                long top = Pop();
                int node = (int)(top & 0xFFFFFFFF), reached = (int)(top >> 32);
                if (reached > cost[node]) continue;
                for (int d = 0; d < 8; d++)
                {
                    int next = Step(node, d);
                    if (next < 0) continue;
                    int through = reached + ((d & 1) == 0 ? 10 : 14);
                    if (through >= cost[next]) continue;
                    cost[next] = through;
                    toward[next] = (byte)((d + 4) & 7);
                    Push(through, next);
                }
            }
        }

        /// <summary>The neighbour in direction <paramref name="d"/> if a ship can sail there (diagonals only when both
        /// sides are open, so lanes never cut a corner of land), otherwise −1.</summary>
        private int Step(int node, int d)
        {
            int x = node % size + DX[d], y = node / size + DY[d];
            if (x < 0 || y < 0 || x >= size || y >= size || !open[y * size + x]) return -1;
            if ((d & 1) == 1 && (!open[(node / size) * size + x] || !open[y * size + node % size])) return -1;
            return y * size + x;
        }

        private int NearestOpen(Vector2Int node, int rings)
        {
            node = ClampNode(node);
            if (open[node.y * size + node.x]) return node.y * size + node.x;
            int best = -1, bestDistance = int.MaxValue;
            for (int j = node.y - rings; j <= node.y + rings; j++)
            for (int i = node.x - rings; i <= node.x + rings; i++)
            {
                if (i < 0 || j < 0 || i >= size || j >= size || !open[j * size + i]) continue;
                int distance = (i - node.x) * (i - node.x) + (j - node.y) * (j - node.y);
                if (distance >= bestDistance) continue;
                bestDistance = distance; best = j * size + i;
            }
            return best;
        }

        private Vector2Int NodeOf(Vector2 point) =>
            new Vector2Int(Mathf.RoundToInt((point.x - origin) / Spacing), Mathf.RoundToInt((point.y - origin) / Spacing));

        private Vector2Int ClampNode(Vector2Int node) =>
            new Vector2Int(Mathf.Clamp(node.x, 0, size - 1), Mathf.Clamp(node.y, 0, size - 1));

        private bool Inside(Vector2Int node) => node.x >= 0 && node.y >= 0 && node.x < size && node.y < size;

        private Vector2 Centre(int node) => new Vector2(origin + (node % size) * Spacing, origin + (node / size) * Spacing);

        // ───────────────────────────── Binary heap of (cost, node) ─────────────────────────────

        private void Push(int priority, int node)
        {
            if (heapCount == heap.Length) Array.Resize(ref heap, heap.Length * 2);
            long item = ((long)priority << 32) | (uint)node;
            int i = heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (heap[parent] <= item) break;
                heap[i] = heap[parent];
                i = parent;
            }
            heap[i] = item;
        }

        private long Pop()
        {
            long top = heap[0];
            long last = heap[--heapCount];
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= heapCount) break;
                if (child + 1 < heapCount && heap[child + 1] < heap[child]) child++;
                if (heap[child] >= last) break;
                heap[i] = heap[child];
                i = child;
            }
            if (heapCount > 0) heap[i] = last;
            return top;
        }
    }
}
