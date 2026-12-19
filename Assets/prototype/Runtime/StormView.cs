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
        public GameObject operatorModel, residentModel;
        public Material paint, workwear;
        public HouseSnow houses;
        public Transform[] benches;
        public GameObject[] signals, shops;
        public GameObject stationLight;
        public ParticleSystem crumbs, snowfall;
        public bool Dust = true;
        enum CameraMode { FirstPerson, Follow, Overhead }
        CameraMode cameraMode;
        public bool FirstPerson => cameraMode == CameraMode.FirstPerson;
        public bool MouseLook => cameraMode != CameraMode.Overhead;
        public void ResetCamera() => cameraMode = CameraMode.FirstPerson;
        public void NextCamera() => cameraMode = (CameraMode)(((int)cameraMode + 1) % 3);
        public readonly FirstPersonLook Look = new FirstPersonLook();
        CinemachineBrain brain;
        SnowWorker hands;
        readonly SkinnedMeshRenderer[] bodies = new SkinnedMeshRenderer[StormWorld.Slots];
        MaterialPropertyBlock cloth;
        static readonly int HipId = Shader.PropertyToID("_Hip"), NeckId = Shader.PropertyToID("_Neck");
        static readonly int CoatId = Shader.PropertyToID("_Coat");
        bool atEye, overhead;
        float followHeight, shoulderAngle;
        public readonly SnowWorker[] Actors = new SnowWorker[StormWorld.Slots];
        readonly Vector3[] villagers =
        {
            new Vector3(-3.7f, 0, 9.45f), new Vector3(3.6f, 0, 10.6f),
            new Vector3(-14.4f, 0, 24f), new Vector3(-1.9f, 0, 22.48f),
            new Vector3(7f, 0, 48.6f), new Vector3(-14.2f, 0, 64f), new Vector3(13.8f, 0, 81f)
        };
        SnowWorker[] residents;
        SnowTracks tracks;
        readonly Vector3[] feet = new Vector3[StormWorld.Slots];
        readonly bool[] restored = new bool[11];
        readonly Clay overlay = new Clay();
        readonly MeshFilter[] roadFlags = new MeshFilter[Town.Areas.Length];
        readonly MeshFilter[] doorFlags = new MeshFilter[Town.Shops.Length];
        Mesh lines;
        StormWorld current;
        int round, lastCollected, lastOwned, lastLevel, affordable = -1;
        float soundDelay;
        bool wasTitle;
        public int BenchCount { get; private set; }
        public bool HasWorkTarget { get; private set; }

        public void Init()
        {
            cloth = new MaterialPropertyBlock();
            brain = output.GetComponent<CinemachineBrain>();
            residents = new SnowWorker[villagers.Length];
            for (int i = 0; i < residents.Length; i++)
            {
                var model = i % 3 == 1 ? operatorModel : residentModel;
                residents[i] = SnowWorker.Create(transform, model, paint, i % 4, true);
                residents[i].name = $"Resident {i + 1}";
            }
            tracks = new SnowTracks(transform, paint);
            hands = SnowWorker.Create(output.transform, operatorModel, paint, 0);
            hands.name = "First person hands";
            hands.PrepareHands();
            hands.gameObject.SetActive(false);
            // 런타임 줌과 시점은 장면에 저장된 Cinemachine 설정과 분리한다.
            var template = rig;
            rig = Instantiate(template, transform);
            rig.name = "Worker follow";
            follow = rig.GetComponent<CinemachineFollow>();
            rig.gameObject.SetActive(true);
            template.gameObject.SetActive(false);
            for (int i = 0; i < Actors.Length; i++)
            {
                Actors[i] = SnowWorker.Create(transform, operatorModel, paint, i);
                bodies[i] = Actors[i].GetComponentInChildren<SkinnedMeshRenderer>();
                bodies[i].sharedMaterial = workwear;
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
            BuildFlags();
        }

        // 골목과 광장에서는 문과 도로 사이가 1m라 바깥쪽 눈둑에 표식이 걸리지 않게 한다.
        static Vector2 DoorMarker(int house)
        {
            var door = Town.Door(house);
            var road = Town.Areas[Town.Road(house)].Bounds;
            var closest = new Vector2(Mathf.Clamp(door.x, road.xMin, road.xMax), Mathf.Clamp(door.y, road.yMin, road.yMax));
            float offset = Mathf.Min(.85f, .36f * Vector2.Distance(door, closest));
            return door + Town.Outside(house) * offset;
        }

        void BuildFlags()
        {
            for (int i = 0; i < roadFlags.Length; ++i)
            {
                var d = Town.Areas[i];
                int steps = Mathf.CeilToInt(d.Length / 7f);
                for (int j = 0; j <= steps; j++)
                {
                    float z = d.Z + .22f + (d.Length - .44f) * j / steps;
                    Flag(new Vector2(d.X - .06f, z), Vector2.right, 1.34f);
                    Flag(new Vector2(d.X + d.Width + .06f, z), Vector2.left, 1.34f);
                }
                roadFlags[i] = BakeFlags("Road flags " + i);
            }
            for (int i = 0; i < doorFlags.Length; ++i)
            {
                var n = Town.Outside(i);
                var center = DoorMarker(i);
                var side = new Vector2(-n.y, n.x);
                Flag(center - side * 1.1f, side, 1.65f);
                Flag(center + side * 1.1f, -side, 1.65f);
                doorFlags[i] = BakeFlags("Door flags " + i);
            }
        }

        MeshFilter BakeFlags(string label)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = label };
            overlay.Apply(filter.sharedMesh);
            overlay.Clear();
            go.GetComponent<MeshRenderer>().sharedMaterial = paint;
            return filter;
        }

        void Flag(Vector2 p, Vector2 inward, float height)
        {
            var top = At(p, height);
            var down = Vector3.down;
            var teal = Hex(0x068E90);
            var yellow = Hex(0xFFB539);
            for (int k = 0; k < 4; ++k)
            {
                var facing = Quaternion.Euler(0, 90 * k, 0);
                var a = top + facing * new Vector3(-.032f, 0, -.032f);
                var b = top + facing * new Vector3(.032f, 0, -.032f);
                overlay.Quad(a, b, b + down * .12f, a + down * .12f, yellow);
                overlay.Quad(a + down * .12f, b + down * .12f, b + down * .43f, a + down * .43f, teal);
                overlay.Quad(a + down * .43f, b + down * .43f, b + down * .54f, a + down * .54f, Paper);
                overlay.Quad(a + down * .54f, b + down * .54f, b + down * height, a + down * height, Ink);
            }
            var tip = top + At(inward) * .39f + down * .26f;
            var start = top + down * .1f;
            var end = top + down * .42f;
            overlay.Tri(start, end, tip, teal);
            overlay.Tri(end, start, tip, teal);
        }

        void FitCoat(int slot)
        {
            var actor = Actors[slot];
            cloth.SetVector(HipId, actor.Hips.position);
            cloth.SetVector(NeckId, actor.Neck.position);
            cloth.SetColor(CoatId, SnowWorker.Coat(slot));
            bodies[slot].SetPropertyBlock(cloth);
        }

        public static Vector3 At(Vector2 p, float y = 0) => new Vector3(p.x, y, p.y);

        public Vector3 AimOrigin(int local) => FirstPerson ? output.transform.position : feet[local] + Vector3.up * 1.38f;

        public int FindPartner(StormWorld world, int local) =>
            Look.FindPartner(world, local, AimOrigin(local), feet);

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

        public void Draw(StormWorld w, int local, bool title, float dt, StormSound sound, System.Action<string> notify, bool workshopOpen = false)
        {
            bool fresh = current != w || round != w.Round || wasTitle != title;
            bool eye = FirstPerson && !title;
            bool high = !MouseLook && !title;
            bool switched = eye != atEye || high != overhead;
            if (switched || fresh)
            {
                atEye = eye;
                overhead = high;
                brain.enabled = high;
                output.orthographic = high;
                output.nearClipPlane = eye ? .025f : .07f;
                output.fieldOfView = eye ? 71 : title ? 39f : 46f;
                hands.gameObject.SetActive(eye);
            }
            current = w;
            round = w.Round;
            wasTitle = title;
            var me = w.Mice[local];
            field.Draw(w, fresh);
            houses.Draw(w, fresh, notify);
            overlay.Clear();
            if (fresh) tracks.Clear();
            DrawResidents(title ? Vector2.zero : me.Position, dt);
            if (snowfall != null)
            {
                snowfall.transform.position = At(title ? Vector2.zero : me.Position, 6f);
                if (snowfall.gameObject.activeSelf != Dust) snowfall.gameObject.SetActive(Dust);
            }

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
                    a.transform.SetPositionAndRotation(new Vector3(1.1f, .014f, -2.25f),
                        Quaternion.Euler(0, 215 + 3 * Mathf.Sin(Time.unscaledTime * .7f), 0));
                    a.transform.localScale = Vector3.one * 1.12f;
                    a.Pose(0, 1, 2, 0, false, dt);
                    FitCoat(i);
                    continue;
                }
                a.transform.localScale = Vector3.one;
                Vector3 destination = At(p.Position, CheeseField.Height(w, p.Position) + .018f);
                bool cut = fresh || newActor || (destination - a.transform.position).sqrMagnitude > 25;
                float lag = i == local ? 35 : 19;
                var pos = cut ? destination : Vector3.Lerp(a.transform.position, destination, 1 - Mathf.Exp(-lag * dt));
                bool mine = MouseLook && i == local;
                if (i == local && cut) Look.Reset(p.Aim);
                var facing = Quaternion.LookRotation(At(mine ? Look.Forward : p.Aim), Vector3.up);
                if (!cut && !mine) facing = Quaternion.Slerp(a.transform.rotation, facing, 1 - Mathf.Exp(-22 * dt));
                a.transform.SetPositionAndRotation(pos, facing);
                feet[i] = pos;
                float rise = CheeseField.Height(w, p.Position + p.Aim * 1.1f) - pos.y;
                a.Pose(i, p.Gear, p.Width, p.Velocity.magnitude, p.Working, dt, rise);
                tracks.Step(i, w, pos, facing, p.Gear, cut);
                FitCoat(i);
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

            for (int i = 0; i < roadFlags.Length; i++)
                roadFlags[i].gameObject.SetActive(!title && w.Remaining[i] > 0);
            if (!title)
            {
                Footprint(w, me);
                tracks.Draw(w);
                soundDelay -= dt;
                if (!fresh && me.Collected > lastCollected)
                {
                    var work = me.Position + me.Aim * (Town.Reach + me.Depth * .45f);
                    if (soundDelay <= 0) { sound.Scoop(); soundDelay = .14f; }
                    if (Dust)
                    {
                        var spray = At(work, CheeseField.Height(w, work) + .17f);
                        var kick = At(me.Right) * (me.Gear <= 0 ? 1.85f : -.95f);
                        Emit(spray, 7 + Mathf.Max(0, me.Gear) * 3, false, kick);
                    }
                }
                if (fresh || lastOwned > me.Owned) affordable = -1;
                if (!fresh && (me.Owned > lastOwned || me.Power + me.Blade + me.Frame > lastLevel))
                {
                    sound.Unlock();
                    if (me.Owned > lastOwned)
                        notify(Tool.For(me.Owned).Name + (me.Owned == me.Gear ? " 구매 및 장착 완료" : " 구매 완료"));
                    else notify("성능 강화 완료");
                    if (Dust) Emit(Actors[local].transform.position + Vector3.up, 24, true);
                }
                int next = me.Owned + 1;
                if (!workshopOpen && !me.Trial && (fresh || me.Owned == lastOwned) && next < Tool.All.Length &&
                    affordable < next && me.Credit(w.Grams) >= Tool.All[next].Cost)
                {
                    affordable = next;
                    notify($"[B] 정비소에서 {Tool.All[next].Name} 구매 가능   ·   {Tool.All[next].Cost:N0} C");
                }
            }
            lastOwned = me.Owned;
            lastLevel = me.Power + me.Blade + me.Frame;
            lastCollected = me.Collected;
            overlay.Apply(lines);
            Restore(w, fresh, sound, notify);
            if (title)
                output.transform.SetPositionAndRotation(new Vector3(-.64f, 1.68f, -6.94f), Quaternion.Euler(10f, 3f, 0));
            else if (eye)
            {
                var basePosition = feet[local];
                float y = basePosition.y + (me.Gear == 3 ? 1.85f : 1.58f);
                if (!fresh && !switched && Mathf.Abs(y - output.transform.position.y) < 1.5f)
                    y = Mathf.Lerp(output.transform.position.y, y, 1 - Mathf.Exp(-12 * dt));
                output.transform.SetPositionAndRotation(new Vector3(basePosition.x, y, basePosition.z), Look.Rotation);
                hands.Hold(local, me, dt, w.ByHand(me));
            }
            else if (high) Frame(w, local, fresh || switched, dt);
            else Follow(me, feet[local], fresh || switched, dt);
            for (int i = 0; i < shops.Length; ++i)
            {
                var r = Town.Shops[i];
                bool blocked = high && me.Position.y >= r.yMax && me.Position.y < r.yMax + 4.6f &&
                    me.Position.x > r.xMin - .8f && me.Position.x < r.xMax + .8f;
                if (!high && !eye && !title)
                {
                    var camera = output.transform.position;
                    // 카메라와 작업자를 가리는 집만 숨긴다.
                    for (int j = 0; j < 16; j++)
                    {
                        var sample = Vector3.Lerp(camera, feet[local], j / 16f);
                        if (sample.x < r.xMin - .25f || sample.x > r.xMax + .25f ||
                            sample.z < r.yMin - .25f || sample.z > r.yMax + .25f) continue;
                        blocked = true;
                        break;
                    }
                }
                shops[i].SetActive(!blocked);
                houses.Show(i, !blocked);
                doorFlags[i].gameObject.SetActive(!title && !blocked && w.DoorSnow(i) > 0);
            }
        }

        void DrawResidents(Vector2 origin, float dt)
        {
            for (int i = 0; i < villagers.Length; ++i)
            {
                var actor = residents[i];
                var center = villagers[i];
                float range = (At(origin) - center).sqrMagnitude;
                actor.gameObject.SetActive(range < 42f * 42f);
                if (!actor.gameObject.activeSelf) continue;
                // 진입로와 집 사이의 가로길에서만 횡단하고, 양쪽 목책 안에서 돌아선다.
                var axis = i < 2 || i == 3 || i == 4 ? Vector3.right : Vector3.forward;
                float t = (Time.time + i * 4.44f) * .48f;
                float travel = Mathf.Sin(t);
                float speed = Mathf.Cos(t);
                var position = center + axis * (travel * 2.1f);
                float h = CheeseField.Height(current, new Vector2(position.x, position.z));
                var rotation = Quaternion.LookRotation(axis * Mathf.Sign(speed));
                actor.transform.SetPositionAndRotation(position + Vector3.up * h,
                    Quaternion.Slerp(actor.transform.rotation, rotation, 1 - Mathf.Exp(-6 * dt)));
                actor.Pose(i % 4, 0, 0, Mathf.Abs(speed), false, dt);
            }
        }

        void Follow(MouseState me, Vector3 at, bool cut, float dt)
        {
            float pitch = Mathf.Clamp(14f + (Look.Pitch - 20) * .65f, 5f, 54f);
            float distance = me.Gear == 3 ? 9.5f : me.Gear == 2 ? 5.9f : 4.9f;
            float y = at.y + (me.Gear == 3 ? 1.88f : 1.09f);
            followHeight = cut ? y : Mathf.Lerp(followHeight, y, 1 - Mathf.Exp(-9f * dt));
            float angle = me.Gear == 0 ? -22f : me.Gear == 3 ? -7f : -16f;
            shoulderAngle = cut ? angle : Mathf.Lerp(shoulderAngle, angle, 1 - Mathf.Exp(-4.5f * dt));
            var view = Quaternion.Euler(pitch, Look.Yaw + shoulderAngle, 0);
            var target = new Vector3(at.x, followHeight, at.z) + view * Vector3.right * .24f;
            var camera = target - view * Vector3.forward * distance;
            output.transform.SetPositionAndRotation(camera, view);
        }

        void Frame(StormWorld w, int local, bool fresh, float dt)
        {
            var p = w.Mice[local];
            Vector2 center = p.Position;
            float aspect = Mathf.Max(.6f, output.aspect);
            float size = Mathf.Max(5.9f, 8.6f / aspect);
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
            Quaternion rotation = Quaternion.Euler(50, 0, 0);
            var target = At(center, .55f) + Vector3.forward * size * .36f;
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
                    if (i == 0) notify("첫 벤치 복원!   길을 따라 솔숲 골목으로 가 보세요");
                }
                if (restored[i] != clear || fresh)
                {
                    benches[i].gameObject.SetActive(clear);
                    signals[i].SetActive(clear);
                    if (i == 0) stationLight.SetActive(clear);
                    restored[i] = clear;
                }
            }
        }

        void Emit(Vector3 pos, int count, bool celebration, Vector3 kick = default)
        {
            var data = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; ++i)
            {
                data.position = pos + Random.insideUnitSphere * (celebration ? 1.1f : .28f);
                data.velocity = kick + Random.insideUnitSphere * (celebration ? 3.2f : 1.6f) + Vector3.up * (celebration ? 4f : 1.8f);
                data.startColor = celebration ? (i % 3 == 1 ? Red : i % 3 == 0 ? Mint : Cheese) : i % 2 == 0 ? Hex(0xF9FDFF) : Hex(0xC7E2FB);
                data.startLifetime = celebration ? 1.1f : .49f;
                data.startSize = Random.Range(.018f, celebration ? .18f : .075f);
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

        void SnowArc(StormWorld w, Vector2 center, Vector2 outward, Color tint)
        {
            var tangent = new Vector2(-outward.y, outward.x);
            var last = Vector3.zero;
            for (int j = -6; j <= 6; j++)
            {
                float a = j * .18f;
                var p = center + (outward * Mathf.Cos(a) + tangent * Mathf.Sin(a)) * .29f;
                var point = At(p, CheeseField.Height(w, p) + .045f);
                if (j > -6) Outline(last, point, FirstPerson ? .022f : .057f, tint);
                last = point;
            }
        }

        // 등고선의 각 교차점은 두 이웃을 가진다. 인접 선분이 정점과 폭을 공유해 근접 시에도 틈이 없다.
        struct Rim
        {
            public int left, right;
            public Vector2 point, average;
            public Vector3 position, side;
        }

        readonly System.Collections.Generic.Dictionary<Vector2, int> crossings = new System.Collections.Generic.Dictionary<Vector2, int>(512);
        Rim[] rim = new Rim[512];

        int Crossing(Vector2 point)
        {
            if (crossings.TryGetValue(point, out int i)) return i;
            i = crossings.Count + 1;
            if (i == rim.Length) System.Array.Resize(ref rim, rim.Length * 2);
            crossings.Add(point, i);
            rim[i] = new Rim { point = point };
            return i;
        }

        void JoinRim(Vector2 a, Vector2 b)
        {
            int u = Crossing(a), v = Crossing(b);
            if (rim[u].left == 0) rim[u].left = v; else rim[u].right = v;
            if (rim[v].left == 0) rim[v].left = u; else rim[v].right = u;
        }

        void SmoothRim(StormWorld w, Color tint)
        {
            int n = crossings.Count;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 1; i <= n; ++i)
                {
                    ref var v = ref rim[i];
                    v.average = v.point * .5f + (rim[v.left].point + rim[v.right].point) * .25f;
                }
                for (int i = 1; i <= n; ++i) rim[i].point = rim[i].average;
            }
            for (int i = 1; i <= n; ++i)
            {
                ref var v = ref rim[i];
                v.position = At(v.point, CheeseField.Height(w, v.point) + (FirstPerson ? .036f : .067f));
                Vector2 tangent = (rim[v.right].point - rim[v.left].point).normalized;
                v.side = new Vector3(tangent.y, 0, -tangent.x) * (FirstPerson ? .010f : .028f);
            }
            for (int i = 1; i <= n; ++i)
            {
                if (rim[i].left > i) Draw(i, rim[i].left);
                if (rim[i].right > i) Draw(i, rim[i].right);
            }

            void Draw(int a, int b)
            {
                Vector3 p = rim[a].position, q = rim[b].position;
                Vector3 l = rim[a].right == b ? rim[a].side : -rim[a].side;
                Vector3 r = rim[b].left == a ? rim[b].side : -rim[b].side;
                var lift = Vector3.up * (FirstPerson ? .003f : .009f);
                overlay.Quad(p - l * 1.7f, q - r * 1.7f, q + r * 1.7f, p + l * 1.7f, Ink);
                overlay.Quad(p - l + lift, q - r + lift, q + r + lift, p + l + lift, tint);
            }
        }

        static bool Selected(StormWorld.Selection work, District d, int x, int z) =>
            (uint)x < d.Width * StormWorld.Resolution && (uint)z < d.Length * StormWorld.Resolution &&
            work.Includes(StormWorld.SnowIndex(d, x, z));

        // 4개 표본이 만나는 지점의 등고선을 잇는다. 비스듬한 단면이나 서로 떨어진 잔설도 표시한다.
        void Contour(StormWorld.Selection work, District d, int x, int z, int corner)
        {
            int mask = (Selected(work, d, x, z) ? 1 : 0) | (Selected(work, d, x + 1, z) ? 2 : 0) |
                (Selected(work, d, x + 1, z + 1) ? 4 : 0) | (Selected(work, d, x, z + 1) ? 8 : 0);
            if (mask == 15 || (mask & (corner - 1)) != 0) return;
            const float unit = 1f / StormWorld.Resolution;
            var c = new Vector2(d.X + (x + 1) * unit, d.Z + (z + 1) * unit);
            var h = Vector2.right * (unit * .5f);
            var v = Vector2.up * (unit * .5f);
            switch (mask)
            {
                case 1: case 14: JoinRim(c - h, c - v); break;
                case 2: case 13: JoinRim(c - v, c + h); break;
                case 3: case 12: JoinRim(c - h, c + h); break;
                case 4: case 11: JoinRim(c + h, c + v); break;
                case 6: case 9: JoinRim(c - v, c + v); break;
                case 7: case 8: JoinRim(c + v, c - h); break;
                case 5: JoinRim(c - h, c - v); JoinRim(c + h, c + v); break;
                case 10: JoinRim(c - v, c + h); JoinRim(c + v, c - h); break;
            }

        }

        void Footprint(StormWorld w, MouseState me)
        {
            HasWorkTarget = false;
            if (me.Residue) return;
            var tint = me.Working ? Hex(0xFFBB39) : Hex(0x36ECD3);
            var work = w.SelectSnow(me.Group);
            HasWorkTarget = work.Count != 0 || work.Doors != 0;
            if (!HasWorkTarget) return;
            for (int door = 0; door < Town.Shops.Length; ++door)
            {
                if ((work.Doors & (1 << door)) == 0) continue;
                var n = Town.Outside(door);
                var p = DoorMarker(door);
                var across = new Vector2(-n.y, n.x);
                SnowArc(w, p - across * .42f, -across, tint);
                SnowArc(w, p + across * .42f, across, tint);
            }
            crossings.Clear();
            for (int i = 0; i < work.Count; ++i)
            {
                int sample = work.Point(i);
                int cell = sample / StormWorld.Samples, area = 0;
                while (cell >= Town.Areas[area].End) ++area;
                var d = Town.Areas[area];
                int x = (cell - d.First) % d.Width * StormWorld.Resolution + sample % StormWorld.Resolution;
                int z = (cell - d.First) / d.Width * StormWorld.Resolution + sample % StormWorld.Samples / StormWorld.Resolution;
                Contour(work, d, x, z, 1);
                Contour(work, d, x - 1, z, 2);
                Contour(work, d, x - 1, z - 1, 4);
                Contour(work, d, x, z - 1, 8);
            }
            SmoothRim(w, tint);
            if (FirstPerson || me.Gear != 3) return;
            Vector3 right = At(me.Right);
            var origin = At(me.Edge, 1.137f) - right * (me.Width * .5f);
            for (int i = 0; i < me.Width; ++i)
            {
                var point = origin + right * i;
                Outline(point, point + right * Mathf.Min(1, me.Width - i), .32f, i % 2 == 0 ? Red : Cream);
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

        void OnDestroy()
        {
            tracks?.Dispose();
            if (lines != null) Destroy(lines);
            foreach (var flags in roadFlags) if (flags) Destroy(flags.sharedMesh);
            foreach (var flags in doorFlags) if (flags) Destroy(flags.sharedMesh);
        }
    }
}
