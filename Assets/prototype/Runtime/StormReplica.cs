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
        NetworkList<SnowPatch> cells;
        NetworkList<Vector2> times;
        NetworkList<int> totals;
        NetworkList<Worker> crew;
        internal StormRoom Host;
        internal event Action<Order> Rejected;
        int lastRevision = -1;

        void Awake()
        {
            cells = new NetworkList<SnowPatch>(new SnowPatch[Town.CellCount]);
            times = new NetworkList<Vector2>(new Vector2[4]);
            totals = new NetworkList<int>(new int[4]);
            crew = new NetworkList<Worker>(new Worker[StormWorld.Slots]);
        }

        struct Worker : INetworkSerializeByMemcpy, IEquatable<Worker>
        {
            public ulong Client;
            public uint LastOrder;
            public int Owned, Frame;
            public Vector2 Position, Aim, Move, Ping;
            public float Span, PingUntil, OfferUntil;
            public int Gear, Power, Blade, Area, Links, Group, Strained, Offer, Collected, LastTick, Rate;
            public bool Here, Working, Residue, Trial;

            public Worker(MouseState p, ulong client, uint lastOrder)
            {
                Client = client; LastOrder = lastOrder;
                Owned = p.Owned; Frame = p.Frame; Trial = p.Trial;
                Position = p.Position; Aim = p.Aim; Move = p.Move; Ping = p.Ping;
                Here = p.Here; Working = p.Working; Residue = p.Residue;
                Gear = p.Gear; Power = p.Power; Blade = p.Blade; Area = p.Area;
                Links = p.Links; Group = p.Group; Strained = p.Strained; Span = p.Span;
                Offer = p.Offer; OfferUntil = p.OfferUntil; PingUntil = p.PingUntil;
                Collected = p.Collected; LastTick = p.LastTick; Rate = p.Rate;
            }

            public void CopyTo(MouseState p)
            {
                p.Owned = Owned; p.Frame = Frame; p.Trial = Trial;
                p.Position = Position; p.Aim = Aim; p.Move = Move; p.Ping = Ping;
                p.Here = Here; p.Working = Working; p.Residue = Residue;
                p.Gear = Gear; p.Power = Power; p.Blade = Blade; p.Area = Area;
                p.Links = Links; p.Group = Group; p.Strained = Strained; p.Span = Span;
                p.Offer = Offer; p.OfferUntil = OfferUntil; p.PingUntil = PingUntil;
                p.Collected = Collected; p.LastTick = LastTick; p.Rate = Rate;
            }

            public bool Equals(Worker other) => base.Equals(other);
        }

        internal void Publish(StormWorld w, ulong[] ids, uint[] sequences)
        {
            seconds.Value = w.Time;
            round.Value = w.Round;
            for (int i = 0; i < StormWorld.Slots; ++i)
            {
                if (!w.Mice[i].Here && !crew[i].Here) continue;
                crew[i] = new Worker(w.Mice[i], ids[i], sequences[i]);
            }
            if (lastRevision == w.Revision) return;
            TeamMg.Value = w.Gathered;
            for (int i = 0; i < Town.Areas.Length; ++i)
            {
                if (totals[i] != w.Remaining[i]) totals[i] = w.Remaining[i];
                var t = new Vector2(w.Started[i], w.Finished[i]);
                if (times[i] != t) times[i] = t;
            }
            foreach (var d in Town.Areas)
                for (int i = d.First; i < d.End; ++i)
                    if (cells[i].Mass(d) != w.Cheese[i]) cells[i] = new SnowPatch(w, d, i);
            revision.Value = lastRevision = w.Revision;
        }

        internal uint LastOrder(int slot) => crew[slot].LastOrder;

        internal int Receive(StormWorld w)
        {
            int local = -1;
            if (revision.Value == 0) return local;
            w.Time = seconds.Value;
            w.Round = round.Value;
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
            foreach (var d in Town.Areas)
                for (int i = d.First; i < d.End; ++i)
                    if (w.Cheese[i] != cells[i].Mass(d)) w.ReadSnow(d, i, cells[i]);
            w.Revision = lastRevision = revision.Value;
            return local;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        internal void MoveRpc(uint seq, Vector2 move, Vector2 aim, bool work, RpcParams rpc = default)
        {
            Host?.AcceptInput(rpc.Receive.SenderClientId, seq, move, aim, work);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        internal void OrderRpc(uint seq, int epoch, Order order, int value, Vector2 point, RpcParams rpc = default)
        {
            ulong from = rpc.Receive.SenderClientId;
            if (Host != null && !Host.AcceptOrder(from, seq, epoch, order, value, point))
                RejectRpc(order, RpcTarget.Single(from, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void RejectRpc(Order order, RpcParams rpc = default) => Rejected?.Invoke(order);
    }
}
