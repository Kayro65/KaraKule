using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dead Space RIG inspired holographic translucent Inventory overlay toggled with [Tab].
/// Displays consumables [1][2][Q], Security Keycards, Mission Parts, and latest Story Log [Enter].
/// </summary>
public class RigInventoryView : MonoBehaviour
{
    public GameObject Root { get; private set; }

    private TextMeshProUGUI headerCountText;

    // Consumable slots
    private struct ConsumableSlot
    {
        public Image bg;
        public Image borderTop, borderBot, borderLft, borderRgt;
        public Image icon;
        public TextMeshProUGUI countText;
        public TextMeshProUGUI labelText;
    }
    private ConsumableSlot slotO2, slotMed, slotDecoy;

    // Keycard slots
    private struct KeycardSlot
    {
        public string cardId;
        public Color activeColor;
        public Image bg;
        public Image borderTop, borderBot, borderLft, borderRgt;
        public Image icon;
        public TextMeshProUGUI countText;
        public TextMeshProUGUI titleText;
    }
    private readonly List<KeycardSlot> keycardSlots = new List<KeycardSlot>();
    private TextMeshProUGUI keycardsHeaderCount;

    // Mission part slots
    private struct PartSlot
    {
        public string itemId;
        public string genPartId;
        public string defaultSub;
        public Image bg;
        public Image borderTop, borderBot, borderLft, borderRgt;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI subText;
    }
    private readonly List<PartSlot> partSlots = new List<PartSlot>();
    private TextMeshProUGUI partsHeaderCount;

    // Latest log row
    private TextMeshProUGUI logsHeaderCount;
    private TextMeshProUGUI logRowTitle;
    private TextMeshProUGUI logRowSub;
    private Image logPlayIcon;

    public static RigInventoryView Build(Transform uiRoot)
    {
        var hostGo = new GameObject("RigInventoryController");
        hostGo.transform.SetParent(uiRoot, false);
        var view = hostGo.AddComponent<RigInventoryView>();
        view.ConstructUI(uiRoot as RectTransform);
        return view;
    }

    public void SetVisible(bool visible)
    {
        if (Root == null) return;
        if (visible)
        {
            Root.transform.SetAsLastSibling();
            Refresh();
        }
        Root.SetActive(visible);
    }

    public void Refresh()
    {
        if (Root == null) return;

        var inv = PlayerInventory.Instance;
        var keys = FindFirstObjectByType<PlayerKeycards>();
        var pg = PowerGridSystem.Instance;

        int o2 = inv != null ? inv.PortableOxygenCount : 0;
        int med = inv != null ? inv.MedkitCount : 0;
        int decoy = inv != null ? inv.DecoyBoltCount : 0;

        UpdateConsumableSlot(slotO2, o2, Palette.CyanAccent);
        UpdateConsumableSlot(slotMed, med, Palette.HealthGreen);
        UpdateConsumableSlot(slotDecoy, decoy, Palette.CyanAccent);

        int cardsOwned = 0;
        foreach (var kc in keycardSlots)
        {
            bool owned = keys != null && keys.HasKeycard(kc.cardId);
            if (owned) cardsOwned++;
            kc.countText.text = owned ? "x1" : "x0";
            kc.countText.color = owned ? Color.white : new Color(0.55f, 0.62f, 0.68f, 0.85f);
            kc.titleText.color = owned ? Palette.TextLight : new Color(0.58f, 0.66f, 0.72f, 0.85f);
            kc.icon.color = owned ? kc.activeColor : new Color(kc.activeColor.r, kc.activeColor.g, kc.activeColor.b, 0.45f);
            kc.bg.color = owned
                ? new Color(kc.activeColor.r * 0.28f, kc.activeColor.g * 0.24f, kc.activeColor.b * 0.16f, 0.78f)
                : new Color(0.05f, 0.08f, 0.11f, 0.52f);
            Color bCol = owned
                ? new Color(kc.activeColor.r, kc.activeColor.g, kc.activeColor.b, 0.85f)
                : new Color(kc.activeColor.r, kc.activeColor.g, kc.activeColor.b, 0.28f);
            SetSlotBorders(kc.borderTop, kc.borderBot, kc.borderLft, kc.borderRgt, bCol);
        }
        if (keycardsHeaderCount != null) keycardsHeaderCount.text = $"{cardsOwned} / 3";

        int partsOwnedOrInstalled = 0;
        foreach (var ps in partSlots)
        {
            bool hasInBag = inv != null && inv.HasItem(ps.itemId);
            bool installedGen = !string.IsNullOrEmpty(ps.genPartId) && pg != null && pg.IsMainPowerOn;
            bool installedValve = ps.itemId == "BasincVanasi" && pg != null && pg.IsCoolingPressurized;
            bool acquired = hasInBag || installedGen || installedValve;

            if (acquired) partsOwnedOrInstalled++;

            if (installedGen || installedValve)
                ps.subText.text = "MONTE EDİLDİ";
            else if (hasInBag)
                ps.subText.text = "ÇANTADA";
            else
                ps.subText.text = ps.defaultSub;

            ps.titleText.color = acquired ? Palette.RigHighlight : new Color(0.65f, 0.72f, 0.78f, 0.88f);
            ps.subText.color = (installedGen || installedValve)
                ? Palette.HealthGreen
                : (hasInBag ? Palette.CyanAccent : new Color(0.45f, 0.54f, 0.62f, 0.85f));
            ps.bg.color = acquired
                ? new Color(0.08f, 0.20f, 0.26f, 0.72f)
                : new Color(0.04f, 0.075f, 0.11f, 0.56f);
            Color bCol = acquired
                ? new Color(Palette.CyanAccent.r, Palette.CyanAccent.g, Palette.CyanAccent.b, 0.65f)
                : new Color(0.28f, 0.42f, 0.52f, 0.28f);
            SetSlotBorders(ps.borderTop, ps.borderBot, ps.borderLft, ps.borderRgt, bCol);
        }
        if (partsHeaderCount != null) partsHeaderCount.text = $"{partsOwnedOrInstalled} / {partSlots.Count}";

        int uniqueTotal = cardsOwned + partsOwnedOrInstalled;
        if (headerCountText != null)
            headerCountText.text = $"{uniqueTotal} / 9 EŞYA";

        // Logs summary bar
        int logCount = inv != null ? inv.CollectedLogIds.Count : 0;
        if (logsHeaderCount != null) logsHeaderCount.text = $"{logCount} / 6";
        if (inv != null && logCount > 0)
        {
            var last = GameStoryData.GetLog(inv.CollectedLogIds[logCount - 1]);
            if (last != null)
            {
                string cleanTitle = last.title.Replace(" // ", " • ");
                logRowTitle.text = ToTitleCaseSimple(cleanTitle);
                logRowSub.text = last.author.ToUpperInvariant();
                logRowTitle.color = Palette.TextLight;
                if (logPlayIcon != null) logPlayIcon.color = Palette.CyanAccent;
                return;
            }
        }
        logRowTitle.text = "Henüz veri kaydı toplanmadı";
        logRowSub.text = "İSTASYONDA DİSKETLERİ [E] İLE OKU";
        logRowTitle.color = Palette.TextMuted;
        if (logPlayIcon != null) logPlayIcon.color = new Color(0.4f, 0.52f, 0.60f, 0.6f);
    }

    private static string ToTitleCaseSimple(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return s.Replace("KAYIT ", "Kayıt ");
    }

    private void UpdateConsumableSlot(ConsumableSlot slot, int count, Color activeAccent)
    {
        bool hasAny = count > 0;
        slot.countText.text = $"x{count}";
        slot.countText.color = hasAny ? Palette.TextLight : new Color(0.55f, 0.63f, 0.70f, 0.8f);
        slot.icon.color = hasAny ? activeAccent : new Color(0.60f, 0.68f, 0.74f, 0.55f);
        slot.labelText.color = hasAny ? Palette.RigHighlight : new Color(0.62f, 0.70f, 0.76f, 0.85f);
        slot.bg.color = hasAny
            ? new Color(0.06f, 0.16f, 0.22f, 0.75f)
            : new Color(0.04f, 0.085f, 0.125f, 0.55f);
        Color bCol = hasAny
            ? new Color(activeAccent.r, activeAccent.g, activeAccent.b, 0.72f)
            : new Color(0.32f, 0.50f, 0.62f, 0.32f);
        SetSlotBorders(slot.borderTop, slot.borderBot, slot.borderLft, slot.borderRgt, bCol);
    }

    private void ConstructUI(RectTransform uiRoot)
    {
        // Transparent non-blocking root overlay so the world stays bright & interactive
        var scrim = MakePanel("InventoryOverlay", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(0f, 0f, 0f, 0f));
        scrim.GetComponent<Image>().raycastTarget = false;
        SetAnchors(scrim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Root = scrim.gameObject;

        // Holographic RIG panel positioned to the right of Idris's shoulder silhouette (Dead Space style)
        var card = MakePanel("InventoryCard", scrim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(158, -22), new Vector2(464, 496), new Vector2(0.5f, 0.5f), new Color(0.024f, 0.072f, 0.108f, 0.86f));
        card.GetComponent<Image>().raycastTarget = false;
        AddBorders(card, new Color(0.28f, 0.68f, 0.84f, 0.48f), 1.2f, out _, out _, out _, out _);

        // Subtle vertical gradient/highlight feel at top edge
        MakeEdge("TopGlow", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -2f), Vector2.zero, new Color(0.35f, 0.82f, 0.98f, 0.65f));

        // Header
        var hdrTitle = MakeText("Title", card, "ENVANTER", 20f, new Color(0.88f, 0.94f, 0.98f, 1f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(hdrTitle.rectTransform, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(20, -44), new Vector2(0, -10));

        headerCountText = MakeText("TotalCount", card, "0 / 9 EŞYA", 11.5f, new Color(0.58f, 0.72f, 0.80f, 0.9f), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        SetAnchors(headerCountText.rectTransform, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-20, -10));

        MakeEdge("HeaderRule", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -48f), new Vector2(-20, -47f), new Color(0.32f, 0.68f, 0.82f, 0.25f));

        // --- Row 1: Consumables (1: O2, 2: Medkit, Q: Yem) ---
        slotO2 = CreateConsumableCard(card, "1", "Oksijen Tüpü", CreateO2CanisterSprite(), 20f, -58f, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            var rm = FindFirstObjectByType<ResourceManager>();
            PlayerInventory.Instance?.UseOxygenCanister(rm);
            Refresh();
        });
        slotMed = CreateConsumableCard(card, "2", "Medkit", CreateMedkitSprite(), 165f, -58f, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            var rm = FindFirstObjectByType<ResourceManager>();
            PlayerInventory.Instance?.UseMedkit(rm);
            Refresh();
        });
        slotDecoy = CreateConsumableCard(card, "Q", "Yem", CreateDecoySprite(), 310f, -58f, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameHUDController.Instance?.ShowToast("Oyun içinde [Q] tuşuyla fırlatılır.", Palette.CyanAccent);
        });

        MakeEdge("Rule1", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -169f), new Vector2(-20, -168f), new Color(0.32f, 0.68f, 0.82f, 0.16f));

        // --- Row 2: Security Keycards ---
        var kcHdr = MakeText("KcHeader", card, "GÜVENLİK KARTLARI", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.92f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(kcHdr.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(20, -193), new Vector2(0, -174));
        keycardsHeaderCount = MakeText("KcCount", card, "0 / 3", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.85f), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        SetAnchors(keycardsHeaderCount.rectTransform, new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -193), new Vector2(-20, -174));

        Sprite cardSpr = CreateKeycardSprite();
        keycardSlots.Clear();
        keycardSlots.Add(CreateKeycardTile(card, "GuvenlikKarti", "Sarı Kart", new Color32(0xE0, 0x9A, 0x36, 255), cardSpr, 20f, -198f));
        keycardSlots.Add(CreateKeycardTile(card, "MaviKart", "Mavi Kart", new Color32(0x4D, 0xA8, 0xD8, 255), cardSpr, 165f, -198f));
        keycardSlots.Add(CreateKeycardTile(card, "KirmiziKart", "Kırmızı Kart", new Color32(0xD8, 0x4A, 0x3E, 255), cardSpr, 310f, -198f));

        MakeEdge("Rule2", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -267f), new Vector2(-20, -266f), new Color(0.32f, 0.68f, 0.82f, 0.16f));

        // --- Row 3: Mission Parts (2 neat rows of 3) ---
        var ptHdr = MakeText("PartsHeader", card, "GÖREV PARÇALARI", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.92f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(ptHdr.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(20, -291), new Vector2(0, -272));
        partsHeaderCount = MakeText("PartsCount", card, "0 / 6", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.85f), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        SetAnchors(partsHeaderCount.rectTransform, new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -291), new Vector2(-20, -272));

        partSlots.Clear();
        partSlots.Add(CreatePartTile(card, "Kablo", "Kablo", "KB DEPO", "Kablo", 20f, -296f));
        partSlots.Add(CreatePartTile(card, "GucHucresi", "Güç Pili", "REVİR", "GucHucresi", 165f, -296f));
        partSlots.Add(CreatePartTile(card, "AktarmaDislisi", "Dişli", "DOĞU HANGAR", "AktarmaDislisi", 310f, -296f));

        partSlots.Add(CreatePartTile(card, "PasliAnahtar", "Revir Anahtarı", "KB DEPO", null, 20f, -338f));
        partSlots.Add(CreatePartTile(card, "BasincVanasi", "Basınç Vanası", "SOĞUTMA", null, 165f, -338f));
        partSlots.Add(CreatePartTile(card, "KapsulCipi", "Başlatma Çipi", "SOĞUTMA", null, 310f, -338f));

        MakeEdge("Rule3", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -385f), new Vector2(-20, -384f), new Color(0.32f, 0.68f, 0.82f, 0.16f));

        // --- Row 4: Logs Bar ---
        var lgHdr = MakeText("LogsHeader", card, "KAYITLAR", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.92f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(lgHdr.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(20, -408), new Vector2(0, -390));
        logsHeaderCount = MakeText("LogsCount", card, "0 / 6", 10.5f, new Color(0.56f, 0.72f, 0.80f, 0.85f), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        SetAnchors(logsHeaderCount.rectTransform, new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -408), new Vector2(-20, -390));

        var logBar = MakePanel("LogEntryBar", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -412), new Vector2(424, 46), new Vector2(0, 1), new Color(0.05f, 0.10f, 0.145f, 0.82f));
        AddBorders(logBar, new Color(0.32f, 0.62f, 0.78f, 0.35f), 1f, out _, out _, out _, out _);
        var logBtn = logBar.gameObject.AddComponent<Button>();
        logBtn.onClick.AddListener(() =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.CloseInventory(keepPaused: true);
            GameStateManager.Instance?.OpenLogArchive();
        });

        var playGo = new GameObject("PlayIcon", typeof(RectTransform), typeof(Image));
        playGo.transform.SetParent(logBar, false);
        var playRt = playGo.GetComponent<RectTransform>();
        playRt.anchorMin = new Vector2(0, 0.5f);
        playRt.anchorMax = new Vector2(0, 0.5f);
        playRt.anchoredPosition = new Vector2(16, 0);
        playRt.sizeDelta = new Vector2(10, 10);
        logPlayIcon = playGo.GetComponent<Image>();
        logPlayIcon.sprite = CreateTriangleSprite();
        logPlayIcon.color = Palette.CyanAccent;
        logPlayIcon.raycastTarget = false;

        logRowTitle = MakeText("LogRowTitle", logBar, "Henüz veri kaydı toplanmadı", 12.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        SetAnchors(logRowTitle.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(34, 0), new Vector2(-78, -5));

        logRowSub = MakeText("LogRowSub", logBar, "İSTASYONDA DİSKETLERİ [E] İLE OKU", 9.5f, new Color(0.55f, 0.68f, 0.76f, 0.9f), FontStyles.Normal, TextAlignmentOptions.TopLeft);
        SetAnchors(logRowSub.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(34, 5), new Vector2(-78, 0));

        var enterBadge = MakePanel("EnterBadge", logBar, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(56, 20), new Vector2(1, 0.5f), new Color(0.08f, 0.14f, 0.20f, 0.9f));
        AddBorders(enterBadge, new Color(0.45f, 0.66f, 0.78f, 0.45f), 1f, out _, out _, out _, out _);
        var enterTxt = MakeText("Txt", enterBadge, "ENTER", 9.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(enterTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Footer [TAB] KAPAT button
        var tabKey = MakePanel("CloseKeyBtn", card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-62, 14), new Vector2(36, 18), new Vector2(1, 0), new Color(0.06f, 0.10f, 0.14f, 0.85f));
        AddBorders(tabKey, new Color(0.45f, 0.62f, 0.74f, 0.45f), 1f, out _, out _, out _, out _);
        var tabBtn = tabKey.gameObject.AddComponent<Button>();
        tabBtn.onClick.AddListener(() =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.CloseInventory();
        });
        var tabTxt = MakeText("TabTxt", tabKey, "TAB", 9.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(tabTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var closeLbl = MakeText("CloseLbl", card, "KAPAT", 9.5f, new Color(0.58f, 0.70f, 0.78f, 0.9f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(closeLbl.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-56, 14), new Vector2(-16, 32));

        Root.SetActive(false);
    }

    private ConsumableSlot CreateConsumableCard(RectTransform parent, string hotkey, string label, Sprite iconSprite, float x, float y, System.Action onClick)
    {
        var box = MakePanel($"Slot_{hotkey}", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(134, 84), new Vector2(0, 1), new Color(0.04f, 0.085f, 0.125f, 0.55f));
        AddBorders(box, new Color(0.32f, 0.50f, 0.62f, 0.32f), 1f, out var bt, out var bb, out var bl, out var br);

        var btn = box.gameObject.AddComponent<Button>();
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.22f, 1.25f, 1.30f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var hk = MakeText("Key", box, hotkey, 10.5f, new Color(0.62f, 0.75f, 0.82f, 0.9f), FontStyles.Bold, TextAlignmentOptions.TopLeft);
        SetAnchors(hk.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -22), new Vector2(28, -5));

        var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icoGo.transform.SetParent(box, false);
        var icoRt = icoGo.GetComponent<RectTransform>();
        icoRt.anchorMin = new Vector2(0.5f, 0.5f);
        icoRt.anchorMax = new Vector2(0.5f, 0.5f);
        icoRt.anchoredPosition = new Vector2(0, 2);
        icoRt.sizeDelta = new Vector2(44, 44);
        var icoImg = icoGo.GetComponent<Image>();
        icoImg.sprite = iconSprite;
        icoImg.raycastTarget = false;

        var cnt = MakeText("Count", box, "x0", 13f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.BottomRight);
        SetAnchors(cnt.rectTransform, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(0, 6), new Vector2(-9, 26));

        var lbl = MakeText($"Lbl_{hotkey}", parent, label, 11.5f, Palette.RigHighlight, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        SetAnchors(lbl.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + 2f, y - 104f), new Vector2(x + 134f, y - 87f));

        return new ConsumableSlot
        {
            bg = box.GetComponent<Image>(),
            borderTop = bt,
            borderBot = bb,
            borderLft = bl,
            borderRgt = br,
            icon = icoImg,
            countText = cnt,
            labelText = lbl
        };
    }

    private KeycardSlot CreateKeycardTile(RectTransform parent, string cardId, string title, Color accent, Sprite cardSpr, float x, float y)
    {
        var box = MakePanel($"Keycard_{cardId}", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(134, 58), new Vector2(0, 1), new Color(0.05f, 0.08f, 0.11f, 0.52f));
        AddBorders(box, new Color(accent.r, accent.g, accent.b, 0.30f), 1f, out var bt, out var bb, out var bl, out var br);

        var icoGo = new GameObject("CardIcon", typeof(RectTransform), typeof(Image));
        icoGo.transform.SetParent(box, false);
        var icoRt = icoGo.GetComponent<RectTransform>();
        icoRt.anchorMin = new Vector2(0, 1);
        icoRt.anchorMax = new Vector2(0, 1);
        icoRt.pivot = new Vector2(0, 1);
        icoRt.anchoredPosition = new Vector2(10, -8);
        icoRt.sizeDelta = new Vector2(26, 18);
        var icoImg = icoGo.GetComponent<Image>();
        icoImg.sprite = cardSpr;
        icoImg.color = accent;
        icoImg.raycastTarget = false;

        var cnt = MakeText("Count", box, "x0", 12.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.TopRight);
        SetAnchors(cnt.rectTransform, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -26), new Vector2(-9, -7));

        var ttl = MakeText("Title", box, title, 11.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        SetAnchors(ttl.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 7), new Vector2(-8, 25));

        return new KeycardSlot
        {
            cardId = cardId,
            activeColor = accent,
            bg = box.GetComponent<Image>(),
            borderTop = bt,
            borderBot = bb,
            borderLft = bl,
            borderRgt = br,
            icon = icoImg,
            countText = cnt,
            titleText = ttl
        };
    }

    private PartSlot CreatePartTile(RectTransform parent, string itemId, string title, string defaultSub, string genPartId, float x, float y)
    {
        var box = MakePanel($"Part_{itemId}", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(134, 36), new Vector2(0, 1), new Color(0.04f, 0.075f, 0.11f, 0.56f));
        AddBorders(box, new Color(0.28f, 0.42f, 0.52f, 0.28f), 1f, out var bt, out var bb, out var bl, out var br);

        var ttl = MakeText("Title", box, title, 11f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        SetAnchors(ttl.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-6, -3));

        var sub = MakeText("Sub", box, defaultSub, 8.8f, Palette.TextMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        SetAnchors(sub.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(10, 3), new Vector2(-6, 0));

        return new PartSlot
        {
            itemId = itemId,
            genPartId = genPartId,
            defaultSub = defaultSub,
            bg = box.GetComponent<Image>(),
            borderTop = bt,
            borderBot = bb,
            borderLft = bl,
            borderRgt = br,
            titleText = ttl,
            subText = sub
        };
    }

    // --- Procedural SDF Wireframe Sprites (razor sharp at any DPI) ---
    private static float SmoothEdge(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static float SdRoundBox(Vector2 p, Vector2 b, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b + new Vector2(r, r);
        return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + Vector2.Max(q, Vector2.zero).magnitude - r;
    }

    private static float OutlineMask(float sdf, float halfThickness, float aa)
    {
        return 1f - SmoothEdge(halfThickness - aa, halfThickness + aa, Mathf.Abs(sdf));
    }

    private static Sprite MakeTexSprite(int w, int h, System.Func<Vector2, float> alphaEval)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float ny = (y / (float)(h - 1)) * 2f - 1f;
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (float)(w - 1)) * 2f - 1f;
                float a = Mathf.Clamp01(alphaEval(new Vector2(nx, ny)));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateO2CanisterSprite()
    {
        return MakeTexSprite(96, 96, p =>
        {
            float aa = 0.032f;
            float body = OutlineMask(SdRoundBox(p - new Vector2(0, -0.10f), new Vector2(0.24f, 0.44f), 0.16f), 0.032f, aa);
            float neck = OutlineMask(SdRoundBox(p - new Vector2(0, 0.44f), new Vector2(0.10f, 0.10f), 0.03f), 0.028f, aa);
            float cap = OutlineMask(SdRoundBox(p - new Vector2(0, 0.56f), new Vector2(0.13f, 0.045f), 0.02f), 0.026f, aa);
            return Mathf.Max(body, Mathf.Max(neck, cap));
        });
    }

    private static Sprite CreateMedkitSprite()
    {
        return MakeTexSprite(96, 96, p =>
        {
            float aa = 0.032f;
            float box = OutlineMask(SdRoundBox(p - new Vector2(0, -0.04f), new Vector2(0.50f, 0.34f), 0.08f), 0.032f, aa);
            float handle = OutlineMask(SdRoundBox(p - new Vector2(0, 0.36f), new Vector2(0.18f, 0.08f), 0.03f), 0.028f, aa);
            float crossH = 1f - SmoothEdge(-aa, aa, SdRoundBox(p - new Vector2(0, -0.04f), new Vector2(0.17f, 0.045f), 0.01f));
            float crossV = 1f - SmoothEdge(-aa, aa, SdRoundBox(p - new Vector2(0, -0.04f), new Vector2(0.045f, 0.17f), 0.01f));
            return Mathf.Max(Mathf.Max(box, handle), Mathf.Max(crossH, crossV));
        });
    }

    private static Sprite CreateDecoySprite()
    {
        return MakeTexSprite(96, 96, p =>
        {
            float aa = 0.032f;
            // Regular hexagon SDF
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float hexDist = Mathf.Max(q.x * 0.866025f + q.y * 0.5f, q.y) - 0.46f;
            float hexRing = OutlineMask(hexDist, 0.034f, aa);
            float dot = 1f - SmoothEdge(-aa, aa, p.magnitude - 0.13f);
            float innerRing = OutlineMask(p.magnitude - 0.24f, 0.022f, aa);
            return Mathf.Max(hexRing, Mathf.Max(dot, innerRing));
        });
    }

    private static Sprite CreateKeycardSprite()
    {
        return MakeTexSprite(96, 64, p =>
        {
            float aa = 0.042f;
            float frame = OutlineMask(SdRoundBox(p, new Vector2(0.84f, 0.72f), 0.10f), 0.05f, aa);
            float stripe = 1f - SmoothEdge(-aa, aa, SdRoundBox(p - new Vector2(0f, 0.28f), new Vector2(0.80f, 0.10f), 0.01f));
            float chip = OutlineMask(SdRoundBox(p - new Vector2(-0.42f, -0.22f), new Vector2(0.18f, 0.16f), 0.03f), 0.04f, aa);
            return Mathf.Max(frame, Mathf.Max(stripe, chip));
        });
    }

    private static Sprite CreateTriangleSprite()
    {
        return MakeTexSprite(48, 48, p =>
        {
            bool inside = p.x >= -0.45f && p.x <= 0.55f && Mathf.Abs(p.y) <= (0.55f - p.x) * 0.72f;
            return inside ? 1f : 0f;
        });
    }

    // --- UI Helpers ---
    private static RectTransform MakePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        return rt;
    }

    private static void AddBorders(RectTransform parent, Color color, float t, out Image top, out Image bot, out Image lft, out Image rgt)
    {
        top = MakeEdge("B_Top", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -t), Vector2.zero, color);
        bot = MakeEdge("B_Bot", parent, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, t), color);
        lft = MakeEdge("B_Lft", parent, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(t, 0), color);
        rgt = MakeEdge("B_Rgt", parent, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, 0), Vector2.zero, color);
    }

    private static void SetSlotBorders(Image top, Image bot, Image lft, Image rgt, Color c)
    {
        if (top != null) top.color = c;
        if (bot != null) bot.color = c;
        if (lft != null) lft.color = c;
        if (rgt != null) rgt.color = c;
    }

    private static Image MakeEdge(string name, Transform parent, Vector2 min, Vector2 max, Vector2 oMin, Vector2 oMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        SetAnchors(rt, min, max, oMin, oMax);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
    }
}
