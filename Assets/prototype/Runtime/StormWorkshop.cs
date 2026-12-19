using System;
using UnityEngine;
using UnityEngine.UI;
using static CheeseStorm.Palette;
using Object = UnityEngine.Object;

namespace CheeseStorm
{
    sealed partial class StormHud
    {
        static readonly Color WorkshopPaper = Hex(0xFFF9EA);
        static readonly Color WorkshopNavy = Hex(0x123442);
        static readonly Color WorkshopText = Hex(0x173847);
        static readonly Color WorkshopMuted = Hex(0x4E6A73);
        static readonly Color WorkshopTeal = Hex(0x087970);
        static readonly Color WorkshopAmber = Hex(0xFFD064);
        static readonly Color WorkshopShort = Hex(0xAC492E);
        static readonly string[] WorkshopCaptions =
        {
            "처음 한 줌을 모읍니다", "좁은 곳을 빠르게 퍼내기", "앞으로 걸으며 밀기",
            "둘이 연결해 넓은 길 밀기", "공원에 큰길을 한 번에"
        };
        static readonly string[] WorkshopDescriptions =
        {
            "현관 앞의 흰 눈을 모아 첫 스푼을 살 비용을 마련하세요.",
            "손과 같은 자리에 서서 두 배 넘게 퍼냅니다. 첫 현관을 여는 데 유용합니다.",
            "앞으로 걸으면서 폭 {0:0.##}m의 눈을 밉니다. 진입로에 첫 통로를 내기에 좋습니다.",
            "폭 {0:0.##}m의 눈을 걷어냅니다. 같은 장비의 동료와 연결하면 더 넓게 밀 수 있습니다.",
            "넓은 공원의 큰길을 열어 보세요. 좁은 골목에서는 보유한 다른 장비로 바꿀 수 있습니다."
        };
        static readonly string[] WorkshopCategories = { "기본 도구", "손도구", "밀기 도구", "동력 장비", "차량" };
        static readonly Order[] WorkshopUpgrades = { Order.Power, Order.Blade, Order.Frame };
        static readonly string[] WorkshopUpgradeNames = { "추진력", "확장 날", "가벼운 프레임" };
        static readonly string[] WorkshopUnits = { "m", "m", "g/초" };

        RectTransform workshopRoot, workshopMount;

        enum WorkshopIconKind { Wrench, Case, Bolt, Width, Depth, Fast, Close, Check, Lock, Chevron, Rotate }

        void CloseWorkshop()
        {
            if (workshopRoot == null) return;
            refresh = null;
            workshopRoot.gameObject.SetActive(false);
            workshopRoot = null;
            workshopMount = null;
        }

        void Workshop()
        {
            var backdrop = page.Find("Backdrop")?.GetComponent<Image>();
            if (backdrop != null) backdrop.color = Alpha(Hex(0x123647), .46f);
            // The artwork uses the approved 1280 × 720 layout on the 1440 × 810 HUD.
            workshopRoot = RectAt(page, "마을 정비소", 0, -2.25f, 1070, 604);
            workshopRoot.localScale = Vector3.one * 1.125f;
            WorkshopBox(workshopRoot, "Window shadow", 0, 11, 1070, 604, Alpha(WorkshopNavy, .86f), 27);
            var frame = WorkshopBox(workshopRoot, "Window border", 0, 0, 1070, 608, WorkshopNavy, 27);
            var sheet = WorkshopBox(frame.rectTransform, "Window surface", 4, 4, 1062, 600, WorkshopPaper, 23);
            sheet.gameObject.AddComponent<Mask>();
            var surface = sheet.rectTransform;
            var head = WorkshopBox(surface, "Header", 0, 0, 1062, 86, WorkshopNavy).rectTransform;
            WorkshopPaint(head, "Header accent", 0, 0, 500, 86, (mesh, r) =>
                WorkshopQuad(mesh, r, 0, 0, .90f, 0, 1, 1, 0, 1, Hex(0x164554)));
            WorkshopDrawIcon(head, WorkshopIconKind.Wrench, 26, 25, 34, WorkshopAmber);
            WorkshopLabel(head, "마을 정비소", 76, 20, 290, 47, 31, WorkshopPaper, TextAnchor.MiddleLeft);
            var wallet = WorkshopBox(head, "Wallet", 808, 22, 165, 42, Hex(0x0B2A37), 14).rectTransform;
            WorkshopLabel(wallet, "내 잔액", 14, 0, 54, 42, 14, Hex(0xC5DADC));
            WorkshopCoin(wallet, 73, 10, 23);
            var money = WorkshopLabel(wallet, "", 101, 0, 53, 42, 23, Hex(0xFFDA75), TextAnchor.MiddleRight);
            var close = WorkshopBox(head, "현장으로 돌아가기", 994, 23, 40, 40, Hex(0x304E5B), 12);
            WorkshopDrawIcon(close.rectTransform, WorkshopIconKind.Close, 9, 9, 22, WorkshopPaper);
            Bind(close.rectTransform, () => game.SetPage(Page.Play));

            var nav = WorkshopBox(surface, "Tabs", 0, 86, 1062, 59, Hex(0xF3EAD3)).rectTransform;
            WorkshopBox(nav, "Tabs border", 0, 57, 1062, 2, Hex(0xDED7BE));
            var worn = WorkshopLabel(nav, "", 765, 0, 277, 57, 16, WorkshopMuted, TextAnchor.MiddleRight);
            var pendingNote = WorkshopLabel(nav, "구매 처리 중", 592, 0, 155, 57, 15, WorkshopTeal, TextAnchor.MiddleRight);
            var gearPage = WorkshopRect(surface, "장비 구매", 27, 170, 1006, 406);
            var upgradePage = WorkshopRect(surface, "성능 강화", 32, 170, 998, 404);
            bool upgrading = false;
            int selected = Mathf.Clamp(Me.Owned + 1, -1, Tool.All.Length - 1);
            var currentModel = (upgradeTab: false, gear: int.MinValue);
            var tabs = new Image[2];
            var tabMarks = new GameObject[2];
            var tabIcons = new WorkshopArtwork[2];
            var tabTitles = new Text[2];
            for (int i = 0; i < tabs.Length; ++i)
            {
                bool isUpgrade = i == 1;
                int x = i == 0 ? 17 : 192;
                WorkshopBox(nav, "Tab border", x, 0, 166, 58, Hex(0xD9D3BB));
                tabs[i] = WorkshopBox(nav, "Tab", x + 1, 0, 164, 58, WorkshopPaper);
                var tab = tabs[i].rectTransform;
                tabMarks[i] = WorkshopBox(tab, "Active tab", 0, 0, 164, 5, Hex(0xFFC844)).gameObject;
                tabIcons[i] = WorkshopDrawIcon(tab, isUpgrade ? WorkshopIconKind.Bolt : WorkshopIconKind.Case,
                    32, 18, 22, WorkshopTeal);
                tabTitles[i] = WorkshopLabel(tab, isUpgrade ? "성능 강화" : "장비 구매",
                    63, 0, 98, 57, 18, WorkshopTeal, TextAnchor.MiddleLeft);
                Bind(tab, () =>
                {
                    if (upgrading == isUpgrade) return;
                    upgrading = isUpgrade;
                    refresh?.Invoke();
                });
            }

            var itemRims = new Image[Tool.All.Length + 1];
            var itemFaces = new Image[itemRims.Length];
            var itemStates = new Text[itemRims.Length];
            var itemIcons = new CanvasGroup[itemRims.Length];
            var itemStatusIcons = new (GameObject check, GameObject padlock)[itemRims.Length];
            var itemArrows = new GameObject[itemRims.Length];
            for (int i = 0; i < itemRims.Length; ++i)
            {
                int gear = i - 1;
                int y = Mathf.RoundToInt(i * 82.75f);
                var item = WorkshopRect(gearPage, Tool.For(gear).Name, 0, y, 224, 75);
                itemRims[i] = WorkshopBox(item, "Equipment border", 0, 0, 224, 75, Hex(0xDED8C2), 13);
                itemFaces[i] = WorkshopBox(item, "Equipment row", 2, 2, 220, 71, Hex(0xFFFEF5), 11);
                var face = itemFaces[i].rectTransform;
                var icon = WorkshopRect(face, "Equipment icon", 7, 9, 55, 53);
                itemIcons[i] = icon.gameObject.AddComponent<CanvasGroup>();
                itemIcons[i].blocksRaycasts = false;
                WorkshopIcon(icon, gear);
                WorkshopLabel(face, Tool.For(gear).Name, 71, 12, 124, 26, 17, WorkshopText, TextAnchor.MiddleLeft);
                itemStates[i] = WorkshopLabel(face, "", 71, 36, 126, 24, 14, WorkshopMuted, TextAnchor.MiddleLeft);
                itemStatusIcons[i] = (
                    WorkshopDrawIcon(face, WorkshopIconKind.Check, 71, 40, 15, WorkshopTeal).gameObject,
                    WorkshopDrawIcon(face, WorkshopIconKind.Lock, 71, 40, 14, WorkshopMuted).gameObject);
                itemArrows[i] = WorkshopDrawIcon(face, WorkshopIconKind.Chevron, 193, 21, 24, WorkshopTeal).gameObject;
                Bind(face, () =>
                {
                    if (selected == gear) return;
                    selected = gear;
                    refresh?.Invoke();
                });
            }

            var gearPoster = WorkshopPoster(gearPage, 246, 344, 406);
            var upgradePoster = WorkshopPoster(upgradePage, 0, 327, 404);
            var detail = WorkshopRect(gearPage, "Equipment detail", 614, 0, 392, 406);
            var comparison = WorkshopLabel(detail, "", 0, 3, 392, 37, 25, WorkshopText, TextAnchor.MiddleLeft);
            var description = WorkshopLabel(detail, "", 0, 45, 392, 49, 16, WorkshopMuted, TextAnchor.UpperLeft);
            string[] statNames = { "작업 폭", "깊이", "처리량" };
            var statIcons = new[] { WorkshopIconKind.Width, WorkshopIconKind.Depth, WorkshopIconKind.Bolt };
            var beforeValues = new Text[3];
            var afterValues = new Text[3];
            for (int i = 0; i < statNames.Length; ++i)
            {
                int y = 106 + i * 49;
                WorkshopRule(detail, 0, y, 392);
                WorkshopDrawIcon(detail, statIcons[i], 0, y + 15, 21, WorkshopText);
                WorkshopLabel(detail, statNames[i], 29, y + 5, 143, 39, 16, WorkshopText, TextAnchor.MiddleLeft);
                beforeValues[i] = WorkshopLabel(detail, "", 215, y + 5, 112, 39, 16, WorkshopMuted, TextAnchor.MiddleRight);
                afterValues[i] = WorkshopLabel(detail, "", 298, y + 5, 94, 39, 18, WorkshopTeal, TextAnchor.MiddleRight);
            }

            var price = WorkshopLabel(detail, "", 0, 274, 191, 34, 15, WorkshopMuted, TextAnchor.MiddleLeft);
            var remainder = WorkshopLabel(detail, "", 192, 274, 200, 34, 15, WorkshopTeal, TextAnchor.MiddleRight);
            Order primaryOrder = Order.BuyEquip;
            var purchase = WorkshopButton(detail, "장비 주문", 0, 312, 392, 52, 20, () => SubmitGear(primaryOrder));
            var note = WorkshopLabel(detail, "", 0, 367, 392, 41, 14, WorkshopMuted);
            var buyOnlyHit = WorkshopBox(detail, "구매만", 0, 371, 392, 34, Color.clear);
            var buyOnly = WorkshopLabel(buyOnlyHit.rectTransform, "", 0, 0, 392, 34, 16, WorkshopTeal);
            var underline = WorkshopBox(buyOnlyHit.rectTransform, "Underline", 0, 28, 1, 1, WorkshopTeal);
            Bind(buyOnlyHit.rectTransform, () => SubmitGear(Order.BuyTool));

            var upgradeDetail = WorkshopRect(upgradePage, "Upgrade detail", 358, 0, 640, 404);
            WorkshopLabel(upgradeDetail, "공용 성능 강화", 0, 3, 310, 36, 22, WorkshopText, TextAnchor.MiddleLeft);
            WorkshopLabel(upgradeDetail, "눈삽 이상 모든 장비에 적용", 357, 11, 283, 30, 14, WorkshopMuted, TextAnchor.MiddleRight);
            var upgradeIcons = new[] { WorkshopIconKind.Bolt, WorkshopIconKind.Width, WorkshopIconKind.Fast };
            var levels = new Text[3];
            var effects = new Text[3];
            var meters = new Image[3][];
            var upgradeButtons = new WorkshopPaymentButton[3];
            var upgradeCosts = new Text[3];
            var upgradePrices = new string[3];
            int[] displayedLevels = { -1, -1, -1 };
            for (int i = 0; i < WorkshopUpgrades.Length; ++i)
            {
                int index = i;
                int y = 44 + 93 * i;
                var badge = WorkshopBox(upgradeDetail, "Upgrade icon", 0, y + 17, 46, 46, Hex(0xAFE2D4), 23).rectTransform;
                WorkshopDrawIcon(badge, upgradeIcons[i], 10, 10, 26, Hex(0x145D5C));
                levels[i] = WorkshopLabel(upgradeDetail, "", 61, y + 12, 210, 30, 19, WorkshopText, TextAnchor.MiddleLeft);
                effects[i] = WorkshopLabel(upgradeDetail, "", 61, y + 42, 395, 29, 16, WorkshopMuted, TextAnchor.MiddleLeft);
                var meter = WorkshopRect(upgradeDetail, "Upgrade stages", 172, y + 25, 78, 8);
                meters[i] = new Image[Tool.UpgradeLimit(WorkshopUpgrades[i])];
                for (int j = 0; j < meters[i].Length; ++j)
                {
                    meters[i][j] = WorkshopBox(meter, "Stage", j * 27, 0, 23, 8, Hex(0xDBDDCD), 3);
                    meters[i][j].rectTransform.localRotation = Quaternion.Euler(0, 0, 5);
                }
                upgradeButtons[i] = WorkshopButton(upgradeDetail, "강화 주문", 488, y + 16, 152, 47, 17, () => SubmitUpgrade(index));
                upgradeCosts[i] = WorkshopLabel(upgradeDetail, "", 488, y + 66, 152, 18, 13, WorkshopMuted);
                WorkshopRule(upgradeDetail, 0, y + 86, 640);
            }
            var upgradeNote = WorkshopLabel(upgradeDetail, "", 0, 326, 640, 29, 14, WorkshopMuted, TextAnchor.MiddleLeft);

            bool first = true;
            (bool tab, int selection, int gear, int owned, bool trial) lastSelection = default;
            (int selection, int gear, int owned, bool trial, int power, int blade, int frame, int factor) lastStats = default;
            (int selection, int gear, int owned, bool trial, bool linked, int credit, bool pending, int power, int blade, int frame) lastPayment = default;
            int lastCredit = int.MinValue;
            bool lastPending = false;
            refresh = RefreshWorkshop;
            RefreshWorkshop();

            void RefreshWorkshop()
            {
                if (game.Room == null || !game.Room.Ready) return;
                var mouse = Me;
                int credit = mouse.Credit(W.Grams);
                bool pending = game.Room.PurchasePending;
                bool linked = mouse.Links != 0;
                int target = mouse.Gear >= 1 ? mouse.Gear : Mathf.Max(1, mouse.Owned);
                int previewGear = upgrading ? target : selected;
                var model = (upgrading, previewGear);
                var selection = (upgrading, selected, mouse.Gear, mouse.Owned, mouse.Trial);
                if (first || selection != lastSelection)
                {
                    gearPage.gameObject.SetActive(!upgrading);
                    upgradePage.gameObject.SetActive(upgrading);
                    for (int i = 0; i < tabs.Length; ++i)
                    {
                        bool active = upgrading == (i == 1);
                        tabs[i].color = active ? WorkshopPaper : Hex(0xF3EAD3);
                        tabMarks[i].SetActive(active);
                        tabIcons[i].color = tabTitles[i].color = active ? WorkshopTeal : WorkshopMuted;
                    }
                    string name = W.ToolName(mouse);
                    worn.text = (mouse.Trial ? "시험 장착　" : "장착 중　") + name;
                    worn.color = mouse.Trial ? WorkshopShort : WorkshopMuted;
                    for (int i = 0; i < itemStates.Length; ++i)
                    {
                        int gear = i - 1;
                        bool equipped = gear == mouse.Gear;
                        bool locked = gear > mouse.Owned + 1;
                        bool chosen = gear == selected;
                        itemRims[i].color = chosen ? Hex(0x148A7F) : Hex(0xDED8C2);
                        itemFaces[i].color = chosen ? Hex(0xDFF4E8) : Hex(0xFFFEF5);
                        itemFaces[i].rectTransform.sizeDelta = new Vector2(220, chosen ? 69 : 71);
                        itemFaces[i].rectTransform.anchoredPosition = new Vector2(112, chosen ? -36.5f : -37.5f);
                        itemArrows[i].SetActive(chosen);
                        bool trial = equipped && mouse.Trial;
                        bool showLock = locked && !equipped;
                        itemIcons[i].alpha = showLock ? .58f : 1;
                        itemStatusIcons[i].check.SetActive(equipped && !trial);
                        itemStatusIcons[i].padlock.SetActive(showLock);
                        itemStates[i].rectTransform.anchoredPosition = new Vector2(equipped && !trial || showLock ? 152 : 134, -48);
                        itemStates[i].color = trial ? WorkshopShort : equipped ? WorkshopTeal : WorkshopMuted;
                        itemStates[i].text = trial ? "시험 장착" : equipped ? "장착 중" : gear <= mouse.Owned
                            ? "보유 중" : WorkshopCredits(Tool.For(gear).Cost);
                    }
                    gearPoster.tag.text = selected == mouse.Gear ? (mouse.Trial ? "시험 장착" : "장착 중") :
                        selected <= mouse.Owned ? "보유 중" : selected == mouse.Owned + 1 ? "다음 장비" : WorkshopCategories[selected + 1];
                    gearPoster.title.text = Tool.For(selected).Name;
                    gearPoster.caption.text = WorkshopCaptions[selected + 1];
                    price.text = selected <= mouse.Owned ? "" : "가격　" + WorkshopCredits(Tool.For(selected).Cost);
                    buyOnly.text = "구매만 하고 " + name + " 유지";
                    underline.rectTransform.sizeDelta = new Vector2(buyOnly.preferredWidth, 1);
                    underline.rectTransform.anchoredPosition = new Vector2(196, -28);
                    upgradePoster.tag.text = "강화 미리보기";
                    upgradePoster.title.text = Tool.For(target).Name;
                    upgradePoster.caption.text = WorkshopCaptions[target + 1];
                    lastSelection = selection;
                }
                if (currentModel != model)
                {
                    MountWorkshopModel(upgrading ? upgradePoster.preview : gearPoster.preview, previewGear);
                    currentModel = model;
                }
                var stats = (selected, mouse.Gear, mouse.Owned, mouse.Trial, mouse.Power, mouse.Blade, mouse.Frame, W.PopulationFactor);
                if (first || stats != lastStats)
                {
                    UpdateStats(mouse, target);
                    lastStats = stats;
                }
                if (first || credit != lastCredit)
                {
                    money.text = credit.ToString("N0");
                    float numberWidth = Mathf.Max(53, money.preferredWidth + 2);
                    float walletWidth = 112 + numberWidth;
                    money.rectTransform.sizeDelta = new Vector2(numberWidth, 42);
                    money.rectTransform.anchoredPosition = new Vector2(101 + numberWidth * .5f, -21);
                    wallet.sizeDelta = new Vector2(walletWidth, 42);
                    wallet.anchoredPosition = new Vector2(973 - walletWidth * .5f, -43);
                    lastCredit = credit;
                }
                if (first || pending != lastPending)
                {
                    pendingNote.gameObject.SetActive(pending);
                    lastPending = pending;
                }
                var payment = (selected, mouse.Gear, mouse.Owned, mouse.Trial, linked, credit, pending, mouse.Power, mouse.Blade, mouse.Frame);
                if (first || payment != lastPayment)
                {
                    UpdatePayments(mouse, credit, pending, linked);
                    lastPayment = payment;
                }
                first = false;
            }

            void UpdateStats(MouseState mouse, int target)
            {
                bool compare = selected != mouse.Gear;
                comparison.text = compare ? W.ToolName(mouse) + "　→　" + Tool.For(selected).Name : "현재 장비 성능";
                float width = mouse.WidthFor(selected);
                description.text = selected is 1 or 2 ? string.Format(WorkshopDescriptions[selected + 1], width) :
                    WorkshopDescriptions[selected + 1];
                SetStat(0, mouse.WidthFor(mouse.Gear), width);
                SetStat(1, mouse.Depth, Tool.For(selected).Depth);
                SetStat(2, W.Output(mouse), W.OutputFor(mouse, selected));
                for (int i = 0; i < WorkshopUpgrades.Length; ++i)
                {
                    int level = mouse.Level(WorkshopUpgrades[i]);
                    displayedLevels[i] = level;
                    int cost = Tool.UpgradeCost(WorkshopUpgrades[i], level);
                    upgradePrices[i] = cost < 0 ? "" : WorkshopCredits(cost);
                    levels[i].text = $"{WorkshopUpgradeNames[i]}　Lv.{level}";
                    var meter = (RectTransform)meters[i][0].transform.parent;
                    meter.anchoredPosition = new Vector2(61 + levels[i].preferredWidth + 46, -73 - i * 93);
                    for (int j = 0; j < meters[i].Length; ++j)
                        meters[i][j].color = j < level ? WorkshopTeal : j == level ? Hex(0xF6BF3E) : Hex(0xDBDDCD);
                    bool max = level >= meters[i].Length;
                    effects[i].text = i switch
                    {
                        0 => UpgradeNumbers(W.OutputFor(mouse, target), W.OutputFor(mouse, target, max ? 0 : 1), "g/초", max),
                        1 => UpgradeNumbers(mouse.WidthFor(target), mouse.WidthFor(target, max ? 0 : 1), "m", max),
                        _ => UpgradeNumbers(mouse.SpeedFor(target), mouse.SpeedFor(target, max ? 0 : 1), "m/초", max)
                    };
                }
                bool complete = true;
                foreach (Order stat in WorkshopUpgrades)
                    if (mouse.Level(stat) < Tool.UpgradeLimit(stat)) complete = false;
                upgradeNote.text = complete ? "모든 강화를 마쳤습니다. 눈삽과 동력 제설기, 대형 제설차에 적용됩니다." :
                    mouse.Owned < 1 ? "눈삽을 구매한 뒤 강화할 수 있습니다. 손과 스푼에는 적용되지 않습니다." :
                    mouse.Owned < 2 ? "한 번에 한 단계씩 구매합니다. 2단계부터 동력 제설기가 필요합니다." :
                    "한 번에 한 단계씩 구매합니다. 구매한 강화는 다른 장비로 바꿔도 유지됩니다.";

                void SetStat(int i, float before, float after)
                {
                    var value = afterValues[i];
                    value.text = $"{after:0.##} {WorkshopUnits[i]}";
                    var previous = beforeValues[i];
                    previous.text = compare ? $"{before:0.##}  →" : "";
                    previous.rectTransform.anchoredPosition = new Vector2(392 - value.preferredWidth - 65, -130.5f - 49 * i);
                }
            }

            void UpdatePayments(MouseState mouse, int credit, bool pending, bool linked)
            {
                var tool = Tool.For(selected);
                bool bought = selected <= mouse.Owned;
                bool equipped = selected == mouse.Gear && !mouse.Trial;
                bool locked = selected > mouse.Owned + 1;
                int balance = credit - tool.Cost;
                bool affordable = balance >= 0;
                bool available = !pending && !locked && affordable;
                bool breaksLink = linked && selected != mouse.Gear && selected < 2;
                primaryOrder = bought ? Order.Equip : Order.BuyEquip;
                remainder.text = bought ? "" : affordable ? "구매 후 " + WorkshopCredits(balance) : WorkshopCredits(-balance) + " 부족";
                remainder.color = affordable ? WorkshopTeal : WorkshopShort;
                bool showBuyOnly = !bought && available;
                string action;
                string hint;
                if (bought)
                {
                    action = equipped ? "✓ 장착 중" : tool.Name + " 장착";
                    hint = equipped ? "현장에서 사용할 도구입니다" : "다시 장착해도 비용이 들지 않습니다";
                }
                else
                {
                    action = locked ? Tool.For(selected - 1).Name + " 보유 필요" :
                        affordable ? "구매 후 장착" : WorkshopCredits(-balance) + " 부족";
                    hint = locked ? "이전 장비부터 구매하세요" : affordable ? "" : "눈 1g을 치우면 1C를 받습니다";
                }
                bool warning = !pending && breaksLink && (bought && !equipped || available);
                if (pending) hint = "주문 응답을 기다리고 있습니다";
                else if (warning) hint = "장착하면 동료와의 연결이 해제됩니다";
                SetWorkshopButton(purchase, pending ? "구매 처리 중" : action,
                    !pending && (bought ? !equipped : available), showBuyOnly);
                note.text = hint;
                note.color = warning ? WorkshopShort : WorkshopMuted;
                bool warningAbove = showBuyOnly && warning;
                note.rectTransform.anchoredPosition = new Vector2(196, warningAbove ? -264 : -387.5f);
                note.rectTransform.sizeDelta = new Vector2(392, warningAbove ? 20 : 41);
                buyOnlyHit.gameObject.SetActive(showBuyOnly);
                for (int i = 0; i < WorkshopUpgrades.Length; ++i)
                {
                    var stat = WorkshopUpgrades[i];
                    int level = mouse.Level(stat);
                    int cost = Tool.UpgradeCost(stat, level);
                    bool max = cost < 0;
                    int neededGear = Tool.RequiredGear(level);
                    bool canBuy = !pending && !max && mouse.Owned >= neededGear && credit >= cost;
                    string label = max ? "최고 단계" : mouse.Owned < neededGear ? Tool.For(neededGear).Name + " 필요" :
                        credit < cost ? WorkshopCredits(cost - credit) + " 부족" : upgradePrices[i];
                    SetWorkshopButton(upgradeButtons[i], pending && !max ? "구매 처리 중" : label, canBuy, canBuy);
                    upgradeCosts[i].text = max || canBuy ? "" : "가격 " + upgradePrices[i];
                }
            }

            void SubmitGear(Order order)
            {
                if (game.Room == null || !game.Room.Ready || game.Room.PurchasePending) return;
                var mouse = Me;
                bool valid = order == Order.Equip ? selected <= mouse.Owned && (selected != mouse.Gear || mouse.Trial) :
                    selected == mouse.Owned + 1 && mouse.Credit(W.Grams) >= Tool.For(selected).Cost;
                if (valid) game.OrderNow(order, selected);
                refresh?.Invoke();
            }

            void SubmitUpgrade(int index)
            {
                if (game.Room == null || !game.Room.Ready || game.Room.PurchasePending) return;
                var mouse = Me;
                var order = WorkshopUpgrades[index];
                int level = mouse.Level(order);
                int cost = Tool.UpgradeCost(order, level);
                if (level == displayedLevels[index] && cost >= 0 && mouse.Owned >= Tool.RequiredGear(level) && mouse.Credit(W.Grams) >= cost)
                    game.OrderNow(order, level);
                refresh?.Invoke();
            }
        }

        static string WorkshopCredits(int value) => $"{value:N0} C";

        static string UpgradeNumbers(float current, float next, string unit, bool max) => max
            ? $"{current:0.##} {unit}　·　최대치" : $"{current:0.##} {unit}　→　{next:0.##} {unit}";

        void MountWorkshopModel(RectTransform preview, int gear)
        {
            if (workshopMount != null)
            {
                workshopMount.gameObject.SetActive(false);
                Object.Destroy(workshopMount.gameObject);
            }
            workshopMount = Full(preview, "Equipment model");
            WorkshopModel(workshopMount, gear);
        }

        (RectTransform preview, Text tag, Text title, Text caption) WorkshopPoster(RectTransform parent, int x, int width, int height)
        {
            var rim = WorkshopBox(parent, "Preview border", x, 0, width, height, Hex(0xA0C6BC), 19);
            var poster = WorkshopBox(rim.rectTransform, "Equipment poster", 1, 1, width - 2, height - 2, Hex(0xB0E3D6), 18);
            poster.gameObject.AddComponent<Mask>();
            int photoHeight = height - 94;
            var photo = WorkshopRect(poster.rectTransform, "Preview image", 0, 0, width - 2, photoHeight);
            photo.gameObject.AddComponent<RectMask2D>();
            WorkshopPaint(photo, "Mint sunburst", 0, 0, width - 2, photoHeight, WorkshopSunburst);
            var preview = Full(photo, "Drag region");
            var tag = WorkshopBox(photo, "Preview badge", 14, 14, 102, 32, Hex(0x15766F), 9);
            var tagLabel = WorkshopLabel(tag.rectTransform, "", 4, 0, 94, 32, 14, WorkshopPaper);
            var hint = Hex(0x35625F);
            WorkshopDrawIcon(photo, WorkshopIconKind.Rotate, width - 105, photoHeight - 26, 18, hint);
            WorkshopLabel(photo, "끌어서 회전", width - 83, photoHeight - 33, 72, 31, 13, hint, TextAnchor.MiddleLeft);
            var label = WorkshopBox(poster.rectTransform, "Preview caption", 0, photoHeight, width - 2, 94, Hex(0x184653));
            var title = WorkshopLabel(label.rectTransform, "", 0, 10, width - 2, 47, 25, WorkshopPaper);
            var caption = WorkshopLabel(label.rectTransform, "", 0, 52, width - 2, 30, 15, Hex(0xAEE6D9));
            return (preview, tagLabel, title, caption);
        }

        sealed class WorkshopPaymentButton
        {
            public Button Button;
            public Text Label;
            public RectTransform Coin;
            public GameObject Disabled;
        }

        WorkshopPaymentButton WorkshopButton(RectTransform parent, string name, int x, int y,
            int width, int height, int fontSize, Action click)
        {
            var holder = WorkshopRect(parent, name, x, y, width, height + 3);
            var border = WorkshopBox(holder, "Button border", 0, 0, width, height + 3, WorkshopNavy, 13);
            var face = WorkshopBox(holder, "Button face", 2, 2, width - 4, height - 4, Hex(0xEF9D27), 11);
            face.gameObject.AddComponent<Mask>();
            WorkshopPaint(face.rectTransform, "Button gradient", 0, 0, width - 4, height - 8, (mesh, r) =>
                WorkshopGradient(mesh, r, Hex(0xFFBF39), Hex(0xFFDF85)));
            var disabled = WorkshopBox(holder, "Disabled face", 2, 2, width - 4, height - 3, Hex(0xE3E5DC), 11);
            var hit = WorkshopBox(holder, "Button input", 0, 0, width, height, Color.clear);
            Bind(hit.rectTransform, click);
            var button = hit.GetComponent<Button>();
            button.targetGraphic = border;
            var colors = button.colors;
            colors.highlightedColor = Hex(0x4DAF9E);
            colors.pressedColor = Hex(0x89A8A0);
            colors.disabledColor = Hex(0xA4B2AE);
            button.colors = colors;
            var text = WorkshopLabel(hit.rectTransform, "", 3, 0, width - 6, height, fontSize, WorkshopText);
            var coin = WorkshopCoin(hit.rectTransform, 0, (height - 22) / 2, 22);
            return new WorkshopPaymentButton { Button = button, Label = text, Coin = coin, Disabled = disabled.gameObject };
        }

        static void SetWorkshopButton(WorkshopPaymentButton control, string text, bool enabled, bool coin)
        {
            if (control.Label.text == text && control.Button.interactable == enabled && control.Coin.gameObject.activeSelf == coin) return;
            control.Button.interactable = enabled;
            control.Disabled.SetActive(!enabled);
            control.Label.text = text;
            control.Label.color = enabled ? WorkshopText : Hex(0x647475);
            control.Coin.gameObject.SetActive(coin);
            var label = control.Label.rectTransform;
            label.anchoredPosition = new Vector2((label.sizeDelta.x + 6) * .5f + (coin ? 14 : 0), label.anchoredPosition.y);
            if (coin)
            {
                var rect = control.Coin;
                rect.anchoredPosition = new Vector2(label.anchoredPosition.x - control.Label.preferredWidth * .5f - 20, rect.anchoredPosition.y);
            }
        }

        RectTransform WorkshopCoin(RectTransform parent, float x, float y, float size)
        {
            var coin = WorkshopBox(parent, "Coin edge", x, y, size, size + 2, Hex(0xA56C28), size / 2);
            WorkshopBox(coin.rectTransform, "Coin rim", 0, 0, size, size, Hex(0xFFE49A), size / 2);
            WorkshopBox(coin.rectTransform, "Coin face", 2, 2, size - 4, size - 4, Hex(0xFFCB48), (size - 4) / 2);
            WorkshopLabel(coin.rectTransform, "C", 0, 0, size, size, Mathf.RoundToInt(size * .62f), Hex(0x926022));
            return coin.rectTransform;
        }

        static RectTransform WorkshopRect(Transform parent, string name, float x, float y, float w, float h) =>
            RectAt(parent, name, x + w * .5f, y + h * .5f, w, h, 0, 1);

        Image WorkshopBox(Transform parent, string name, float x, float y, float w, float h, Color tint, float radius = 0)
        {
            var image = Panel(parent, name, x + w * .5f, y + h * .5f, w, h, tint, 0, 1);
            if (radius > 0) image.pixelsPerUnitMultiplier = 23 / radius;
            else { image.sprite = null; image.type = Image.Type.Simple; }
            return image;
        }

        Text WorkshopLabel(Transform parent, string label, float x, float y, float w, float h, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var text = TextAt(parent, label, 0, 0, w, h, size, color, alignment);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0, 1);
            text.rectTransform.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
            return text;
        }

        static WorkshopArtwork WorkshopPaint(Transform parent, string name, float x, float y, float w, float h,
            Action<VertexHelper, Rect> paint)
        {
            var art = WorkshopRect(parent, name, x, y, w, h).gameObject.AddComponent<WorkshopArtwork>();
            art.raycastTarget = false;
            art.Paint = paint;
            return art;
        }

        static void WorkshopRule(Transform parent, float x, float y, float width)
        {
            WorkshopPaint(parent, "Dashed divider", x, y, width, 1, (mesh, r) =>
            {
                for (float start = 0; start < r.width; start += 5)
                {
                    float left = start / r.width;
                    float right = Mathf.Min(start + 2.5f, r.width) / r.width;
                    WorkshopQuad(mesh, r, left, 0, right, 0, right, 1, left, 1, Hex(0xD4CFBD));
                }
            });
        }

        static void WorkshopSunburst(VertexHelper mesh, Rect r)
        {
            WorkshopGradient(mesh, r, Hex(0xCBEDD9), Hex(0xA5DFD2));
            Vector2 center = new Vector2(r.center.x, r.yMin + r.height * .42f);
            float length = Mathf.Max(r.width, r.height);
            for (int i = 0; i < 11; ++i)
            {
                float angle = (10 + i * 360f / 11) * Mathf.Deg2Rad;
                float end = angle + 17 * Mathf.Deg2Rad;
                var tint = Alpha(Color.white, .22f);
                int start = mesh.currentVertCount;
                mesh.AddVert(center, tint, Vector2.zero);
                mesh.AddVert(center + length * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), tint, Vector2.zero);
                mesh.AddVert(center + length * new Vector2(Mathf.Cos(end), Mathf.Sin(end)), tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
            }
        }

        static void WorkshopGradient(VertexHelper mesh, Rect r, Color bottom, Color top)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(r.xMin, r.yMin), bottom, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, r.yMin), bottom, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, r.yMax), top, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMin, r.yMax), top, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        static void WorkshopQuad(VertexHelper mesh, Rect r, float ax, float ay, float bx, float by,
            float cx, float cy, float dx, float dy, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(Rect.NormalizedToPoint(r, new Vector2(ax, ay)), tint, Vector2.zero);
            mesh.AddVert(Rect.NormalizedToPoint(r, new Vector2(bx, by)), tint, Vector2.zero);
            mesh.AddVert(Rect.NormalizedToPoint(r, new Vector2(cx, cy)), tint, Vector2.zero);
            mesh.AddVert(Rect.NormalizedToPoint(r, new Vector2(dx, dy)), tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        static WorkshopArtwork WorkshopDrawIcon(Transform parent, WorkshopIconKind icon, float x, float y, float size, Color tint)
        {
            var art = WorkshopRect(parent, icon.ToString(), x, y, size, size).gameObject.AddComponent<WorkshopArtwork>();
            art.raycastTarget = false;
            art.color = tint;
            art.Paint = (mesh, r) =>
            {
                switch (icon)
                {
                    case WorkshopIconKind.Wrench:
                        Stroke((22, 6), (22, 9), (20, 12), (17, 14), (14, 13), (6, 22), (3, 22),
                            (1, 20), (2, 17), (10, 9), (10, 6), (12, 3), (15, 1), (18, 1), (14, 5), (18, 9), (22, 6));
                        break;
                    case WorkshopIconKind.Case:
                        Stroke((3, 8), (21, 8), (21, 21), (3, 21), (3, 8));
                        Stroke((8, 8), (8, 4), (16, 4), (16, 8));
                        Stroke((3, 13), (21, 13));
                        Stroke((12, 12), (12, 16));
                        break;
                    case WorkshopIconKind.Bolt:
                        Stroke((14, 2), (3, 14), (11, 14), (9, 22), (21, 10), (13, 10), (14, 2));
                        break;
                    case WorkshopIconKind.Width:
                        Stroke((3, 12), (21, 12));
                        Stroke((7, 8), (3, 12), (7, 16));
                        Stroke((17, 8), (21, 12), (17, 16));
                        Stroke((5, 3), (19, 3));
                        Stroke((5, 21), (19, 21));
                        break;
                    case WorkshopIconKind.Depth:
                        Stroke((12, 2), (12, 22));
                        Stroke((8, 6), (12, 2), (16, 6));
                        Stroke((8, 18), (12, 22), (16, 18));
                        Stroke((3, 5), (3, 19));
                        Stroke((21, 5), (21, 19));
                        break;
                    case WorkshopIconKind.Fast:
                        Stroke((14, 6), (20, 12), (14, 18));
                        Stroke((6, 8), (11, 8));
                        Stroke((4, 12), (12, 12));
                        Stroke((2, 16), (10, 16));
                        break;
                    case WorkshopIconKind.Close:
                        Stroke((5, 5), (19, 19));
                        Stroke((5, 19), (19, 5));
                        break;
                    case WorkshopIconKind.Check:
                        Stroke((3, 12), (9, 18), (21, 6));
                        break;
                    case WorkshopIconKind.Lock:
                        Stroke((4, 10), (20, 10), (20, 22), (4, 22), (4, 10));
                        Stroke((8, 10), (8, 6), (10, 3), (14, 3), (16, 6), (16, 10));
                        Stroke((12, 15), (12, 18));
                        break;
                    case WorkshopIconKind.Chevron:
                        Stroke((8, 3), (17, 12), (8, 21));
                        break;
                    case WorkshopIconKind.Rotate:
                        Stroke((4, 16), (6, 10), (11, 7), (17, 7), (21, 10), (21, 16), (16, 18), (11, 18));
                        Stroke((3, 19), (4, 13), (9, 17));
                        break;
                }

                void Stroke(params (float x, float y)[] path)
                {
                    for (int i = 1; i < path.Length; ++i)
                    {
                        var a = Point(path[i - 1]);
                        var b = Point(path[i]);
                        var offset = Vector2.Perpendicular((b - a).normalized) * (r.width * .045f);
                        int start = mesh.currentVertCount;
                        mesh.AddVert(a + offset, art.color, Vector2.zero);
                        mesh.AddVert(b + offset, art.color, Vector2.zero);
                        mesh.AddVert(b - offset, art.color, Vector2.zero);
                        mesh.AddVert(a - offset, art.color, Vector2.zero);
                        mesh.AddTriangle(start, start + 1, start + 2);
                        mesh.AddTriangle(start, start + 2, start + 3);
                    }
                }

                Vector2 Point((float x, float y) p) => Rect.NormalizedToPoint(r, new Vector2(p.x / 24, 1 - p.y / 24));
            };
            return art;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    sealed class WorkshopArtwork : MaskableGraphic
    {
        public Action<VertexHelper, Rect> Paint { private get; set; }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Paint?.Invoke(vertices, GetPixelAdjustedRect());
        }
    }
}
