using System;
using UnityEngine;

namespace CheeseStorm
{
    public enum Order : byte
    {
        Equip, Power, Blade, Link = 5, Extend, Ping, Residue,
        ResetStation, Snow, Travel, Harvester, ResetTown, Unlink, BuyTool, BuyEquip, Frame
    }

    public sealed class MouseState
    {
        public bool Here, Working, Residue, Trial;
        public Vector2 Position, Move, Aim = Vector2.up, Ping;
        public int Gear = -1, Owned = -1, Power, Blade, Frame, Area, Links, Strained, Offer = -1, Group;
        public int Collected, LastTick, Rate;
        public float OfferUntil, PingUntil, Span;
        public float Width => WidthFor(Gear);
        public float Speed => Working ? SpeedFor(Gear) : 6f;
        public int Depth => Tool.For(Gear).Depth;
        public int PowerPercent => Gear >= 1 ? 100 + Power * 15 : 100;
        public float WidthFor(int gear, int extra = 0) => Tool.For(gear).Width + (gear >= 1 ? (Blade + extra) * .5f : 0f);
        public float SpeedFor(int gear, int extra = 0) => Tool.For(gear).WorkSpeed + (gear >= 1 ? (Frame + extra) * .25f : 0f);

        public int Level(Order stat) => stat switch
        {
            Order.Power => Power,
            Order.Blade => Blade,
            Order.Frame => Frame,
            _ => -1
        };

        public int Credit(int grams)
        {
            for (int gear = 0; gear <= Owned; ++gear) grams -= Tool.All[gear].Cost;
            return grams - SpentOn(Order.Power) - SpentOn(Order.Blade) - SpentOn(Order.Frame);
        }

        int SpentOn(Order stat)
        {
            int spent = 0;
            for (int level = 0; level < Level(stat); ++level) spent += Tool.UpgradeCost(stat, level);
            return spent;
        }

        public Vector2 Right => new Vector2(Aim.y, -Aim.x);
        public Vector2 Edge => Position + Aim * Town.Reach;
        public int Partners => Count(Group);
        public Vector2 Velocity
        {
            get
            {
                // 손이나 스푼으로 퍼내는 중에는 전진만 멈추고 옆걸음과 후진을 유지한다.
                Vector2 direction = Move;
                if (Working && Gear < 1 && LastTick > 0 && !Residue)
                    direction -= Aim * Mathf.Max(0, Vector2.Dot(direction, Aim));
                return direction * Speed;
            }
        }

        public int TargetDoor
        {
            get
            {
                int house = Town.DoorAt(Position + Aim * .82f);
                return house >= 0 && Vector2.Dot(Aim, Town.Outside(house)) < -.2f ? house : -1;
            }
        }

        public static int Count(int mask)
        {
            int n = 0;
            for (; mask > 0; mask &= mask - 1) n++;
            return n;
        }

        public bool Covers(Vector2 point)
        {
            var delta = point - (Edge + Aim * (Depth * .5f));
            return Contact(delta, Aim, Width, Depth, Gear <= 0, out _) <= 1.000001f;
        }

        internal static float Contact(Vector2 delta, Vector2 aim, float width, float depth, bool scoop, out float forward)
        {
            forward = Vector2.Dot(aim, delta);
            if (scoop) return delta.sqrMagnitude / (ScoopRadius * ScoopRadius);
            float radius = Mathf.Min(width, depth) * .3f;
            float side = Mathf.Abs(aim.y * delta.x - aim.x * delta.y);
            float x = Mathf.Max(0, side - (width * .5f - radius));
            float z = Mathf.Max(0, Mathf.Abs(forward) - (depth * .5f - radius));
            return (x * x + z * z) / (radius * radius);
        }

        internal const float ScoopRadius = .58f;
    }

    public sealed partial class StormWorld
    {
        public const int Slots = 4;
        public const float Interval = 0.1f;
        public readonly MouseState[] Mice = new MouseState[Slots];
        public readonly ushort[] Cheese = new ushort[Town.CellCount];
        public readonly int[] Remaining = new int[4];
        public readonly float[] Started = new float[4], Finished = new float[4];
        public int Gathered, Revision, Round;
        public float Time;
        public int Grams => Gathered / 1000;
        public bool ByHand(MouseState p) => p.Gear == -1;
        public string ToolName(MouseState p) => Tool.For(p.Gear).Name;
        int BaseRate(MouseState p) => Tool.For(p.Gear).Grams;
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
            Gathered = 0;
            Round++;
            for (int i = 0; i < Town.Areas.Length; ++i) Refill(i);
            for (int i = 0; i < Slots; ++i)
            {
                bool here = Mice[i].Here;
                Mice[i] = new MouseState();
                if (here) Enter(i);
                else BreakStroke(i);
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
            FillSnow(id);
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
            BreakStroke(slot);
            Detach(slot);
            Mice[slot] = new MouseState();
            for (int j = 0; j < 10; ++j) history[slot, j] = 0;
            fraction[slot] = 0;
        }

        void Travel(int slot, int area)
        {
            BreakStroke(slot);
            Detach(slot);
            MouseState p = Mice[slot];
            // 제설기 두 대가 골목 8칸과 광장 12칸을 덮도록 각각 4m, 8m 떨어져 출발한다.
            float side = slot % 2 == 0 ? -1 : 1;
            float gap = area == 0 ? (slot < 2 ? 1.5f : 3.5f) : area == 1 ? 2 : 4;
            p.Position = Town.Areas[area].Gate + new Vector2(side * gap, area > 0 && slot >= 2 ? -2 : 0);
            // 공원 중앙 진입로에 한 줄로 세운다.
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
            BeginStroke(slot);
        }

        public float Output(MouseState p, int extraPower = 0) => OutputFor(p, p.Gear, extraPower);

        public float OutputFor(MouseState p, int gear, int extraPower = 0)
        {
            int powerPercent = gear >= 1 ? 100 + (p.Power + extraPower) * 15 : 100;
            return Tool.For(gear).Grams * powerPercent * PopulationFactor / 10000f;
        }

        void Equip(int slot, int gear, bool trial = false)
        {
            MouseState p = Mice[slot];
            if (p.Gear != gear || p.Trial != trial) BreakStroke(slot);
            if (gear < 2) Detach(slot);
            p.Gear = gear;
            p.Trial = trial;
            if (p.Partners <= 1 || p.Links == 0) p.Span = p.Width;
        }

        public bool IsLast(int area) => Remaining[area] > 0 && Remaining[area] * 200L <= Town.Areas[area].Total;

        public bool Apply(int id, Order order, int value = 0, Vector2 point = default)
        {
            if ((uint)id >= Slots) return false;
            var p = Mice[id];
            if (!p.Here) return false;
            switch (order)
            {
                case Order.Equip:
                    if (value < -1 || value >= Tool.All.Length || value > p.Owned) return false;
                    Equip(id, value);
                    break;
                case Order.BuyTool:
                case Order.BuyEquip:
                    if ((uint)value >= Tool.All.Length || value != p.Owned + 1 || p.Credit(Grams) < Tool.All[value].Cost)
                        return false;
                    p.Owned = value;
                    if (order == Order.BuyEquip) Equip(id, value);
                    break;
                case Order.Blade:
                case Order.Power:
                case Order.Frame:
                    int cost = Tool.UpgradeCost(order, value);
                    if (cost < 0 || p.Level(order) != value || p.Owned < Tool.RequiredGear(value) || p.Credit(Grams) < cost)
                        return false;
                    if (order == Order.Power) ++p.Power;
                    else if (order == Order.Blade)
                    {
                        ++p.Blade;
                        p.Span = p.Partners > 1 ? WidthOf(p.Group) : p.Width;
                    }
                    else ++p.Frame;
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
                    BreakStroke(id);
                    p.Residue = !p.Residue;
                    break;
                case Order.Travel:
                    if ((uint)value >= Town.Areas.Length) return false;
                    Travel(id, value);
                    break;
                case Order.Snow:
                case Order.Harvester:
                    Equip(id, order == Order.Snow ? 2 : 3, true);
                    break;
                case Order.ResetStation:
                    if (id != 0) return false;
                    Gathered = Mathf.Max(0, Gathered - (Town.Areas[0].Total - Remaining[0]));
                    Refill(0);
                    Array.Clear(history, 0, history.Length);
                    Array.Clear(fraction, 0, fraction.Length);
                    for (int i = 0; i < Slots; ++i)
                    {
                        var m = Mice[i];
                        if (!m.Here) continue;
                        // 진입로 수입을 되돌릴 때 강화는 한꺼번에 환불하고, 남은 예산으로 산 장비만 유지한다.
                        if (m.Credit(Grams) < 0) m.Power = m.Blade = m.Frame = 0;
                        while (m.Owned >= 0 && m.Credit(Grams) < 0) --m.Owned;
                        if (m.Gear > m.Owned) m.Gear = -1;
                        m.Trial = false;
                        m.Span = m.Width;
                        m.Rate = m.LastTick = 0;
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
            // 제설 경계에서 이동도 잘라 프레임 속도에 따라 좁은 줄을 건너뛰지 않게 한다.
            double remaining = dt;
            while (remaining > .000001)
            {
                float step = (float)Math.Min(Interval - clock, remaining);
                Time += step;
                remaining -= step;
                clock += step;
                for (int slot = 0; slot < Slots; ++slot)
                {
                    var p = Mice[slot];
                    if (!p.Here) continue;
                    BeginStroke(slot);
                    p.Position = Town.Move(p.Position, p.Velocity * step);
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
