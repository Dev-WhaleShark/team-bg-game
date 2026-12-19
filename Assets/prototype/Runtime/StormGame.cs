using System;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CheeseStorm
{
    public enum Page { Home, Party, Invite, Address, Loading, Play, Parts, Map, Test, Options, End }
    public enum RoomKind { Solo, Host, Guest, CodeHost, CodeGuest }

    public sealed class StormGame : MonoBehaviour
    {
        public StormView view;
        public NetworkManager network;
        public StormReplica sharedState;
        public StormRoom Room { get; private set; }
        public Page Current { get; private set; }
        public StormSound Audio { get; private set; }
        public bool ToggleWork { get; private set; }
        public string Entry { get; private set; } = "";
        public string ReportPath { get; private set; } = "";
        public MouseState Me => Room.World.Mice[Room.Local];
        public int Target { get; private set; } = -1;
        public bool InTown => Current >= Page.Play;
        public bool FreePointer => view.MouseLook && keyboard != null && keyboard.tabKey.isPressed;
        Task leaving = Task.CompletedTask;
        readonly StormWorld preview = new StormWorld();
        StormHud hud;
        SessionRecord record;
        Keyboard keyboard;
        Vector2 lastCursor;
        bool workLatch, ignoreButton, sawEnd, oldBackground, pointerAims;
        bool captured, skipLook;
        int lastRound;

        void Start()
        {
            oldBackground = Application.runInBackground;
            Application.runInBackground = true;
            preview.Enter(0);
            view.Init();
            Audio = gameObject.AddComponent<StormSound>();
            Audio.Init();
            hud = new StormHud(this);
            SetPage(Page.Home);
        }

        public void SetPage(Page next)
        {
            bool leavePractice = next == Page.Parts && Room != null && Room.Practicing;
            if (leavePractice) EndPractice();
            Current = next;
            if (next == Page.Address) Entry = "127.0.0.1";
            if (next == Page.Invite) Entry = "";
            workLatch = false;
            ignoreButton = Mouse.current != null && Mouse.current.leftButton.isPressed;
            pointerAims = false;
            Target = -1;
            SyncCursor();
            if (Mouse.current != null) lastCursor = Mouse.current.position.ReadValue();
            if (Room != null && Room.Ready) Room.ControlPlayer(Vector2.zero, view.Look.Forward, false);
            hud.SetPage(next);
            if (leavePractice) hud.Notify("연습 종료   ·   원래 마을의 정비소입니다");
        }

        void SyncCursor()
        {
            CaptureMouse(Current == Page.Play && view.MouseLook && Application.isFocused && !FreePointer);
        }

        void CaptureMouse(bool lockMouse)
        {
            // OS가 잠금을 반영하기 전에도 첫 프레임만 건너뛰고 다음 마우스 입력은 처리한다.
            if (captured == lockMouse) return;
            captured = lockMouse;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
            workLatch = false;
            ignoreButton = true;
            skipLook = true;
        }

        void OnDisable() => CaptureMouse(false);

        public void Begin(RoomKind kind, string address = "")
        {
            if (Room != null) return;
            if (kind == RoomKind.Solo)
            {
                Room = new StormRoom();
                Room.Notice += hud.Notify;
                EnterTown();
                return;
            }
            if (!leaving.IsCompleted || network.ShutdownInProgress)
            {
                hud.Notify("이전 방을 정리하고 있어요. 잠시 후 다시 시도하세요");
                return;
            }
            SetPage(Page.Loading);
            Room = new StormRoom(network, sharedState);
            Room.Notice += hud.Notify;
            if (kind == RoomKind.Host || kind == RoomKind.Guest)
                Room.Direct(kind == RoomKind.Host, kind == RoomKind.Host ? "127.0.0.1" : address);
            else _ = Room.Online(kind == RoomKind.CodeHost, address);
        }

        void EnterTown()
        {
            if (Room.Authority) record = new SessionRecord(Room.World);
            view.ResetCamera();
            view.Look.Reset(Me.Aim);
            sawEnd = false;
            lastRound = Room.World.Round;
            ReportPath = "";
            SetPage(Page.Play);
        }

        public Task Home(string reason = "")
        {
            record?.Stop();
            record = null;
            var previous = Room;
            Room = null;
            var closed = Task.CompletedTask;
            if (previous != null)
            {
                previous.Notice -= hud.Notify;
                closed = previous.Close();
                // 서비스 응답을 기다리는 동안 제목과 혼자 플레이는 바로 이용할 수 있다.
                if (!previous.Solo) leaving = closed;
            }
            SetPage(Page.Home);
            if (reason.Length > 0) hud.Notify(reason);
            return closed;
        }

        public void Export()
        {
            if (record == null) return;
            try
            {
                ReportPath = record.Export();
                GUIUtility.systemCopyBuffer = ReportPath;
                hud.Notify("CSV 저장 완료 · 파일 경로를 복사했어요");
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                hud.Notify("저장할 폴더의 쓰기 권한을 확인하세요");
            }
        }

        public void ToggleControl() { ToggleWork = !ToggleWork; workLatch = false; }

        public void OrderNow(Order order, int value = 0, bool close = false)
        {
            if (Room == null || !Room.Ready) return;
            Room.Request(order, value);
            if (order == Order.Travel || order == Order.ResetStation || order == Order.ResetTown ||
                order == Order.Snow || order == Order.Harvester) view.Look.Reset(Me.Aim);
            if (order == Order.ResetTown) sawEnd = false;
            if (close) SetPage(Page.Play);
        }

        public void EndPractice()
        {
            Room.EndPractice();
            view.Look.Reset(Me.Aim);
        }

        void AcceptText(char c)
        {
            if (Current != Page.Invite && Current != Page.Address) return;
            if (Entry.Length >= (Current == Page.Address ? 15 : 16)) return;
            if (c >= '0' && c <= '9' || (Current == Page.Address ? c == '.' : c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z'))
                Entry += char.ToUpperInvariant(c);
        }

        void Update()
        {
            if (Keyboard.current != keyboard)
            {
                if (keyboard != null) keyboard.onTextInput -= AcceptText;
                keyboard = Keyboard.current;
                if (keyboard != null) keyboard.onTextInput += AcceptText;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .25f);
            if (keyboard != null) Keys(keyboard);
            SyncCursor();
            if (Room != null)
            {
                if (Room.Error.Length > 0) { _ = Home(Room.Error); return; }
                if (Room.Ready && InTown) Control();
                Room.Step(dt);
                if (Room.Ready && Current == Page.Loading && Room.NetworkReady) EnterTown();
                if (Room.Ready && InTown)
                {
                    if (!Room.Practicing) record?.Observe(dt);
                    if (lastRound != Room.World.Round || !Room.World.Done) sawEnd = false;
                    lastRound = Room.World.Round;
                    if (!Room.World.Done && Current == Page.End) SetPage(Page.Play);
                    if (Room.World.Done && !sawEnd && !Room.Practicing) { sawEnd = true; SetPage(Page.End); }
                }
            }
            bool live = InTown && Room != null && Room.Ready;
            view.Draw(live ? Room.World : preview, live ? Room.Local : 0, !live, dt, Audio, hud.Notify, Current == Page.Parts);
            hud.Render(dt);
        }

        void Keys(Keyboard k)
        {
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (Current == Page.Loading) _ = Home();
                else if (Current == Page.Invite || Current == Page.Address) SetPage(Page.Party);
                else if (Current == Page.Party) SetPage(Page.Home);
                else if (InTown) SetPage(Current == Page.Play ? Page.Options : Page.Play);
                return;
            }
            if (Current == Page.Address || Current == Page.Invite)
            {
                if (k.backspaceKey.wasPressedThisFrame && Entry.Length > 0) Entry = Entry.Substring(0, Entry.Length - 1);
                if (k.ctrlKey.isPressed && k.aKey.wasPressedThisFrame) Entry = "";
                if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame)
                {
                    Entry = "";
                    string text = GUIUtility.systemCopyBuffer ?? "";
                    for (int i = 0; i < Mathf.Min(text.Length, 32); ++i) AcceptText(text[i]);
                }
                if (k.enterKey.wasPressedThisFrame) Begin(Current == Page.Invite ? RoomKind.CodeGuest : RoomKind.Guest, Entry);
                return;
            }
            if (Current == Page.Home && k.enterKey.wasPressedThisFrame) { Begin(RoomKind.Solo); return; }
            if (!InTown || Room == null || !Room.Ready) return;
            if (k.bKey.wasPressedThisFrame) SetPage(Current == Page.Parts ? Page.Play : Page.Parts);
            if (k.mKey.wasPressedThisFrame) SetPage(Current == Page.Map ? Page.Play : Page.Map);
            if (k.f1Key.wasPressedThisFrame) SetPage(Current == Page.Test ? Page.Play : Page.Test);
            if (Current != Page.Play || FreePointer) return;
            if (k.vKey.wasPressedThisFrame)
            {
                CycleCamera();
            }
            if (k.digit0Key.wasPressedThisFrame) OrderNow(Order.Equip, -1);
            if (k.digit1Key.wasPressedThisFrame) OrderNow(Order.Equip, 0);
            if (k.digit2Key.wasPressedThisFrame) OrderNow(Order.Equip, 1);
            if (k.digit3Key.wasPressedThisFrame) OrderNow(Order.Equip, 2);
            if (k.digit7Key.wasPressedThisFrame) OrderNow(Order.Equip, 3);
            if (k.fKey.wasPressedThisFrame) OrderNow(Order.Residue);
        }

        public void CycleCamera()
        {
            view.NextCamera();
            SetPage(Page.Play);
            hud.Notify(view.FirstPerson ? "1인칭  ·  Tab을 누르는 동안 마우스 해제" :
                view.MouseLook ? "뒤에서 보기  ·  마우스로 방향 전환" : "위에서 보기  ·  마우스로 작업 방향 선택");
        }

        void Control()
        {
            var mouse = Mouse.current;
            var k = keyboard;
            if (Current != Page.Play || mouse == null || k == null || !Application.isFocused ||
                (view.MouseLook && !captured))
            {
                Target = -1;
                Room.ControlPlayer(Vector2.zero, view.Look.Forward, false);
                return;
            }
            if (!mouse.leftButton.isPressed) ignoreButton = false;
            var move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            Vector2 aim;
            bool overUi = !view.MouseLook && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (view.MouseLook)
            {
                if (!skipLook) view.Look.Turn(mouse.delta.ReadValue());
                aim = view.Look.Forward;
                move = view.Look.Movement(move);
                var eye = view.AimOrigin(Room.Local);
                Target = view.FindPartner(Room.World, Room.Local);
                if (mouse.middleButton.wasPressedThisFrame) Room.Request(Order.Ping, 0, view.Look.PingPoint(Room.World, eye));
            }
            else
            {
                aim = PointerAim(mouse, overUi);
                view.Look.Face(aim);
            }
            skipLook = false;
            if (k.eKey.wasPressedThisFrame) OrderNow(k.shiftKey.isPressed ? Order.Extend : Order.Link, Target);
            int n = Me.Owned + 2;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0 && !overUi && !Room.Practicing && n > 1)
                OrderNow(Order.Equip, (Me.Gear + 1 + n + (scroll < 0 ? 1 : -1)) % n - 1);
            if (!ignoreButton && !overUi && mouse.leftButton.wasPressedThisFrame) workLatch = !workLatch;
            bool work = !overUi && !ignoreButton && (ToggleWork ? workLatch : mouse.leftButton.isPressed);
            Room.ControlPlayer(move, aim, work);
        }

        Vector2 PointerAim(Mouse mouse, bool overUi)
        {
            var point = mouse.position.ReadValue();
            if (!skipLook && !overUi && ((point - lastCursor).sqrMagnitude > 5 ||
                (!ignoreButton && mouse.leftButton.wasPressedThisFrame))) pointerAims = true;
            lastCursor = point;
            Target = -1;
            if (skipLook || overUi) return view.Look.Forward;
            var ground = view.GroundPoint(point);
            if (mouse.middleButton.wasPressedThisFrame) Room.Request(Order.Ping, 0, ground);
            float best = Mathf.Max(52, Screen.height * .11f);
            for (int i = 0; i < StormWorld.Slots; ++i)
            {
                if (!Room.World.Mice[i].Here || i == Room.Local) continue;
                Vector3 screen = view.output.WorldToScreenPoint(view.Actors[i].transform.position + Vector3.up);
                float gap = ((Vector2)screen - point).magnitude;
                if (gap < best) { Target = i; best = gap; }
            }
            var diff = ground - Me.Position;
            if (!pointerAims || diff.sqrMagnitude <= .12f) return view.Look.Forward;
            var aim = diff.normalized;
            if (Mathf.Abs(aim.x) < .105f) return new Vector2(0, Mathf.Sign(aim.y));
            if (Mathf.Abs(aim.y) < .105f) return new Vector2(Mathf.Sign(aim.x), 0);
            return aim;
        }

        void OnApplicationFocus(bool focused)
        {
            skipLook = ignoreButton = true;
            if (!focused)
            {
                CaptureMouse(false);
                workLatch = false;
                if (Room != null && Room.Ready) Room.ControlPlayer(Vector2.zero, view.Look.Forward, false);
            }
        }

        void OnDestroy()
        {
            if (keyboard != null) keyboard.onTextInput -= AcceptText;
            record?.Stop();
            if (Room != null) _ = Room.Close();
            hud?.Dispose();
            Application.runInBackground = oldBackground;
        }
    }
}
