using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CheeseStorm
{
    public sealed class StormRoom
    {
        public const ushort Port = 47835;
        public const ushort Protocol = 2;
        readonly StormWorld town = new StormWorld();
        StormWorld practice;
        public StormWorld World => practice ?? town;
        public bool Practicing => practice != null;
        public bool PurchasePending => pendingOrder != 0;
        public int Local { get; private set; } = -1;
        public bool Authority => Solo || (manager != null && manager.IsHost);
        public bool Solo => manager == null;
        public bool NetworkReady => Solo || started;
        public bool Ready => Local >= 0 && !closed && (Solo || (replica != null && replica.IsSpawned));
        public string Error { get; private set; } = "";
        public string Code => session?.Code ?? "";
        public event Action<string> Notice;

        readonly ulong[] ids = new ulong[StormWorld.Slots];
        readonly float[] lastInputAge = new float[StormWorld.Slots];
        readonly uint[] inputSeq = new uint[StormWorld.Slots], orderSeq = new uint[StormWorld.Slots];
        readonly NetworkManager manager;
        readonly StormReplica prefab;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        static Task authentication;
        ISession session;
        StormReplica replica;
        bool closed, oldWork, started;
        float nextInput, nextSnapshot, waiting;
        uint commands, controls, pendingOrder;
        int pendingRound;
        readonly bool[] lastResult = new bool[StormWorld.Slots];

        // 이 실행 중 같은 방으로 돌아온 사람만 복구한다. 다른 사람이 같은 자리에 들어와도 인계하지 않는다.
        static readonly Guid playerKey = Guid.NewGuid();
        readonly Dictionary<ulong, Guid> clients = new Dictionary<ulong, Guid>();
        readonly Dictionary<Guid, MouseState> saved = new Dictionary<Guid, MouseState>();

        public StormRoom()
        {
            World.Enter(0);
            Local = 0;
        }

        public StormRoom(NetworkManager manager, StormReplica prefab)
        {
            this.manager = manager;
            this.prefab = prefab;
            manager.NetworkConfig.ProtocolVersion = Protocol;
            manager.NetworkConfig.ConnectionData = playerKey.ToByteArray();
            manager.OnServerStarted += StartServer;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnTransportFailure += TransportFailed;
            manager.ConnectionApprovalCallback = Approve;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool own = request.ClientNetworkId == NetworkManager.ServerClientId;
            var key = request.Payload != null && request.Payload.Length == 16 ? new Guid(request.Payload) : Guid.Empty;
            response.Approved = own || manager.ConnectedClientsIds.Count < StormWorld.Slots &&
                (key == Guid.Empty || !clients.ContainsValue(key));
            if (response.Approved && !own && key != Guid.Empty) clients[request.ClientNetworkId] = key;
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (!response.Approved) response.Reason = "Room full";
        }

        public void Direct(bool host, string address)
        {
            if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                ip.ToString() != address)
            {
                Error = "방장의 IPv4 주소를 확인하세요";
                return;
            }
            var transport = (UnityTransport)manager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(address, Port, host ? "0.0.0.0" : null);
            started = host ? manager.StartHost() : manager.StartClient();
            if (!started) Error = "연결할 수 없어요. 같은 포트를 사용 중인지 확인하세요";
        }

        static async Task Authenticate()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(
                    Application.isEditor ? "cheese-editor" : "cheese-player"));
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async Task Online(bool host, string code)
        {
            var token = lifetime.Token;
            try
            {
                // 방을 취소해도 UGS의 앱 단위 로그인은 진행 중일 수 있다.
                if (authentication == null || authentication.IsCompleted) authentication = Authenticate();
                await authentication;
                token.ThrowIfCancellationRequested();
                // 세션의 네트워크 핸들러가 NGO를 시작하므로 여기서 StartHost/StartClient를 다시 호출하지 않는다.
                if (host)
                {
                    var options = new SessionOptions { MaxPlayers = StormWorld.Slots, IsPrivate = true }.WithRelayNetwork();
                    session = await MultiplayerService.Instance.CreateSessionAsync(options, token);
                }
                else session = await MultiplayerService.Instance.JoinSessionByCodeAsync(
                    code.Trim().ToUpperInvariant(), new JoinSessionOptions(), token);
                if (closed) await LeaveSession();
                else started = true;
            }
            catch (Exception e)
            {
                if (closed) return;
                Error = e is SessionException s ? "온라인 방 연결 실패 · " + s.Error :
                    "Unity 서비스 연결 실패 · " + e.GetType().Name;
            }
        }

        void StartServer()
        {
            World.Enter(0);
            ids[0] = NetworkManager.ServerClientId;
            Local = 0;
            replica = Object.Instantiate(prefab);
            replica.Host = this;
            replica.NetworkObject.Spawn();
            replica.Publish(World, ids, orderSeq);
        }

        void Connected(ulong client)
        {
            if (!manager.IsServer || client == NetworkManager.ServerClientId) return;
            for (int slot = 1; slot < ids.Length; ++slot)
            {
                if (World.Mice[slot].Here) continue;
                World.Enter(slot);
                if (clients.TryGetValue(client, out var key) && saved.TryGetValue(key, out var prior))
                {
                    var current = World.Mice[slot];
                    current.Owned = prior.Owned;
                    current.Gear = prior.Gear;
                    current.Power = prior.Power;
                    current.Blade = prior.Blade;
                    current.Frame = prior.Frame;
                    current.Collected = prior.Collected;
                    current.Span = current.Width;
                    saved.Remove(key);
                }
                inputSeq[slot] = orderSeq[slot] = 0;
                lastInputAge[slot] = 0;
                ids[slot] = client;
                nextSnapshot = 0;
                Notice?.Invoke($"{slot + 1}번 일꾼이 도착했어요");
                return;
            }
            manager.DisconnectClient(client, "Room full");
        }

        void Disconnected(ulong client)
        {
            if (closed) return;
            if (!manager.IsServer || client == NetworkManager.ServerClientId)
            {
                Error = manager.DisconnectReason == "Room full" ? "방이 가득 찼어요" : "방장과의 연결이 종료됐어요";
                return;
            }
            int slot = Array.IndexOf(ids, client);
            if (clients.TryGetValue(client, out var key))
            {
                if (slot > 0) saved[key] = World.Mice[slot];
                clients.Remove(client);
            }
            if (slot < 1) return;
            World.Leave(slot);
            ids[slot] = 0;
            Notice?.Invoke($"{slot + 1}번 일꾼이 떠났어요");
        }

        void TransportFailed() => Error = "통신을 시작할 수 없어요. 주소와 포트를 확인하세요";

        public void ControlPlayer(Vector2 move, Vector2 aim, bool work)
        {
            if (!Ready) return;
            if (Authority) World.Input(Local, move, aim, work);
            else if (nextInput <= 0 || oldWork != work)
            {
                replica.MoveRpc(++controls, move, aim, work);
                nextInput = 1f / 30;
                oldWork = work;
            }
        }

        internal void AcceptInput(ulong from, uint id, Vector2 move, Vector2 aim, bool work)
        {
            int slot = Array.IndexOf(ids, from);
            if (slot < 1 || inputSeq[slot] >= id || !(move.sqrMagnitude <= 2.01f && aim.sqrMagnitude <= 2.01f)) return;
            lastInputAge[slot] = 0;
            inputSeq[slot] = id;
            World.Input(slot, move, aim, work);
        }

        static bool Purchase(Order order) => order == Order.BuyTool || order == Order.BuyEquip ||
            order == Order.Power || order == Order.Blade || order == Order.Frame;

        static bool PracticeOrder(Order order) =>
            order == Order.Snow || order == Order.Harvester || order == Order.ResetStation;

        internal bool AcceptOrder(ulong from, uint id, int round, Order order, int value, Vector2 point)
        {
            int slot = Array.IndexOf(ids, from);
            if (slot < 1 || round != World.Round || id == 0 || orderSeq[slot] > id ||
                !(point.sqrMagnitude < 1000000) || PracticeOrder(order)) return false;
            if (orderSeq[slot] == id) return lastResult[slot];
            orderSeq[slot] = id;
            bool repeatLink = order == Order.Link && World.Mice[slot].Links != 0;
            lastResult[slot] = repeatLink || World.Apply(slot, order, value, point);
            nextSnapshot = 0;
            return lastResult[slot];
        }

        public void EndPractice()
        {
            practice = null;
        }

        public void Request(Order order, int value = 0, Vector2 point = default)
        {
            if (!Ready) return;
            if (PracticeOrder(order))
            {
                if (!Solo) { Reject(order); return; }
                if (!Practicing)
                {
                    int area = town.Mice[Local].Area;
                    practice = new StormWorld();
                    practice.Enter(0);
                    practice.Apply(0, Order.Travel, area);
                }
            }
            if (Practicing && order == Order.ResetStation)
            {
                // 연습을 반복할 때는 마을의 구매 내역에 손대지 않고 체험 장비만 다시 든다.
                int gear = World.Mice[Local].Gear;
                if (World.Apply(Local, order) && gear >= 2)
                    World.Apply(Local, gear == 2 ? Order.Snow : Order.Harvester);
                return;
            }
            if (Practicing && (Purchase(order) || order == Order.Equip || order == Order.ResetTown)) return;
            if (order == Order.Link && World.Mice[Local].Links != 0) order = Order.Unlink;
            if (!Authority)
            {
                if (PurchasePending && (Purchase(order) || order == Order.Equip)) return;
                ++commands;
                if (Purchase(order))
                {
                    pendingOrder = commands;
                    pendingRound = World.Round;
                }
                replica.OrderRpc(commands, World.Round, order, value, point);
            }
            else if (!World.Apply(Local, order, value, point)) Reject(order);
            else if (order == Order.ResetTown) saved.Clear();
        }

        void Reject(Order order)
        {
            switch (order)
            {
                case Order.Link:
                case Order.Extend: Notice?.Invoke("동력 제설기 이상을 들고 가까운 동료를 조준하세요"); break;
                case Order.Residue: Notice?.Invoke("구역 안에서 연결 해제 후 잔량 0.5% 이하일 때 사용하세요"); break;
                case Order.Equip: Notice?.Invoke("[B] 정비소에서 먼저 구매하세요"); break;
                case Order.Snow:
                case Order.Harvester:
                case Order.ResetStation: Notice?.Invoke("연습은 혼자 플레이할 때 이용하세요"); break;
                case Order.ResetTown: Notice?.Invoke("방장만 초기화할 수 있어요"); break;
                default: Notice?.Invoke("잔액과 보유 장비, 강화 단계를 확인하세요"); break;
            }
        }

        public void Step(float dt)
        {
            if (closed) return;
            if (Solo) { World.Advance(dt); return; }
            if (!Ready && started && (waiting += dt) > 15) Error = "연결 시간 초과 · 주소와 같은 네트워크인지 확인하세요";
            if (!manager.IsListening) return;
            nextInput -= dt;
            if (!Authority)
            {
                if (replica == null)
                {
                    if (manager.SpawnManager == null) return;
                    foreach (var entity in manager.SpawnManager.SpawnedObjectsList)
                        if (entity.TryGetComponent(out replica)) break;
                    if (replica == null) return;
                    replica.Rejected += Reject;
                }
                if (replica.IsSpawned)
                {
                    Local = replica.Receive(World);
                    if (Local >= 0 && PurchasePending &&
                        (pendingRound != World.Round || replica.LastOrder(Local) >= pendingOrder)) pendingOrder = 0;
                }
                return;
            }
            if (!Ready) return;
            for (int i = 1; i < StormWorld.Slots; i++)
            {
                if (!World.Mice[i].Here) continue;
                lastInputAge[i] += dt;
                if (lastInputAge[i] > 0.5f) World.Input(i, Vector2.zero, Vector2.zero, false);
            }
            World.Advance(dt);
            nextSnapshot -= dt;
            if (nextSnapshot > 0) return;
            nextSnapshot = 0.05f;
            replica.Publish(World, ids, orderSeq);
        }

        async Task LeaveSession()
        {
            if (session == null) return;
            var leaving = session;
            session = null;
            try
            {
                if (leaving.IsHost) await leaving.AsHost().DeleteAsync();
                else await leaving.LeaveAsync();
            }
            catch (Exception) { Error = "온라인 방에서 나가는 중 연결이 끊겼어요"; }
        }

        public async Task Close()
        {
            if (closed) return;
            closed = true;
            lifetime.Cancel();
            lifetime.Dispose();
            if (Solo) return;
            if (replica != null) replica.Rejected -= Reject;
            manager.OnServerStarted -= StartServer;
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.OnTransportFailure -= TransportFailed;
            manager.ConnectionApprovalCallback = null;
            var leaving = LeaveSession();
            if (manager != null && manager.IsListening && !manager.ShutdownInProgress) manager.Shutdown();
            await leaving;
        }
    }
}
