using UnityEngine;

namespace CheeseStorm
{
    // 앞선 틱에서 지금까지 도구가 지나간 면적을 고른다. 화면도 같은 선택기의 현재 단면을 쓴다.
    public sealed partial class StormWorld
    {
        readonly struct Stroke
        {
            public readonly Vector2 Origin, Aim;
            public Stroke(Vector2 origin, Vector2 aim) { Origin = origin; Aim = aim; }
        }

        readonly Stroke[] strokes = new Stroke[Slots];
        void BreakStroke(int slot) => strokes[slot] = default;

        void BeginStroke(int slot)
        {
            var p = Mice[slot];
            if (!p.Working || p.Residue) BreakStroke(slot);
            else if (strokes[slot].Aim == Vector2.zero) strokes[slot] = new Stroke(p.Position, p.Aim);
        }

        public sealed class Selection
        {
            // 1~255는 분배 가중치, 256은 전진한 날이 밀어낸 뒤쪽 띠다.
            internal const int Pushed = 256;
            internal readonly ushort[] Weight = new ushort[SampleCount];
            internal readonly int[] Points = new int[SampleCount];
            public int Count { get; private set; }
            public int Doors { get; private set; }
            public bool Includes(int i) => Weight[i] != 0;
            public int Point(int i) => Points[i];

            internal void Clear()
            {
                for (int i = 0; i < Count; i++) Weight[Points[i]] = 0;
                Count = Doors = 0;
            }

            internal void Add(int index, int weight)
            {
                if (weight <= Weight[index]) return;
                if (Weight[index] == 0) Points[Count++] = index;
                Weight[index] = (ushort)weight;
            }

            internal void Door(int house) => Doors |= 1 << house;
        }

        readonly Selection targets = new Selection();

        // 반환값은 다음 선택 때 재사용한다. 현관은 화면에서 도로와 떨어진 별도 표식으로 그린다.
        public Selection SelectSnow(int group) => SelectSnow(group, false);

        Selection SelectSnow(int group, bool swept)
        {
            targets.Clear();
            for (int i = 0; i < Slots; i++)
            {
                if ((group & (1 << i)) == 0) continue;
                var p = Mice[i];
                var prev = strokes[i];
                Vector2 travel = p.Position - prev.Origin;
                bool connect = swept && Vector2.Dot(prev.Aim, p.Aim) > .5f && travel.sqrMagnitude <= .64f;
                bool push = connect && p.Gear > 0 && Vector2.Dot(travel, p.Aim) > .001f;
                float turn = (p.Aim - prev.Aim).magnitude;
                int intervals = connect ? Mathf.Clamp(Mathf.CeilToInt(
                    (travel.magnitude + turn * (p.Depth + .5f * p.Width)) * Resolution), 1, 16) : 1;
                for (int step = connect ? 0 : intervals; step <= intervals; ++step)
                {
                    float t = step / (float)intervals;
                    var origin = Vector2.Lerp(prev.Origin, p.Position, t);
                    var aim = Vector2.Lerp(prev.Aim, p.Aim, t).normalized;
                    Stamp(p, origin, aim, push);
                }

                for (int j = i + 1; j < Slots; ++j)
                {
                    if ((group & (1 << j)) != 0 && Taut(i, j)) Bridge(p, Mice[j]);
                }

                int door = p.TargetDoor;
                if (door < 0 || DoorSnow(door) <= 0) continue;
                targets.Door(door);
                if (swept) DigDoor(door, p);
            }
            return targets;
        }

        // 현관의 양쪽, 위아래가 한꺼번에 낮아지지 않도록 겨냥한 부분부터 주변으로 퍼낸다.
        void DigDoor(int door, MouseState p)
        {
            District d = Town.Areas[Town.Road(door)];
            var center = WalkPoint(door, p.Position + p.Aim * .82f);
            float spread = p.Width * .52f;
            for (int j = 0; j < Town.WalkCells; ++j)
            {
                int c = Town.WalkCell(door, j);
                if (Cheese[c] == 0) continue;
                for (int k = c * Samples; k < (c + 1) * Samples; k++)
                {
                    if (snow[k] == 0) continue;
                    var delta = SamplePoint(d, k) - center;
                    delta.y *= door < 2 ? .6f : .31f;
                    float ratio = 1 + delta.sqrMagnitude / (spread * spread);
                    targets.Add(k, 1 + Mathf.RoundToInt(254 / (ratio * ratio)));
                }
            }
        }

        static void Limits(District d, Vector2 min, Vector2 max, out int x0, out int x1, out int z0, out int z1)
        {
            x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - d.X) * Resolution));
            z0 = Mathf.Max(0, Mathf.FloorToInt((min.y - d.Z) * Resolution));
            x1 = Mathf.Min(d.Width * Resolution, Mathf.CeilToInt((max.x - d.X) * Resolution));
            z1 = Mathf.Min(d.Length * Resolution, Mathf.CeilToInt((max.y - d.Z) * Resolution));
        }

        static Vector2 At(District d, int x, int z) =>
            new Vector2(d.X + (x + .5f) / Resolution, d.Z + (z + .5f) / Resolution);

        void Stamp(MouseState p, Vector2 origin, Vector2 aim, bool push)
        {
            bool scoop = p.Gear <= 0;
            float width = p.Width, depth = p.Depth;
            Vector2 right = new Vector2(aim.y, -aim.x);
            Vector2 center = origin + aim * (Town.Reach + depth * .5f);
            Vector2 span = scoop ? Vector2.one * MouseState.ScoopRadius :
                new Vector2(Mathf.Abs(right.x) * width + Mathf.Abs(aim.x) * depth,
                    Mathf.Abs(right.y) * width + Mathf.Abs(aim.y) * depth) * .5f;
            foreach (var d in Town.Areas)
            {
                Limits(d, center - span, center + span, out int x0, out int x1, out int z0, out int z1);
                for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    int k = SnowIndex(d, x, z);
                    if (snow[k] == 0 || targets.Weight[k] == Selection.Pushed) continue;
                    Vector2 point = At(d, x, z);
                    Vector2 offset = point - center;
                    float sq = MouseState.Contact(offset, aim, width, depth, scoop, out float forward);
                    // 밀며 지나가는 날의 뒤쪽 한 줄은 폭 전체를 걷는다. 앞쪽 곡면은 출력에 따라 낮아진다.
                    float back = forward + depth * .5f;
                    bool crossed = push && back >= 0 && back <= 1f / Resolution + .001f &&
                        Mathf.Abs(Vector2.Dot(offset, right)) <= width * .5f;
                    if (!crossed && sq > 1.000001f) continue;
                    int weight = crossed ? Selection.Pushed :
                        scoop ? 1 + Mathf.RoundToInt(254 * (1 - sq) * (1 - sq)) :
                        Mathf.RoundToInt((1 - .86f * sq) * (152 - 164 * forward / depth));
                    if (Town.Clear(origin, point)) targets.Add(k, weight);
                }
            }
        }

        void Bridge(MouseState a, MouseState b)
        {
            float length = Mathf.Min(a.Depth, b.Depth);
            Vector2 p = a.Edge, q = b.Edge, endA = p + a.Aim * length, endB = q + b.Aim * length;
            Vector2 min = Vector2.Min(Vector2.Min(p, q), Vector2.Min(endA, endB));
            Vector2 max = Vector2.Max(Vector2.Max(p, q), Vector2.Max(endA, endB));
            foreach (var d in Town.Areas)
            {
                Limits(d, min, max, out int x0, out int x1, out int z0, out int z1);
                for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    int k = SnowIndex(d, x, z);
                    if (snow[k] == 0 || targets.Includes(k)) continue;
                    Vector2 at = At(d, x, z);
                    if (Between(a, b, at) && Town.Clear(a.Position, at) && Town.Clear(b.Position, at))
                        targets.Add(k, 152);
                }
            }
        }
    }
}
