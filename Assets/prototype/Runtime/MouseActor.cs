using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseStorm
{
    public sealed class MouseActor : MonoBehaviour
    {
        [Serializable]
        public struct Workwear
        {
            public Material fabric;
            public Material trim;
        }

        [Serializable]
        public struct ToolRig
        {
            public Transform mount;
            public Vector3 rest;
            public Vector3 leftGrip;
            public Vector3 rightGrip;
            public Transform[] wings;
            public Transform[] wheels;
            public Transform reel;
        }

        [SerializeField] private Transform torso;
        [SerializeField] private Transform tail;
        [SerializeField] private Transform[] ears, boots, legs, sleeves, hands;
        [SerializeField] private Renderer[] fabric, trim;
        [SerializeField] private Workwear[] wardrobe;
        [SerializeField] private ToolRig[] tools;

        private int activeSlot = -1, activeTool = -1;
        private float idlePhase, walkPhase, workPhase, stride, effort, rise, wheelAngle, reelAngle;
        private bool hidden;

        public void HideBody(bool hide)
        {
            if (hidden == hide) return;
            hidden = hide;
            foreach (var part in GetComponentsInChildren<Renderer>(true))
                part.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        public void PrepareHands()
        {
            // 같은 프리팹의 손과 장비만 카메라 가까이 그려서 벽이나 치즈 속으로 들어가지 않게 한다.
            foreach (var part in GetComponentsInChildren<Renderer>(true))
            {
                var t = part.transform;
                bool show = t == sleeves[0] || t == sleeves[1] || t.IsChildOf(hands[0]) || t.IsChildOf(hands[1]);
                foreach (var tool in tools) show |= t.IsChildOf(tool.mount);
                part.enabled = show;
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.receiveShadows = false;
            }
            transform.localScale = Vector3.one * .16f;
        }

        public void Hold(int slot, MouseState me, float dt)
        {
            if (activeTool != me.Gear)
            {
                bool riding = me.Gear == 3;
                float tilt = riding ? -9 : me.Gear == 2 ? -15 : -22;
                float offset = me.Gear < 2 ? .39f : 0;
                var rotation = Quaternion.Euler(tilt, 0, 0);
                transform.localRotation = rotation;
                transform.localPosition = .16f * (Vector3.right * offset - rotation * Vector3.up * (riding ? 1.50f : 1.28f));
                hands[0].gameObject.SetActive(me.Gear != 0);
                sleeves[0].gameObject.SetActive(me.Gear != 0);
            }
            Pose(slot, me.Gear, me.Width, me.Move.magnitude * (me.Working ? 4 : 6), me.Working, dt);
        }

        public void Configure(Transform torso, Transform tail, Transform[] ears, Transform[] boots, Transform[] legs,
            Transform[] sleeves, Transform[] hands, Renderer[] fabric, Renderer[] trim,
            Workwear[] wardrobe, ToolRig[] tools)
        {
            this.torso = torso;
            this.tail = tail;
            this.ears = ears;
            this.boots = boots;
            this.legs = legs;
            this.sleeves = sleeves;
            this.hands = hands;
            this.fabric = fabric;
            this.trim = trim;
            this.wardrobe = wardrobe;
            this.tools = tools;
        }

        public void Pose(int slot, int tool, float width, float speed, bool working, float dt, float stepHeight = 0f)
        {
            if (slot != activeSlot)
            {
                foreach (Renderer part in fabric) part.sharedMaterial = wardrobe[slot].fabric;
                foreach (Renderer part in trim) part.sharedMaterial = wardrobe[slot].trim;
                activeSlot = slot;
            }

            if (tool != activeTool)
            {
                for (int i = 0; i < tools.Length; i++) tools[i].mount.gameObject.SetActive(i == tool);
                activeTool = tool;
            }

            ToolRig rig = tools[tool];
            bool riding = tool == 3;
            speed = Mathf.Clamp(speed, 0f, 6f);
            float ease = 1f - Mathf.Exp(-14f * dt);
            stride = Mathf.Lerp(stride, Mathf.Clamp01(speed / 2.6f), ease);
            effort = Mathf.Lerp(effort, working ? 1f : 0f, ease);
            idlePhase = Advance(idlePhase, 3.1f * dt);
            walkPhase = Advance(walkPhase, (5.5f + 2.5f * speed) * dt);
            workPhase = Advance(workPhase, (tool == 0 ? 9f : 6.5f) * dt);
            float breath = Mathf.Sin(idlePhase);
            float stroke = Mathf.Sin(workPhase);
            float step = Mathf.Sin(walkPhase);
            float travel = Mathf.Cos(walkPhase);
            float walk = riding ? 0f : stride;

            torso.localPosition = new Vector3(0f, (riding ? .20f : 0f) + .014f * breath + .06f * walk * Mathf.Abs(step),
                riding ? -.16f : 0f);
            torso.localRotation = Quaternion.Euler(4f * walk + 2f * effort * stroke, 0f, 5f * walk * travel);
            tail.localRotation = Quaternion.Euler(4f * breath, (5f + 12f * walk) * Mathf.Sin(idlePhase + 1.3f) + 6f * effort * stroke, 0f);

            if (tool >= 2)
            {
                float extension = riding ? Mathf.InverseLerp(4f, 24f, width) : Mathf.InverseLerp(1f, 4f, width);
                float span = riding ? .58f + .52f * extension : .49f + .33f * extension;
                rig.wings[0].localPosition = Vector3.left * span;
                rig.wings[1].localPosition = Vector3.right * span;
            }

            if (riding)
            {
                wheelAngle = Mathf.Repeat(wheelAngle + speed / .27f * Mathf.Rad2Deg * dt, 360f);
                reelAngle = Mathf.Repeat(reelAngle + 690f * effort * dt, 360f);
                foreach (Transform wheel in rig.wheels) wheel.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);
                rig.reel.localRotation = Quaternion.Euler(reelAngle, 0f, 0f);
            }
            else
            {
                float pitch = (tool == 0 ? 10f : tool == 1 ? 7f : 4f) * effort * stroke;
                rise = Mathf.Lerp(rise, Mathf.Clamp01(stepHeight), ease);
                rig.mount.localRotation = Quaternion.Euler(pitch - 43f * rise, 0f, 0f);
                rig.mount.localPosition = rig.rest + Vector3.up * (.28f * rise) + Vector3.forward * (.046f + .046f * stroke) * effort;
            }

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float lift = step * side;
                ears[i].localRotation = Quaternion.Euler(-19f + 4f * breath + 8f * walk * lift,
                    16f * side, -13f * side + 6f * breath * side + 5f * effort * stroke);
                boots[i].localPosition = new Vector3(side * (riding ? .30f : .225f),
                    riding ? .485f : walk * (.059f * Mathf.Abs(lift) + .09f * Mathf.Max(0f, lift)),
                    riding ? .225f : .16f * walk * travel * side);
                boots[i].localRotation = Quaternion.Euler(riding ? -13f : -12f * walk * lift, 7f * side, 0f);
                Vector3 ankle = torso.InverseTransformPoint(boots[i].TransformPoint(new Vector3(0f, .181f, -.017f)));
                FitLimb(legs[i], new Vector3(.222f * side, .471f, -.024f), ankle, .235f);

                Vector3 grip = (i == 0 && tool == 0)
                    ? new Vector3(-.40f, .67f + .025f * breath, .28f - .15f * walk * travel)
                    : torso.InverseTransformPoint(rig.mount.TransformPoint(i == 0 ? rig.leftGrip : rig.rightGrip));
                FitLimb(sleeves[i], new Vector3(.34f * side, .91f, .11f), grip, .205f);
                hands[i].localRotation = sleeves[i].localRotation;
                hands[i].localPosition = grip;
            }
        }

        private static void FitLimb(Transform limb, Vector3 start, Vector3 end, float diameter)
        {
            Vector3 reach = end - start;
            limb.localPosition = start + reach * .5f;
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, reach);
            limb.localScale = new Vector3(diameter, reach.magnitude * .5f + .042f, diameter);
        }

        private static float Advance(float phase, float delta) => Mathf.Repeat(phase + delta, 2f * Mathf.PI);
    }
}
