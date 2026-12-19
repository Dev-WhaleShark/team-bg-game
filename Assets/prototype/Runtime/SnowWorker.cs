using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    public sealed class SnowWorker : MonoBehaviour
    {
        private const int BareHands = -1;
        private const int Spoon = 0;
        private const int Shovel = 1;
        private static readonly Vector3 PalmOffset = new Vector3(0f, -.006f, .088f);
        private static readonly Color32[] Coats = { Hex(0x286F79), Hex(0x9A5148), Hex(0x695B87), Hex(0x365E94) };
        private static readonly Color32[] Knits = { Hex(0x8D3D37), Hex(0x30556D), Hex(0x60724B), Hex(0xA36E47) };
        public static Color Coat(int slot) => Coats[slot];
        private static readonly Color32 Reflective = Hex(0xDDE7E6);
        private static readonly Color32 Cobalt = Hex(0x285DA1);
        private static readonly Color32 EdgeBlue = Hex(0x3D79BB);
        private static readonly Color32 Rubber = Hex(0x253238);
        private static readonly Color32 Leather = Hex(0x50382D);
        private static readonly Color32 Amber = Hex(0xED9A3E);
        private static readonly Color32 Steel = Hex(0x738793);

        private sealed class ToolRig
        {
            public Transform blade, chassis;
            public float reach, gripHeight, gripDepth, width, extension, railSpan;
        }

        // Operations use a calibrated segment direction and bend plane instead of the FBX local axes.
        private sealed class Limb
        {
            public readonly Transform upper, lower, end;
            public readonly Vector3 restEnd;
            public readonly Quaternion endFacing;
            private readonly float upperLength, lowerLength;
            private readonly Quaternion upperBasis, lowerBasis, endRest;

            public Limb(Transform frame, Transform upper, Transform lower, Transform end, bool arm)
            {
                this.upper = upper;
                this.lower = lower;
                this.end = end;
                Vector3 first = lower.position - upper.position;
                Vector3 second = end.position - lower.position;
                upperLength = frame.InverseTransformVector(first).magnitude;
                lowerLength = frame.InverseTransformVector(second).magnitude;
                Vector3 normal = Vector3.Cross(first + second, arm ? -frame.forward : frame.forward).normalized;
                upperBasis = Quaternion.Inverse(Quaternion.LookRotation(first, normal)) * upper.rotation;
                lowerBasis = Quaternion.Inverse(Quaternion.LookRotation(second, normal)) * lower.rotation;
                endFacing = arm ? Quaternion.LookRotation(second, frame.up) : frame.rotation;
                endRest = Quaternion.Inverse(endFacing) * end.rotation;
                restEnd = frame.InverseTransformPoint(end.position);
            }

            public void Solve(Transform frame, Vector3 target, Vector3 pole, Quaternion endOrientation,
                bool followForearm = false)
            {
                Vector3 start = frame.InverseTransformPoint(upper.position);
                Vector3 aim = target - start;
                float distance = aim.magnitude;
                aim = distance > .0001f ? aim / distance : Vector3.down;
                float reach = Mathf.Clamp(distance, Mathf.Abs(upperLength - lowerLength) + .001f,
                    upperLength + lowerLength - .001f);
                Vector3 bend = Vector3.ProjectOnPlane(pole, aim).normalized;
                if (bend.sqrMagnitude < .0001f)
                    bend = Vector3.ProjectOnPlane(Vector3.right, aim).normalized;
                Vector3 plane = frame.TransformDirection(Vector3.Cross(aim, bend));
                float along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
                float away = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Vector3 joint = start + aim * along + bend * away;
                upper.rotation = Quaternion.LookRotation(frame.TransformDirection(joint - start), plane) * upperBasis;
                lower.rotation = Quaternion.LookRotation(frame.TransformDirection(start + aim * reach - joint), plane) * lowerBasis;
                end.rotation = followForearm
                    ? Quaternion.LookRotation(end.position - lower.position, frame.up) * endRest
                    : frame.rotation * endOrientation * endRest;
            }
        }

        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Renderer> worldParts = new List<Renderer>();
        private readonly List<ShadowCastingMode> worldShadows = new List<ShadowCastingMode>();
        private readonly Limb[] arms = new Limb[2], legs = new Limb[2];
        private readonly Transform[] rails = new Transform[2], viewHands = new Transform[2], viewSleeves = new Transform[2];
        private readonly ToolRig[] tools = new ToolRig[4];
        private Material paint;
        private GameObject model;
        private Transform hips, neck, spine, chest, bar, spoon;
        private Mesh upperSleeve, forearmSleeve, glove;
        private Vector3 hipsRest;
        private Quaternion hipsRotationRest, spineRest, chestRest;
        private int currentTool = int.MinValue;
        private bool villager, hidden, handsOnly, wasWorking;
        private int wardrobe;
        private float gait, breath, activity, stride, effort, grade;

        public Transform Hips => hips;
        public Transform Neck => neck;

        public static SnowWorker Create(Transform parent, GameObject modelPrefab, Material paint, int slot, bool villager = false)
        {
            var root = new GameObject(villager ? "Snow village resident" : "Snow worker");
            root.transform.SetParent(parent, false);
            if (parent != null) root.layer = parent.gameObject.layer;
            var worker = root.AddComponent<SnowWorker>();
            worker.villager = villager;
            worker.wardrobe = slot % Coats.Length;
            worker.paint = paint;
            if (paint != null)
            {
                worker.upperSleeve = worker.CreateMesh("Striped upper sleeve", SleeveShape(true, worker.wardrobe, villager));
                worker.forearmSleeve = worker.CreateMesh("Tapered forearm sleeve", SleeveShape(false, worker.wardrobe, villager));
                worker.glove = worker.CreateMesh("Insulated mitten", GloveShape());
            }
            worker.BindModel(modelPrefab);
            if (!villager && paint != null)
                worker.BuildTools();
            worker.Pose(slot, BareHands, 1f, 0f, false, 0f);
            return worker;
        }

        private void BindModel(GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.LogWarning("SnowWorker needs a character prefab.", this);
                return;
            }

            model = Instantiate(prefab, transform, false);
            model.SetActive(true);
            var bones = new Dictionary<string, Transform>();
            var animator = model.GetComponentInChildren<Animator>(true);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (var bone in skin.bones)
                    if (bone != null) bones[bone.name] = bone;
            }

            hips = FindBone(bones, animator, "Hips", HumanBodyBones.Hips);
            neck = FindBone(bones, animator, "Neck", HumanBodyBones.Neck);
            spine = FindBone(bones, animator, "Spine_02", HumanBodyBones.Spine);
            chest = FindBone(bones, animator, "Spine_03", HumanBodyBones.Chest);
            if (hips != null)
            {
                hipsRest = hips.localPosition;
                hipsRotationRest = hips.localRotation;
            }
            if (spine != null) spineRest = spine.localRotation;
            if (chest != null) chestRest = chest.localRotation;

            arms[0] = BindLimb(bones, animator, "Shoulder_L", "Elbow_L", "Hand_L",
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, true);
            arms[1] = BindLimb(bones, animator, "Shoulder_R", "Elbow_R", "Hand_R",
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, true);
            legs[0] = BindLimb(bones, animator, "UpperLeg_L", "LowerLeg_L", "Ankle_L",
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, false);
            legs[1] = BindLimb(bones, animator, "UpperLeg_R", "LowerLeg_R", "Ankle_R",
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, false);

            foreach (var modelAnimator in model.GetComponentsInChildren<Animator>(true))
                modelAnimator.enabled = false;
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
                TrackWorldRenderer(part);

            if (arms[0] == null || arms[1] == null || legs[0] == null || legs[1] == null)
                Debug.LogWarning("SnowWorker could not find every character limb.", this);

            if (paint == null) return;
            var head = FindBone(bones, animator, "Head", HumanBodyBones.Head);
            BuildWorkwear(head);
            for (int i = 0; i < arms.Length; ++i)
            {
                if (arms[i] == null) continue;
                var arm = arms[i];
                Vector3 curlAxis = arm.endFacing * Vector3.right;
                string side = i == 0 ? "_L" : "_R";
                for (int bone = 1; bone <= 3; ++bone)
                {
                    float angle = bone == 1 ? 25f : 52f;
                    CurlFinger(bones, "Finger_0" + bone + side, curlAxis, angle);
                    CurlFinger(bones, "IndexFinger_0" + bone + side, curlAxis, angle);
                }

                AttachSleeve(arm.upper, arm.lower, upperSleeve, .11f, 1.05f);
                AttachSleeve(arm.lower, arm.end, forearmSleeve, -.07f, 1.02f);
                var mitten = AddPart(arm.end, "Work glove", glove, true);
                mitten.rotation = arm.endFacing;
            }
        }

        private static Transform FindBone(Dictionary<string, Transform> bones, Animator animator, string name, HumanBodyBones human)
        {
            if (bones.TryGetValue(name, out var bone)) return bone;
            return animator != null && animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid
                ? animator.GetBoneTransform(human)
                : null;
        }

        private Limb BindLimb(Dictionary<string, Transform> bones, Animator animator, string upper, string lower, string end,
            HumanBodyBones upperHuman, HumanBodyBones lowerHuman, HumanBodyBones endHuman, bool arm)
        {
            var start = FindBone(bones, animator, upper, upperHuman);
            var joint = FindBone(bones, animator, lower, lowerHuman);
            var tip = FindBone(bones, animator, end, endHuman);
            return start != null && joint != null && tip != null && joint.IsChildOf(start) && tip.IsChildOf(joint)
                ? new Limb(transform, start, joint, tip, arm)
                : null;
        }

        private static void CurlFinger(Dictionary<string, Transform> bones, string name, Vector3 axis, float angle)
        {
            if (bones.TryGetValue(name, out var finger))
                finger.rotation = Quaternion.AngleAxis(angle, axis) * finger.rotation;
        }

        public void HideBody(bool hide)
        {
            if (hidden == hide) return;
            hidden = hide;
            for (int i = 0; i < worldParts.Count; ++i)
            {
                if (worldShadows[i] == ShadowCastingMode.Off)
                    worldParts[i].forceRenderingOff = hide;
                else
                    worldParts[i].shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : worldShadows[i];
            }
        }

        public void PrepareHands()
        {
            if (handsOnly || villager || paint == null) return;
            handsOnly = true;
            if (model != null) model.SetActive(false);
            HideBody(false);
            foreach (var part in worldParts)
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.receiveShadows = false;
            }

            transform.localScale = Vector3.one * .34f;
            transform.localPosition = new Vector3(0f, -.55f, .39f);
            transform.localRotation = Quaternion.identity;
            var viewModel = new GameObject("Camera sleeves and gloves");
            viewModel.transform.SetParent(transform, false);
            viewModel.layer = gameObject.layer;
            for (int i = 0; i < viewHands.Length; ++i)
            {
                viewHands[i] = AddPart(viewModel.transform, i == 0 ? "Left glove" : "Right glove", glove, false);
                viewSleeves[i] = AddPart(viewModel.transform, i == 0 ? "Left sleeve" : "Right sleeve", upperSleeve, false);
            }
            Pose(0, currentTool, 1f, 0f, false, 0f);
        }

        public void Hold(int slot, MouseState me, float dt, bool byHand = false)
        {
            if (me == null) return;
            Pose(slot, byHand ? BareHands : me.Gear, byHand ? 0f : me.Width,
                me.Velocity.magnitude, me.Working, dt);
        }

        public void Pose(int slot, int tool, float width, float speed, bool working, float dt, float stepHeight = 0f)
        {
            dt = Mathf.Max(0f, dt);
            tool = Mathf.Clamp(tool, BareHands, tools.Length - 1);
            bool smallTool = tool < Shovel;
            bool riding = !villager && tool == 3;
            if (tool != currentTool)
            {
                SelectTool(tool);
                activity = 0f;
                effort = 0f;
            }
            if (handsOnly)
                transform.localPosition = new Vector3(0f, riding ? -.62f : -.55f, .39f);
            speed = Mathf.Clamp(speed, 0f, 6f);
            float ease = 1f - Mathf.Exp(-14f * dt);
            stride = Mathf.Lerp(stride, Mathf.Clamp01(speed / 2.6f), ease);
            if (smallTool && working && !wasWorking && effort < .08f)
                activity = 0f;
            wasWorking = working;
            effort = Mathf.Lerp(effort, working && !villager ? 1f : 0f, ease);
            grade = Mathf.Lerp(grade, Mathf.Clamp(stepHeight, -.6f, .6f), ease);
            gait = Mathf.Repeat(gait + Mathf.Min(speed * 4.7f, 14f) * dt, Mathf.PI * 2f);
            breath = Mathf.Repeat(breath + 2.7f * dt, Mathf.PI * 2f);
            if (!smallTool || working || effort > .01f)
                activity = Mathf.Repeat(activity + (tool == BareHands ? 5.1f : tool == Spoon ? 6.9f : tool == Shovel ? 8f : 15f) * dt,
                    Mathf.PI * 2f);

            float phase = activity / (Mathf.PI * 2f);
            float dip = EaseBetween(phase, 0f, .24f) * (1f - EaseBetween(phase, tool == BareHands ? .46f : .40f, .89f));
            float crouch = smallTool ? effort * Mathf.Lerp(.26f, 1f, dip) * (tool == BareHands ? 1f : .62f) : 0f;
            float walk = riding ? 0f : stride * (1f - .48f * crouch);
            float rise = Mathf.Sin(gait);
            float travel = Mathf.Cos(gait);
            float pulse = Mathf.Sin(activity) * effort;
            Vector3 grip = !villager && tool >= Shovel && tools[tool] != null
                ? PoseTool(tool, width, pulse, walk)
                : new Vector3(0f, 1.03f, .44f);

            if (!handsOnly)
                PoseBody(riding, smallTool, crouch, walk, rise, travel, pulse);

            for (int i = 0; i < 2; ++i)
            {
                float side = i == 0 ? -1f : 1f;
                float swing = travel * side * walk;
                if (villager)
                {
                    var arm = arms[i];
                    if (arm == null) continue;
                    Vector3 shoulder = transform.InverseTransformPoint(arm.upper.position);
                    Vector3 wrist = shoulder + new Vector3(side * .072f, -.55f, .025f - swing * .20f);
                    arm.Solve(transform, wrist, new Vector3(side * .22f, 0f, -1f), Quaternion.identity, followForearm: true);
                    continue;
                }

                var palm = grip + Vector3.right * (side * .27f);
                var turn = Quaternion.Euler(32f, -side * 8f, 0f);
                if (smallTool)
                    SmallToolHand(tool, side, phase, swing, out palm, out turn);

                palm = PoseHand(i, side, palm, turn);
                if (tool == Spoon && i == 1 && spoon != null)
                    spoon.SetLocalPositionAndRotation(palm, turn);
            }
        }

        private void PoseBody(bool riding, bool smallTool, float crouch, float walk, float rise, float travel, float pulse)
        {
            if (hips != null)
            {
                Vector3 shift = new Vector3(.023f * travel * walk, (riding ? .16f : -.042f) - .38f * crouch
                    + .009f * Mathf.Sin(breath) + .027f * Mathf.Abs(rise) * walk, riding ? -.07f : -.045f * crouch);
                hips.localPosition = hipsRest + hips.parent.InverseTransformVector(transform.TransformVector(shift));
                TurnBone(hips, hipsRotationRest, Quaternion.Euler(51f * crouch, 0f, 0f));
            }

            if (spine != null && spine != chest)
                TurnBone(spine, spineRest, Quaternion.Euler(14f * crouch, 0f, 0f));
            if (chest != null)
            {
                float upperLean = smallTool ? 3f * crouch : effort * 5f + pulse * 2f;
                TurnBone(chest, chestRest, Quaternion.Euler(walk * 4f + upperLean,
                    villager ? travel * walk * 5f : 0f, walk * travel * 2f));
            }

            for (int i = 0; i < 2; ++i)
            {
                var leg = legs[i];
                if (leg == null) continue;
                float side = i == 0 ? -1f : 1f;
                float lift = Mathf.Max(0f, rise * side) * .115f * walk;
                Vector3 foot = riding
                    ? leg.restEnd + new Vector3(side * .065f, .265f, .20f)
                    : leg.restEnd + new Vector3(side * (.025f + .045f * crouch), lift,
                        travel * side * walk * .29f + .08f * crouch);
                leg.Solve(transform, foot, Vector3.forward + Vector3.right * (side * .08f),
                    Quaternion.Euler(riding ? -6f : rise * side * walk * 10f, side * 5f, 0f));
            }
        }

        private void TurnBone(Transform bone, Quaternion rest, Quaternion turn)
        {
            Quaternion axes = Quaternion.Inverse(bone.parent.rotation) * transform.rotation;
            bone.localRotation = axes * turn * Quaternion.Inverse(axes) * rest;
        }

        private void SmallToolHand(int tool, float side, float phase, float swing, out Vector3 palm, out Quaternion turn)
        {
            // Stroke keys are palm targets (xyz) and wrist pitch (w) in worker space.
            var idle = new Vector4(side * .29f, .81f, .19f - swing * .10f, 69f);
            Vector4 motion;
            float yaw = -side * 12f;
            float ground = Mathf.Clamp(grade, -.14f, .19f);
            if (tool == BareHands)
            {
                motion = Stroke(phase,
                    new Vector4(side * .25f, .59f, .37f, 47f),
                    new Vector4(side * .34f, .20f + ground, .79f, 33f),
                    new Vector4(side * .105f, .16f + ground, .66f, 51f),
                    new Vector4(.37f + side * .13f, .72f, .61f, -16f), .23f, .44f, .74f);
                yaw = Mathf.Lerp(-side * 18f, 53f, EaseBetween(phase, .44f, .74f) * (1f - EaseBetween(phase, .74f, 1f)));
            }
            else if (side > 0f)
            {
                idle = new Vector4(.35f, .91f, .27f - swing * .055f, 58f);
                motion = Stroke(phase,
                    new Vector4(.27f, .80f, .36f, 49f),
                    new Vector4(.25f, .47f + ground, .42f, 40f),
                    new Vector4(.26f, .36f + ground, .51f, 29f),
                    new Vector4(.40f, .80f, .45f, -12f), .24f, .43f, .72f);
                yaw = Mathf.Lerp(0f, 38f, EaseBetween(phase, .43f, .72f) * (1f - EaseBetween(phase, .72f, 1f)));
            }
            else
            {
                motion = new Vector4(-.30f, .73f, .25f + phase * (1f - phase) * .24f, 52f);
            }

            Vector4 pose = Vector4.Lerp(idle, motion, effort);
            palm = new Vector3(pose.x, pose.y, pose.z);
            float pitch = pose.w;
            if (handsOnly)
            {
                palm.y = 1f + (palm.y - .60f) * .34f;
                pitch *= .59f;
            }
            turn = Quaternion.Euler(pitch, Mathf.Lerp(-side * 12f, yaw, effort), 0f);
        }

        private static float EaseBetween(float phase, float first, float last)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(first, last, phase));
        }

        private static Vector4 Stroke(float phase, Vector4 ready, Vector4 reach, Vector4 gather, Vector4 cast,
            float reached, float gathered, float released)
        {
            if (phase < reached) return Vector4.Lerp(ready, reach, EaseBetween(phase, 0f, reached));
            if (phase < gathered) return Vector4.Lerp(reach, gather, EaseBetween(phase, reached, gathered));
            if (phase < released) return Vector4.Lerp(gather, cast, EaseBetween(phase, gathered, released));
            return Vector4.Lerp(cast, ready, EaseBetween(phase, released, 1f));
        }

        private Vector3 PoseHand(int index, float side, Vector3 palm, Quaternion turn)
        {
            Vector3 wrist = palm - turn * PalmOffset;
            if (handsOnly)
            {
                viewHands[index].SetLocalPositionAndRotation(wrist, turn);
                Vector3 elbow = new Vector3(side * .50f, .40f, .02f);
                FitSleeve(viewSleeves[index], elbow, wrist);
                return palm;
            }

            var arm = arms[index];
            if (arm == null) return palm;
            arm.Solve(transform, wrist, new Vector3(side * .32f, -1f, -.65f), turn);
            return transform.InverseTransformPoint(arm.end.position) + turn * PalmOffset;
        }

        private void SelectTool(int tool)
        {
            currentTool = tool;
            if (spoon != null) spoon.gameObject.SetActive(tool == Spoon);
            if (bar != null) bar.gameObject.SetActive(tool >= Shovel);
            foreach (var rail in rails)
                if (rail != null) rail.gameObject.SetActive(tool >= Shovel);
            for (int i = Shovel; i < tools.Length; ++i)
            {
                if (tools[i] == null) continue;
                tools[i].blade.gameObject.SetActive(i == tool);
                if (tools[i].chassis != null) tools[i].chassis.gameObject.SetActive(i == tool);
            }
        }

        private Vector3 PoseTool(int tool, float width, float pulse, float walk)
        {
            var rig = tools[tool];
            float sway = tool >= 2 ? pulse * .009f : pulse * .028f;
            float extraWidth = Mathf.Clamp(width - (tool == 3 ? 4f : 1f), 0f, tool == 3 ? 20f : 5f);
            rig.blade.localScale = new Vector3(rig.width + rig.extension * extraWidth, 1f, 1f);
            rig.blade.localPosition = new Vector3(0f, grade + (tool == 3 ? .10f : 0f), rig.reach + sway);
            rig.blade.localRotation = Quaternion.Euler(-pulse * 3f, 0f, 0f);
            if (rig.chassis != null)
                rig.chassis.localPosition = new Vector3(0f, tool == 3 ? 0f : grade, sway);

            Vector3 grip = new Vector3(0f, rig.gripHeight + .011f * Mathf.Sin(breath)
                + .01f * walk * Mathf.Abs(Mathf.Sin(gait)), rig.gripDepth + sway);
            bar.localPosition = grip;
            for (int i = 0; i < 2; ++i)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 top = grip + Vector3.right * (side * .36f);
                Vector3 foot = new Vector3(side * rig.railSpan, tool == 3 ? .34f : grade + .22f,
                    tool == 3 ? .43f : rig.reach - .11f + sway);
                Vector3 rail = top - foot;
                rails[i].localPosition = foot;
                rails[i].localRotation = Quaternion.FromToRotation(Vector3.up, rail);
                rails[i].localScale = new Vector3(1f, rail.magnitude, 1f);
            }
            return grip;
        }

        private void BuildTools()
        {
            spoon = AddMesh(transform, "Silver snow spoon", SpoonShape(), true);
            tools[Shovel] = new ToolRig { width = 1.25f, extension = .05f, reach = 1.05f, gripHeight = 1.03f, gripDepth = .44f, railSpan = .38f };
            tools[2] = new ToolRig { width = 1.76f, extension = .15f, reach = 1.24f, gripHeight = 1.08f, gripDepth = .49f, railSpan = .30f };
            tools[3] = new ToolRig { width = 2.46f, extension = .063f, reach = 1.58f, gripHeight = 1.26f, gripDepth = .49f, railSpan = .29f };
            for (int i = Shovel; i < tools.Length; ++i)
                tools[i].blade = AddMesh(transform, "Snow blade " + i, BladeShape(i), true);
            tools[2].chassis = AddMesh(transform, "Powered snow pusher", ChassisShape(false), true);
            tools[3].chassis = AddMesh(transform, "Compact snow plow", ChassisShape(true), true);

            var railShape = new Clay();
            Tube(railShape, Vector3.zero, Vector3.up, .027f, Cobalt);
            rails[0] = AddMesh(transform, "Left cobalt rail", railShape, true);
            rails[1] = AddMesh(transform, "Right cobalt rail", railShape, true);

            var handle = new Clay();
            Tube(handle, Vector3.left * .372f, Vector3.right * .372f, .030f, Cobalt);
            for (int i = 0; i < 2; ++i)
            {
                float x = i == 0 ? -.27f : .27f;
                Tube(handle, new Vector3(x - .09f, 0f, 0f), new Vector3(x + .09f, 0f, 0f), .039f, Rubber);
            }
            bar = AddMesh(transform, "Cobalt crossbar with grips", handle, true);
        }

        // 스킨이나 실제 작업 자세를 건드리지 않고 같은 장비 메시로 정비소의 회전 모형을 만든다.
        internal Mesh DisplayMesh(int gear)
        {
            var parts = new List<CombineInstance>(7);
            void Add(Mesh mesh, Vector3 offset, Quaternion turn, Vector3 scale)
            {
                parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(offset, turn, scale) });
            }
            Mesh Part(Transform child) => child.GetComponent<MeshFilter>().sharedMesh;
            if (gear == BareHands)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var tilt = Quaternion.Euler(0, 0, -12 * side) * Quaternion.Euler(-76, 0, 0);
                    Add(glove, new Vector3(side * .088f, 0, 0), tilt, Vector3.one);
                    Add(glove, new Vector3(side * .031f, .026f, .021f), Quaternion.Euler(0, 0, 32 * side) * tilt,
                        new Vector3(.44f, .61f, .46f));
                }
            }
            else if (gear == Spoon) Add(Part(spoon), Vector3.zero, Quaternion.identity, Vector3.one);
            else
            {
                var rig = tools[gear];
                float width = rig.width + rig.extension * (Tool.For(gear).Width - (gear == 3 ? 4f : 1f));
                Add(Part(rig.blade), new Vector3(0, gear == 3 ? .10f : 0, rig.reach),
                    Quaternion.identity, new Vector3(width, 1, 1));
                if (rig.chassis != null) Add(Part(rig.chassis), Vector3.zero, Quaternion.identity, Vector3.one);
                var grip = new Vector3(0, rig.gripHeight, rig.gripDepth);
                Add(Part(bar), grip, Quaternion.identity, Vector3.one);
                for (int i = 0; i < rails.Length; i++)
                {
                    float side = i == 0 ? -1 : 1;
                    var foot = new Vector3(side * rig.railSpan, gear == 3 ? .34f : .22f, gear == 3 ? .43f : rig.reach - .11f);
                    var rail = grip + Vector3.right * (side * .36f) - foot;
                    Add(Part(rails[i]), foot, Quaternion.FromToRotation(Vector3.up, rail), new Vector3(1, rail.magnitude, 1));
                }
            }
            var display = new Mesh { name = "Workshop " + Tool.For(gear).Name };
            display.CombineMeshes(parts.ToArray());
            return display;
        }

        private static Clay SpoonShape()
        {
            var shape = new Clay();
            Color32 silver = Hex(0xAEBBC5);
            Color32 rim = Hex(0xD9E3E9);
            AddSpoonBowl(shape, silver, rim);
            Tube(shape, new Vector3(0f, 0f, -.16f), new Vector3(0f, .012f, .47f), .019f, silver, 10);
            Tube(shape, new Vector3(0f, 0f, -.17f), new Vector3(0f, 0f, -.075f), .024f, Steel, 10);
            return shape;
        }

        private static void AddSpoonBowl(Clay shape, Color32 silver, Color32 rim)
        {
            Vector3 center = Vector3.forward * .54f;
            var outer = new Vector3(.115f, .021f, .155f);
            var lip = new Vector3(.107f, .023f, .147f);
            var inner = new Vector3(.067f, -.021f, .097f);
            var underside = new Vector3(.068f, -.032f, .099f);
            Vector3 low = center + Vector3.down * .040f;
            Vector3 recess = center + Vector3.down * .031f;
            const int sides = 16;
            for (int i = 0; i < sides; ++i)
            {
                float a = i * (Mathf.PI * 2f / sides);
                float b = (i + 1) * (Mathf.PI * 2f / sides);
                Vector3 outerA = RingPoint(center, Quaternion.identity, outer, a);
                Vector3 outerB = RingPoint(center, Quaternion.identity, outer, b);
                Vector3 lipA = RingPoint(center, Quaternion.identity, lip, a);
                Vector3 lipB = RingPoint(center, Quaternion.identity, lip, b);
                Vector3 innerA = RingPoint(center, Quaternion.identity, inner, a);
                Vector3 innerB = RingPoint(center, Quaternion.identity, inner, b);
                Vector3 lowerA = RingPoint(center, Quaternion.identity, underside, a);
                Vector3 lowerB = RingPoint(center, Quaternion.identity, underside, b);
                shape.Tri(low, lowerB, lowerA, Steel);
                shape.Quad(lowerA, lowerB, outerB, outerA, silver);
                shape.Quad(lipA, outerA, outerB, lipB, rim);
                shape.Quad(innerA, lipA, lipB, innerB, silver);
                shape.Tri(recess, innerA, innerB, Hex(0x98AAB9));
            }
        }

        private static Clay BladeShape(int tool)
        {
            var shape = new Clay();
            Color32 face = tool == 2 ? Hex(0xC16B24) : Cobalt;
            Color32 top = tool == 2 ? Amber : EdgeBlue;
            float height = tool == 3 ? .58f : tool == 2 ? .46f : .34f;
            var a = new Vector3(0f, .055f, .13f);
            var b = new Vector3(0f, .10f, .018f);
            var c = new Vector3(0f, height * .66f, -.095f);
            var d = new Vector3(0f, height, -.047f);
            BladeFace(shape, a, b, face);
            BladeFace(shape, b, c, face);
            BladeFace(shape, c, d, top);
            Box(shape, new Vector3(0f, .050f, .124f), new Vector3(1.02f, .063f, .065f), Steel);
            Box(shape, new Vector3(0f, height, -.045f), new Vector3(1.02f, .053f, .070f), top);
            for (int i = -1; i <= 1; ++i)
            {
                Box(shape, new Vector3(i * .31f, height * .55f, -.119f), new Vector3(.035f, height * .57f, .095f), top);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                Box(shape, new Vector3(i * .49f, height * .45f, .025f), new Vector3(.038f, height * .79f, .23f), top);
            }
            return shape;
        }

        private static void BladeFace(Clay shape, Vector3 lower, Vector3 upper, Color32 color)
        {
            Vector3 half = Vector3.right * .5f;
            shape.Quad(lower - half, lower + half, upper + half, upper - half, color);
            Vector3 thickness = Vector3.back * .055f;
            shape.Quad(lower + half + thickness, lower - half + thickness,
                upper - half + thickness, upper + half + thickness, color);
        }

        private static Clay ChassisShape(bool riding)
        {
            var shape = new Clay();
            if (riding)
            {
                Box(shape, new Vector3(0f, .23f, .22f), new Vector3(1.01f, .16f, 1.30f), Rubber);
                Box(shape, new Vector3(0f, .43f, .75f), new Vector3(.83f, .43f, .65f), Cobalt);
                Box(shape, new Vector3(0f, .656f, .73f), new Vector3(.84f, .058f, .62f), EdgeBlue);
                Box(shape, new Vector3(0f, .24f, 1.23f), new Vector3(.77f, .105f, .59f), Rubber);
                for (int side = -1; side <= 1; side += 2)
                {
                    Wheel(shape, side * .54f, .25f, -.23f, .25f, side);
                    Wheel(shape, side * .54f, .25f, .72f, .25f, side);
                    Box(shape, new Vector3(side * .54f, .52f, -.23f), new Vector3(.28f, .09f, .58f), EdgeBlue);
                    Box(shape, new Vector3(side * .54f, .52f, .72f), new Vector3(.28f, .09f, .58f), EdgeBlue);
                    Box(shape, new Vector3(side * .30f, .55f, 1.09f), new Vector3(.15f, .09f, .046f), Amber);
                }
            }
            else
            {
                Box(shape, new Vector3(0f, .25f, .90f), new Vector3(.82f, .40f, .58f), Rubber);
                Box(shape, new Vector3(0f, .43f, .90f), new Vector3(.77f, .21f, .53f), Amber);
                Box(shape, new Vector3(0f, .55f, .84f), new Vector3(.38f, .066f, .29f), Steel);
                Wheel(shape, -.48f, .18f, .81f, .18f, -1);
                Wheel(shape, .48f, .18f, .81f, .18f, 1);
            }
            return shape;
        }

        private static void Wheel(Clay shape, float x, float y, float z, float radius, int side)
        {
            var center = new Vector3(x, y, z);
            Vector3 axle = Vector3.right * side;
            Tube(shape, center - axle * .10f, center + axle * .10f, radius, Rubber, 12);
            Tube(shape, center + axle * .100f, center + axle * .127f, radius * .55f, Steel, 10);
            Tube(shape, center + axle * .126f, center + axle * .144f, radius * .24f, Cobalt, 8);
        }

        private void BuildWorkwear(Transform head)
        {
            if (head != null)
            {
                var hat = new Clay();
                Loft(hat, Vector3.zero, Quaternion.identity, 14,
                    new[] { new Vector3(.143f, .145f, .143f), new Vector3(.158f, .154f, .153f),
                        new Vector3(.158f, .188f, .151f), new Vector3(.146f, .204f, .144f),
                        new Vector3(.132f, .241f, .131f), new Vector3(.094f, .281f, .094f),
                        new Vector3(.037f, .300f, .037f) },
                    new[] { Hex(0xAB552D), Hex(0xC66D36), Hex(0xB75D30), Hex(0xD18043), Hex(0xD88749), Hex(0xE29350) });
                var beanie = AddMesh(head, "Knit cap", hat, true);
                if (villager)
                {
                    var cap = beanie.GetComponent<MeshFilter>().sharedMesh;
                    var colors = cap.colors32;
                    for (int i = 0; i < colors.Length; i++)
                        colors[i] = Color32.Lerp(Knits[wardrobe], colors[i], .09f);
                    cap.colors32 = colors;
                    beanie.localScale = Vector3.one * 1.10f;
                }
                beanie.rotation = transform.rotation;
                beanie.localPosition = head.InverseTransformVector(transform.TransformVector(new Vector3(0f, -.012f, .012f)));
            }
            if (neck != null)
            {
                var wool = new Clay();
                Loft(wool, Vector3.zero, Quaternion.identity, 12,
                    new[] { new Vector3(.116f, .014f, .109f), new Vector3(.125f, .038f, .118f),
                        new Vector3(.117f, .067f, .109f), new Vector3(.108f, .086f, .103f) },
                    new[] { Hex(0x293E46), Hex(0x344D54), Hex(0x2D454B) });
                var scarf = AddMesh(neck, "Wool neck warmer", wool, true);
                scarf.rotation = transform.rotation;
            }
        }

        private static Clay SleeveShape(bool striped, int slot, bool resident)
        {
            Color32 cloth = resident ? (slot % 2 == 0 ? Hex(0xA3483F) : Hex(0xAD6538)) : Coats[slot];
            var shape = new Clay();
            if (striped)
            {
                Loft(shape, Vector3.zero, Quaternion.identity, 8,
                    new[] { new Vector3(.103f, 0f, .102f), new Vector3(.098f, .30f, .094f),
                        new Vector3(.086f, .58f, .083f), new Vector3(.083f, .68f, .080f),
                        new Vector3(.070f, 1f, .069f) },
                    new[] { cloth, cloth, resident ? cloth : Reflective, cloth });
            }
            else
            {
                Loft(shape, Vector3.zero, Quaternion.identity, 8,
                    new[] { new Vector3(.073f, 0f, .070f), new Vector3(.068f, .30f, .065f),
                        new Vector3(.055f, .88f, .053f), new Vector3(.053f, 1f, .052f) },
                    new[] { cloth, cloth, Color32.Lerp(cloth, Rubber, .3f) });
            }
            return shape;
        }

        private void AttachSleeve(Transform parent, Transform end, Mesh mesh, float startFraction, float endFraction)
        {
            var sleeve = AddPart(parent, "Work sleeve", mesh, true);
            Vector3 axis = parent.InverseTransformPoint(end.position);
            FitSleeve(sleeve, axis * startFraction, axis * endFraction);
        }

        private static void FitSleeve(Transform sleeve, Vector3 start, Vector3 end)
        {
            Vector3 axis = end - start;
            sleeve.SetLocalPositionAndRotation(start, Quaternion.FromToRotation(Vector3.up, axis));
            sleeve.localScale = new Vector3(1f, axis.magnitude, 1f);
        }

        private static Clay GloveShape()
        {
            var shape = new Clay();
            Loft(shape, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 8,
                new[] { new Vector3(.062f, -.034f, .048f), new Vector3(.064f, .025f, .046f),
                    new Vector3(.077f, .092f, .061f), new Vector3(.069f, .145f, .060f),
                    new Vector3(.042f, .172f, .039f) },
                new[] { Rubber, Leather, Leather, Leather });
            return shape;
        }

        private static void Box(Clay shape, Vector3 center, Vector3 dimensions, Color32 color)
        {
            Vector3 h = dimensions * .5f;
            var a = center + new Vector3(-h.x, -h.y, -h.z);
            var b = center + new Vector3(h.x, -h.y, -h.z);
            var c = center + new Vector3(h.x, -h.y, h.z);
            var d = center + new Vector3(-h.x, -h.y, h.z);
            Vector3 height = Vector3.up * dimensions.y;
            var e = a + height;
            var f = b + height;
            var g = c + height;
            var j = d + height;
            shape.Quad(a, b, c, d, color);
            shape.Quad(e, j, g, f, color);
            shape.Quad(b, a, e, f, color);
            shape.Quad(d, c, g, j, color);
            shape.Quad(a, d, j, e, color);
            shape.Quad(c, b, f, g, color);
        }

        private static void Tube(Clay shape, Vector3 start, Vector3 end, float radius, Color32 color, int sides = 8)
        {
            Vector3 axis = end - start;
            Loft(shape, start, Quaternion.FromToRotation(Vector3.up, axis), sides,
                new[] { new Vector3(radius, 0f, radius), new Vector3(radius, axis.magnitude, radius) }, new[] { color });
        }

        private static void Loft(Clay shape, Vector3 origin, Quaternion rotation, int sides, Vector3[] rings, Color32[] colors)
        {
            Vector3 bottom = origin + rotation * (Vector3.up * rings[0].y);
            int last = rings.Length - 1;
            Vector3 top = origin + rotation * (Vector3.up * rings[last].y);
            for (int i = 0; i < sides; ++i)
            {
                float a = i * (2f * Mathf.PI / sides);
                float b = (i + 1) * (2f * Mathf.PI / sides);
                Vector3 left = RingPoint(origin, rotation, rings[0], a);
                Vector3 right = RingPoint(origin, rotation, rings[0], b);
                shape.Tri(bottom, right, left, colors[0]);
                for (int j = 1; j <= last; ++j)
                {
                    Vector3 nextLeft = RingPoint(origin, rotation, rings[j], a);
                    Vector3 nextRight = RingPoint(origin, rotation, rings[j], b);
                    shape.Quad(left, right, nextRight, nextLeft, colors[j - 1]);
                    left = nextLeft;
                    right = nextRight;
                }
                shape.Tri(top, left, right, colors[last - 1]);
            }
        }

        private static Vector3 RingPoint(Vector3 origin, Quaternion rotation, Vector3 ring, float angle)
        {
            return origin + rotation * new Vector3(Mathf.Sin(angle) * ring.x, ring.y, Mathf.Cos(angle) * ring.z);
        }

        private Transform AddMesh(Transform parent, string label, Clay shape, bool world)
        {
            return AddPart(parent, label, CreateMesh(label, shape), world);
        }

        private Mesh CreateMesh(string label, Clay shape)
        {
            var mesh = new Mesh { name = label };
            shape.Apply(mesh);
            meshes.Add(mesh);
            return mesh;
        }

        private Transform AddPart(Transform parent, string label, Mesh mesh, bool world)
        {
            var part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = gameObject.layer;
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            if (world) TrackWorldRenderer(renderer);
            else
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return part.transform;
        }

        private void TrackWorldRenderer(Renderer renderer)
        {
            worldParts.Add(renderer);
            worldShadows.Add(renderer.shadowCastingMode);
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                Destroy(mesh);
        }
    }
}
