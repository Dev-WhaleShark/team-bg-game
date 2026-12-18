using UnityEngine;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    // 작은 소품 하나당 같은 재질의 메시 하나만 보관한다.
    sealed class ToyMesh
    {
        public readonly Clay G = new Clay();

        public void Box(int tint, float x, float y, float z, float w, float h, float d, float bevel = .04f,
            float pitch = 0, float yaw = 0, float roll = 0)
        {
            var q = Quaternion.Euler(pitch, yaw, roll);
            var origin = new Vector3(x, y, z);
            var color = Hex(tint);
            w *= .5f; h *= .5f; d *= .5f;
            float b = Mathf.Min(bevel, Mathf.Min(w, Mathf.Min(h, d)) * .78f);
            Vector3 Point(float a, float height, float depth) => origin + q * new Vector3(a, height, depth);
            var lo = new[] { Point(-w, -h + b, -d), Point(-w, -h + b, d), Point(w, -h + b, d), Point(w, -h + b, -d) };
            var hi = new[] { Point(-w, h - b, -d), Point(-w, h - b, d), Point(w, h - b, d), Point(w, h - b, -d) };
            var lid = new[] { Point(-w+b, h, -d+b), Point(-w+b, h, d-b), Point(w-b, h, d-b), Point(w-b, h, -d+b) };
            var foot = new[] { Point(-w+b, -h, -d+b), Point(-w+b, -h, d-b), Point(w-b, -h, d-b), Point(w-b, -h, -d+b) };
            G.Quad(lid[0], lid[1], lid[2], lid[3], color);
            G.Quad(foot[3], foot[2], foot[1], foot[0], color);
            for (int j = 0; j < 4; ++j)
            {
                int k = (j + 1) % 4;
                G.Quad(hi[j], lo[j], lo[k], hi[k], color);
                if (b <= 0) continue;
                G.Quad(lid[j], hi[j], hi[k], lid[k], color);
                G.Quad(lo[j], foot[j], foot[k], lo[k], color);
            }
        }

        public void Post(int tint, float x, float y, float z, float bottom, float top, float h,
            int sides = 12, float pitch = 0, float roll = 0)
        {
            var o = new Vector3(x, y, z);
            var q = Quaternion.Euler(pitch, 0, roll);
            var c = Hex(tint);
            Vector3 low = o - q * Vector3.up * (h * .5f), high = o + q * Vector3.up * (h * .5f);
            var last = q * Vector3.right;
            for (int i = 1; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                var next = q * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                G.Tri(high, high + next * top, high + last * top, c);
                G.Tri(low, low + last * bottom, low + next * bottom, c);
                G.Quad(low + last * bottom, high + last * top, high + next * top, low + next * bottom, c);
                last = next;
            }
        }

        public void Ball(int tint, float x, float y, float z, float w, float h, float d, int sides = 9)
        {
            var c = Hex(tint);
            int steps = Mathf.Max(4, sides / 2 + 1);
            Vector3 Point(int i, int j)
            {
                float a = Mathf.PI * 2 * i / sides;
                float t = Mathf.PI * (j / (float)steps - .5f);
                return new Vector3(x + w * .5f * Mathf.Cos(t) * Mathf.Cos(a),
                    y + h * .5f * Mathf.Sin(t), z + d * .5f * Mathf.Cos(t) * Mathf.Sin(a));
            }
            for (int i = 0; i < sides; ++i)
            for (int j = 0; j < steps; ++j)
            {
                Vector3 a = Point(i, j), b = Point(i, j + 1), e = Point(i + 1, j + 1), f = Point(i + 1, j);
                if (j == 0) G.Tri(a, b, e, c);
                else if (j == steps - 1) G.Tri(a, b, f, c);
                else G.Quad(a, b, e, f, c);
            }
        }

        public void Tile(int tint, float x, float z, float w, float d, float y = 0)
        {
            G.Quad(new Vector3(x - w / 2, y, z - d / 2), new Vector3(x - w / 2, y, z + d / 2),
                new Vector3(x + w / 2, y, z + d / 2), new Vector3(x + w / 2, y, z - d / 2), Hex(tint));
        }
    }
}
