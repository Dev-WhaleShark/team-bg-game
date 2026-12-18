using System;
using UnityEngine;

namespace CheeseStorm
{
    public enum Order : byte
    {
        Equip, Power, Blade, ToPower, ToBlade, Link, Extend, Ping, Residue,
        ResetStation, Snow, Travel, Harvester, ResetTown, Unlink
    }

    public sealed class MouseState
    {
        public bool Here, Working, Residue;
        public Vector2 Position, Move, Aim = Vector2.up, Ping;
        public int Gear, Power, Blade, Area, Links, Strained, Offer = -1, Group;
        public int Collected, LastTick, Rate;
        public float OfferUntil, PingUntil, Span;
        public int Width => Tool.All[Gear].Width + Blade;
        public int Depth => Tool.All[Gear].Depth;
        public int Bought => Power + Blade;
        public int Cost => Tool.Price(Bought);
        public int Credit(int grams) => grams - Tool.Spent(Bought);
        public Vector2 Right => new Vector2(Aim.y, -Aim.x);
        public Vector2 Edge => Position + Aim * Town.Reach;
        public int Partners => Count(Group);

        public static int Count(int mask)
        {
            int n = 0;
            for (; mask > 0; mask &= mask - 1) n++;
            return n;
        }

        public bool Covers(Vector2 cell)
        {
            var d = cell - Edge;
            float z = Vector2.Dot(Aim, d), x = Vector2.Dot(Right, d);
            return z >= 0 && z < Depth && x >= -Width * 0.5f && x < Width * 0.5f;
        }
    }

    public sealed partial class StormWorld
    {
        public const int Slots = 4;
        public const float Interval = 0.1f;
        public readonly MouseState[] Mice = new MouseState[Slots];
        public readonly ushort[] Cheese = new ushort[Town.CellCount];
        public readonly int[] Remaining = new int[4];
        public readonly float[] Started = new float[4], Finished = new float[4];
        public int Gathered, Granted, Revision, Round;
        public float Time;
        public int Grams => Gathered / 1000;
        public int Tier => Mathf.Max(Granted, Grams >= 14400 ? 2 : Grams >= 720 ? 1 : 0);
        public bool Done => Gathered == Town.TotalMg;
        public float Elapsed => Done ? Mathf.Max(Mathf.Max(Finished[0], Finished[1]), Mathf.Max(Finished[2], Finished[3])) : Time;
        public int Online
        {
            get
            {
                int n = 0;
                foreach (var mouse in Mice) if (mouse.Here) ++n;
                return n;
            }
        }

        public int PopulationFactor => Online <= 2 ? 160 : Online == 3 ? 120 : 100;
        public event Action<int, Order, int> Ordered;

        public StormWorld()
        {
            for (int i = 0; i < Slots; i++) Mice[i] = new MouseState();
            Reset();
        }

        public void Reset()
        {
            Time = 0;
            Granted = 0;
            Gathered = 0;
            Round++;
            for (int i = 0; i < Town.Areas.Length; ++i) Refill(i);
            for (int i = 0; i < Slots; ++i)
            {
                bool here = Mice[i].Here;
                Mice[i] = new MouseState();
                if (here) Enter(i);
            }
            Array.Clear(strain, 0, strain.Length);
            Array.Clear(fraction, 0, fraction.Length);
            Array.Clear(history, 0, history.Length);
            clock = 0;
            tick = 0;
        }

        void Refill(int id)
        {
            var district = Town.Areas[id];
            Remaining[id] = district.Total;
            Started[id] = Finished[id] = -1;
            for (int c = district.First; c < district.End; ++c)
                Cheese[c] = (ushort)district.PerCell;
            Revision++;
        }

        public void Enter(int slot)
        {
            var p = Mice[slot] = new MouseState { Here = true, Group = 1 << slot };
            p.Span = p.Width;
            Travel(slot, 0);
        }

        public void Leave(int slot)
        {
            Detach(slot);
            Mice[slot] = new MouseState();
            for (int j = 0; j < 10; ++j) history[slot, j] = 0;
            fraction[slot] = 0;
        }

        void Travel(int slot, int area)
        {
            Detach(slot);
            MouseState p = Mice[slot];
            // 두 눈삽이 골목 8칸과 광장 12칸을 덮도록 각각 4m, 8m 떨어져 출발한다.
            float side = slot % 2 == 0 ? -1 : 1;
            float gap = area == 0 ? (slot < 2 ? 1.5f : 3.5f) : area == 1 ? 2 : 4;
            p.Position = Town.Areas[area].Gate + new Vector2(side * gap, area > 0 && slot >= 2 ? -2 : 0);
            // 수확기 전폭에 첫 줄도 포함되도록 중앙 진입로에 한 줄로 세운다.
            if (area == 3) p.Position = Town.Areas[area].Gate - Vector2.up * (1 + 1.6f * slot);
            p.Area = area;
            p.Aim = Vector2.up;
            p.Move = Vector2.zero;
            p.Working = p.Residue = false;
        }

        public void Input(int slot, Vector2 move, Vector2 aim, bool work)
        {
            var p = Mice[slot];
            p.Move = Vector2.ClampMagnitude(move, 1);
            if (aim.sqrMagnitude > 0.001f) p.Aim = aim.normalized;
            p.Working = work;
        }

        public float Output(MouseState p, int extraPower = 0)
        {
            float rate = Mathf.Max(Tool.All[p.Gear].Grams, Tool.All[Tier].Grams * 0.8f);
            return rate * (100 + (p.Power + extraPower) * 5) * PopulationFactor / 10000f;
        }

        public bool IsLast(int area) => Remaining[area] > 0 && Remaining[area] * 200L <= Town.Areas[area].Total;

        public bool Apply(int id, Order order, int value = 0, Vector2 point = default)
        {
            var p = Mice[id];
            if (!p.Here) return false;
            switch (order)
            {
                case Order.Equip:
                    if (value < 0 || value > Tier) return false;
                    if (value < 2) Detach(id);
                    p.Gear = value;
                    break;
                case Order.Blade:
                case Order.Power:
                    if (p.Credit(Grams) < p.Cost || (order == Order.Power ? p.Power : p.Blade) >= 10) return false;
                    if (order == Order.Power) ++p.Power; else ++p.Blade;
                    break;
                case Order.ToPower:
                case Order.ToBlade:
                    bool toPower = order == Order.ToPower;
                    if (toPower ? p.Blade == 0 || p.Power == 10 : p.Power == 0 || p.Blade == 10) return false;
                    p.Power += toPower ? 1 : -1;
                    p.Blade += toPower ? -1 : 1;
                    break;
                case Order.Link:
                case Order.Extend:
                    if (!Link(id, value, order == Order.Extend)) return false;
                    break;
                case Order.Unlink:
                    Detach(id);
                    break;
                case Order.Ping:
                    p.Ping = new Vector2(Mathf.Clamp(point.x, -16, 16), Mathf.Clamp(point.y, -6, 96));
                    p.PingUntil = Time + 4;
                    break;
                case Order.Residue:
                    if (p.Links != 0 || !IsLast(p.Area) || !Town.Areas[p.Area].Bounds.Contains(p.Position)) return false;
                    p.Residue = !p.Residue;
                    break;
                case Order.Travel:
                    if ((uint)value >= Town.Areas.Length) return false;
                    Travel(id, value);
                    break;
                case Order.Snow:
                case Order.Harvester:
                    p.Gear = order == Order.Snow ? 2 : 3;
                    Granted = Mathf.Max(Granted, p.Gear);
                    break;
                case Order.ResetStation:
                    if (id != 0) return false;
                    Gathered -= Town.Areas[0].Total - Remaining[0];
                    Granted = 0;
                    Refill(0);
                    Array.Clear(history, 0, history.Length);
                    Array.Clear(fraction, 0, fraction.Length);
                    for (int i = 0; i < Slots; ++i)
                    {
                        var m = Mice[i];
                        if (!m.Here) continue;
                        if (m.Credit(Grams) < 0) m.Power = m.Blade = 0;
                        m.Gear = m.Rate = m.LastTick = 0;
                        Travel(i, 0);
                    }
                    break;
                case Order.ResetTown:
                    if (id != 0) return false;
                    Reset();
                    break;
                default: return false;
            }
            Ordered?.Invoke(id, order, value);
            return true;
        }

        public void Advance(float dt)
        {
            // 수거 경계에서 이동도 잘라 프레임 속도에 따라 좁은 줄을 건너뛰지 않게 한다.
            while (dt > 0.000001f)
            {
                float step = Mathf.Min(Interval - clock, dt);
                Time += step;
                dt -= step;
                clock += step;
                foreach (var p in Mice)
                {
                    if (!p.Here) continue;
                    p.Position = Town.Move(p.Position, p.Move * (p.Working ? 4 : 6) * step);
                    p.Area = Town.Nearest(p.Position);
                    if (p.Residue && (!IsLast(p.Area) || !Town.Areas[p.Area].Bounds.Contains(p.Position)))
                        p.Residue = false;
                }
                UpdateLinks(step);
                if (clock < Interval - 0.000001f) continue;
                clock = 0;
                Collect();
            }
        }
    }
}
