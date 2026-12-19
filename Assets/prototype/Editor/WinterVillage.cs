using System;
using UnityEngine;
using UnityEngine.Rendering;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    internal static class WinterVillage
    {
        const int Snow = 0xF3F9FF, SnowEdge = 0xD7E6F1;
        const float WallWidth = 5.32f, WallDepth = 4.02f, WallHeight = 2.28f;
        const float CottageWidth = 5.84f, CottageDepth = 4.88f;
        const float RoofHalfWidth = 2.92f, EaveDepth = 2.32f, EaveHeight = 2.29f, RidgeHeight = 3.68f;

        public static GameObject[] Build(Transform root, Material paint, Func<string, Clay, Mesh> bake)
        {
            var cream = bake("Winter_CottageCream", Cottage(0xE8DDC5, 0x8E4E45, 0x75554A, -1.35f, false).G);
            var sage = bake("Winter_CottageSage", Cottage(0xA7B69B, 0x405B71, 0x657B80, 1.30f, false).G);
            var gold = bake("Winter_CottageOchre", Cottage(0xD7BC8E, 0x61584E, 0x705249, 1.52f, true).G);
            var fir = bake("Winter_SnowFir", SnowFir().G);
            var fence = bake("Winter_SplitRail", Fence().G);
            var forest = bake("Winter_ForestSilhouette", Forest().G);
            var foothill = bake("Winter_SnowFoothill", Hill(0xD8E6F0, 0xE9F2FA).G);
            var ridge = bake("Winter_BlueRidge", Hill(0xADC4D9, 0xB9CFE2).G);

            GameObject Place(string name, Mesh mesh, float x, float z, float yaw, Vector3 scale, bool shadows = true)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                var t = go.transform;
                t.SetParent(root, false);
                t.localPosition = new Vector3(x, 0, z);
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                t.localScale = scale;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = paint;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = shadows;
                return go;
            }

            var plans = new[]
            {
                (name: "Cream roadside cottage", mesh: cream, yaw: 0f, height: 1f),
                (name: "Sage roadside cottage", mesh: sage, yaw: 0f, height: .96f),
                (name: "Market cottage", mesh: cream, yaw: 90f, height: .86f),
                (name: "Gabled clock cottage", mesh: gold, yaw: -90f, height: .96f),
                (name: "Plaza cottage", mesh: sage, yaw: -90f, height: .89f)
            };
            var houses = new GameObject[plans.Length];
            for (int i = 0; i < plans.Length; i++)
            {
                Rect bounds = Town.Shops[i];
                var plan = plans[i];
                bool turned = plan.yaw != 0;
                float width = turned ? bounds.height : bounds.width;
                float depth = turned ? bounds.width : bounds.height;
                houses[i] = Place(plan.name, plan.mesh, bounds.center.x, bounds.center.y, plan.yaw,
                    new Vector3((width - .12f) / CottageWidth, plan.height, (depth - .12f) / CottageDepth));
            }

            void ScenicCottage(Mesh mesh, float x, float z, float yaw, float scale)
            {
                Place("Outlying cottage", mesh, x, z, yaw, Vector3.one * scale);
            }

            // The entrance pair shares the roadside kits and sits farther inside the opening camera's view.
            ScenicCottage(cream, -20.0f, 29, -18, .92f);
            ScenicCottage(sage, 20.2f, 27, 20, .95f);
            ScenicCottage(gold, 20.7f, 50, -34, .89f);
            ScenicCottage(cream, -22.0f, 65, 54, .97f);
            ScenicCottage(sage, 22.5f, 83, -35, .88f);
            ScenicCottage(cream, -8.5f, 107, 14, .90f);
            ScenicCottage(gold, 4.5f, 110, -12, .78f);

            void FenceRun(float x0, float z0, float x1, float z1)
            {
                var span = new Vector2(x1 - x0, z1 - z0);
                float yaw = Mathf.Atan2(span.x, span.y) * Mathf.Rad2Deg;
                Place("Snow-dusted rail fence", fence, (x0 + x1) * .5f, (z0 + z1) * .5f, yaw,
                    new Vector3(1, 1, span.magnitude / 3.2f));
            }

            Rect entry = Town.Areas[0].Bounds;
            FenceRun(entry.xMin - .35f, 2.6f, entry.xMin - .96f, 5.8f);
            FenceRun(entry.xMin - .83f, 6.45f, entry.xMin - .72f, 9.75f);
            FenceRun(entry.xMin - .82f, 10.45f, entry.xMin - 1.50f, 13.60f);
            FenceRun(entry.xMax + .72f, 8.75f, entry.xMax + 1.12f, 12.05f);
            Rect market = Town.Areas[1].Bounds;
            Rect plaza = Town.Areas[2].Bounds;
            Rect walk = Town.Areas[3].Bounds;
            FenceRun(market.xMin - 1.15f, 18.0f, market.xMin - 1.15f, 21.2f);
            FenceRun(market.xMin - .94f, 32.0f, market.xMin - .98f, 35.2f);
            FenceRun(plaza.xMax + 1.12f, 34.5f, plaza.xMax + 1.12f, 37.7f);
            FenceRun(walk.xMin - 1.37f, 56.0f, walk.xMin - 1.45f, 59.2f);
            FenceRun(walk.xMax + 1.42f, 68.3f, walk.xMax + 1.38f, 71.5f);
            FenceRun(walk.xMin - 1.35f, 83.5f, walk.xMin - 1.23f, 86.7f);

            void Fir(float x, float z, float yaw, float width, float height)
            {
                Place("Snow fir", fir, x, z, yaw, new Vector3(width, height, width));
            }

            Fir(-18.0f, 16.8f, 24, 1.04f, 1.14f);
            Fir(18.1f, 17.9f, -18, 1.09f, 1.20f);
            Fir(-18.4f, 36.3f, 58, .88f, 1.04f);
            Fir(18.6f, 35.3f, 18, .83f, .95f);

            var random = new System.Random(1842);
            float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            foreach (int side in new[] { -1, 1 })
            {
                // Open breaks near the cottages and tighter groups by the promenade.
                foreach (float z in new[] { -8f, -.5f, 8f, 41f, 46f, 55f, 59f, 71f, 76f, 89f, 94f })
                    Fir(side * Between(18.7f, 21.8f), z + Between(-.8f, .8f), Between(0, 360),
                        Between(.75f, 1.18f), Between(.78f, 1.30f));

                for (int i = 0; i < 7; i++)
                {
                    float z = 2 + i * 15 + Between(-3, 3);
                    Fir(side * Between(25.3f, 29f), z, Between(0, 360), Between(.73f, 1.05f), Between(.82f, 1.15f));
                }
            }
            for (int i = -3; i <= 3; i++)
            {
                Fir(i * 5.9f + Between(-.7f, .7f), -13 + Between(-1.5f, 1.5f), Between(0, 360), .92f, Between(.85f, 1.32f));
                Fir(i * 6.3f + Between(-.6f, .6f), 101 + Between(-1.15f, 1.15f), Between(0, 360), .88f, Between(.81f, 1.18f));
            }

            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 7; i++)
                {
                    Place("Forest edge", forest, side * (30f + Between(0, 5)), -9 + i * 18, side * 82,
                        new Vector3(Between(1.06f, 1.32f), Between(.85f, 1.14f), 1.30f), false);
                }
                for (int i = 0; i < 4; i++)
                {
                    Place("Snow foothill", foothill, side * (53 + i % 2 * 5), -16 + i * 43, side * (14 + i * 9),
                        new Vector3(30, Between(5.0f, 8.0f), 29), false);
                    Place("Blue ridge", ridge, side * (84 - i % 2 * 5), -29 + i * 53, side * (8 + i * 9),
                        new Vector3(38, Between(12, 19), 42), false);
                }
            }
            for (int i = -2; i <= 2; i++)
            {
                Place("Forest edge", forest, i * 16.5f, 115 + Between(-2, 2), Between(-9, 9), new Vector3(1.12f, 1, 1), false);
                Place("Forest edge", forest, i * 16.5f, -23 + Between(-2, 2), Between(-9, 9), new Vector3(1.12f, 1, 1), false);
                Place("Snow foothill", foothill, i * 23, 130, i * 27, new Vector3(30, Between(5, 9), 20), false);
                Place("Snow foothill", foothill, i * 23, -41, i * 29, new Vector3(28, Between(5, 8), 22), false);
                Place("Blue ridge", ridge, i * 34, 155 + i % 2 * 6, i * 19, new Vector3(45, Between(14, 23), 28), false);
                Place("Blue ridge", ridge, i * 34, -66 + i % 2 * 6, i * 22, new Vector3(44, Between(13, 21), 29), false);
            }
            return houses;
        }

        static ToyMesh Cottage(int wall, int trim, int door, float chimneyX, bool clock)
        {
            var model = new ToyMesh();
            const float halfWidth = WallWidth * .5f, halfDepth = WallDepth * .5f;
            model.Box(wall, 0, WallHeight * .5f, 0, WallWidth, WallHeight, WallDepth, .075f);
            model.Box(0x9B9E99, 0, .16f, 0, WallWidth + .12f, .36f, WallDepth + .1f, .075f);
            float gableShoulder = Mathf.Lerp(RidgeHeight, EaveHeight, halfDepth / EaveDepth) - .075f;
            float gableBase = WallHeight - .075f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * halfWidth;
                var front = new Vector3(x, gableBase, -halfDepth);
                var frontTop = new Vector3(x, gableShoulder, -halfDepth);
                var center = new Vector3(x, gableBase, 0);
                var peak = new Vector3(x, RidgeHeight - .075f, 0);
                var backTop = new Vector3(x, gableShoulder, halfDepth);
                var back = new Vector3(x, gableBase, halfDepth);
                if (side > 0)
                {
                    model.G.Quad(front, frontTop, peak, center, Hex(wall));
                    model.G.Quad(center, peak, backTop, back, Hex(wall));
                }
                else
                {
                    model.G.Quad(center, peak, frontTop, front, Hex(wall));
                    model.G.Quad(back, backTop, peak, center, Hex(wall));
                }
                Window(model, trim, 0, 1.34f, halfWidth, side * -90);
            }
            Window(model, trim, -1.48f, 1.33f, halfDepth, 0);
            Window(model, trim, 1.51f, 1.33f, halfDepth, 0);
            Window(model, trim, -.87f, 1.34f, halfDepth, 180);
            Window(model, trim, .87f, 1.34f, halfDepth, 180);

            model.Box(trim, .12f, 1.00f, -2.04f, .98f, 1.78f, .13f);
            model.Box(door, .12f, 1.00f, -2.113f, .79f, 1.62f, .055f, .025f);
            model.Box(0x53697A, .12f, 1.43f, -2.145f, .51f, .45f, .04f);
            model.Box(0xC7C0AF, .12f, 1.43f, -2.170f, .043f, .46f, .019f);
            model.Box(0xC5A474, .39f, .92f, -2.176f, .075f, .055f, .04f);
            model.Box(0xAFB7B7, .12f, .09f, -2.202f, 1.25f, .20f, .47f, .06f);

            Roof(model.G, trim);
            model.Box(0x93776C, chimneyX, 3.66f, .85f, .55f, 1.41f, .56f, .044f);
            model.Box(0x76665E, chimneyX, 4.30f, .85f, .67f, .16f, .65f, .035f);
            model.Box(Snow, chimneyX, 4.40f, .85f, .69f, .12f, .67f, .056f);
            if (clock)
            {
                model.Post(trim, -2.694f, 2.75f, 0, .31f, .31f, .13f, 16, 0, 90);
                model.Post(0xEFE5D2, -2.774f, 2.75f, 0, .254f, .254f, .065f, 16, 0, 90);
                model.Box(0x453E36, -2.813f, 2.818f, -.038f, .026f, .167f, .025f, .006f, -29);
                model.Box(0x453E36, -2.813f, 2.735f, .058f, .026f, .114f, .025f, .006f, -74);
            }
            return model;
        }

        static void Window(ToyMesh model, int trim, float x, float y, float depth, float yaw)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            void Part(int color, float offset, float height, float projection, float w, float h, float d, float bevel)
            {
                Vector3 p = rotation * new Vector3(x + offset, y + height, -depth - projection);
                model.Box(color, p.x, p.y, p.z, w, h, d, bevel, yaw: yaw);
            }

            Part(trim, 0, 0, .02f, .92f, .98f, .12f, .038f);
            Part(0x50687C, 0, .02f, .086f, .72f, .79f, .026f, .012f);
            Part(0x77939F, -.185f, .217f, .100f, .33f, .36f, .012f, .005f);
            Part(0xC8C4B6, 0, .02f, .119f, .048f, .81f, .033f, .007f);
            Part(0xC8C4B6, 0, .02f, .120f, .74f, .042f, .033f, .007f);
            Part(0xB5B4A8, 0, -.49f, .10f, 1.00f, .12f, .23f, .036f);
            Part(Snow, 0, -.416f, .112f, .95f, .064f, .18f, .030f);
        }

        static void Roof(Clay geometry, int trim)
        {
            float[] roofZ = { -EaveDepth, 0, EaveDepth };
            float Height(float z) => Mathf.Lerp(RidgeHeight, EaveHeight, Mathf.Abs(z) / EaveDepth);
            Vector3 RoofPoint(float x, float z, float offset = 0) => new Vector3(x, Height(z) + offset, z);

            Color32 fascia = Hex(trim);
            Color32 underside = Hex(0x5F544F);
            for (int i = 0; i < roofZ.Length - 1; i++)
            {
                float z = roofZ[i], next = roofZ[i + 1];
                var a = RoofPoint(-RoofHalfWidth, z);
                var b = RoofPoint(-RoofHalfWidth, next);
                var c = RoofPoint(RoofHalfWidth, next);
                var d = RoofPoint(RoofHalfWidth, z);
                var drop = Vector3.down * .12f;
                geometry.Quad(a, b, c, d, fascia);
                geometry.Quad(d + drop, c + drop, b + drop, a + drop, underside);
                geometry.Quad(b, a, a + drop, b + drop, fascia);
                geometry.Quad(d, c, c + drop, d + drop, fascia);
            }
            var front = RoofPoint(-RoofHalfWidth, -EaveDepth);
            var back = RoofPoint(RoofHalfWidth, EaveDepth);
            var width = Vector3.right * CottageWidth;
            var down = Vector3.down * .12f;
            geometry.Quad(front, front + width, front + width + down, front + down, fascia);
            geometry.Quad(back, back - width, back - width + down, back + down, fascia);

            float[] capX = { -2.91f, -2.76f, -1.85f, -.82f, .27f, 1.39f, 2.76f, 2.91f };
            float[] capZ = { -2.34f, -2.32f, -2.10f, -1.01f, -.33f, 0, .35f, 1.20f, 2.11f, 2.29f, 2.34f };
            float[] thickness = { -.013f, .13f, .32f, .38f, .344f, .283f, .366f, .405f, .36f, .127f, -.013f };
            Vector3 Cap(int i, int j)
            {
                float x = capX[i], z = capZ[j];
                float side = Mathf.Abs(z) / EaveDepth;
                z += .076f * side * side * Mathf.Sin(x * 2.03f + z * 1.32f);
                bool end = i == 0 || i == capX.Length - 1;
                if (end) z *= .955f;
                float offset = end ? -.012f : thickness[j] + .026f * Mathf.Sin(x * 2.1f + z) * (1 - .5f * side);
                return RoofPoint(x, z, offset);
            }

            for (int i = 0; i < capX.Length - 1; i++)
            for (int j = 0; j < capZ.Length - 1; j++)
            {
                bool rim = i == 0 || i == capX.Length - 2 || j == 0 || j == capZ.Length - 2;
                geometry.Quad(Cap(i, j), Cap(i, j + 1), Cap(i + 1, j + 1), Cap(i + 1, j), Hex(rim ? SnowEdge : Snow));
            }
        }

        static ToyMesh Fence()
        {
            var model = new ToyMesh();
            for (int i = -1; i <= 1; i++)
            {
                float z = i * 1.6f;
                float y = .53f + .035f * i;
                int timber = i == 0 ? 0x8E7865 : 0x816C5C;
                model.Box(timber, .021f * i, y, z, .17f, 1.12f, .18f, .026f, i * -2, 0, i * 1.6f);
                model.Box(Snow, .020f * i, y + .567f, z, .19f, .085f, .19f, .040f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * .80f;
                model.Box(0x97816D, 0, .40f, z, .115f, .135f, 1.60f, .029f, side * 2.0f);
                model.Box(0xA18A73, 0, .76f, z, .121f, .152f, 1.60f, .027f, side * -1.3f);
                model.Box(Snow, 0, .842f, z - .015f * side, .124f, .065f, 1.53f, .029f, side * -1.3f);
            }
            return model;
        }

        static ToyMesh SnowFir()
        {
            var model = new ToyMesh();
            model.Post(0x796354, 0, .72f, 0, .17f, .085f, 1.5f, 9);
            float[] bases = { .66f, 1.55f, 2.39f, 3.12f };
            float[] radii = { 1.44f, 1.13f, .84f, .55f };
            float[] heights = { 1.88f, 1.75f, 1.63f, 1.46f };
            const int sides = 12;
            for (int tier = 0; tier < bases.Length; tier++)
            {
                Vector3 Tip(float dy) => new Vector3(.07f * tier - .10f, bases[tier] + heights[tier] + dy, .025f * tier);
                Vector3 Ring(int index, float radial, float level, float scallop)
                {
                    float angle = 2 * Mathf.PI * index / sides + .25f * tier;
                    float lobe = Mathf.Cos(angle * 6 + tier);
                    float radius = radii[tier] * radial * (1 + .08f * lobe + .05f * Mathf.Sin(angle * 3 + tier));
                    return new Vector3(.07f * tier - .10f + radius * Mathf.Cos(angle),
                        bases[tier] + heights[tier] * level - lobe * scallop, .025f * tier + radius * Mathf.Sin(angle));
                }

                var baseCenter = new Vector3(.07f * tier - .10f, bases[tier] + .035f, .025f * tier);
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    Vector3 hem = Ring(i, 1, .105f, .046f), hemNext = Ring(next, 1, .105f, .046f);
                    Vector3 branch = Ring(i, .66f, .36f, .015f), branchNext = Ring(next, .66f, .36f, .015f);
                    model.G.Tri(baseCenter, hem, hemNext, Hex(0x3B534A));
                    model.G.Quad(hem, branch, branchNext, hemNext, Hex(tier % 2 == 0 ? 0x4E6D5D : 0x597865));
                    model.G.Tri(branch, Tip(0), branchNext, Hex(0x537465));

                    Vector3 edge = Ring(i, .88f, .17f, .062f), edgeNext = Ring(next, .88f, .17f, .062f);
                    Vector3 roll = Ring(i, .95f, .25f, .051f), rollNext = Ring(next, .95f, .25f, .051f);
                    Vector3 shoulder = Ring(i, .71f, .46f, .022f), shoulderNext = Ring(next, .71f, .46f, .022f);
                    Vector3 crown = Ring(i, .29f, .78f, .008f), crownNext = Ring(next, .29f, .78f, .008f);
                    model.G.Quad(edge, roll, rollNext, edgeNext, Hex(SnowEdge));
                    model.G.Quad(roll, shoulder, shoulderNext, rollNext, Hex(Snow));
                    model.G.Quad(shoulder, crown, crownNext, shoulderNext, Hex(Snow));
                    model.G.Tri(crown, Tip(.13f), crownNext, Hex(Snow));
                }
            }
            return model;
        }

        static ToyMesh Forest()
        {
            var model = new ToyMesh();
            for (int i = 0; i < 11; i++)
            {
                float height = 2.4f + (i * 11 % 7) * .43f;
                float x = (i - 5) * 1.66f;
                float z = 1.06f * Mathf.Sin(i * 2.20f);
                int tint = i % 3 == 0 ? 0x79949F : 0x8EA6AF;
                model.Post(0x7A8B8D, x, height * .10f, z, .12f, .08f, height * .23f, 6);
                // 원경에도 가까운 전나무와 같은 눈 덮인 가지 두 단을 남긴다.
                model.Post(tint, x, height * .33f, z, height * .27f, .09f, height * .42f, 7);
                model.Post(0xC9DBED, x, height * .415f, z, height * .255f, .08f, height * .45f, 7);
                model.Post(tint, x + .04f, height * .62f, z, height * .20f, .04f, height * .46f, 7);
                model.Post(0xDCE8F5, x + .04f, height * .73f, z, height * .19f, .009f, height * .55f, 7);
            }
            return model;
        }

        static ToyMesh Hill(int baseColor, int topColor)
        {
            var model = new ToyMesh();
            const int sides = 18;
            float[] sizes = { 1, .84f, .60f, .32f, .13f };
            float[] heights = { -.055f, .20f, .57f, .86f, .98f };
            Vector3 Ring(int i, int level)
            {
                float a = 2 * Mathf.PI * i / sides;
                float r = sizes[level] * (.94f + .085f * Mathf.Sin(3 * a + .7f) + .04f * Mathf.Cos(5 * a));
                float folded = level == 0 ? 0 : Mathf.Sin(2 * a + .82f) * .09f * sizes[level];
                return new Vector3(Mathf.Cos(a) * r - level * .030f, heights[level] + folded, Mathf.Sin(a) * r + level * .023f);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                for (int level = 0; level < sizes.Length - 1; level++)
                    model.G.Quad(Ring(i, level), Ring(i, level + 1), Ring(next, level + 1), Ring(next, level),
                        Hex(level == 0 ? baseColor : topColor));
                model.G.Tri(Ring(i, 4), new Vector3(-.13f, 1.01f, .09f), Ring(next, 4), Hex(topColor));
            }
            return model;
        }
    }
}
