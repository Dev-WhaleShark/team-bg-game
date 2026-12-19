using UnityEngine;

namespace CheeseStorm
{
    public sealed partial class StormWorld
    {
        // 1m 합계는 지도·현관·통신이 공유한다. 실제 작업량과 표면은 12.5cm 간격으로 보존한다.
        public const int Resolution = 8;
        public const int Samples = Resolution * Resolution;
        const int SampleCount = Town.CellCount * Samples;
        readonly ushort[] snow = new ushort[SampleCount];

        public static int SnowIndex(District d, int x, int z) =>
            (d.First + z / Resolution * d.Width + x / Resolution) * Samples +
            z % Resolution * Resolution + x % Resolution;

        public static Vector2 SamplePoint(District d, int index)
        {
            int i = index % Samples;
            return d.Center(index / Samples) + new Vector2(
                (i % Resolution + .5f) / Resolution - .5f,
                (i / Resolution + .5f) / Resolution - .5f);
        }

        // 50,000mg를 64등분할 때 남는 16mg도 보존한다.
        static int Capacity(District d, int sample) =>
            d.PerCell / Samples + ((sample % Samples * 37) % Samples < d.PerCell % Samples ? 1 : 0);

        public int SnowMass(int sample) => snow[sample];

        void FillSnow(int area)
        {
            var d = Town.Areas[area];
            for (int i = d.First * Samples; i < d.End * Samples; ++i)
                snow[i] = (ushort)Capacity(d, i);
        }

        // 같은 도로 여섯 구획의 높이를 문 앞 2m 폭에 펼친다. 별도 보상이나 이중 적설은 없다.
        public static Vector2 WalkPoint(int house, Vector2 at)
        {
            var d = Town.Areas[Town.Road(house)];
            var normal = Town.Outside(house);
            Vector2 local = at - Town.Door(house);
            float x = Mathf.Clamp(Vector2.Dot(local, new Vector2(-normal.y, normal.x)), -.81f, .81f);
            float front = Mathf.InverseLerp(0, house < 2 ? 1.8f : .92f, Vector2.Dot(local, normal));
            return d.Center(Town.WalkCell(house, 0)) +
                new Vector2((house == 1 || house == 2 ? -1 : 1) * (.5f + x), Mathf.Lerp(-.31f, 2.31f, front));
        }

        // 도로·발·표식·현관이 같은 3차 B-스플라인 표면을 읽는다. 경계에서 높이나 기울기가 튀지 않는다.
        static Vector4 Kernel(float t)
        {
            float a = 1 - t, b = t * t;
            return new Vector4(a * a * a, 4 - 6 * b + 3 * t * b,
                1 + 3 * t + 3 * b - 3 * t * b, t * b) * (1f / 6);
        }

        // 먼저 일정한 폭으로 두 방향을 여과한다. 도로와 평행하지 않은 자국도 12.5cm 톱니가 드러나지 않는다.
        sealed class Surface
        {
            readonly int stride, length, originX, originZ;
            readonly bool door;
            readonly float[] filtered, horizontal;
            int marked = -1;

            public Surface(District d, int house = -1)
            {
                door = house >= 0;
                if (door)
                {
                    int start = Mathf.Min(Town.WalkCell(house, 0), Town.WalkCell(house, 1)) - d.First;
                    originX = start % d.Width * Resolution;
                    originZ = start / d.Width * Resolution;
                }
                stride = (door ? 2 : d.Width) * Resolution + 4;
                length = (door ? Town.WalkCells / 2 : d.Length) * Resolution + 4;
                filtered = new float[stride * length];
                horizontal = new float[filtered.Length];
            }

            public void Invalidate() => marked = -1;

            static float Filter(float[] layer, int k, int step) =>
                (layer[k] * 6 + (layer[k - step] + layer[k + step]) * 4 +
                    layer[k - 2 * step] + layer[k + 2 * step]) * .0625f;

            public float Read(StormWorld world, District d, Vector2 point)
            {
                float x = (point.x - d.X) * Resolution - originX + 1.5f;
                float z = (point.y - d.Z) * Resolution - originZ + 1.5f;
                int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
                if (ix < 1 || iz < 1 || ix >= stride - 2 || iz >= length - 2) return 0;
                if (marked != world.Revision)
                {
                    // 현관은 공유하는 2 × 3m의 경계값을 연장한다. 이웃 도로의 높이가 섞이지 않는다.
                    int border = door ? 0 : 2;
                    for (int row = border; row < length - border; ++row)
                    {
                        int start = row * stride;
                        int sz = door ? originZ + Mathf.Clamp(row - 2, 0, length - 5) : row - 2;
                        for (int col = border; col < stride - border; ++col)
                        {
                            int sx = door ? originX + Mathf.Clamp(col - 2, 0, stride - 5) : col - 2;
                            int i = SnowIndex(d, sx, sz);
                            filtered[start + col] = world.snow[i] / (float)Capacity(d, i);
                        }
                        for (int col = 2; col < stride - 2; ++col)
                            horizontal[start + col] = Filter(filtered, start + col, 1);
                    }
                    for (int row = 2; row < length - 2; ++row)
                    for (int col = 2; col < stride - 2; ++col)
                        filtered[row * stride + col] = Filter(horizontal, row * stride + col, stride);
                    marked = world.Revision;
                }
                var u = Kernel(x - ix);
                var v = Kernel(z - iz);
                float value = 0;
                for (int j = 0; j < 4; j++)
                {
                    int i = (iz + j - 1) * stride + ix - 1;
                    value += v[j] * (u.x * filtered[i] + u.y * filtered[i + 1] +
                        u.z * filtered[i + 2] + u.w * filtered[i + 3]);
                }
                return Mathf.Clamp01(value);
            }
        }

        readonly Surface[] surfaces = new Surface[Town.Areas.Length];

        readonly Surface[] walks = new Surface[Town.Shops.Length];

        internal float WalkLevel(int house, Vector2 point)
        {
            var d = Town.Areas[Town.Road(house)];
            if (walks[house] == null) walks[house] = new Surface(d, house);
            return walks[house].Read(this, d, point);
        }

        static int AreaOf(District d)
        {
            int area = 0;
            while (d.First > Town.Areas[area].First) ++area;
            return area;
        }

        public float SnowLevel(District d, Vector2 point)
        {
            int area = AreaOf(d);
            if (surfaces[area] == null) surfaces[area] = new Surface(d);
            return surfaces[area].Read(this, d, point);
        }
    }
}
