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
            new District("버스 정류장", -6, 0, 12, 8, 0, 50),
            new District("시장 골목", -13, 14, 8, 24, 96, 8),
            new District("시계탑 광장", 1, 14, 12, 32, 288, 4),
            new District("공원 대로", -12, 52, 24, 40, 672, 50)
        };

        // 건물 외곽은 이동과 수거가 같은 평면 도형을 쓴다. 벤치와 가로등은 통과할 수 있다.
        public static readonly Rect[] Shops =
        {
            new Rect(-14, 0, 6, 5), new Rect(8, 0, 6, 5),
            new Rect(-4, 16, 4, 5), new Rect(-4, 24, 4, 5), new Rect(-4, 32, 4, 5)
        };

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
        public readonly int Key, Width, Depth, Grams, Unlock;
        Tool(string name, int key, int width, int depth, int grams, int unlock)
        {
            Name = name;
            Key = key;
            Width = width;
            Depth = depth;
            Grams = grams;
            Unlock = unlock;
        }

        public static readonly Tool[] All =
        {
            new Tool("티스푼", 1, 1, 1, 5, 0),
            new Tool("모종삽", 2, 2, 2, 25, 720),
            new Tool("눈삽", 3, 4, 2, 125, 14400),
            new Tool("대형 수확기", 7, 24, 6, 50000, 72000000)
        };

        public static int Price(int bought) => bought < 4 ? 150 : bought < 8 ? 3000 :
            bought < 12 ? 36000 : bought < 16 ? 360000 : 2800000;

        public static int Spent(int bought)
        {
            int total = 0;
            for (int i = 0; i < bought; ++i) total += Price(i);
            return total;
        }
    }
}
