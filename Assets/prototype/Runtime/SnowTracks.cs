using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseStorm
{
    // 발자국은 로컬 장식이다. 같은 메시를 재사용하고 눈 표면이 변하면 높이를 다시 맞춘다.
    sealed class SnowTracks
    {
        struct Print
        {
            public Vector3 center, right, forward;
            public bool inSnow;
        }

        readonly Print[] prints = new Print[80];
        readonly Vector3[] last = new Vector3[StormWorld.Slots];
        readonly bool[] left = new bool[StormWorld.Slots];
        readonly Mesh mesh;
        readonly Clay geometry = new Clay();
        int cursor, count, revision;
        bool dirty;

        public SnowTracks(Transform parent, Material paint)
        {
            var go = new GameObject("Tracks", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Boot impressions" };
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Clear()
        {
            cursor = count = 0;
            mesh.Clear();
        }

        public void Step(int slot, StormWorld world, Vector3 position, Quaternion rotation, int gear, bool cut)
        {
            if (cut || gear == 3) { last[slot] = position; return; }
            if ((position - last[slot]).sqrMagnitude < .52f * .52f) return;
            last[slot] = position;
            left[slot] = !left[slot];
            float sign = left[slot] ? -1 : 1;
            var right = rotation * Vector3.right;
            var forward = rotation * Vector3.forward;
            var center = position + sign * .14f * right - forward * .14f;
            prints[cursor] = new Print { center = center, right = right, forward = forward + sign * .1f * right,
                inSnow = CheeseField.Height(world, new Vector2(center.x, center.z)) > .02f };
            cursor = (cursor + 1) % prints.Length;
            count = Mathf.Min(count + 1, prints.Length);
            dirty = true;
        }

        public void Draw(StormWorld world)
        {
            if (!dirty && world.Revision == revision) return;
            dirty = false;
            revision = world.Revision;
            geometry.Clear();
            for (int i = 0; i < count; i++)
            {
                var p = prints[i];
                var c = p.center;
                var point = new Vector2(c.x, c.z);
                float height = CheeseField.Height(world, point);
                if (p.inSnow != (height > .02f)) continue;
                bool road = height < .02f && (Town.CellAt(point) >= 0 || (c.z < 0 && Mathf.Abs(c.x + 1.5f) < .68f));
                var color = Palette.Hex(road ? 0x495968 : 0xBDCEE2);
                c.y = height + (p.inSnow ? .012f : .006f);
                for (int j = -3; j <= 3; j++)
                {
                    if (j == -1) continue;
                    var a = c + p.forward * (j * .039f);
                    geometry.Stroke(a - p.right * .055f, a + p.right * .055f, .032f, color);
                }
            }
            geometry.Apply(mesh);
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
