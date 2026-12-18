using UnityEngine;

namespace CheeseStorm
{
    public sealed class CheeseField : MonoBehaviour
    {
        public MeshFilter[] surfaces;
        readonly Clay clay = new Clay();
        readonly Mesh[] live = new Mesh[4];
        readonly int[] mass = { -1, -1, -1, -1 };
        int lastRevision = -1;

        public void Draw(StormWorld world, bool fresh)
        {
            if (!fresh && lastRevision == world.Revision) return;
            for (int i = 0; i < surfaces.Length; ++i)
            {
                if (!fresh && mass[i] == world.Remaining[i]) continue;
                if (live[i] == null)
                {
                    live[i] = new Mesh { name = "Cheddar • " + Town.Areas[i].Name };
                    live[i].MarkDynamic();
                    surfaces[i].sharedMesh = live[i];
                }
                Build(clay, live[i], world, i);
                mass[i] = world.Remaining[i];
            }
            lastRevision = world.Revision;
        }

        void OnDestroy()
        {
            foreach (Mesh m in live) if (m != null) Destroy(m);
        }

        public static float Height(StormWorld world, Vector2 point)
        {
            for (int i = 0; i < Town.Areas.Length; ++i)
            {
                var d = Town.Areas[i];
                if (!d.Bounds.Contains(point)) continue;
                return Height(world.Cheese[d.Index(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))], d);
            }
            return 0;
        }

        static float Height(int mg, District d)
        {
            if (mg == 0) return 0;
            float max = d.PerCell > 8000 ? 0.97f : d.PerCell > 4000 ? 0.54f : 0.37f;
            return 0.045f + max * (mg / (float)d.PerCell);
        }

        static float Random01(int n)
        {
            uint x = (uint)n;
            x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15;
            x *= 0x846ca68b; x ^= x >> 16;
            return (x & 65535) / 65535f;
        }

        public static void Build(Clay clay, Mesh mesh, StormWorld world, int area)
        {
            clay.Clear();
            var d = Town.Areas[area];
            Color top = Palette.Hex(0xFFC336), light = Palette.Hex(0xFFCE46);
            Color edge = Palette.Hex(0xFFB11B), face = Palette.Hex(0xF19A1E);
            Color hole = Palette.Hex(0xDC841F), glint = Palette.Hex(0xFFE583);
            for (int i = d.First; i < d.End; ++i)
            {
                int mg = world.Cheese[i];
                if (mg == 0) continue;
                var c = d.Center(i);
                float y = Height(mg, d);
                float bevel = Mathf.Min(0.07f, y * 0.4f);
                int column = (i - d.First) % d.Width;
                int row = (i - d.First) / d.Width;
                bool l = column == 0 || mg > world.Cheese[i - 1];
                bool r = column == d.Width - 1 || mg > world.Cheese[i + 1];
                bool f = row == 0 || mg > world.Cheese[i - d.Width];
                bool b = row == d.Length - 1 || mg > world.Cheese[i + d.Width];
                float x0 = c.x - .5f, x1 = c.x + .5f, z0 = c.y - .5f, z1 = c.y + .5f;
                float left = x0 + (l ? bevel : 0), right = x1 - (r ? bevel : 0);
                float front = z0 + (f ? bevel : 0), back = z1 - (b ? bevel : 0);
                var a = new Vector3(left, y, front); var e = new Vector3(left, y, back);
                var g = new Vector3(right, y, back); var h = new Vector3(right, y, front);
                var aa = new Vector3(x0, y - bevel, z0); var ee = new Vector3(x0, y - bevel, z1);
                var gg = new Vector3(x1, y - bevel, z1); var hh = new Vector3(x1, y - bevel, z0);
                var shade = Color.Lerp(top, light, Random01(i * 63 + 14));
                float t = 1f - (float)mg / d.PerCell;
                clay.Quad(a, e, g, h, Color.Lerp(shade, face, t * 0.48f));
                if (l) Side(clay, a, e, aa, ee, edge, face);
                if (b) Side(clay, e, g, ee, gg, edge, face);
                if (r) Side(clay, g, h, gg, hh, edge, face);
                if (f) Side(clay, h, a, hh, aa, edge, face);

                var pos = new Vector3(c.x, y + 0.006f, c.y);
                int seed = 19 * i + 7;
                if (Random01(seed) < 0.43f)
                {
                    float size = 0.055f + Random01(seed + 1) * 0.115f;
                    Vector3 pit = pos + new Vector3(Random01(seed + 2) * .48f - .24f, 0, Random01(seed + 3) * .48f - .24f);
                    clay.Disc(pit, size * 1.1f, size, 8, glint);
                    clay.Disc(pit + new Vector3(0, .005f, .017f), size, size * .88f, 8, hole);
                }
                if (Random01(seed + 4) > .7f) continue;
                var grain = pos + new Vector3(Random01(seed + 5) * .64f - .32f, .012f, Random01(seed + 6) * .64f - .32f);
                float angle = Random01(seed + 7) * Mathf.PI;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .115f;
                clay.Stroke(grain - dir, grain + dir, .046f, Random01(seed + 8) < .6f ? glint : edge);
            }
            clay.Apply(mesh);
        }

        static void Side(Clay clay, Vector3 a, Vector3 b, Vector3 lowA, Vector3 lowB, Color32 edge, Color32 face)
        {
            clay.Quad(b, a, lowA, lowB, edge);
            var bottomA = lowA; bottomA.y = 0;
            var bottomB = lowB; bottomB.y = 0;
            clay.Quad(lowB, lowA, bottomA, bottomB, face);
        }
    }
}
