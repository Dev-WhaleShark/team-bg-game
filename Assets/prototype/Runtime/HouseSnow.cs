using UnityEngine;

namespace CheeseStorm
{
    // 같은 도로 칸을 사용하는 현관 눈은 별도의 저장 데이터나 네트워크 패킷이 필요 없다.
    public sealed class HouseSnow : MonoBehaviour
    {
        public MeshFilter[] banks;
        public Transform[] ornaments;
        readonly Bank[] live = new Bank[Town.Shops.Length];
        int lastRevision = -1;

        public void Draw(StormWorld world, bool fresh, System.Action<string> notify)
        {
            if (!fresh && lastRevision == world.Revision) return;
            for (int i = 0; i < banks.Length; i++)
            {
                float remaining = world.DoorSnow(i);
                if (live[i] == null)
                {
                    var mesh = new Mesh { name = "Drift at door " + i };
                    mesh.MarkDynamic();
                    banks[i].sharedMesh = mesh;
                    live[i] = new Bank(i, mesh, 8);
                }
                var bank = live[i];
                if (!fresh && bank.Remaining > 0 && remaining == 0)
                    notify(Town.Areas[Town.Road(i)].Name + " 집 앞의 눈을 다 치웠어요!");
                if (fresh || bank.Remaining != remaining) bank.Update(remaining, world);
            }
            lastRevision = world.Revision;
        }

        public void Show(int i, bool visible)
        {
            banks[i].gameObject.SetActive(visible);
            if (ornaments[i] != null) ornaments[i].gameObject.SetActive(visible);
        }

        void OnDestroy()
        {
            foreach (var b in live) if (b != null) Destroy(b.Mesh);
        }

        public static void Preview(Mesh mesh, int i) => new Bank(i, mesh, 3).Update(1);

        public static float Height(StormWorld world, Vector2 p)
        {
            float height = 0;
            for (int i = 0; i < Town.Shops.Length; ++i)
            {
                var r = Town.Shops[i];
                if (p.x < r.xMin - 2.5f || p.x > r.xMax + 2.5f ||
                    p.y < r.yMin - 2.5f || p.y > r.yMax + 2.5f) continue;
                var profile = new Profile(i, p);
                height = Mathf.Max(height, profile.Sample(profile.Level(world)));
            }
            return height;
        }

        readonly struct Profile
        {
            readonly float full, cleared;
            readonly Vector2 walk;
            readonly int house;

            public Profile(int i, Vector2 p)
            {
                var r = Town.Shops[i];
                Vector2 d = p - r.center;
                float dx = Mathf.Abs(d.x) - r.width * .5f;
                float dz = Mathf.Abs(d.y) - r.height * .5f;
                float dist = new Vector2(Mathf.Max(0, dx), Mathf.Max(0, dz)).magnitude;
                float n = Mathf.PerlinNoise(28 + p.x * .47f, 73 + p.y * .5f);
                float clumps = Mathf.PerlinNoise(4 + p.x * 1.37f, 13 + p.y * 1.43f);
                float wind = Mathf.Sin(p.x * 1.8f + p.y * .7f);
                float falloff = 1 - Mathf.SmoothStep(0, 1, dist / (1.27f + n * 1.10f));
                float deposit = (.92f + .85f * n + .22f * clumps + .13f * wind) * falloff;
                // 눈더미와 도로의 경계에서 제설한 아스팔트를 다시 덮지 않는다.
                foreach (var area in Town.Areas)
                {
                    var rect = area.Bounds;
                    float gap = Mathf.Max(Mathf.Max(rect.xMin - p.x, p.x - rect.xMax),
                        Mathf.Max(rect.yMin - p.y, p.y - rect.yMax));
                    deposit *= Mathf.SmoothStep(0, 1, gap * 1.6f);
                }
                var normal = Town.Outside(i);
                float across = Mathf.Abs(Vector2.Dot(d, new Vector2(-normal.y, normal.x)));
                float path = Vector2.Dot(d, normal) > .5f
                    ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1.46f, across + (clumps - .5f) * .24f)) : 1;
                house = i;
                walk = StormWorld.WalkPoint(i, p);
                full = deposit;
                cleared = deposit * path;
            }
            public float Level(StormWorld world) => world == null || full <= cleared ? 1 :
                world.DoorSnow(house) <= 0 ? 0 : world.WalkLevel(house, walk);
            public float Sample(float remaining) => Mathf.Lerp(cleared, full, remaining) - .04f;
            public float Loose(float remaining) => (full - cleared) * remaining;
        }

        sealed class Bank
        {
            public readonly Mesh Mesh;
            public float Remaining { get; private set; } = -1;
            readonly Profile[] profiles;
            readonly Vector3[] positions;
            readonly Color32[] colors;

            public Bank(int i, Mesh mesh, int resolution)
            {
                Mesh = mesh;
                Rect r = Town.Shops[i];
                var rect = new Rect(r.x - 2.5f, r.y - 2.5f, r.width + 5, r.height + 5);
                positions = CheeseField.CreateGrid(mesh, rect, resolution);
                profiles = new Profile[positions.Length];
                colors = new Color32[positions.Length];
                for (int n = 0; n < positions.Length; n++)
                    profiles[n] = new Profile(i, new Vector2(positions[n].x, positions[n].z));
            }

            public void Update(float remaining, StormWorld world = null)
            {
                Remaining = remaining;
                for (int i = 0; i < profiles.Length; ++i)
                {
                    float amount = profiles[i].Level(world);
                    float height = profiles[i].Sample(amount);
                    positions[i].y = height;
                    colors[i] = CheeseField.SnowColor(height, profiles[i].Loose(amount));
                }
                Mesh.vertices = positions;
                Mesh.colors32 = colors;
                Mesh.RecalculateNormals();
                Mesh.RecalculateBounds();
            }
        }
    }
}
