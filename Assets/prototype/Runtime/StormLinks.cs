using UnityEngine;

namespace CheeseStorm
{
    public sealed partial class StormWorld
    {
        readonly float[,] strain = new float[Slots, Slots];

        static bool CanReach(MouseState a, MouseState b)
        {
            float gap = a.Width + b.Width;
            return (a.Position - b.Position).sqrMagnitude <= gap * gap && Town.Clear(a.Position, b.Position);
        }

        bool CanJoin(int a, int b)
        {
            if (b < 0 || b >= Slots || a == b) return false;
            MouseState p = Mice[a], q = Mice[b];
            return p.Here && q.Here && p.Gear >= 2 && q.Gear >= 2 && !p.Residue && !q.Residue &&
                MouseState.Count(p.Links) < 2 && MouseState.Count(q.Links) < 2 &&
                (Chain(a, false) & (1 << b)) == 0 && CanReach(p, q);
        }

        bool Link(int id, int target, bool extend)
        {
            MouseState p = Mice[id];
            // 수락 패킷이 중복돼도 연결을 해제하지 않는다. 해제에는 별도 명령을 쓴다.
            if (!extend && p.Links != 0) return false;
            if (p.Offer >= 0 && p.OfferUntil > Time)
            {
                int from = p.Offer;
                if (!CanJoin(id, from) || (!extend && Mice[from].Links != 0)) return false;
                p.Links |= 1 << from;
                Mice[from].Links |= 1 << id;
                p.Offer = -1;
                return true;
            }
            if (!CanJoin(id, target)) return false;
            var q = Mice[target];
            if (q.Offer >= 0 || (!extend && q.Links != 0)) return false;
            q.Offer = id;
            q.OfferUntil = Time + 5;
            return true;
        }

        void Cut(int a, int b)
        {
            Mice[a].Links &= ~(1 << b);
            Mice[b].Links &= ~(1 << a);
            strain[Mathf.Min(a, b), Mathf.Max(a, b)] = 0;
        }

        void Detach(int id)
        {
            for (int i = 0; i < Slots; i++)
            {
                Cut(id, i);
                if (Mice[i].Offer == id) Mice[i].Offer = -1;
            }
            Mice[id].Offer = -1;
        }

        public bool Taut(int i, int j)
        {
            var p = Mice[i];
            var q = Mice[j];
            return (p.Links & (1 << j)) != 0 && (p.Strained & (1 << j)) == 0 &&
                p.Working && q.Working && Vector2.Dot(p.Aim, q.Aim) >= 0.5f - 0.00001f;
        }

        public int Connected(int id) => Chain(id, false);

        int Chain(int id, bool activeOnly)
        {
            int mask = 1 << id, before;
            do
            {
                before = mask;
                for (int i = 0; i < Slots; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    if (!activeOnly) mask |= Mice[i].Links;
                    else for (int j = 0; j < Slots; j++) if (Taut(i, j)) mask |= 1 << j;
                }
            } while (before != mask);
            return mask;
        }

        public float WidthOf(int mask)
        {
            var dir = Vector2.zero;
            for (int i = 0; i < Slots; ++i)
                if ((mask & (1 << i)) != 0) dir += Mice[i].Aim;
            var right = new Vector2(dir.y, -dir.x).normalized;
            float left = float.MaxValue, far = float.MinValue;
            for (int i = 0; i < Slots; ++i)
            {
                if ((mask & (1 << i)) == 0) continue;
                var p = Mice[i];
                float offset = Vector2.Dot(right, p.Position);
                left = Mathf.Min(left, offset - p.Width * 0.5f);
                far = Mathf.Max(far, offset + p.Width * 0.5f);
            }
            return far - left;
        }

        void UpdateLinks(float dt)
        {
            foreach (var p in Mice) p.Strained = 0;
            for (int i = 0; i < Slots; ++i)
            {
                var p = Mice[i];
                if (!p.Here) continue;
                if (p.Offer >= 0 && (p.OfferUntil <= Time || !CanJoin(i, p.Offer))) p.Offer = -1;
                for (int j = i + 1; j < Slots; ++j)
                {
                    if ((p.Links & (1 << j)) == 0) continue;
                    if (CanReach(p, Mice[j])) { strain[i, j] = 0; continue; }
                    p.Strained |= 1 << j;
                    Mice[j].Strained |= 1 << i;
                    strain[i, j] += dt;
                    if (strain[i, j] >= 0.99999f) Cut(i, j);
                }
            }
            for (int i = 0; i < Slots; ++i)
            {
                var p = Mice[i];
                if (!p.Here) continue;
                p.Group = p.Links == 0 ? 1 << i : Chain(i, true);
                p.Span = p.Partners > 1 ? WidthOf(p.Group) : p.Width;
            }
        }

        // 서로 다른 길이의 장비도 짧은 날의 깊이까지만 두 도구 사이를 채운다.
        public static bool Between(MouseState a, MouseState b, Vector2 cell)
        {
            Vector2 start = a.Edge, end = b.Edge;
            int depth = Mathf.Min(a.Depth, b.Depth);
            Vector2 left = start + a.Aim * depth, right = end + b.Aim * depth;
            return Triangle(start, end, right, cell) || Triangle(start, right, left, cell);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static bool Triangle(Vector2 a, Vector2 b, Vector2 c, Vector2 p)
        {
            float area = Cross(b - a, c - a);
            if (Mathf.Abs(area) < 0.00001f) return false;
            float s = Cross(b - a, p - a) / area, t = Cross(p - a, c - a) / area;
            return s >= 0 && t >= 0 && s + t <= 1;
        }
    }
}
