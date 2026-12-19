using UnityEngine;

namespace CheeseStorm
{
    // 마우스 시점은 로컬에서 유지한다. 서버 스냅숏은 그보다 늦게 도착한다.
    public sealed class FirstPersonLook
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 20;
        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0);
        public Vector2 Forward => new Vector2(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad));

        public void Reset(Vector2 aim)
        {
            Face(aim);
            Pitch = 20;
        }

        public void Face(Vector2 aim) => Yaw = Mathf.Atan2(aim.x, aim.y) * Mathf.Rad2Deg;

        public void Turn(Vector2 pixels)
        {
            const float sensitivity = .13f;
            Yaw = Mathf.Repeat(Yaw + pixels.x * sensitivity, 360);
            Pitch = Mathf.Clamp(Pitch - pixels.y * sensitivity, -70, 78);
        }

        public Vector2 Movement(Vector2 input)
        {
            Vector2 forward = Forward;
            return Vector2.ClampMagnitude(forward * input.y + new Vector2(forward.y, -forward.x) * input.x, 1);
        }

        public Vector2 PingPoint(StormWorld world, Vector3 eye)
        {
            // 표시된 눈의 높이와 같은 함수를 사용한다. 눈밀대 바로 앞의 눈은 날의 높이까지 겨냥할 수 있다.
            var dir = Rotation * Vector3.forward;
            var start = new Vector2(eye.x, eye.z);
            if (dir.y >= 0) dir = StormView.At(Forward);
            var last = start;
            for (float t = .05f; t <= 20; t += .05f)
            {
                var point = eye + dir * t;
                var cell = new Vector2(point.x, point.z);
                if (!Town.Clear(last, cell)) return last;
                // 길 바깥의 장식용 눈벽은 뒤에 있는 집을 가리키는 핑을 가로막지 않는다.
                float surface = Town.CellAt(cell) >= 0 ? CheeseField.Height(world, cell) : 0;
                if (surface > .04f && t < 1.55f && Pitch > 0)
                    surface += .55f;
                if (point.y <= surface) return cell;
                last = cell;
            }
            return start + new Vector2(dir.x, dir.z) * 20;
        }

        public int FindPartner(StormWorld world, int local, Vector3 eye, Vector3[] feet)
        {
            var axis = Rotation * Vector3.forward;
            var forward = Forward;
            var start = new Vector2(eye.x, eye.z);
            var me = world.Mice[local];
            int best = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < StormWorld.Slots; ++i)
            {
                var other = world.Mice[i];
                if (i == local || !other.Here) continue;
                var pos = feet[i];
                float depth = Vector2.Dot(new Vector2(pos.x, pos.z) - start, forward);
                if (depth <= 0 || depth >= nearest) continue;
                Vector3 hit = eye + axis * (depth / Mathf.Cos(Pitch * Mathf.Deg2Rad));
                var separation = hit - pos;
                separation.y -= Mathf.Clamp(separation.y, .45f, 1.4f);
                float radius = Mathf.Max(.48f, .045f * depth);
                if (separation.sqrMagnitude > radius * radius || !Town.Clear(me.Position, other.Position)) continue;
                best = i;
                nearest = depth;
            }
            return best;
        }
    }
}
