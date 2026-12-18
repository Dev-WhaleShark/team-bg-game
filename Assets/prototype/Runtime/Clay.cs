using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseStorm
{
    public static class Palette
    {
        public static Color Ink = Hex(0x152F44), Deep = Hex(0x102337), Cream = Hex(0xFFF0D2),
            Paper = Hex(0xFFFCF2), Cheese = Hex(0xFFBF32), Red = Hex(0xEF5145),
            Mint = Hex(0x80CCBB), Green = Hex(0xA6F57B), Teal = Hex(0x077F92),
            Paving = Hex(0x90D3C4), Slate = Hex(0x46697F), Honey = Hex(0xE99221);
        public static readonly Color[] Teams = { Teal, Hex(0xDF4939), Hex(0x9450BC), Hex(0x326AE3) };
        public static Color32 Hex(int value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
        public static Color Alpha(Color tint, float alpha) { tint.a = alpha; return tint; }
    }

    // 정적 마을과 변형되는 치즈 면은 같은 정점 색상 재질을 공유한다.
    public sealed class Clay
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        public void Clear()
        {
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            normals.Clear();
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            var format = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            if (mesh.indexFormat != format) mesh.indexFormat = format;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
        }

        void Add(Vector3 v, Color32 color, Vector3 normal)
        {
            vertices.Add(v);
            normals.Add(normal);
            colors.Add(color);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            int k = vertices.Count;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Add(a, color, normal); Add(b, color, normal);
            Add(c, color, normal); Add(d, color, normal);
            triangles.Add(k); triangles.Add(k + 1); triangles.Add(k + 2);
            triangles.Add(k); triangles.Add(k + 2); triangles.Add(k + 3);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            int k = vertices.Count;
            var normal = Vector3.Cross(b - a, c - a).normalized;
            Add(a, color, normal); Add(b, color, normal); Add(c, color, normal);
            triangles.Add(k); triangles.Add(k + 1); triangles.Add(k + 2);
        }

        public void Stroke(Vector3 a, Vector3 b, float width, Color32 color)
        {
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * (width * 0.5f);
            Quad(a - side, b - side, b + side, a + side, color);
        }

        public void Disc(Vector3 center, float rx, float rz, int sides, Color32 color)
        {
            var v = center + Vector3.right * rx;
            for (int j = 1; j <= sides; ++j)
            {
                float t = j * Mathf.PI * 2 / sides;
                var next = center + new Vector3(Mathf.Cos(t) * rx, 0, Mathf.Sin(t) * rz);
                Tri(center, next, v, color);
                v = next;
            }
        }
    }
}
