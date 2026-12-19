using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    internal static class WinterDetails
    {
        const int Snow = 0xF3F9FF, SnowShade = 0xDCE9F4;
        const int Timber = 0x806B59, WornWood = 0xA38A73, Iron = 0x47565D;

        public static void Build(Transform root, GameObject[] houses, Material paint, Func<string, Clay, Mesh> bake)
        {
            var window = bake("Winter_DetailWarmPanes", WarmPanes().G);
            var lamp = bake("Winter_DetailDoorLantern", DoorLantern().G);
            var chimney = bake("Winter_DetailChimneyCap", ChimneyCap().G);
            var wood = bake("Winter_DetailWoodpile", Woodpile().G);
            var mail = bake("Winter_DetailMailbox", Mailbox().G);
            var sign = bake("Winter_DetailWaypost", Waypost().G);
            var fence = bake("Winter_DetailBuriedFence", BuriedFence().G);
            var snowman = bake("Winter_DetailSnowman", Snowman().G);
            var shed = bake("Winter_DetailShed", Shed().G);
            var fir = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/prototype/Meshes/Winter_SnowFir.asset");

            Transform Put(Transform parent, string name, Mesh mesh, Vector3 position, float yaw = 0,
                float scale = 1, bool castShadow = true)
            {
                var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                var t = obj.transform;
                t.SetParent(parent, false);
                t.localPosition = position;
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                t.localScale = Vector3.one * scale;
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = paint;
                if (!castShadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
                return t;
            }

            // Anchors share the cottage kit's coordinate system. The scene builder can mirror each
            // cottage's visibility through its named group under the detail root.
            var chimneyXs = new[] { -1.35f, 1.30f, -1.35f, 1.52f, 1.30f };
            for (int i = 0; i < houses.Length && i < chimneyXs.Length; i++)
            {
                if (!houses[i]) continue;
                var cottage = houses[i].transform;
                var group = new GameObject($"House {i}").transform;
                group.SetParent(root, false);
                group.SetPositionAndRotation(cottage.position, cottage.rotation);
                group.localScale = new Vector3(
                    root.InverseTransformVector(cottage.TransformVector(Vector3.right)).magnitude,
                    root.InverseTransformVector(cottage.TransformVector(Vector3.up)).magnitude,
                    root.InverseTransformVector(cottage.TransformVector(Vector3.forward)).magnitude);

                float frontWindow = i % 2 == 0 ? -1.48f : 1.51f;
                Put(group, "Warm front window", window, new Vector3(frontWindow, 1.33f, -2.12f), castShadow: false);
                if (i == 0 || i == 1 || i == 3)
                    Put(group, "Warm gable window", window, new Vector3(-2.77f, 1.34f, 0), 90, castShadow: false);
                Put(group, "Porch lantern", lamp, new Vector3(.83f, 1.93f, -2.019f));
                Put(group, "Rounded chimney snow", chimney, new Vector3(chimneyXs[i], 4.43f, .85f), castShadow: false);

                switch (i)
                {
                    case 0:
                        Put(group, "Front-yard firewood", wood, new Vector3(-2.12f, 0, -3.20f), -7, .96f);
                        break;
                    case 1:
                        Put(group, "Gable-side firewood", wood, new Vector3(-3.74f, 0, 1.96f), 90, .86f);
                        break;
                    case 3:
                        Put(group, "Back-wall firewood", wood, new Vector3(1.25f, 0, 3.02f), 180, .86f);
                        break;
                }
            }

            Rect entry = Town.Areas[0].Bounds;
            Rect park = Town.Areas[3].Bounds;
            Put(root, "Left cottage mailbox", mail, new Vector3(entry.xMin - .72f, 0, 1.08f), -10);
            Put(root, "Right cottage mailbox", mail, new Vector3(entry.xMax + .68f, 0, 4.50f), 17);
            Put(root, "Entrance waypost", sign, new Vector3(entry.xMin - .38f, 0, 10.10f), -13);
            Put(root, "Park waypost", sign, new Vector3(park.xMax + 1.68f, 0, park.yMin + 1.40f), 145, .94f);
            Put(root, "Left entrance fence", fence, new Vector3(entry.xMin - .64f, 0, -.20f), 4);
            Put(root, "Right entrance fence", fence, new Vector3(entry.xMax + .91f, 0, 6.53f), 4);
            Put(root, "Entrance snowman", snowman, new Vector3(entry.xMin - 2.55f, 0, 11.43f), 30);
            Put(root, "Park snowman", snowman, new Vector3(park.xMax + 2.44f, 0, 63.40f), -22, .85f);
            Put(root, "Plaza utility shed", shed, new Vector3(17.80f, 0, 30.78f), 15);
            Put(root, "Woodlot shed", shed, new Vector3(-18.62f, 0, 51.80f), 41, .85f);

            if (fir)
            {
                Put(root, "Left verge fir", fir, new Vector3(-16.03f, 0, 8.68f), 37, 1.24f);
                Put(root, "Left grove fir", fir, new Vector3(-18.48f, 0, 13.19f), 12, 1.08f);
                Put(root, "Right verge fir", fir, new Vector3(16.22f, 0, 13.74f), 61, 1.21f);
                Put(root, "Right grove fir", fir, new Vector3(18.83f, 0, 21.69f), -28, 1.11f);
            }
        }

        static ToyMesh WarmPanes()
        {
            var m = new ToyMesh();
            m.Box(0xF2CE91, -.184f, .214f, 0, .314f, .347f, .019f, .008f);
            m.Box(0xE5B67B, .184f, .214f, 0, .314f, .347f, .019f, .008f);
            m.Box(0xD1A374, -.184f, -.176f, 0, .314f, .345f, .019f, .008f);
            m.Box(0xDDB381, .184f, -.176f, 0, .314f, .345f, .019f, .008f);
            return m;
        }

        static ToyMesh DoorLantern()
        {
            var m = new ToyMesh();
            const int Brass = 0xAA8F65;
            m.Box(Iron, 0, .04f, -.014f, .125f, .263f, .072f);
            m.Box(Iron, 0, .09f, -.118f, .058f, .061f, .255f);
            m.Box(Iron, 0, -.023f, -.228f, .257f, .077f, .221f);
            m.Box(0xF5BA6E, 0, -.161f, -.228f, .188f, .211f, .167f, .020f);
            m.Box(Brass, 0, -.111f, -.314f, .159f, .056f, .012f, .005f);
            m.Box(Iron, 0, -.275f, -.228f, .229f, .057f, .209f);
            for (int side = -1; side <= 1; side += 2)
                m.Box(Iron, .093f * side, -.157f, -.309f, .026f, .225f, .028f, .006f, roll: side * -4);
            m.Post(Iron, 0, .049f, -.228f, .175f, .072f, .105f, 8);
            m.Ball(Snow, .015f, .097f, -.23f, .30f, .108f, .28f, 9);
            return m;
        }

        static ToyMesh ChimneyCap()
        {
            var m = new ToyMesh();
            m.Ball(SnowShade, -.012f, .02f, .012f, .742f, .168f, .72f, 12);
            m.Ball(Snow, .026f, .074f, -.022f, .688f, .195f, .665f, 12);
            return m;
        }

        static ToyMesh Woodpile()
        {
            var m = new ToyMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(Timber, side * .66f, .08f, 0, .14f, .17f, 1.00f);
                m.Box(0x7D6756, side * .82f, .78f, -.06f, .13f, 1.58f, .15f, roll: side * 2);
            }
            for (int row = 0; row < 5; row++)
            {
                int logs = row % 2 == 0 ? 5 : 4;
                for (int j = 0; j < logs; j++)
                {
                    float x = (j - (logs - 1) * .5f) * .301f;
                    float y = .30f + row * .235f + .018f * Mathf.Sin(j * 5 + row);
                    float radius = .132f + .017f * Mathf.Cos(j * 4 + row * 5);
                    float length = .74f + .13f * Mathf.Sin(j * 4 + row * 7);
                    float z = .08f * Mathf.Sin(j * 2 + row);
                    m.Post((j + row) % 2 == 0 ? 0x745440 : 0x846049, x, y, z, radius, radius * .91f, length, 8, 90);
                    m.Post(0xC29768, x, y, z - length * .5f, radius * .83f, radius * .83f, .012f, 8, 90);
                    m.Post(0xB28156, x + .028f, y + .011f, z - length * .5f - .007f, radius * .29f, radius * .29f, .005f, 7, 90);
                }
            }
            m.Box(Timber, 0, 1.46f, .015f, 1.87f, .11f, 1.02f, .027f, -7);
            m.Ball(Snow, -.30f, 1.54f, -.09f, 1.23f, .19f, .99f, 10);
            m.Ball(Snow, .34f, 1.55f, .028f, 1.17f, .23f, .97f, 10);
            return m;
        }

        static ToyMesh Mailbox()
        {
            var m = new ToyMesh();
            m.Box(Timber, 0, .65f, 0, .145f, 1.32f, .145f, .027f, pitch: -2);
            m.Box(WornWood, 0, 1.245f, .034f, .48f, .105f, .62f, .025f);
            m.Box(0x4C6269, 0, 1.42f, .034f, .412f, .293f, .580f, .072f);
            m.Box(0x687A7B, 0, 1.42f, -.261f, .361f, .248f, .037f, .068f);
            m.Box(Iron, 0, 1.470f, -.284f, .090f, .037f, .036f, .012f);
            m.Box(0xA04335, .228f, 1.584f, .073f, .041f, .328f, .050f, .010f, pitch: -7);
            m.Box(0xB85342, .229f, 1.723f, -.015f, .044f, .132f, .182f, .015f, pitch: -7);
            m.Ball(Snow, -.012f, 1.566f, .031f, .420f, .160f, .573f, 10);
            return m;
        }

        static ToyMesh Waypost()
        {
            var m = new ToyMesh();
            m.Box(Timber, 0, .76f, 0, .152f, 1.54f, .16f, .028f, roll: 4);
            m.Box(WornWood, -.082f, 1.27f, -.075f, .83f, .265f, .108f, .026f, roll: 3);
            var point = new Vector3(.569f, 1.297f, -.076f);
            var tipFront = point + new Vector3(0, 0, -.054f);
            var low = new Vector3(.326f, 1.165f, -.13f);
            var high = new Vector3(.326f, 1.428f, -.13f);
            var offset = Vector3.forward * .108f;
            var wood = Hex(WornWood);
            m.G.Tri(low, high, tipFront, wood);
            m.G.Tri(tipFront + offset, high + offset, low + offset, wood);
            m.G.Quad(high, high + offset, tipFront + offset, tipFront, wood);
            m.G.Quad(tipFront, tipFront + offset, low + offset, low, wood);
            m.Box(Snow, -.135f, 1.427f, -.077f, .797f, .072f, .132f, .032f, roll: 3);
            m.Ball(Snow, -.052f, 1.517f, -.016f, .217f, .129f, .202f, 9);
            m.Post(0x625244, -.317f, 1.249f, -.138f, .023f, .023f, .019f, 6, 90);
            m.Post(0x625244, .125f, 1.274f, -.139f, .023f, .023f, .019f, 6, 90);
            return m;
        }

        static ToyMesh BuriedFence()
        {
            var m = new ToyMesh();
            for (int i = -1; i <= 1; i++)
            {
                float z = i * 1.50f;
                float y = .50f + .036f * i;
                m.Box(Timber, i * .015f, y, z, .18f, 1.03f, .19f, .027f, pitch: i * 3, roll: i * -3);
                m.Ball(Snow, i * .027f, y + .521f, z, .226f, .153f, .230f, 10);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float z = .75f * side;
                m.Box(0x94806A, 0, .32f, z, .118f, .139f, 1.50f, .036f, side * 1.9f);
                m.Box(WornWood, 0, .63f, z, .128f, .156f, 1.50f, .032f, side * -2.5f);
                m.Box(SnowShade, -.003f, .718f, z, .158f, .113f, 1.44f, .05f, side * -2.5f);
                m.Ball(Snow, -.006f, .765f + .009f * side, z + .084f, .166f, .120f, 1.24f, 10);
            }
            return m;
        }

        static ToyMesh Snowman()
        {
            var m = new ToyMesh();
            const int Coal = 0x4B5050, Scarf = 0x9F5548;
            m.Ball(Snow, 0, .39f, 0, .96f, .92f, .89f, 13);
            m.Ball(Snow, -.025f, .98f, -.028f, .66f, .65f, .63f, 12);
            m.Ball(Snow, .010f, 1.425f, -.046f, .49f, .49f, .48f, 12);
            m.Post(Scarf, -.004f, 1.249f, -.036f, .214f, .220f, .088f, 12);
            m.Box(Scarf, .169f, 1.104f, -.171f, .125f, .291f, .092f, .035f, 19, 12, 24);
            m.Post(Coal, .028f, 1.641f, -.036f, .281f, .275f, .048f, 11, roll: -8);
            m.Post(Iron, .039f, 1.755f, -.035f, .170f, .155f, .212f, 11, roll: -8);
            m.Ball(Snow, .051f, 1.874f, -.026f, .334f, .082f, .310f, 10);
            m.Ball(Coal, -.079f, 1.461f, -.268f, .052f, .054f, .042f, 7);
            m.Ball(Coal, .087f, 1.471f, -.265f, .047f, .050f, .043f, 7);
            m.Post(0xBC7542, .008f, 1.411f, -.328f, .048f, .010f, .177f, 8, -85);
            m.Ball(Coal, -.033f, 1.066f, -.326f, .061f, .059f, .04f, 7);
            m.Ball(Coal, -.028f, .912f, -.336f, .054f, .053f, .038f, 7);
            m.Post(Timber, -.433f, 1.118f, .025f, .031f, .013f, .49f, 6, 13, 56);
            m.Post(Timber, .421f, 1.095f, -.009f, .030f, .011f, .42f, 7, -12, -53);
            m.Post(Timber, -.574f, 1.263f, .046f, .018f, .008f, .194f, 6, -17, 28);
            return m;
        }

        static ToyMesh Shed()
        {
            var m = new ToyMesh();
            const int Siding = 0x93685B, Trim = 0x69564C, Boards = 0x81594C;
            m.Box(Siding, 0, .91f, 0, 2.82f, 1.84f, 2.25f, .051f);
            m.Box(0x9C9C92, 0, .10f, 0, 2.87f, .22f, 2.29f, .044f);
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float z = dir * 1.125f;
                var left = new Vector3(-1.41f, 1.77f, z);
                var peak = new Vector3(0, 2.68f, z);
                var right = new Vector3(1.41f, 1.77f, z);
                if (dir < 0) m.G.Tri(left, peak, right, Hex(Siding));
                else m.G.Tri(right, peak, left, Hex(Siding));
                m.Box(Trim, dir * 1.367f, .95f, -1.122f, .113f, 1.755f, .125f);
                m.Box(Trim, dir * 1.367f, .95f, 1.122f, .113f, 1.755f, .125f);
                m.Box(Trim, dir * .78f, 2.236f, 0, 1.82f, .128f, 2.73f, .030f, roll: -dir * 29);
                m.Box(SnowShade, dir * .77f, 2.326f, 0, 1.785f, .17f, 2.67f, .066f, roll: -dir * 29);
                m.Box(Snow, dir * .766f, 2.385f, .012f, 1.772f, .19f, 2.62f, .072f, roll: -dir * 29);
            }
            m.Ball(Snow, 0, 2.80f, 0, .44f, .19f, 2.57f, 12);
            m.Box(Trim, -.37f, .973f, -1.150f, 1.49f, 1.69f, .104f);
            for (int i = 0; i < 5; i++)
            {
                int tint = i % 2 == 0 ? Boards : Siding;
                m.Box(tint, -.93f + i * .28f, .979f, -1.208f, .27f, 1.54f, .064f, .020f);
            }
            m.Box(Trim, -.39f, 1.007f, -1.250f, 1.70f, .088f, .061f, .017f, roll: 46);
            m.Box(Iron, .183f, 1.013f, -1.261f, .054f, .15f, .043f, .013f);
            m.Box(Trim, .794f, 1.246f, -1.153f, .55f, .49f, .102f);
            m.Box(0xA6A294, .794f, 1.251f, -1.208f, .405f, .351f, .024f, .012f);
            m.Box(Trim, .794f, 1.250f, -1.227f, .046f, .354f, .026f, .009f);
            m.Box(0xAAA497, .794f, 1.005f, -1.216f, .60f, .084f, .215f, .030f);
            m.Ball(Snow, .797f, 1.059f, -1.234f, .57f, .064f, .186f, 10);
            return m;
        }
    }
}
