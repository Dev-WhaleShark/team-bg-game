using UnityEngine;

namespace CheeseStorm
{
    // 작업 깊이, 발 위치와 제설선은 같은 연속 표면을 사용한다.
    public sealed class CheeseField : MonoBehaviour
    {
        public MeshFilter[] surfaces;
        readonly SnowGrid[] grids = new SnowGrid[Town.Areas.Length];
        readonly int[] mass = new int[Town.Areas.Length];
        int lastRevision = -1;

        public void Draw(StormWorld world, bool fresh)
        {
            if (!fresh && lastRevision == world.Revision) return;
            for (int i = 0; i < surfaces.Length; ++i)
            {
                if (!fresh && mass[i] == world.Remaining[i] && grids[i] != null) continue;
                bool rebuild = fresh || grids[i] == null;
                if (grids[i] == null)
                {
                    var mesh = new Mesh { name = "Snow • " + Town.Areas[i].Name };
                    mesh.MarkDynamic();
                    grids[i] = new SnowGrid(mesh, Town.Areas[i], i == 0 ? 16 : i == 3 ? 8 : 12);
                    surfaces[i].sharedMesh = mesh;
                }
                grids[i].Refresh(world, rebuild);
                mass[i] = world.Remaining[i];
            }
            lastRevision = world.Revision;
        }

        void OnDestroy()
        {
            foreach (var grid in grids) if (grid != null) Destroy(grid.Mesh);
        }

        public static void Build(Mesh mesh, StormWorld world, int area)
        {
            // 편집 모드에서는 성긴 미리보기만 씬에 연결한다.
            new SnowGrid(mesh, Town.Areas[area], area == 3 ? 2 : 4).Refresh(world);
        }

        public static float Height(StormWorld world, Vector2 point)
        {
            float bank = Mathf.Max(HouseSnow.Height(world, point), ApproachBank(point) - .03f);
            foreach (var d in Town.Areas)
            {
                if (point.x < d.X - 1.5f || point.x > d.X + d.Width + 1.5f ||
                    point.y < d.Z - .5f || point.y > d.Z + d.Length + .5f) continue;
                return Mathf.Max(bank, new Sample(d, point.x, point.y).Read(world, d, out _));
            }
            return bank;
        }

        // 눈이 없는 곳은 노면 아래로 내린다. 작업량에는 제설 대상만 들어가며
        // 길가의 둔덕은 제거된 눈의 양에서 계산하므로 뒤늦게 접속해도 일치한다.
        readonly struct Sample
        {
            readonly Vector2 point;
            readonly float depth, verge;
            readonly int row;

            public Sample(District d, float x, float z)
            {
                float broad = Mathf.PerlinNoise(34 + x * .32f, 81 + z * .27f);
                float detail = Mathf.PerlinNoise(22 + x * 1.57f, 48 + z * 1.31f);
                point = new Vector2(x, z);
                row = Mathf.Clamp(Mathf.FloorToInt(z - d.Z), 0, d.Length - 1);
                float side = Mathf.Abs(x - d.Gate.x) - d.Width * .5f;
                float crown = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-2.2f, -.25f, side));
                float tire = Mathf.Abs(Mathf.Abs(x - d.Gate.x - 1.55f * Mathf.Sin(z * .21f - 1.4f)) - .84f);
                float rut = Mathf.Clamp01(1 - tire * 3.9f);
                float pack = d.PerCell > 8000 ? .58f : d.PerCell > 4000 ? .51f : .38f;
                float edge = Mathf.Min(-side, Mathf.Min(z - d.Z, d.Z + d.Length - z));
                float taper = Mathf.SmoothStep(.09f, 1, (edge + .09f) / (.51f + .14f * detail));
                depth = (pack * (.43f + .94f * broad + .31f * detail - .27f * rut) + .36f * crown) * taper;
                float bank = (side - .32f - .22f * (broad - .5f)) / (.92f + .25f * detail);
                float end = Mathf.Min(z - d.Z, d.Z + d.Length - z);
                // 길가의 눈은 양 끝 작업 칸의 중심까지 되밀리지 않는다.
                verge = Mathf.Max(0, 1 - bank * bank) * Mathf.SmoothStep(0, 1, (side + .34f) * 2.8f) *
                    Mathf.SmoothStep(0, 1, end + .45f) *
                    (.57f + .55f * broad + .24f * detail);
            }

            public float Read(StormWorld world, District d, out float loose, float[] rows = null)
            {
                float t = world.SnowLevel(d, point);
                // 가장자리의 얇은 잔설이 사각형 기둥으로 남지 않도록 노면까지 둥글게 이어 준다.
                float snow = depth * Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .42f);
                loose = snow > .026f ? snow : 0;
                if (verge > 0)
                {
                    float moved = rows == null ? ClearedRow(world, d, row) : rows[row];
                    float packed = verge * (.52f + .57f * moved);
                    loose = Mathf.Max(0, snow - Mathf.Max(.026f, packed));
                    snow = Mathf.Max(snow, packed);
                }
                return snow - .026f;
            }
        }

        // 이 정점에서 실제로 걷어낼 수 있는 두께로 작업 눈과 길가 눈둑을 구분한다.
        public static Color32 SnowColor(float height, float loose)
        {
            if (loose <= 0)
                return Color32.Lerp(Palette.Hex(0x8FAAC8), Palette.Hex(0xC1D4EB), height * 1.5f);
            return Color32.Lerp(Palette.Hex(0x66DAD2), Palette.Hex(0xF5FFFC), loose * 3.5f);
        }

        static float ClearedRow(StormWorld world, District d, int row)
        {
            int remaining = 0;
            int start = d.First + d.Width * row;
            for (int x = 0; x < d.Width; ++x) remaining += world.Cheese[start + x];
            return 1f - remaining / (float)(d.Width * d.PerCell);
        }

        // 도로, 현관, 길가 눈둑은 같은 정점과 삼각형 배치를 사용한다.
        public static Vector3[] CreateGrid(Mesh mesh, Rect rect, int resolution)
        {
            int width = Mathf.RoundToInt(rect.width * resolution) + 1;
            int length = Mathf.RoundToInt(rect.height * resolution) + 1;
            var positions = new Vector3[width * length];
            var faces = new int[(width - 1) * (length - 1) * 6];
            int k = 0;
            for (int row = 0; row < length; row++)
            for (int col = 0; col < width; col++)
            {
                int n = row * width + col;
                positions[n] = new Vector3(rect.x + col / (float)resolution, 0, rect.y + row / (float)resolution);
                if (col == width - 1 || row == length - 1) continue;
                faces[k++] = n; faces[k++] = n + width; faces[k++] = n + 1;
                faces[k++] = n + 1; faces[k++] = n + width; faces[k++] = n + width + 1;
            }
            mesh.Clear();
            if (positions.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = positions;
            mesh.triangles = faces;
            return positions;
        }

        public static float ApproachBank(Vector2 p)
        {
            if (p.y > .35f || p.y < -9f || Mathf.Abs(p.x + 1.5f) > 3) return 0;
            float broad = Mathf.PerlinNoise(8 + p.x, 30 + p.y * .72f);
            float grain = Mathf.PerlinNoise(82 + p.x * 3.3f, 42 + p.y * 2.6f);
            float offset = Mathf.Abs(p.x + 1.5f) - (.66f + .15f * (broad - .5f) + .06f * (grain - .5f));
            float inside = Mathf.SmoothStep(0, 1, offset / .42f);
            float outside = Mathf.SmoothStep(0, 1, (1.55f - offset + broad * .44f) / 1.38f);
            float end = Mathf.SmoothStep(0, 1, Mathf.Min(.32f - p.y, p.y + 9) * 1.4f);
            return inside * outside * end * (.18f + .46f * broad + grain * .12f);
        }

        sealed class SnowGrid
        {
            public readonly Mesh Mesh;
            readonly District district;
            readonly Vector3[] vertices;
            readonly Color32[] colors;
            readonly Sample[] samples;
            readonly float[] rows;
            readonly int stride, scale;

            public SnowGrid(Mesh mesh, District d, int scale)
            {
                Mesh = mesh;
                district = d;
                rows = new float[d.Length];
                this.scale = scale;
                stride = (d.Width + 3) * scale + 1;
                vertices = CreateGrid(mesh, new Rect(d.X - 1.5f, d.Z - .5f, d.Width + 3, d.Length + 1), scale);
                colors = new Color32[vertices.Length];
                samples = new Sample[vertices.Length];
                for (int n = 0; n < vertices.Length; n++)
                    samples[n] = new Sample(d, vertices[n].x, vertices[n].z);
                mesh.bounds = new Bounds(new Vector3(d.Gate.x, .5f, d.Z + d.Length * .5f),
                    new Vector3(d.Width + 4, 3, d.Length + 2));
            }

            public void Refresh(StormWorld world, bool rebuild = true)
            {
                // 한 판에서 눈의 양은 줄기만 한다. 바뀐 줄과 필터가 닿는 앞뒤 0.5m만 다시 읽는다.
                // 그리드는 도로 시작보다 0.5m 앞에서 시작하고 양옆 눈둑까지 한 줄에 포함한다.
                int first = vertices.Length, end = 0;
                for (int r = 0; r < rows.Length; r++)
                {
                    float moved = ClearedRow(world, district, r);
                    if (!rebuild && rows[r] == moved) continue;
                    rows[r] = moved;
                    first = Mathf.Min(first, r * scale * stride);
                    end = ((r + 2) * scale + 1) * stride;
                }
                if (first >= end) return;
                for (int i = first; i < end; ++i)
                {
                    float y = samples[i].Read(world, district, out float loose, rows);
                    vertices[i].y = y;
                    colors[i] = SnowColor(y, loose);
                }
                Mesh.vertices = vertices;
                Mesh.colors32 = colors;
                Mesh.RecalculateNormals();
            }
        }
    }
}
