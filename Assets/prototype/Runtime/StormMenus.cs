using System;
using UnityEngine;
using UnityEngine.UI;
using static CheeseStorm.Palette;
using Object = UnityEngine.Object;

namespace CheeseStorm
{
    sealed partial class StormHud
    {
        public void SetPage(Page which)
        {
            for (int i = page.childCount - 1; i >= 0; --i)
            {
                page.GetChild(i).gameObject.SetActive(false);
                Object.Destroy(page.GetChild(i).gameObject);
            }
            refresh = null;
            textIn = 0;
            live.gameObject.SetActive(which == Page.Play);
            if (which == Page.Play) return;
            if (which == Page.Home) { Title(); return; }
            var shade = Full(page, "Backdrop").gameObject.AddComponent<Image>();
            shade.color = Alpha(Deep, .57f);
            switch (which)
            {
                case Page.Party: Party(); break;
                case Page.Address: case Page.Invite: Join(which == Page.Invite); break;
                case Page.Loading:
                    var panel = Sheet("방에 연결하는 중", 545, 232, false);
                    TextAt(panel, "잠시만 기다려 주세요", 0, -2, 440, 44, 21, Slate);
                    ButtonAt(panel, "취소", 0, 62, 300, () => _ = game.Home(), false);
                    break;
                case Page.Parts: Workshop(); break;
                case Page.Map: Map(); break;
                case Page.Test: Tests(); break;
                case Page.Options: Options(); break;
                case Page.End: Finish(); break;
            }
            refresh?.Invoke();
        }

        void Title()
        {
            var mast = RectAt(page, "Logo", 0, -106, 530, 305, .263f, .5f);
            mast.localRotation = Quaternion.Euler(0, 0, 5);
            void Logo(string text, int y, int size, Color color)
            {
                var shade = TextAt(mast, text, 0, y + 10, 560, 173, size, Ink, TextAnchor.MiddleCenter, true);
                var rim = shade.gameObject.AddComponent<Outline>();
                rim.effectColor = Ink;
                rim.effectDistance = new Vector2(6, -6);
                var front = TextAt(mast, text, 0, y, 560, 173, size, color, TextAnchor.MiddleCenter, true);
                var outline = front.gameObject.AddComponent<Outline>();
                outline.effectColor = Ink;
                outline.effectDistance = new Vector2(4, -4);
            }
            Logo("CHEESE", -67, 119, Paper);
            Logo("STORM", 35, 136, Cheese);
            var ribbon = Panel(mast, "Town", 0, 127, 340, 50, Teal);
            TextAt(ribbon.transform, "치즈 폭풍에 묻힌 마을 구출 작전", 0, -2, 332, 48, 19, Paper);
            var actions = RectAt(page, "Start", 0, 163, 430, 205, .263f, .5f);
            void StartChoice(string s, float y, Color bg, Color fg, Action click)
            {
                Panel(actions, "Shadow", 0, y + 7, 361, 74, Ink);
                ActionButton(actions, s, 0, y, 361, 74, bg, fg, 26, click);
            }
            StartChoice("혼자 시작하기", -35, Cheese, Ink, () => game.Begin(RoomKind.Solo));
            StartChoice("친구와 플레이", 57, Ink, Paper, () => game.SetPage(Page.Party));
#if !UNITY_EDITOR
            var corner = RectAt(page, "Exit", -82, -40, 116, 46, 1, 0);
            ActionButton(corner, "종료", 0, 0, 106, 42, Ink, Paper, 17, () => Application.Quit());
#endif
            var tip = Panel(page, "Tip", 0, -40, 524, 44, Alpha(Ink,.92f), .5f, 0);
            TextAt(tip.transform, "WASD 이동    ·    마우스 조준    ·    왼쪽 버튼 수거    ·    V 시점", 0, -1, 500, 40, 17, Cream);
        }

        RectTransform Sheet(string title, int width, int height, bool close = true)
        {
            Panel(page, "Shadow", 0, 10, width, height, Shadow);
            var p = Panel(page, "Panel", 0, 0, width, height, Paper).rectTransform;
            TextAt(p, title, 0, 50 - height / 2, width - 120, 59, 32, Ink);
            if (close) SmallButton(p, "Esc", width / 2 - 57, 48 - height / 2, 64, 37,
                () => game.SetPage(game.InTown ? Page.Play : game.Current == Page.Party ? Page.Home : Page.Party));
            return p;
        }

        Button ButtonAt(RectTransform t, string s, float x, float y, float w, Action click, bool main=true)
            => ActionButton(t, s, x, y, w, 58, main ? Cheese : Ink, main ? Ink : Paper, 21, click);

        void Party()
        {
            var p = Sheet("친구와 플레이", 664, 514);
            TextAt(p, "초대 코드로 만나기", 0, -132, 594, 39, 23, Teal);
            TextAt(p, "인터넷 연결이 필요해요. 방장이 코드를 친구에게 알려 주세요.", 0, -94, 626, 38, 17, Slate);
            ButtonAt(p, "온라인 방 만들기", -145, -30, 272, () => game.Begin(RoomKind.CodeHost));
            ButtonAt(p, "코드로 참가", 145, -30, 272, () => game.SetPage(Page.Invite), false);
            TextAt(p, "같은 네트워크에서 만나기", 0, 53, 602, 40, 23, Teal);
            TextAt(p, $"같은 PC는 127.0.0.1  ·  다른 PC는 방장의 내부 IP  ·  UDP {StormRoom.Port}", 0, 91, 625, 35, 16, Slate);
            ButtonAt(p, "LAN 방 만들기", -145, 157, 272, () => game.Begin(RoomKind.Host));
            ButtonAt(p, "IP로 참가", 145, 157, 272, () => game.SetPage(Page.Address), false);
            TextAt(p, "최대 4인   ·   방장이 나가면 시험 진행이 종료됩니다.", 0, 220, 609, 31, 16, Slate);
        }

        void Join(bool invite)
        {
            var p = Sheet(invite ? "초대 코드 입력" : "방장 IPv4 주소 입력", 602, 336);
            var field = Panel(p, "Code", 0, -20, 510, 81, Ink);
            var readout = TextAt(field.transform, "", 0, -3, 493, 70, 32, Paper);
            refresh = () => readout.text = game.Entry + (Mathf.Sin(Time.unscaledTime * 6) > 0 ? "│" : "");
            TextAt(p, "키보드로 입력하거나 Ctrl + V로 붙여 넣으세요.", 0, 52, 525, 44, 18, Slate);
            ButtonAt(p, "참가하기", 0, 108, 327, () => game.Begin(invite ? RoomKind.CodeGuest : RoomKind.Guest, game.Entry));
        }

        void Workshop()
        {
            var p = Sheet("장비 정비소", 728, 493);
            var money = TextAt(p, "", 0, -132, 678, 48, 22, Teal);
            var power = TextAt(p, "", -98, -49, 448, 63, 21, Ink, TextAnchor.MiddleLeft);
            var blade = TextAt(p, "", -98, 38, 448, 63, 21, Ink, TextAnchor.MiddleLeft);
            var buyPower = ButtonAt(p, "동력 강화", 223, -49, 185, () => game.OrderNow(Order.Power));
            var buyBlade = ButtonAt(p, "날 확장", 223, 38, 185, () => game.OrderNow(Order.Blade));
            TextAt(p, "무료 재분배   ·   구매 횟수를 유지하며 한 단계씩 옮깁니다", 0, 113, 656, 44, 18, Slate);
            var toPower = ButtonAt(p, "확장 날 → 동력", -151, 175, 286, () => game.OrderNow(Order.ToPower), false);
            var toBlade = ButtonAt(p, "동력 → 확장 날", 151, 175, 286, () => game.OrderNow(Order.ToBlade), false);
            refresh = () =>
            {
                int credit = Me.Credit(W.Grams);
                money.text = $"보유 {credit:N0} C     /     다음 강화 {Me.Cost:N0} C";
                power.text = $"동력  {Me.Power} / 10    ·    {W.Output(Me):0.##} → {W.Output(Me, 1):0.##} g/초";
                blade.text = $"확장 날  {Me.Blade} / 10    ·    {Me.Width} → {Me.Width+1}칸";
                buyPower.interactable = credit >= Me.Cost && Me.Power < 10;
                buyBlade.interactable = credit >= Me.Cost && Me.Blade < 10;
                toPower.interactable = Me.Blade > 0 && Me.Power < 10;
                toBlade.interactable = Me.Power > 0 && Me.Blade < 10;
            };
        }

        void Tests()
        {
            var p = Sheet("플레이 테스트", 698, 572);
            TextAt(p, "구역으로 이동", 0, -168, 627, 46, 22, Teal);
            for (int i = 0; i < Town.Areas.Length; ++i)
            {
                int j = i;
                ButtonAt(p, Town.Areas[i].Name, i % 2 == 0 ? -149 : 149, -103 + i / 2 * 76, 280,
                    () => game.OrderNow(Order.Travel, j, true), false);
            }
            TextAt(p, "장비 지급   ·   팀 전체 해금, 나만 즉시 장착", 0, 49, 591, 39, 19, Teal);
            ButtonAt(p, "눈삽 지급", -149, 107, 280, () => game.OrderNow(Order.Snow, 0, true));
            ButtonAt(p, "수확기 지급", 149, 107, 280, () => game.OrderNow(Order.Harvester, 0, true));
            var reset = ButtonAt(p, "정류장 초기화", 0, 190, 298, () => game.OrderNow(Order.ResetStation, 0, true), false);
            reset.interactable = game.Room.Authority;
            TextAt(p, "방장만 초기화할 수 있어요. 지급 장비를 회수하고 모두 정류장으로 돌아갑니다.", 0, 248, 666, 32, 15, Slate);
        }

        void Map()
        {
            var p = Sheet("마을 지도와 작업 기록", 815, 620);
            var map = RectAt(p, "Map", -210, 10, 238, 400);
            Panel(map, "Road", 0, 0, 191, 435, Mint);
            var chart = RectAt(map, "Cheese", 0, 0, 32 * 5.4f, 104 * 4.1f).gameObject.AddComponent<RawImage>();
            chart.texture = mapTiles;
            chart.raycastTarget = false;
            mapTiles.SetPixels32(new Color32[mapTiles.width * mapTiles.height]);
            int revision = -1;
            bool flash = false;
            var names = new Text[4];
            var pins = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                names[i] = TextAt(p, "", 149, -163 + i * 86, 438, 76, 20, Ink, TextAnchor.MiddleLeft);
            }
            for (int i = 0; i < 4; i++)
            {
                pins[i] = Panel(map, "Location", 0, 0, 26, 26, Teams[i]).rectTransform;
                TextAt(pins[i], (i + 1).ToString(), 0, -1, 25, 23, 15, Paper);
            }
            var total = TextAt(p, "", 113, 174, 465, 54, 21, Teal);
            if (game.Room.Authority) ButtonAt(p, "시험 기록 CSV 저장", 116, 241, 355, game.Export, false);
            else TextAt(p, "방장이 시험 기록을 저장할 수 있어요", 116, 240, 452, 45, 18, Slate);
            TextAt(p, "노랑은 치즈  ·  빨강은 잔여", -210, 256, 255, 36, 16, Slate);
            refresh = () =>
            {
                bool pulse = Time.unscaledTime % 1 < .5f;
                bool redraw = revision != W.Revision;
                for (int i = 0; i < 4; i++)
                {
                    var a = Town.Areas[i]; var actor = W.Mice[i];
                    bool last = W.IsLast(i);
                    if (last && pulse != flash) redraw = true;
                    if (redraw)
                        for (int c = a.First; c < a.End; ++c)
                        {
                            var pos = a.Center(c);
                            Color tint = W.Cheese[c] == 0 ? Teal : last ? (pulse ? Red : Paper) :
                                Color.Lerp(Cream, Cheese, (float)W.Cheese[c] / a.PerCell);
                            mapTiles.SetPixel(Mathf.FloorToInt(pos.x) + 16, Mathf.FloorToInt(pos.y) + 7, tint);
                        }
                    string duration = W.Started[i] < 0 ? "미시작" :
                        ((W.Finished[i] < 0 ? W.Time : W.Finished[i]) - W.Started[i]).ToString("0.0") + "초";
                    names[i].text = $"{a.Name}    ·    {duration}\n잔량 {Weight(W.Remaining[i])}  /  {Weight(a.Total)}";
                    pins[i].gameObject.SetActive(actor.Here);
                    pins[i].anchoredPosition = new Vector2(actor.Position.x * 5.4f, (actor.Position.y - 45) * 4.1f);
                }
                if (redraw)
                {
                    flash = pulse;
                    mapTiles.Apply();
                    revision = W.Revision;
                }
                total.text = $"팀 수거량  {Weight(W.Gathered)}  /  {Weight(Town.TotalMg)}";
            };
        }

        void Options()
        {
            var p = Sheet("설정", 670, 596);
            var info = TextAt(p, "", 0, -193, 585, 50, 18, Teal);
            var action = ButtonAt(p, "", -145, -125, 275, game.ToggleControl, false);
            var dust = ButtonAt(p, "", 145, -125, 275, () => game.view.Dust = !game.view.Dust, false);
            var gains = new Text[2];
            for (int i = 0; i < 2; ++i)
            {
                int n = i;
                gains[i] = TextAt(p, "", 0, -39 + 70 * i, 300, 58, 21, Ink);
                foreach (int sign in new[]{-1,1})
                    ButtonAt(p, sign > 0 ? "+" : "-", 203 * sign, -39 + i * 70, 93,
                        () => game.Audio.Gain(game.Audio.Fx + (n == 0 ? .1f * sign : 0), game.Audio.Music + (n == 1 ? .1f * sign : 0)), false);
            }
            ButtonAt(p, "계속 작업", 0, 114, 559, () => game.SetPage(Page.Play));
            ButtonAt(p, "새 시험 시작", -146, 193, 267, () => game.OrderNow(Order.ResetTown,0,true),false).interactable = game.Room.Authority;
            ButtonAt(p, "제목으로", 146, 193, 267, () => _ = game.Home(),false);
            TextAt(p, "새 시험이나 방장 퇴장 시 이 맵의 진행 기록은 남지 않습니다.", 0, 254, 596, 39, 17, Slate);
            refresh = () =>
            {
                info.text = game.Room.Solo ? "조작은 내 쥐에게만 적용됩니다" :
                    game.Room.Code.Length > 0 ? "초대 코드  " + game.Room.Code : "LAN 연결   ·   UDP " + StormRoom.Port;
                action.GetComponentInChildren<Text>().text = game.ToggleWork ? "수거   ·   클릭 전환" : "수거   ·   누르고 있기";
                dust.GetComponentInChildren<Text>().text = game.view.Dust ? "치즈 가루   ·   켬" : "치즈 가루   ·   끔";
                gains[0].text = $"효과음    {game.Audio.Fx:P0}";
                gains[1].text = $"음악    {game.Audio.Music:P0}";
            };
        }

        void Finish()
        {
            var p = Sheet("마을을 되찾았어요!", 688, 425);
            TextAt(p, "정류장에서 공원까지  ·  벤치 11개 복원", 0, -72, 615, 55, 23, Teal);
            TextAt(p, $"총 {Weight(W.Gathered)}    /    {Clock(W.Elapsed)}", 0, 8, 621, 82, 38, Ink);
            ButtonAt(p, "새 시험 시작", -145, 119, 268, () => game.OrderNow(Order.ResetTown,0,true)).interactable = game.Room.Authority;
            ButtonAt(p, "마을 둘러보기", 145, 119, 268, () => game.SetPage(Page.Play),false);
        }
    }
}
