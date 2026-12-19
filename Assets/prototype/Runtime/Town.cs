using UnityEngine;

namespace CheeseStorm
{
    public readonly struct District
    {
        public readonly string Name;
        public readonly int X, Z, Width, Length, First, PerCell;
        public int End => First + Width * Length;
        public int Total => Width * Length * PerCell;
        public Vector2 Gate => new Vector2(X + Width * 0.5f, Z - 0.5f);
        public Rect Bounds => new Rect(X, Z, Width, Length);

        public District(string name, int x, int z, int width, int length, int first, int grams)
        {
            Name = name;
            X = x;
            Z = z;
            Width = width;
            Length = length;
            First = first;
            PerCell = grams * 1000;
        }

        public Vector2 Center(int index) => new Vector2(
            X + (index - First) % Width + 0.5f, Z + (index - First) / Width + 0.5f);

        public int Index(int x, int z) => First + (z - Z) * Width + x - X;
    }

    public static class Town
    {
        public const int CellCount = 1632;
        public const int TotalMg = 55872000;
        public const float Reach = 0.45f;
        public static readonly District[] Areas =
        {
            new District("마을 진입로", -6, 0, 12, 8, 0, 50),
            new District("솔숲 골목", -13, 14, 8, 24, 96, 8),
            new District("마을 광장", 1, 14, 12, 32, 288, 4),
            new District("설원 공원", -12, 52, 24, 40, 672, 50)
        };

        // 이동과 제설은 건물 외곽을 같은 평면 도형으로 판정한다. 벤치와 가로등은 통과할 수 있다.
        public static readonly Rect[] Shops =
        {
            new Rect(-14, 0, 6, 5), new Rect(8, 0, 6, 5),
            new Rect(-4, 16, 4, 5), new Rect(-4, 24, 4, 5), new Rect(-4, 32, 4, 5)
        };

        // 각 현관과 도로 끝 여섯 칸은 같은 제설 작업이다. 문 정면에서도 이 눈을 치울 수 있다.
        public const int WalkCells = 6;
        public static int Road(int house) => house < 2 ? 0 : house == 2 ? 1 : 2;
        public static Vector2 Outside(int house) => house < 2 ? Vector2.down :
            house == 2 ? Vector2.left : Vector2.right;
        public static Vector2 Door(int house)
        {
            var r = Shops[house];
            var normal = Outside(house);
            return r.center + normal * (house < 2 ? r.height : r.width) * .5f;
        }

        public static int WalkCell(int house, int order)
        {
            var d = Areas[Road(house)];
            bool east = house == 1 || house == 2;
            int x = east ? d.X + d.Width - 1 - order % 2 : d.X + order % 2;
            int z = house < 2 ? d.Z : (int)Shops[house].center.y - 1;
            return d.Index(x, z + order / 2);
        }

        public static int DoorAt(Vector2 p)
        {
            for (int i = 0; i < Shops.Length; i++)
            {
                Vector2 offset = p - Door(i);
                float front = Vector2.Dot(offset, Outside(i));
                if (front > -.48f && front < 1.65f && offset.sqrMagnitude - front * front < 1.24f) return i;
            }
            return -1;
        }

        public static readonly Vector2[] Benches = MakeBenches();
        static Vector2[] MakeBenches()
        {
            var list = new Vector2[11];
            list[0] = new Vector2(0, 4);
            for (int i = 0; i < 10; ++i)
                list[1 + i] = new Vector2(i % 2 == 0 ? -6 : 6, 56 + i / 2 * 8);
            return list;
        }

        public static int Nearest(Vector2 p)
        {
            int best = 0;
            float dist = float.MaxValue;
            for (int i = 0; i < Areas.Length; ++i)
            {
                var r = Areas[i].Bounds;
                float dx = Mathf.Max(0, Mathf.Max(r.xMin - p.x, p.x - r.xMax));
                float dz = Mathf.Max(0, Mathf.Max(r.yMin - p.y, p.y - r.yMax));
                float d = dx * dx + dz * dz;
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }

        public static int CellAt(Vector2 p)
        {
            foreach (var a in Areas)
                if (a.Bounds.Contains(p))
                    return a.Index(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            return -1;
        }

        public static Vector2 Move(Vector2 p, Vector2 step)
        {
            const float radius = 0.46f;
            var next = p + step;
            next.x = Mathf.Clamp(next.x, -15.4f, 15.4f);
            next.y = Mathf.Clamp(next.y, -5.5f, 95.5f);
            foreach (Rect wall in Shops)
            {
                float left = wall.xMin - radius, right = wall.xMax + radius;
                float front = wall.yMin - radius, back = wall.yMax + radius;
                if (next.x <= left || next.x >= right || next.y <= front || next.y >= back) continue;
                if (p.x <= left || p.x >= right) next.x = p.x <= left ? left : right;
                else next.y = p.y <= front ? front : back;
            }
            return next;
        }

        public static bool Clear(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            foreach (Rect r in Shops)
            {
                float enter = 0, exit = 1;
                if (Clip(from.x, d.x, r.xMin, r.xMax, ref enter, ref exit)
                    && Clip(from.y, d.y, r.yMin, r.yMax, ref enter, ref exit)) return false;
            }
            return true;
        }

        static bool Clip(float p, float d, float lo, float hi, ref float enter, ref float exit)
        {
            if (Mathf.Abs(d) < 0.00001f) return p >= lo && p <= hi;
            float a = (lo - p) / d, b = (hi - p) / d;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter <= exit;
        }
    }

    public readonly struct Tool
    {
        public readonly string Name;
        public readonly int Key, Cost, Width, Depth, Grams;
        internal readonly float WorkSpeed;

        Tool(string name, int key, int cost, int width, int depth, int grams, float workSpeed = 2.1f)
        {
            Name = name;
            Key = key;
            Cost = cost;
            Width = width;
            Depth = depth;
            Grams = grams;
            WorkSpeed = workSpeed;
        }

        static readonly Tool Hand = new Tool("장갑 낀 손", 0, 0, 1, 1, 8);
        public static readonly Tool[] All =
        {
            new Tool("스푼", 1, 50, 1, 1, 18),
            new Tool("눈삽", 2, 200, 2, 2, 25),
            new Tool("동력 제설기", 3, 2500, 4, 2, 125),
            new Tool("대형 제설차", 7, 12000, 8, 3, 600, 4f)
        };

        public static Tool For(int gear) => (uint)gear < All.Length ? All[gear] : Hand;

        static readonly int[] PowerCosts = { 150, 300, 600 };
        static readonly int[] BladeCosts = { 250, 450 };
        static readonly int[] FrameCosts = { 200, 400 };

        static int[] UpgradeCosts(Order stat) => stat switch
        {
            Order.Power => PowerCosts,
            Order.Blade => BladeCosts,
            Order.Frame => FrameCosts,
            _ => System.Array.Empty<int>()
        };

        public static int UpgradeCost(Order stat, int currentLevel)
        {
            var costs = UpgradeCosts(stat);
            return (uint)currentLevel < costs.Length ? costs[currentLevel] : -1;
        }

        public static int UpgradeLimit(Order stat) => UpgradeCosts(stat).Length;
        public static int RequiredGear(int currentLevel) => currentLevel == 0 ? 1 : 2;
    }
}
