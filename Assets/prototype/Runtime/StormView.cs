using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    public sealed class StormView : MonoBehaviour
    {
        public Camera output;
        public CinemachineCamera rig;
        public CinemachineFollow follow;
        public Transform focus;
        public CheeseField field;
        public MouseActor worker, firstWorker;
        public Material paint;
        public Transform[] benches;
        public GameObject[] signals, shops;
        public GameObject stationLight;
        public ParticleSystem crumbs;
        public bool Dust = true;
        public bool FirstPerson { get; set; } = true;
        public readonly FirstPersonLook Look = new FirstPersonLook();
        CinemachineBrain brain;
        MouseActor hands;
        Color titleSky;
        bool atEye;

        public readonly MouseActor[] Actors = new MouseActor[4];
        readonly Vector3[] feet = new Vector3[StormWorld.Slots];
        readonly bool[] restored = new bool[11];
        readonly Clay overlay = new Clay();
        Mesh lines;
        StormWorld current;
        int round, lastCollected, lastTier;
        float soundDelay;
        bool wasTitle;
        public int BenchCount { get; private set; }

        public void Init()
        {
            brain = output.GetComponent<CinemachineBrain>();
            titleSky = output.backgroundColor;
            hands = Instantiate(worker, output.transform);
            hands.name = "First person hands";
            hands.PrepareHands();
            hands.gameObject.SetActive(false);
            // 런타임 줌과 시점은 장면에 저장된 Cinemachine 설정과 분리한다.
            var template = rig;
            rig = Instantiate(template, transform);
            rig.name = "Worker follow";
            follow = rig.GetComponent<CinemachineFollow>();
            template.gameObject.SetActive(false);
            for (int i = 0; i < Actors.Length; i++)
            {
                Actors[i] = i == 0 ? firstWorker : Instantiate(worker, transform);
                Actors[i].name = $"Worker {i + 1}";
                Actors[i].gameObject.SetActive(false);
            }
            var go = new GameObject("Work area and fabric", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            lines = new Mesh { name = "Tools" };
            lines.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = lines;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public static Vector3 At(Vector2 p, float y = 0) => new Vector3(p.x, y, p.y);

        public int FindPartner(StormWorld world, int local) =>
            Look.FindPartner(world, local, output.transform.position, feet);

        public Vector2 GroundPoint(Vector2 screen)
        {
            var ray = output.ScreenPointToRay(screen);
            var v = ray.origin - ray.direction * (ray.origin.y / ray.direction.y);
            Vector2 q = new Vector2(v.x, v.z);
            if (current == null) return q;
            float y = CheeseField.Height(current, q);
            v += ray.direction * (y / ray.direction.y);
            return new Vector2(v.x, v.z);
        }

        public void Draw(StormWorld w, int local, bool title, float dt, StormSound sound, System.Action<string> notify)
        {
            bool fresh = current != w || round != w.Round || wasTitle != title;
            bool eye = FirstPerson && !title;
            bool switched = eye != atEye;
            if (switched)
            {
                atEye = eye;
                // 같은 카메라를 사용하되 1인칭에서는 Cinemachine의 추적 지연을 적용하지 않는다.
                brain.enabled = !eye;
                output.orthographic = !eye;
                output.nearClipPlane = eye ? .025f : rig.Lens.NearClipPlane;
                output.fieldOfView = eye ? 71 : rig.Lens.FieldOfView;
                output.backgroundColor = eye ? Hex(0xA1DCFA) : titleSky;
                hands.gameObject.SetActive(eye);
            }
            current = w;
            round = w.Round;
            wasTitle = title;
            var me = w.Mice[local];
            field.Draw(w, fresh);
            overlay.Clear();

            for (int i = 0; i < Actors.Length; ++i)
            {
                var a = Actors[i];
                var p = w.Mice[i];
                bool visible = title ? i == 0 : p.Here;
                bool newActor = visible && !a.gameObject.activeSelf;
                a.gameObject.SetActive(visible);
                a.HideBody(eye && i == local);
                if (!visible) continue;
                if (title)
                {
                    a.transform.SetPositionAndRotation(new Vector3(1.32f, 0, -1.93f),
                        Quaternion.Euler(0, 153 + 5 * Mathf.Sin(Time.unscaledTime * .7f), 0));
                    a.transform.localScale = Vector3.one * 1.42f;
                    a.Pose(0, 0, 1, 0, false, dt);
                    continue;
                }
                a.transform.localScale = Vector3.one;
                Vector3 destination = At(p.Position, CheeseField.Height(w, p.Position) + .018f);
                bool cut = fresh || newActor || (destination - a.transform.position).sqrMagnitude > 25;
                float lag = i == local ? 35 : 19;
                var pos = cut ? destination : Vector3.Lerp(a.transform.position, destination, 1 - Mathf.Exp(-lag * dt));
                bool mine = eye && i == local;
                if (i == local && cut) Look.Reset(p.Aim);
                var facing = Quaternion.LookRotation(At(mine ? Look.Forward : p.Aim), Vector3.up);
                if (!cut && !mine) facing = Quaternion.Slerp(a.transform.rotation, facing, 1 - Mathf.Exp(-22 * dt));
                a.transform.SetPositionAndRotation(pos, facing);
                feet[i] = pos;
                float rise = CheeseField.Height(w, p.Position + p.Aim * 1.1f) - pos.y;
                a.Pose(i, p.Gear, p.Width, p.Move.magnitude * (p.Working ? 4 : 6), p.Working, dt, rise);
                if (!mine) Ring(pos + Vector3.up * .025f, .7f, Teams[i], .075f);
                if (p.PingUntil > w.Time)
                    Ring(At(p.Ping, CheeseField.Height(w, p.Ping) + .12f), .67f + .24f * Mathf.Sin(Time.time * 8), Teams[i], .15f);
                for (int j = i + 1; j < Actors.Length; j++)
                {
                    if (!w.Mice[j].Here) continue;
                    if ((p.Links & (1 << j)) != 0) Band(w, i, j, false);
                    else if (p.Offer == j || w.Mice[j].Offer == i) Band(w, i, j, true);
                }
            }

            if (!title)
            {
                Footprint(w, me);
                soundDelay -= dt;
                if (!fresh && me.Collected > lastCollected)
                {
                    var work = me.Position + me.Aim * (Town.Reach + me.Depth * .45f);
                    if (soundDelay <= 0) { sound.Scoop(); soundDelay = .14f; }
                    if (Dust) Emit(At(work, CheeseField.Height(w, work) + .3f), 5 + me.Gear * 3, false);
                }
                if (!fresh && w.Tier > lastTier)
                {
                    var t = Tool.All[w.Tier];
                    sound.Unlock();
                    notify($"{t.Name} 해금!   [{t.Key}] 장착");
                    if (Dust) Emit(Actors[local].transform.position + Vector3.up, 30, true);
                }
            }
            lastTier = w.Tier;
            lastCollected = me.Collected;
            overlay.Apply(lines);
            Restore(w, fresh, sound, notify);
            for (int i = 0; i < shops.Length; ++i)
            {
                var r = Town.Shops[i];
                bool blocked = me.Position.y >= r.yMax && me.Position.y < r.yMax + 4.6f &&
                    me.Position.x > r.xMin - .8f && me.Position.x < r.xMax + .8f;
                shops[i].SetActive(eye || title || !blocked);
            }
            if (eye)
            {
                var basePosition = feet[local];
                float y = basePosition.y + (me.Gear == 3 ? 1.56f : 1.36f);
                if (!fresh && !switched && Mathf.Abs(y - output.transform.position.y) < 1.5f)
                    y = Mathf.Lerp(output.transform.position.y, y, 1 - Mathf.Exp(-12 * dt));
                output.transform.SetPositionAndRotation(new Vector3(basePosition.x, y, basePosition.z), Look.Rotation);
                hands.Hold(local, me, dt);
            }
            else Frame(w, local, title, fresh || switched, dt);
        }

        void Frame(StormWorld w, int local, bool title, bool fresh, float dt)
        {
            var p = w.Mice[local];
            Vector2 center = p.Position;
            float aspect = Mathf.Max(.6f, output.aspect);
            float size = title ? Mathf.Max(3.6f, 5.3f / aspect) : Mathf.Max(5.9f, 8.6f / aspect);
            if (!title)
            {
                if (p.Gear == 3) size = Mathf.Max(10.4f, (p.Width * .5f + 3.6f) / aspect);
                else if (p.Gear == 2) size = Mathf.Max(7.1f, 10.9f / aspect);
                // 버튼을 놓아 천이 처져도 카메라는 연결된 일꾼 전체를 계속 담는다.
                if (p.Links != 0)
                {
                    int chain = w.Connected(local);
                    Vector2 low = center, high = center;
                    float margin = 0;
                    for (int i = 0; i < StormWorld.Slots; ++i)
                    {
                        if ((chain & (1 << i)) == 0) continue;
                        var q = w.Mice[i];
                        low = Vector2.Min(low, q.Position);
                        high = Vector2.Max(high, q.Position);
                        margin = Mathf.Max(margin, q.Width * .5f + 2.6f);
                    }
                    center = (low + high) * .5f;
                    size = Mathf.Max(size, ((high.x - low.x) * .5f + margin) / aspect);
                    size = Mathf.Max(size, (high.y - low.y) * .5f + 3.7f);
                }
            }
            Quaternion rotation = Quaternion.Euler(title ? 28 : 50, title ? -12 : 0, 0);
            var target = title ? new Vector3(-.83f, 1.13f, -.66f) : At(center, .55f) + Vector3.forward * size * .36f;
            bool teleport = fresh || (focus.position - target).sqrMagnitude > 49;
            focus.position = target;
            rig.transform.rotation = rotation;
            follow.FollowOffset = rotation * Vector3.back * 38f;
            var lens = rig.Lens;
            lens.OrthographicSize = teleport ? size : Mathf.Lerp(lens.OrthographicSize, size, 1 - Mathf.Exp(-5f * dt));
            rig.Lens = lens;
            if (teleport) rig.PreviousStateIsValid = false;
        }

        void Restore(StormWorld w, bool fresh, StormSound sound, System.Action<string> notify)
        {
            BenchCount = 0;
            for (int i = 0; i < benches.Length; ++i)
            {
                bool clear = w.Restored(i);
                if (i > 0 && clear) BenchCount++;
                if (clear && !restored[i] && !fresh)
                {
                    if (i == 0 || i % 2 == 1) sound.Restored(i);
                    if (Dust) Emit(benches[i].position + Vector3.up, 32, true);
                    if (i == 0) notify("첫 벤치 복원!   F1에서 눈삽을 받아 보세요");
                }
                if (restored[i] != clear || fresh)
                {
                    signals[i].SetActive(clear);
                    if (i == 0) stationLight.SetActive(clear);
                    restored[i] = clear;
                }
            }
        }

        void Emit(Vector3 pos, int count, bool celebration)
        {
            var data = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; ++i)
            {
                data.position = pos + Random.insideUnitSphere * (celebration ? 1.1f : .28f);
                data.velocity = Random.insideUnitSphere * (celebration ? 3.2f : 1.6f) + Vector3.up * (celebration ? 4f : 1.8f);
                data.startColor = celebration ? (i % 3 == 1 ? Red : i % 3 == 0 ? Mint : Cheese) : i % 2 == 0 ? Cream : Cheese;
                data.startLifetime = celebration ? 1.1f : .49f;
                data.startSize = Random.Range(.065f, celebration ? .24f : .135f);
                crumbs.Emit(data, 1);
            }
        }

        void Ring(Vector3 c, float r, Color color, float width)
        {
            var last = c + Vector3.right * r;
            for (int i = 1; i <= 32; ++i)
            {
                float t = Mathf.PI * i / 16;
                var next = c + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * r;
                overlay.Stroke(last, next, width, color);
                last = next;
            }
        }

        void Footprint(StormWorld w, MouseState me)
        {
            if (me.Residue) return;
            int mask = me.Group;
            foreach (var d in Town.Areas)
            {
                for (int i = d.First; i < d.End; ++i)
                {
                    if (w.Cheese[i] == 0) continue;
                    var c = d.Center(i);
                    if (!w.Contains(mask, c)) continue;
                    var pos = At(c, CheeseField.Height(w, c) + (FirstPerson ? .022f : .052f));
                    var sx = Vector3.right * .431f;
                    var sz = Vector3.forward * .431f;
                    var tint = me.Working ? Green : Paper;
                    if (FirstPerson && me.Width < 8)
                    {
                        // 눈앞의 칸은 모서리만 표시해 치즈의 높이와 질감이 보이게 한다.
                        for (int a = -1; a <= 1; a += 2)
                        for (int b = -1; b <= 1; b += 2)
                        {
                            Vector3 corner = pos + sx * a + sz * b;
                            Outline(corner, corner - sx * (.44f * a), .024f, tint);
                            Outline(corner, corner - sz * (.44f * b), .024f, tint);
                        }
                    }
                    else if (me.Width < 8)
                    {
                        Outline(pos - sx - sz, pos - sx + sz, .063f, tint);
                        Outline(pos - sx + sz, pos + sx + sz, .063f, tint);
                        Outline(pos + sx + sz, pos + sx - sz, .063f, tint);
                        Outline(pos + sx - sz, pos - sx - sz, .063f, tint);
                    }
                    else overlay.Disc(pos, .069f, .069f, 8, tint);
                }
            }
            if (me.Width < 2 || FirstPerson) return;
            Vector3 u = At(me.Right) * (me.Width * .5f), v = At(me.Aim) * me.Depth;
            Vector3 origin = At(me.Edge, 1.137f);
            Outline(origin - u, origin + u, .085f, Mint);
            Outline(origin - u, origin - u + v, .085f, Mint);
            Outline(origin + u, origin + u + v, .085f, Mint);
            Outline(origin - u + v, origin + u + v, .09f, Paper);
            if (me.Gear == 3)
            {
                for (int i = 0; i < me.Width; ++i)
                {
                    var point = origin - u + At(me.Right) * i;
                    Outline(point, point + At(me.Right), .32f, i % 2 == 0 ? Red : Cream);
                }
            }
        }

        void Outline(Vector3 a, Vector3 b, float width, Color color)
        {
            overlay.Stroke(a, b, width * 1.85f, Ink);
            var offset = Vector3.up * (FirstPerson ? .002f : .009f);
            overlay.Stroke(a + offset, b + offset, width, color);
        }

        void Band(StormWorld w, int i, int j, bool pending)
        {
            var p = w.Mice[i]; var q = w.Mice[j];
            bool taut = w.Taut(i, j);
            bool danger = (p.Strained & (1 << j)) != 0;
            var a = At(p.Edge, 1.27f);
            var b = At(q.Edge, 1.27f);
            int count = Mathf.CeilToInt(Vector3.Distance(a, b) * 3);
            if (!pending && !taut && !danger && Vector2.Dot(p.Aim, q.Aim) < .5f)
            {
                Direction(a, p.Aim);
                Direction(b, q.Aim);
            }
            var prev = a;
            for (int k = 1; k <= count; ++k)
            {
                float t = k / (float)count;
                var pos = Vector3.Lerp(a, b, t);
                if (!taut) pos += Vector3.back * (.52f * Mathf.Sin(t * Mathf.PI));
                if (!pending || k % 2 == 0)
                {
                    var color = pending ? Paper : taut ? (k % 2 == 0 ? Paper : Red) : Mint;
                    if (danger && Mathf.Sin(Time.time * 25) > 0) color = Red;
                    Outline(prev, pos, pending ? .092f : taut ? .27f : .12f, color);
                }
                prev = pos;
            }
        }

        void Direction(Vector3 origin, Vector2 aim)
        {
            Vector3 dir = At(aim), wing = Vector3.Cross(Vector3.up, dir) * .27f;
            for (int i = 1; i < 5; ++i)
                Outline(origin + dir * (.4f * i), origin + dir * (.4f * i + .22f), .09f, Paper);
            var point = origin + dir * 2.3f;
            Outline(point - dir * .4f + wing, point, .1f, Paper);
            Outline(point - dir * .4f - wing, point, .1f, Paper);
        }

        void OnDestroy() { if (lines != null) Destroy(lines); }
    }
}
