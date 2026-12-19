using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static CheeseStorm.Palette;
using Object = UnityEngine.Object;

namespace CheeseStorm
{
    sealed partial class StormHud : IDisposable
    {
        readonly StormGame game;
        readonly Canvas canvas;
        readonly RectTransform root, page, live, alert;
        readonly Font font, display;
        readonly Texture2D texture;
        readonly Texture2D mapTiles = new Texture2D(32, 104, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        readonly Sprite pill;
        readonly Text message, district, progress, amount, next, balance, tool, prompt, help, rate, lobby, elapsed;
        readonly Image fill, promptBg, reticle;
        readonly RectTransform sight, session, details, workHint;
        readonly RectTransform scoopIcon, spoonIcon, bladeIcon;
        readonly Text[] badges = new Text[4];
        float noticeLeft, textIn;
        Action refresh;
        StormWorld W => game.Room.World;
        MouseState Me => game.Me;
        static readonly Color Shadow = Alpha(Deep, .26f);

        public StormHud(StormGame owner)
        {
            game = owner;
            font = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic Bold","Malgun Gothic","Noto Sans KR","Apple SD Gothic Neo","Arial"}, 28);
            display = Font.CreateDynamicFontFromOSFont(new[]{"Franklin Gothic Heavy","Arial Black","Segoe UI Black","Arial"}, 108);
            texture = new Texture2D(48, 48, TextureFormat.RGBA32, false) {wrapMode = TextureWrapMode.Clamp};
            for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
            {
                float r = new Vector2(Mathf.Min(x, 47 - x) - 23, Mathf.Min(y, 47 - y) - 23).magnitude;
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(23.2f - r)));
            }
            texture.Apply();
            pill = Sprite.Create(texture, new Rect(0, 0, 48, 48), Vector2.one * .5f, 100, 0,
                SpriteMeshType.FullRect, new Vector4(23, 23, 23, 23));
            var go = new GameObject("Snow village UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            root = (RectTransform)go.transform;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
                new GameObject("Snow village Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            live = Full(root, "Work");
            sight = RectAt(live, "Aim", 0, 0, 30, 30);
            Panel(sight, "Outline", 0, 0, 11, 11, Ink);
            reticle = Panel(sight, "Center", 0, 0, 6, 6, Paper);
            for (int s = -1; s <= 1; s += 2)
            {
                Panel(sight, "Rim", s * 12, 0, 8, 5, Ink);
                Panel(sight, "Mark", s * 12, 0, 6, 2, Paper);
            }
            for (int i = 0; i < 4; ++i)
            {
                var bg = Panel(live, "Worker marker", 0, 0, 43, 29, Teams[i]);
                badges[i] = TextAt(bg.rectTransform, (i + 1).ToString(), 0, -1, 40, 27, 17, Paper);
            }

            var left = Card("District", 198, 70, 324, 82, 0, 1);
            var snow = Panel(left, "Snow", -118, 0, 54, 54, Hex(0xC6F5FA)).rectTransform;
            DrawFlake(snow);
            district = TextAt(left, "", -15, -11, 146, 35, 23, Paper, TextAnchor.MiddleLeft);
            progress = TextAt(left, "", 98, -11, 88, 36, 23, Hex(0xFFD384), TextAnchor.MiddleRight);
            Panel(left, "Track", 27, 16, 228, 9, Slate);
            fill = Panel(left, "Cleared", -87, 16, 0, 9, Hex(0x7DE3D9));
            fill.rectTransform.pivot = new Vector2(0, .5f);
            Bind(left, () => game.SetPage(Page.Map));

            var wallet = Card("Credits", -121, 57, 170, 54, 1, 1);
            var coin = Panel(wallet, "Coin", -56, 0, 27, 27, Hex(0xFFCF76)).rectTransform;
            TextAt(coin, "C", 0, -1, 26, 26, 17, Ink);
            balance = TextAt(wallet, "", 16, -1, 110, 44, 22, Paper, TextAnchor.MiddleRight);
            Bind(wallet, () => game.SetPage(Page.Parts));

            var equipment = Card("Equipment", 153, -72, 234, 80, 0, 0);
            var icon = Panel(equipment, "Gear", -78, 0, 53, 53, Hex(0x8EE1DF)).rectTransform;
            scoopIcon = RectAt(icon, "Mittens", 0, 0, 50, 50);
            for (int side = -1; side <= 1; side += 2)
            {
                var mitten = RectAt(scoopIcon, "Mitten", side * 9, -1, 20, 32);
                mitten.localRotation = Quaternion.Euler(0, 0, -13 * side);
                Panel(mitten, "Palm", 0, -2, 14, 23, Ink);
                Panel(mitten, "Thumb", -side * 7, 1, 6, 11, Ink);
                Panel(mitten, "Cuff", 0, 13, 14, 5, Ink);
            }
            spoonIcon = RectAt(icon, "Spoon", 0, 0, 50, 50);
            spoonIcon.localRotation = Quaternion.Euler(0, 0, -38);
            Panel(spoonIcon, "Bowl", 0, -10, 15, 21, Ink);
            Panel(spoonIcon, "Handle", 0, 9, 5, 24, Ink);
            bladeIcon = RectAt(icon, "Shovel", 0, 0, 50, 50);
            Panel(bladeIcon, "Handle", 0, -12, 17, 4, Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                Panel(bladeIcon, "Handle", side * 7, -5, 4, 15, Ink);
                Panel(bladeIcon, "Blade", side * 14, 9, 4, 12, Ink);
            }
            Panel(bladeIcon, "Blade", 0, 3, 31, 4, Ink);
            Panel(bladeIcon, "Blade", 0, 14, 32, 4, Ink);
            tool = TextAt(equipment, "", 30, -12, 143, 32, 21, Paper, TextAnchor.MiddleLeft);
            amount = TextAt(equipment, "", 30, 14, 143, 29, 16, Hex(0xC6E0EB), TextAnchor.MiddleLeft);
            Bind(equipment, () => game.SetPage(Page.Parts));

            var keys = Card("Shortcuts", -173, -60, 274, 56, 1, 0);
            Shortcut(keys, "B", "정비소", -66, () => game.SetPage(Page.Parts));
            Shortcut(keys, "V", "시점", 65, game.CycleCamera);

            details = Card("Work details", -181, 150, 290, 94, 1, 1);
            next = TextAt(details, "", 0, -19, 260, 38, 18, Mint);
            help = TextAt(details, "", 0, 15, 260, 40, 19, Paper);
            Bind(details, () => game.SetPage(Page.Parts));
            workHint = Card("Controls", 0, -62, 522, 49, .5f, 0);
            rate = TextAt(workHint, "", 0, -1, 490, 42, 18, Paper);
            promptBg = Panel(live, "Hint", 0, -129, 444, 45, Alpha(Ink, .92f), .5f, 0);
            prompt = TextAt(promptBg.rectTransform, "", 0, -1, 420, 40, 18, Paper);
            session = Card("Session", 0, 56, 326, 45, .5f, 1);
            lobby = TextAt(session, "", -50, -1, 201, 40, 17, Mint);
            elapsed = TextAt(session, "", 102, -1, 113, 40, 17, Paper);
            page = Full(root, "Menus");
            alert = Panel(root, "Notification", 0, 113, 525, 58, Ink, .5f, 1).rectTransform;
            message = TextAt(alert, "", 0, 0, 505, 50, 21, Cheese);
            alert.gameObject.SetActive(false);
        }

        RectTransform Card(string name, float x, float y, float w, float h, float ax, float ay)
        {
            var border = RectAt(live, name + " frame", x, y, w, h, ax, ay);
            Panel(border, name + " shadow", 2, 4, w + 3, h + 3, Shadow);
            Panel(border, name + " rim", 0, 0, w + 4, h + 4, Alpha(Paper, .77f));
            return Panel(border.transform, name, 0, 0, w, h, Alpha(Ink, .96f)).rectTransform;
        }

        void DrawFlake(RectTransform icon)
        {
            for (int i = 0; i < 6; i++)
            {
                var branch = RectAt(icon, "Branch", 0, 0, 40, 40);
                branch.localRotation = Quaternion.Euler(0, 0, 60 * i);
                Panel(branch, "Ice", 0, -8, 3, 19, Ink);
                for (int side = -1; side <= 1; side += 2)
                    Panel(branch, "Tip", side * 3, -11, 2.5f, 8, Ink).transform.localRotation =
                        Quaternion.Euler(0, 0, -45 * side);
            }
        }

        void Bind(RectTransform target, Action click)
        {
            var image = target.GetComponent<Image>();
            image.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { game.Audio.Click(); click(); });
        }

        void Shortcut(Transform parent, string key, string label, float x, Action click)
        {
            var button = Panel(parent, label, x, 0, 120, 46, Color.clear).rectTransform;
            var cap = Panel(button, key, -37, 0, 30, 32, Paper).rectTransform;
            TextAt(cap, key, 0, -1, 29, 32, 20, Ink);
            TextAt(button, label, 19, -1, 72, 39, 19, Paper, TextAnchor.MiddleLeft);
            Bind(button, click);
        }

        static RectTransform RectAt(Transform parent, string name, float x, float y, float w, float h, float ax=.5f, float ay=.5f)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(ax, ay);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        static RectTransform Full(Transform parent, string name)
        {
            var t = RectAt(parent, name, 0, 0, 0, 0);
            t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
            return t;
        }

        Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color, float ax=.5f, float ay=.5f)
        {
            var image = RectAt(parent, name, x, y, w, h, ax, ay).gameObject.AddComponent<Image>();
            image.sprite = pill;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.28f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        Text TextAt(Transform parent, string text, float x, float y, float w, float h, int size, Color color,
            TextAnchor alignment=TextAnchor.MiddleCenter, bool logo=false)
        {
            var t = RectAt(parent, text == "" ? "Readout" : text, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = logo ? display : font;
            t.fontSize = size;
            t.color = color;
            t.alignment = alignment;
            t.supportRichText = false;
            t.resizeTextForBestFit = !logo;
            t.resizeTextMinSize = Mathf.Min(13, size);
            t.resizeTextMaxSize = size;
            t.horizontalOverflow = logo ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        Button ActionButton(Transform parent, string text, float x, float y, float w, float h, Color bg, Color fg, int size, Action click)
        {
            var face = Panel(parent, text, x, y, w, h, bg);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.14f, 1.09f);
            colors.pressedColor = new Color(.8f, .86f, .86f);
            colors.disabledColor = new Color(.65f, .65f, .65f, .4f);
            colors.fadeDuration = .065f;
            button.colors = colors;
            TextAt(face.rectTransform, text, 0, -1, w - 10, h, size, fg);
            button.onClick.AddListener(() => { game.Audio.Click(); click(); });
            return button;
        }

        void SmallButton(Transform parent, string text, float x, float y, float w, float h, Action click)
            => ActionButton(parent, text, x, y, w, h, Teal, Paper, 16, click);

        public void Notify(string text)
        {
            message.text = text;
            noticeLeft = 2.7f;
            alert.gameObject.SetActive(true);
        }

        public static string Weight(int mg)
        {
            if (mg == 0) return "0 g";
            if (mg < 1000) return (mg / 1000f).ToString("0.###") + " g";
            if (mg < 1000000) return (mg / 1000f).ToString("0.#") + " g";
            return (mg / 1000000f).ToString("0.###") + " kg";
        }

        static string Clock(float t) => $"{(int)t / 60:00}:{(int)t % 60:00}";

        public void Render(float dt)
        {
            if (noticeLeft > 0)
            {
                noticeLeft -= dt;
                alert.localScale = Vector3.one * (.9f + .1f * Mathf.Clamp01((2.7f - noticeLeft) * 7));
                if (noticeLeft <= 0) alert.gameObject.SetActive(false);
            }
            if (game.InTown && game.Room != null && game.Room.Ready && game.Current == Page.Play)
            {
                sight.gameObject.SetActive(game.view.FirstPerson && !game.FreePointer);
                reticle.color = game.Target >= 0 ? Teams[game.Target] : Me.Working ? Green : Paper;
                for (int i = 0; i < badges.Length; ++i)
                {
                    var pos = game.view.output.WorldToScreenPoint(game.view.Actors[i].transform.position + Vector3.up * 1.91f);
                    var tag = badges[i].transform.parent;
                    pos.y += 16 * canvas.scaleFactor;
                    bool visible = W.Mice[i].Here && W.Online > 1 && pos.z > 0 &&
                        (!game.view.MouseLook || i != game.Room.Local && Town.Clear(Me.Position, W.Mice[i].Position)) &&
                        Mathf.Min(pos.x, Screen.width - pos.x) >= 22 * canvas.scaleFactor &&
                        Mathf.Min(pos.y, Screen.height - pos.y) >= 15 * canvas.scaleFactor;
                    tag.gameObject.SetActive(visible);
                    if (visible) tag.position = new Vector3(pos.x, pos.y, 0);
                }
                int id = Me.Area;
                float percent = 1 - W.Remaining[id] / (float)Town.Areas[id].Total;
                float width = Mathf.Lerp(fill.rectTransform.sizeDelta.x, percent * 228, 1 - Mathf.Exp(-15 * dt));
                fill.rectTransform.sizeDelta = new Vector2(width, 9);
                fill.enabled = width > 1;
            }
            textIn -= dt;
            if (textIn > 0) return;
            textIn = .1f;
            if (game.Current == Page.Play && game.Room != null && game.Room.Ready) Readouts();
            refresh?.Invoke();
        }

        void Readouts()
        {
            int id = Me.Area;
            var d = Town.Areas[id];
            int left = W.Remaining[id], taken = d.Total - left;
            district.text = d.Name;
            progress.text = left == 0 ? "100%" : (Math.Floor(1000.0 * taken / d.Total) / 10).ToString("0.#") + "%";
            amount.text = $"작업 폭  {Me.Width:0.#} m";
            bool info = game.FreePointer || !game.view.MouseLook;
            details.parent.gameObject.SetActive(info);
            session.parent.gameObject.SetActive(info || !game.Room.Solo);
            workHint.parent.gameObject.SetActive(info || Me.Partners > 1);
            int cash = Me.Credit(W.Grams);
            bool more = Me.Owned + 1 < Tool.All.Length;
            var soon = Tool.For(more ? Me.Owned + 1 : -1);
            int shortfall = soon.Cost - cash;
            if (game.Room.Practicing)
            {
                next.text = "연습 마을";
                help.text = "F1 내 마을로 돌아가기";
            }
            else if (!more)
            {
                next.text = "마을에 남은 눈";
                help.text = Weight(Town.TotalMg - W.Gathered);
            }
            else
            {
                next.text = $"다음 장비   {soon.Name}  ·  {soon.Cost:N0} C";
                help.text = shortfall > 0 ? $"{shortfall:N0} C 부족" : "[B] 정비소에서 구매 가능";
            }
            balance.text = game.Room.Practicing ? "연습 중" : $"{cash:N0} C";
            tool.text = W.ToolName(Me);
            scoopIcon.gameObject.SetActive(W.ByHand(Me));
            spoonIcon.gameObject.SetActive(Me.Gear == 0);
            bladeIcon.gameObject.SetActive(Me.Gear > 0);
            int sum = 0;
            for (int i = 0; i < 4; ++i) if ((Me.Group & (1 << i)) != 0) sum += W.Mice[i].Rate;
            rate.text = Me.Working || sum > 0 ? $"{(Me.Partners > 1 ? Me.Partners + "인 연결   " : "")}폭 {Me.Span:0.#} m    ·    +{Weight(sum)}/초" :
                "WASD 이동  ·  M 지도  ·  F1 구역  ·  휠 교체  ·  " +
                (game.ToggleWork ? "좌클릭 전환" : "좌클릭 유지");
            lobby.text = game.Room.Solo ? "혼자 플레이   ·   Esc 설정" : $"{W.Online} / 4   ·   " +
                (game.Room.Code.Length > 0 ? game.Room.Code : game.Room.Authority ? "LAN 방장" : "LAN 참가");
            elapsed.text = Clock(W.Elapsed);
            string text = "";
            int door = Me.TargetDoor;
            int invited = -1;
            for (int i = 0; i < W.Mice.Length; ++i)
                if (W.Mice[i].Offer == game.Room.Local) invited = i;
            if (game.Room.Practicing) text = "연습 중   ·   F1 내 마을로 돌아가기";
            else if (Me.Offer >= 0)
            {
                var offer = W.Mice[Me.Offer];
                float gap = W.WidthOf((1 << Me.Offer) | (1 << game.Room.Local));
                text = $"{Me.Offer + 1}번 초대 · 폭 {gap:0.#} m   [{(Me.Links != 0 || offer.Links != 0 ? "Shift+E" : "E")}] 수락   {Mathf.CeilToInt(Me.OfferUntil - W.Time)}초";
            }
            else if (invited >= 0)
                text = $"{invited + 1}번 연결 요청  ·  폭 {W.WidthOf((1 << invited) | (1 << game.Room.Local)):0.#} m  ·  {Mathf.CeilToInt(W.Mice[invited].OfferUntil - W.Time)}초";
            else if (Me.Strained != 0) text = "연결이 끊어져요!  동료에게 가까이 가세요";
            else if (Me.Links != 0) text = Me.Partners > 1 ? "함께 작업 중  +15%    ·    E 연결 해제" : "같은 방향으로 함께 작업하세요    ·    E 해제";
            else if (door >= 0 && W.DoorSnow(door) > 0)
                text = $"현관 제설  {W.DoorPercent(door):0.#}%    ·    왼쪽 버튼으로 눈 치우기";
            else if (W.IsLast(id)) text = Me.Residue ? "남은 눈 정리 중    ·    F 해제" : "0.5% 이하 남았어요    ·    구역 안에서 F";
            else if (more && shortfall <= 0 && Me.Gear == Me.Owned && Me.Owned < 1)
                text = noticeLeft > 0 ? "" : $"[B] 정비소에서 {soon.Name} 구매   ·   {soon.Cost:N0} C";
            else if (game.view.FirstPerson && left > 0 && !game.view.HasWorkTarget)
                text = "깃발 안쪽의 흰 눈에 다가가세요";
            else if (id == 3) text = $"벤치 {game.view.BenchCount} / 10    ·    " +
                (left == 0 ? $"{W.Finished[3] - W.Started[3]:0.0}초" : "정면으로 조준하고 W + 좌클릭");
            else if (left == 0) text = "복원 완료    ·    F1 다음 구역으로 이동";
            else if (Me.Gear >= 2 && W.Online > 1) text = "동료 조준 후 E 연결    ·    Shift+E 줄 확장";
            else if (Me.Owned > Me.Gear && !Me.Working)
                text = $"[{Tool.All[Me.Owned].Key}] {Tool.All[Me.Owned].Name} 장착   ·   휠로 교체";
            else if (Me.Gear <= 0 && more && shortfall > 0)
                text = Me.Working ? $"{soon.Name}까지 {shortfall:N0} C   ·   B 정비소" :
                    (Me.Gear < 0 ? "왼쪽 버튼을 누르고 양손으로 눈을 퍼내세요" : "W + 왼쪽 버튼으로 퍼내기   ·   B 정비소");
            else if (!Me.Working && Me.Owned >= 1 && Me.Power + Me.Blade + Me.Frame == 0 &&
                cash >= Tool.UpgradeCost(Order.Power, 0)) text = "B 정비소   ·   성능 강화 가능";
            prompt.text = text;
            promptBg.gameObject.SetActive(text.Length > 0);
        }

        public void Dispose()
        {
            CloseWorkshop();
            Object.Destroy(pill);
            Object.Destroy(texture);
            Object.Destroy(mapTiles);
            Object.Destroy(font);
            Object.Destroy(display);
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
