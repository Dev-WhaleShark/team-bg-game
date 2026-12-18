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
        readonly RectTransform sight;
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
            var go = new GameObject("Cheese Storm UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            root = (RectTransform)go.transform;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
                new GameObject("Cheese Storm Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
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

            var left = Panel(live, "District", 180, 78, 310, 110, Ink, 0, 1).rectTransform;
            district = TextAt(left, "", -47, -27, 175, 37, 24, Paper, TextAnchor.MiddleLeft);
            progress = TextAt(left, "", 83, -26, 105, 36, 24, Cheese, TextAnchor.MiddleRight);
            Panel(left, "Track", 0, 2, 268, 11, Slate);
            fill = Panel(left, "Restored", -134, 2, 268, 11, Cheese);
            fill.rectTransform.pivot = new Vector2(0, .5f);
            amount = TextAt(left, "", -42, 28, 189, 27, 17, Cream, TextAnchor.MiddleLeft);
            SmallButton(left, "[M] 지도", 95, 28, 91, 28, () => game.SetPage(Page.Map));

            var right = Panel(live, "Next tool", -176, 68, 302, 90, Ink, 1, 1).rectTransform;
            next = TextAt(right, "", 0, -16, 262, 32, 18, Mint, TextAnchor.MiddleLeft);
            help = TextAt(right, "", 0, 15, 262, 40, 24, Cheese, TextAnchor.MiddleLeft);
            var bottomLeft = Panel(live, "Workshop", 153, -60, 258, 66, Ink, 0, 0).rectTransform;
            balance = TextAt(bottomLeft, "", -44, 0, 136, 42, 23, Cheese, TextAnchor.MiddleLeft);
            SmallButton(bottomLeft, "[B] 강화", 66, 0, 96, 39, () => game.SetPage(Page.Parts));

            var bottomRight = Panel(live, "Tools", -191, -60, 334, 66, Ink, 1, 0).rectTransform;
            tool = TextAt(bottomRight, "", -45, -1, 205, 44, 19, Paper, TextAnchor.MiddleLeft);
            SmallButton(bottomRight, "F1  시험", 104, 0, 97, 39, () => game.SetPage(Page.Test));
            var mid = Panel(live, "Action", 0, -58, 482, 59, Alpha(Ink, .95f), .5f, 0).rectTransform;
            rate = TextAt(mid, "", 0, -1, 454, 48, 19, Cream);
            promptBg = Panel(live, "Hint", 0, 167, 446, 51, Teal, .5f, 1);
            prompt = TextAt(promptBg.rectTransform, "", 0, -1, 423, 44, 19, Paper);

            var crew = Panel(live, "Session", 0, 45, 326, 45, Alpha(Ink,.93f), .5f, 1).rectTransform;
            lobby = TextAt(crew, "", -50, -1, 201, 40, 17, Mint);
            elapsed = TextAt(crew, "", 102, -1, 113, 40, 17, Cream);
            page = Full(root, "Menus");
            alert = Panel(root, "Notification", 0, 113, 525, 58, Ink, .5f, 1).rectTransform;
            message = TextAt(alert, "", 0, 0, 505, 50, 21, Cheese);
            alert.gameObject.SetActive(false);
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
                        (!game.view.FirstPerson || i != game.Room.Local && Town.Clear(Me.Position, W.Mice[i].Position)) &&
                        Mathf.Min(pos.x, Screen.width - pos.x) >= 22 * canvas.scaleFactor &&
                        Mathf.Min(pos.y, Screen.height - pos.y) >= 15 * canvas.scaleFactor;
                    tag.gameObject.SetActive(visible);
                    if (visible) tag.position = new Vector3(pos.x, pos.y, 0);
                }
                int id = Me.Area;
                float percent = 1 - W.Remaining[id] / (float)Town.Areas[id].Total;
                float width = Mathf.Lerp(fill.rectTransform.sizeDelta.x, percent * 268, 1 - Mathf.Exp(-15 * dt));
                fill.rectTransform.sizeDelta = new Vector2(width, 11);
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
            amount.text = Weight(taken) + " / " + Weight(d.Total);
            if (W.Tier == 3)
            {
                next.text = "시험장 전체 잔량";
                help.text = Weight(Town.TotalMg - W.Gathered);
            }
            else
            {
                var soon = Tool.All[W.Tier + 1];
                next.text = "다음 장비   " + soon.Name;
                help.text = W.Tier == 2 ? "F1에서 수확기 지급" : Weight(soon.Unlock * 1000 - W.Gathered) + " 남음";
            }
            balance.text = $"{Me.Credit(W.Grams):N0} C";
            tool.text = $"[{Tool.All[Me.Gear].Key}] {Tool.All[Me.Gear].Name}  ·  휠";
            int sum = 0;
            for (int i = 0; i < 4; ++i) if ((Me.Group & (1 << i)) != 0) sum += W.Mice[i].Rate;
            rate.text = Me.Working || sum > 0 ? $"{(Me.Partners > 1 ? Me.Partners + "인 연결   " : "")}폭 {Me.Span:0.#}칸    ·    +{Weight(sum)}/초" :
                (game.view.FirstPerson ? "WASD 이동  ·  V 시점  ·  Tab 커서  ·  " : "WASD 이동   ·   V 1인칭   ·   ") +
                (game.ToggleWork ? "좌클릭 전환" : "좌클릭 유지");
            lobby.text = game.Room.Solo ? "혼자 플레이   ·   Esc 설정" : $"{W.Online} / 4   ·   " +
                (game.Room.Code.Length > 0 ? game.Room.Code : game.Room.Authority ? "LAN 방장" : "LAN 참가");
            elapsed.text = Clock(W.Elapsed);
            string text = "";
            int invited = -1;
            for (int i = 0; i < W.Mice.Length; ++i)
                if (W.Mice[i].Offer == game.Room.Local) invited = i;
            if (Me.Offer >= 0)
            {
                var offer = W.Mice[Me.Offer];
                float gap = W.WidthOf((1 << Me.Offer) | (1 << game.Room.Local));
                text = $"{Me.Offer + 1}번 초대 · 폭 {gap:0.#}칸   [{(Me.Links != 0 || offer.Links != 0 ? "Shift+E" : "E")}] 수락   {Mathf.CeilToInt(Me.OfferUntil - W.Time)}초";
            }
            else if (invited >= 0)
                text = $"{invited + 1}번 연결 요청  ·  폭 {W.WidthOf((1 << invited) | (1 << game.Room.Local)):0.#}칸  ·  {Mathf.CeilToInt(W.Mice[invited].OfferUntil - W.Time)}초";
            else if (Me.Strained != 0) text = "연결이 끊어져요!  동료에게 가까이 가세요";
            else if (Me.Links != 0) text = Me.Partners > 1 ? "함께 작업 중  +15%    ·    E 연결 해제" : "같은 방향으로 함께 작업하세요    ·    E 해제";
            else if (W.IsLast(id)) text = Me.Residue ? "잔여 수거 중    ·    F 해제" : "0.5% 이하 남았어요    ·    구역 안에서 F";
            else if (id == 3) text = $"벤치 {game.view.BenchCount} / 10    ·    " +
                (left == 0 ? $"{W.Finished[3] - W.Started[3]:0.0}초" : "정면으로 조준하고 W + 좌클릭");
            else if (left == 0) text = "복원 완료    ·    F1 다음 구역으로 이동";
            else if (Me.Gear >= 2 && W.Online > 1) text = "동료 조준 후 E 연결    ·    Shift+E 줄 확장";
            else if (W.Grams < 5) text = "표시된 치즈를 왼쪽 버튼으로 수거하세요";
            else if (W.Tier > Me.Gear) text = $"[{Tool.All[W.Tier].Key}] {Tool.All[W.Tier].Name} 장착 가능";
            else if (Me.Credit(W.Grams) >= Me.Cost && Me.Bought == 0) text = "정비비가 모였어요    ·    B 강화";
            prompt.text = text;
            promptBg.gameObject.SetActive(text.Length > 0);
        }

        public void Dispose()
        {
            Object.Destroy(pill);
            Object.Destroy(texture);
            Object.Destroy(mapTiles);
            Object.Destroy(font);
            Object.Destroy(display);
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
