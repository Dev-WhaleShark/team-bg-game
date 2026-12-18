using System;
using System.Collections.Generic;
using UnityEngine;

namespace CheeseStorm
{
    public static class MouseWorkshop
    {
        public static GameObject Build(Func<string, Material> mat)
        {
            if (mat == null) throw new ArgumentNullException(nameof(mat));
            var root = new GameObject("Mouse Worker");
            try
            {
                new Workshop(mat).BuildMouse(root);
                return root;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        private sealed class Workshop
        {
            private const string Fur = "A38B7F", FurShade = "81695E", Muzzle = "E5C9A7", Peach = "F2AB91";
            private const string Sole = "594238", Boot = "8D6147", Nose = "100D11", Ivory = "FFF0D2";
            private const string Fabric = "077F92", Trim = "63C2BD", Buckle = "F1BA63";
            private const string Steel = "A4BCC8", Edge = "DFECEB", Slate = "456078", Rubber = "263440";
            private const string Orange = "E49B49", Amber = "A55835";

            private readonly Func<string, Material> mat;
            private readonly List<Renderer> fabric = new List<Renderer>();
            private readonly List<Renderer> trim = new List<Renderer>();

            public Workshop(Func<string, Material> mat) => this.mat = mat;

            public void BuildMouse(GameObject root)
            {
                Transform torso = Pivot(root.transform, "Body", Vector3.zero);
                FabricPart(Ball(torso, "Coveralls", Fabric, 0f, .68f, 0f, .86f, .85f, .65f));
                FabricPart(Ball(torso, "Bib", Trim, 0f, .73f, .292f, .56f, .49f, .16f), true);
                FabricPart(Ball(torso, "Bib Pocket", Fabric, 0f, .68f, .365f, .29f, .19f, .06f));
                Ball(torso, "Pocket Seam", Ivory, 0f, .727f, .393f, .20f, .018f, .017f);
                FabricPart(Ball(torso, "Back Pocket", Trim, 0f, .75f, -.316f, .35f, .236f, .094f), true);
                Ball(torso, "Back Pocket Seam", Ivory, 0f, .786f, -.356f, .235f, .018f, .019f);
                Ball(torso, "Head", Fur, 0f, 1.15f, .12f, .87f, .71f, .72f);
                Ball(torso, "Chin", Muzzle, 0f, 1.025f, .414f, .55f, .28f, .32f);
                Ball(torso, "Smile", FurShade, 0f, .985f, .553f, .19f, .063f, .048f);
                Ball(torso, "Nose", Nose, 0f, 1.166f, .622f, .191f, .126f, .143f);
                Ball(torso, "Nose Shine", "8E7C79", -.035f, 1.20f, .673f, .057f, .022f, .017f);
                Ball(torso, "Forehead Tuft", Fur, -.097f, 1.452f, .229f, .185f, .182f, .17f, 16f, 0f, 34f);

                var ears = new Transform[2];
                var boots = new Transform[2];
                var legs = new Transform[2];
                var sleeves = new Transform[2];
                var hands = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    ears[i] = BuildFaceSide(torso, side);
                    FabricPart(Ball(torso, "Shoulder Strap", Trim, .242f * side, .94f, .236f,
                        .107f, .30f, .095f, -29f, 0f, -15f * side), true);
                    Ball(torso, "Brass Snap", Buckle, .205f * side, .861f, .333f, .093f, .093f, .046f, -23f);

                    boots[i] = Pivot(root.transform, "Boot", Vector3.zero);
                    Ball(boots[i], "Rubber Sole", Sole, 0f, .047f, .074f, .32f, .094f, .44f);
                    Ball(boots[i], "Leather Upper", Boot, 0f, .111f, .07f, .30f, .192f, .418f);
                    FabricPart(Ball(boots[i], "Trouser Cuff", Trim, 0f, .195f, -.017f, .244f, .11f, .255f), true);
                    legs[i] = Part(torso, "Trouser Leg", PrimitiveType.Capsule, Fabric, Vector3.zero, Vector3.one);
                    FabricPart(legs[i]);

                    sleeves[i] = Part(torso, "Sleeve", PrimitiveType.Capsule, Fabric, Vector3.zero, Vector3.one);
                    FabricPart(sleeves[i]);
                    hands[i] = Pivot(torso, "Grip", Vector3.zero);
                    FabricPart(Ball(hands[i], "Sleeve Cuff", Trim, 0f, -.078f, 0f, .198f, .095f, .203f), true);
                    Ball(hands[i], "Paw", Muzzle, 0f, .006f, 0f, .219f, .199f, .196f);
                    Ball(hands[i], "Thumb", "D6B192", -.075f * side, .027f, .064f, .097f, .116f, .106f);
                }

                MouseActor actor = root.AddComponent<MouseActor>();
                actor.Configure(torso, BuildTail(torso), ears, boots, legs, sleeves, hands, fabric.ToArray(), trim.ToArray(),
                    new[] { Suit(Fabric, Trim), Suit("BA4438", "ED8466"), Suit("784498", "BC8FD6"), Suit("315EC0", "80AEF1") },
                    new[] { BuildSpoon(root.transform), BuildTrowel(root.transform), BuildSnowShovel(root.transform), BuildHarvester(root.transform) });
                actor.Pose(0, 0, 1f, 0f, false, 0f);
            }

            private Transform BuildFaceSide(Transform torso, float side)
            {
                Transform ear = Pivot(torso, "Ear", new Vector3(.435f * side, 1.36f, .073f));
                Ball(ear, "Fur Rim", FurShade, 0f, .065f, 0f, .49f, .484f, .161f);
                Ball(ear, "Apricot Ear", Peach, 0f, .069f, .051f, .411f, .405f, .12f);
                Ball(ear, "Inner Fold", "CA7E79", -.031f * side, .032f, .096f, .259f, .258f, .067f);
                Ball(ear, "Soft Edge", "F7BDA3", .014f * side, .089f, .116f, .192f, .179f, .032f);

                Ball(torso, "Eye Rim", FurShade, .215f * side, 1.287f, .404f, .185f, .22f, .11f, -25f, 22f * side);
                Ball(torso, "Eye", "211A20", .218f * side, 1.296f, .445f, .118f, .164f, .075f, -25f, 22f * side);
                Ball(torso, "Catchlight", Ivory, .218f * side - .02f, 1.329f, .472f, .043f, .045f, .033f);
                Ball(torso, "Brow", FurShade, .207f * side, 1.42f, .352f, .14f, .044f, .04f, -30f, 16f * side, 12f * side);
                Ball(torso, "Muzzle Pad", Muzzle, .116f * side, 1.085f, .504f, .323f, .223f, .241f, -10f, 0f, -10f * side);
                Ball(torso, "Whisker Spot", FurShade, .193f * side, 1.089f, .608f, .033f, .029f, .03f);
                Ball(torso, "Incisor", Ivory, .034f * side, .981f, .581f, .062f, .079f, .044f, 8f, 0f, 3f * side);
                Rod(torso, "Upper Whisker", "AD8E7A", new Vector3(.20f * side, 1.087f, .585f),
                    new Vector3(.421f * side, 1.132f, .56f), .013f);
                Rod(torso, "Lower Whisker", "AD8E7A", new Vector3(.20f * side, 1.060f, .577f),
                    new Vector3(.405f * side, 1.017f, .548f), .011f);
                return ear;
            }

            private Transform BuildTail(Transform torso)
            {
                Transform tail = Pivot(torso, "Tail", new Vector3(0f, .44f, -.225f));
                Vector3[] points = { Vector3.zero, new Vector3(.03f, -.07f, -.22f), new Vector3(.13f, -.17f, -.43f),
                    new Vector3(.29f, -.24f, -.59f), new Vector3(.49f, -.25f, -.66f), new Vector3(.67f, -.19f, -.60f),
                    new Vector3(.77f, -.10f, -.48f), new Vector3(.78f, -.055f, -.37f) };
                for (int i = 0; i < points.Length - 1; i++)
                    Rod(tail, "Tail Curve", i == 0 ? "B86F6E" : "D98F8B", points[i], points[i + 1], .09f - .01f * i);
                return tail;
            }

            private MouseActor.ToolRig BuildSpoon(Transform root)
            {
                Vector3 grip = new Vector3(.29f, .01f, .023f);
                var tool = Tool(root, "Teaspoon", new Vector3(0f, .65f, .49f), Vector3.zero, grip);
                Rod(tool.mount, "Spoon Handle", Edge, new Vector3(.335f, .04f, -.065f), new Vector3(.09f, -.351f, .587f), .078f);
                Ball(tool.mount, "Spoon Back", Slate, .06f, -.403f, .695f, .397f, .103f, .49f, 9f, -15f);
                Ball(tool.mount, "Polished Rim", Edge, .06f, -.365f, .695f, .43f, .071f, .51f, 9f, -15f);
                Ball(tool.mount, "Spoon Bowl", Steel, .06f, -.337f, .698f, .334f, .026f, .402f, 9f, -15f);
                return tool;
            }

            private MouseActor.ToolRig BuildTrowel(Transform root)
            {
                var tool = Tool(root, "Garden Trowel", new Vector3(0f, .68f, .49f),
                    new Vector3(-.16f, .015f, .023f), new Vector3(-.031f, -.111f, .278f));
                Rod(tool.mount, "Wooden Shaft", Boot, new Vector3(-.155f, .018f, .025f), new Vector3(.19f, -.343f, .73f), .096f);
                Rod(tool.mount, "End Grip", "668169", new Vector3(-.28f, .015f, .023f), new Vector3(-.025f, .015f, .023f), .11f);
                Rod(tool.mount, "Shaft Collar", Edge, new Vector3(.14f, -.307f, .64f), new Vector3(.191f, -.35f, .75f), .135f);
                Ball(tool.mount, "Forged Blade", Slate, .20f, -.421f, .99f, .445f, .10f, .82f, 10f, 5f);
                Ball(tool.mount, "Sharpened Edge", Edge, .20f, -.386f, 1.027f, .475f, .062f, .82f, 10f, 5f);
                Ball(tool.mount, "Blade Ridge", Steel, .20f, -.355f, .973f, .331f, .057f, .64f, 10f, 5f);
                return tool;
            }

            private MouseActor.ToolRig BuildSnowShovel(Transform root)
            {
                var tool = Tool(root, "Snow Shovel", new Vector3(0f, .71f, .46f),
                    new Vector3(-.23f, .014f, .08f), new Vector3(.12f, -.10f, .347f));
                Rod(tool.mount, "Cross Grip", Rubber, new Vector3(-.34f, .014f, .08f), new Vector3(.24f, .014f, .08f), .104f);
                Rod(tool.mount, "Shovel Shaft", Boot, new Vector3(.12f, .014f, .08f), new Vector3(.12f, -.37f, .97f), .106f);
                Ball(tool.mount, "Scoop Back", Slate, 0f, -.359f, 1.10f, 1.11f, .413f, .61f, -13f);
                Ball(tool.mount, "Scoop Face", Steel, 0f, -.365f, 1.208f, 1.065f, .324f, .58f, -15f);
                Ball(tool.mount, "Scraper Lip", Edge, 0f, -.499f, 1.369f, 1.11f, .083f, .345f);
                tool.wings = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    Transform wing = tool.wings[i] = Pivot(tool.mount, "Sliding Scoop Wing", Vector3.zero);
                    Ball(wing, "Wing", "6694AB", 0f, -.391f, 1.156f, .68f, .279f, .57f, -17f);
                    Ball(wing, "Wing Edge", Edge, 0f, -.499f, 1.32f, .68f, .073f, .32f);
                }
                return tool;
            }

            private MouseActor.ToolRig BuildHarvester(Transform root)
            {
                var tool = Tool(root, "Ride-On Harvester", Vector3.zero,
                    new Vector3(-.223f, .94f, .553f), new Vector3(.223f, .94f, .553f));
                Transform mount = tool.mount;
                Ball(mount, "Low Chassis", Slate, 0f, .287f, .454f, 1.13f, .34f, 1.67f);
                Ball(mount, "Fenders", Amber, 0f, .475f, .405f, 1.21f, .157f, 1.53f);
                Ball(mount, "Saddle", Boot, 0f, .432f, -.255f, .78f, .151f, .55f);
                Ball(mount, "Seat Back", Boot, 0f, .631f, -.463f, .65f, .399f, .19f, -12f);
                Ball(mount, "Bonnet", Orange, 0f, .535f, .878f, .88f, .427f, .998f);
                Ball(mount, "Bonnet Stripe", Ivory, 0f, .742f, .904f, .24f, .035f, .55f);
                Ball(mount, "Intake", Rubber, 0f, .553f, 1.312f, .534f, .207f, .194f);
                Rod(mount, "Control Stem", Slate, new Vector3(0f, .529f, .64f), new Vector3(0f, .94f, .553f), .107f);
                Rod(mount, "Steering Bar", Rubber, new Vector3(-.286f, .94f, .553f), new Vector3(.286f, .94f, .553f), .087f);

                tool.wheels = new Transform[4];
                tool.wings = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    tool.wheels[i * 2] = BuildWheel(mount, side, -.208f);
                    tool.wheels[i * 2 + 1] = BuildWheel(mount, side, .969f);
                    Ball(mount, "Headlamp", Ivory, .342f * side, .591f, 1.231f, .172f, .15f, .184f);
                    Transform wing = tool.wings[i] = Pivot(mount, "Sliding Cutter Wing", Vector3.zero);
                    Ball(wing, "Wing Guard", Amber, 0f, .325f, 1.597f, .95f, .341f, .52f);
                    Ball(wing, "Wing Cap", Orange, 0f, .426f, 1.58f, .94f, .153f, .47f);
                    Ball(wing, "Cutter Blade", Edge, 0f, .178f, 1.841f, .98f, .097f, .59f, -7f);
                }

                Ball(mount, "Header Shield", Orange, 0f, .437f, 1.601f, 1.48f, .328f, .619f);
                Ball(mount, "Cutter Bar", Steel, 0f, .151f, 1.957f, 1.46f, .104f, .421f);
                tool.reel = Pivot(mount, "Rotating Reel", new Vector3(0f, .337f, 1.945f));
                Axle(tool.reel, "Steel Reel Core", Slate, Vector3.zero, 1.36f, .232f);
                for (int i = 0; i < 4; i++)
                {
                    Transform flight = Pivot(tool.reel, "Reel Vane", Vector3.zero);
                    flight.localRotation = Quaternion.Euler(90f * i, 0f, 0f);
                    Ball(flight, "Vane", i % 2 == 0 ? Edge : Buckle, 0f, 0f, .145f, 1.35f, .098f, .169f);
                }
                return tool;
            }

            private Transform BuildWheel(Transform mount, float side, float z)
            {
                Transform wheel = Pivot(mount, "Wheel", new Vector3(.581f * side, .27f, z));
                Axle(wheel, "Tyre", Rubber, Vector3.zero, .244f, .54f);
                Axle(wheel, "Rim", Buckle, new Vector3(.126f * side, 0f, 0f), .045f, .322f);
                Ball(wheel, "Hub Spoke", Slate, .151f * side, 0f, 0f, .057f, .298f, .085f, 27f);
                return wheel;
            }

            private MouseActor.Workwear Suit(string cloth, string detail) =>
                new MouseActor.Workwear { fabric = mat(cloth), trim = mat(detail) };

            private void FabricPart(Transform part, bool isTrim = false) =>
                (isTrim ? trim : fabric).Add(part.GetComponent<Renderer>());

            private static MouseActor.ToolRig Tool(Transform root, string name, Vector3 rest, Vector3 left, Vector3 right) =>
                new MouseActor.ToolRig { mount = Pivot(root, name, rest), rest = rest, leftGrip = left, rightGrip = right };

            private static Transform Pivot(Transform parent, string name, Vector3 position)
            {
                Transform pivot = new GameObject(name).transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = position;
                return pivot;
            }

            private Transform Ball(Transform parent, string name, string color, float x, float y, float z,
                float width, float height, float depth, float pitch = 0f, float yaw = 0f, float roll = 0f)
            {
                Transform part = Part(parent, name, PrimitiveType.Sphere, color,
                    new Vector3(x, y, z), new Vector3(width, height, depth));
                part.localRotation = Quaternion.Euler(pitch, yaw, roll);
                return part;
            }

            private void Rod(Transform parent, string name, string color, Vector3 start, Vector3 end, float diameter)
            {
                Vector3 axis = end - start;
                Transform rod = Part(parent, name, PrimitiveType.Capsule, color, start + axis * .5f,
                    new Vector3(diameter, (axis.magnitude + diameter) * .5f, diameter));
                rod.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            }

            private void Axle(Transform parent, string name, string color, Vector3 position, float width, float diameter)
            {
                Transform part = Part(parent, name, PrimitiveType.Cylinder, color, position,
                    new Vector3(diameter, width * .5f, diameter));
                part.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            private Transform Part(Transform parent, string name, PrimitiveType mesh, string color,
                Vector3 position, Vector3 scale)
            {
                GameObject part = GameObject.CreatePrimitive(mesh);
                part.name = name;
                Transform shape = part.transform;
                shape.SetParent(parent, false);
                shape.localPosition = position;
                shape.localScale = scale;
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
                part.GetComponent<Renderer>().sharedMaterial = mat(color);
                return shape;
            }
        }
    }
}
