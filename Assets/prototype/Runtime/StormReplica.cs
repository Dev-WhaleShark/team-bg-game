using System;
using Unity.Netcode;
using UnityEngine;

namespace CheeseStorm
{
    // 서버가 소유한 한 개의 오브젝트로 일꾼과 바닥을 함께 복제한다.
    public sealed class StormReplica : NetworkBehaviour
    {
        public readonly NetworkVariable<int> TeamMg = new NetworkVariable<int>();
        readonly NetworkVariable<float> seconds = new NetworkVariable<float>();
        readonly NetworkVariable<int> revision = new NetworkVariable<int>();
        readonly NetworkVariable<int> round = new NetworkVariable<int>();
        readonly NetworkVariable<int> granted = new NetworkVariable<int>();
        NetworkList<ushort> cells;
        NetworkList<Vector2> times;
        NetworkList<int> totals;
        NetworkList<Worker> crew;
        internal StormRoom Host;
        internal event Action<Order> Rejected;
        int lastRevision = -1;

        void Awake()
        {
            cells = new NetworkList<ushort>(new StormWorld().Cheese);
            times = new NetworkList<Vector2>(new Vector2[4]);
            totals = new NetworkList<int>(new int[4]);
            crew = new NetworkList<Worker>(new Worker[StormWorld.Slots]);
        }

        struct Worker : INetworkSerializeByMemcpy, IEquatable<Worker>
        {
            public ulong Client;
            public Vector2 Position, Aim, Move, Ping;
            public float Span, PingUntil, OfferUntil;
            public int Gear, Power, Blade, Area, Links, Group, Strained, Offer, Collected, LastTick, Rate;
            public bool Here, Working, Residue;

            public Worker(MouseState p, ulong client)
            {
                Client = client;
                Position = p.Position; Aim = p.Aim; Move = p.Move; Ping = p.Ping;
                Here = p.Here; Working = p.Working; Residue = p.Residue;
                Gear = p.Gear; Power = p.Power; Blade = p.Blade; Area = p.Area;
                Links = p.Links; Group = p.Group; Strained = p.Strained; Span = p.Span;
                Offer = p.Offer; OfferUntil = p.OfferUntil; PingUntil = p.PingUntil;
                Collected = p.Collected; LastTick = p.LastTick; Rate = p.Rate;
            }

            public void CopyTo(MouseState p)
            {
                p.Position = Position; p.Aim = Aim; p.Move = Move; p.Ping = Ping;
                p.Here = Here; p.Working = Working; p.Residue = Residue;
                p.Gear = Gear; p.Power = Power; p.Blade = Blade; p.Area = Area;
                p.Links = Links; p.Group = Group; p.Strained = Strained; p.Span = Span;
                p.Offer = Offer; p.OfferUntil = OfferUntil; p.PingUntil = PingUntil;
                p.Collected = Collected; p.LastTick = LastTick; p.Rate = Rate;
            }

            public bool Equals(Worker other) => base.Equals(other);
        }

        internal void Publish(StormWorld w, ulong[] ids)
        {
            seconds.Value = w.Time;
            round.Value = w.Round;
            granted.Value = w.Granted;
            for (int i = 0; i < StormWorld.Slots; ++i)
            {
                if (!w.Mice[i].Here && !crew[i].Here) continue;
                crew[i] = new Worker(w.Mice[i], ids[i]);
            }
            if (lastRevision == w.Revision) return;
            TeamMg.Value = w.Gathered;
            for (int i = 0; i < Town.Areas.Length; ++i)
            {
                if (totals[i] != w.Remaining[i]) totals[i] = w.Remaining[i];
                var t = new Vector2(w.Started[i], w.Finished[i]);
                if (times[i] != t) times[i] = t;
            }
            for (int i = 0; i < w.Cheese.Length; ++i)
                if (cells[i] != w.Cheese[i]) cells[i] = w.Cheese[i];
            revision.Value = lastRevision = w.Revision;
        }

        internal int Receive(StormWorld w)
        {
            int local = -1;
            if (revision.Value == 0) return local;
            w.Time = seconds.Value;
            w.Round = round.Value;
            w.Granted = granted.Value;
            for (int i = 0; i < StormWorld.Slots; ++i)
            {
                crew[i].CopyTo(w.Mice[i]);
                if (crew[i].Here && crew[i].Client == NetworkManager.LocalClientId) local = i;
            }
            if (lastRevision == revision.Value) return local;
            w.Gathered = TeamMg.Value;
            for (int i = 0; i < Town.Areas.Length; ++i)
            {
                w.Remaining[i] = totals[i];
                w.Started[i] = times[i].x;
                w.Finished[i] = times[i].y;
            }
            for (int i = 0; i < cells.Count; ++i) w.Cheese[i] = cells[i];
            w.Revision = lastRevision = revision.Value;
            return local;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        internal void MoveRpc(uint seq, Vector2 move, Vector2 aim, bool work, RpcParams rpc = default)
        {
            Host?.AcceptInput(rpc.Receive.SenderClientId, seq, move, aim, work);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        internal void OrderRpc(uint seq, Order order, int value, Vector2 point, RpcParams rpc = default)
        {
            ulong from = rpc.Receive.SenderClientId;
            if (Host != null && !Host.AcceptOrder(from, seq, order, value, point))
                RejectRpc(order, RpcTarget.Single(from, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void RejectRpc(Order order, RpcParams rpc = default) => Rejected?.Invoke(order);
    }
}
