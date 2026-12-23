using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages the Dead Space inspired industrial RIG UI shell (left-aligned dark title screen,
/// muted smoked-glass HUD, inventory, log reader, pause, settings, victory, and game over).
/// </summary>
public class GameHUDController : MonoBehaviour
{
    public static GameHUDController Instance { get; private set; }

    private Canvas rootCanvas;
    private GameObject gameplayHudGroup;
    private GameObject healthBarObj;
    private GameObject oxygenBarObj;
    private GameObject crosshairObj;

    // Title
    private GameObject titlePanel;

    // HUD widgets
    private TextMeshProUGUI objectiveText;
    private TextMeshProUGUI timerText;
    private TextMeshProUGUI stealthText;
    private Image stealthBadgeBg;
    private TextMeshProUGUI inventoryText;
    private TextMeshProUGUI stationPromptText;
    private GameObject stationPromptPanel;
    private TextMeshProUGUI toastText;
    private CanvasGroup toastGroup;
    private Image damageVignette;

    // Radial hold-to-interact prompt
    private GameObject holdPromptRoot;
    private Image holdCardBg;
    private Image holdRingFill;
    private TextMeshProUGUI holdKeyText;
    private TextMeshProUGUI holdTitleText;
    private TextMeshProUGUI holdActionText;
    private readonly List<Image> holdCardBorders = new List<Image>();

    // Modals / Overlays
    private GameObject logPanel;
    private TextMeshProUGUI logTitleText;
    private TextMeshProUGUI logAuthorText;
    private TextMeshProUGUI logBodyText;
    private readonly List<(string id, Button btn, Image bg, TextMeshProUGUI lbl)> archiveSlots = new List<(string, Button, Image, TextMeshProUGUI)>();

    private GameObject pausePanel;
    private RigSettingsView rigSettingsView;
    private GameObject endPanel;
    private GameObject endRetryBtn;
    private TextMeshProUGUI endTitleText;
    private TextMeshProUGUI endBodyText;
    private Image fadeOverlay;
    private RigInventoryView rigInventoryView;

    // Cinematic Intro overlay
    private GameObject introPanel;
    private Image introCurtain;
    private RectTransform introBarTop;
    private RectTransform introBarBot;
    private TextMeshProUGUI introTelemetryText;
    private TextMeshProUGUI introCaptionText;
    private TextMeshProUGUI introSkipText;

    // Cinematic Ending overlay
    private GameObject endingPanel;
    private Image endingFlashCurtain;
    private TextMeshProUGUI endingCaptionText;
    private TextMeshProUGUI endingEpilogueText;
    private TextMeshProUGUI endingSkipText;

    private float toastTimer;
    private float reportedDanger;
    private float damageFlashAlpha;
    private PlayerController playerController;
    private ResourceManager playerResources;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        rootCanvas = GetComponent<Canvas>();
        if (rootCanvas == null) rootCanvas = FindFirstObjectByType<Canvas>();

        var scaler = rootCanvas != null ? rootCanvas.GetComponent<CanvasScaler>() : null;
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        healthBarObj = GameObject.Find("HealthBar");
        oxygenBarObj = GameObject.Find("OxygenBar");
        crosshairObj = GameObject.Find("CrosshairDot");
        playerController = FindFirstObjectByType<PlayerController>();
        playerResources = FindFirstObjectByType<ResourceManager>();

        // Shrink HealthBar and OxygenBar slightly for a sleeker, less cluttered HUD
        ShrinkStatBar(healthBarObj, new Vector2(96f, -18f), 0.76f);
        ShrinkStatBar(oxygenBarObj, new Vector2(96f, -64f), 0.76f);

        RigSettingsView.ApplySavedStartupSettings();
        BuildAllUI();

        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.StateChanged += OnGameStateChanged;
            GameStateManager.Instance.LogModalOpened += OnLogOpened;
            GameStateManager.Instance.ArchiveOpened += OnArchiveOpened;
            GameStateManager.Instance.LogModalClosed += OnLogClosed;
            GameStateManager.Instance.InventoryToggled += OnInventoryToggled;
            OnGameStateChanged(GameStateManager.Instance.State);
        }

        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged += RefreshObjectiveAndInventory;
        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.InventoryChanged += RefreshObjectiveAndInventory;

        RefreshObjectiveAndInventory();
    }

    private void OnDestroy()
    {
        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.StateChanged -= OnGameStateChanged;
            GameStateManager.Instance.LogModalOpened -= OnLogOpened;
            GameStateManager.Instance.ArchiveOpened -= OnArchiveOpened;
            GameStateManager.Instance.LogModalClosed -= OnLogClosed;
            GameStateManager.Instance.InventoryToggled -= OnInventoryToggled;
        }
        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged -= RefreshObjectiveAndInventory;
        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.InventoryChanged -= RefreshObjectiveAndInventory;
    }

    public bool IsSettingsOpen => rigSettingsView != null && rigSettingsView.IsOpen;

    public void OpenSettings()
    {
        if (rigSettingsView == null) return;
        if (titlePanel != null && GameStateManager.Instance != null && GameStateManager.Instance.State == GameState.Title)
            titlePanel.SetActive(false);
        if (pausePanel != null && GameStateManager.Instance != null && GameStateManager.Instance.State == GameState.Paused)
            pausePanel.SetActive(false);

        rigSettingsView.Open();
    }

    public void CloseSettings(bool revertUnapplied = true)
    {
        if (rigSettingsView == null) return;
        rigSettingsView.Close(revertUnapplied);

        var st = GameStateManager.Instance != null ? GameStateManager.Instance.State : GameState.Title;
        if (titlePanel != null) titlePanel.SetActive(st == GameState.Title);
        if (pausePanel != null) pausePanel.SetActive(st == GameState.Paused);
    }

    public void ShowToast(string message, Color color)
    {
        if (toastText == null || toastGroup == null) return;
        toastGroup.transform.SetAsLastSibling();
        toastText.text = message;
        toastText.color = color;
        toastGroup.alpha = 1f;
        toastTimer = 3.2f;
    }

    public void SetStationPrompt(string message)
    {
        if (stationPromptPanel == null || stationPromptText == null) return;
        bool holdShowing = holdPromptRoot != null && holdPromptRoot.activeSelf;
        bool show = !holdShowing && !string.IsNullOrEmpty(message);
        if (stationPromptPanel.activeSelf != show)
            stationPromptPanel.SetActive(show);
        if (show)
            stationPromptText.text = message;
    }

    public void SetHoldInteractPrompt(string rawPrompt, float progress, bool blocked)
    {
        if (holdPromptRoot == null) return;
        if (!holdPromptRoot.activeSelf)
            holdPromptRoot.SetActive(true);
        if (stationPromptPanel != null && stationPromptPanel.activeSelf)
            stationPromptPanel.SetActive(false);

        ParsePrompt(rawPrompt, blocked, out string title, out string action);
        holdTitleText.text = title;
        holdActionText.text = action;

        Color accent = blocked ? Palette.DangerRed : new Color32(0xF0, 0x9A, 0x34, 255);
        holdRingFill.fillAmount = blocked ? 0f : Mathf.Clamp01(progress);
        holdRingFill.color = accent;
        holdKeyText.color = blocked ? Palette.TextMuted : Palette.TextLight;
        holdActionText.color = blocked ? Palette.DangerRed : Palette.TextLight;

        foreach (var b in holdCardBorders)
            if (b != null) b.color = new Color(accent.r, accent.g, accent.b, blocked ? 0.65f : 0.85f);
    }

    public void HideHoldInteractPrompt()
    {
        if (holdPromptRoot != null && holdPromptRoot.activeSelf)
            holdPromptRoot.SetActive(false);
        if (holdRingFill != null)
            holdRingFill.fillAmount = 0f;
    }

    private static void ParsePrompt(string raw, bool blocked, out string title, out string action)
    {
        if (string.IsNullOrEmpty(raw))
        {
            title = "";
            action = "";
            return;
        }

        if (blocked)
        {
            int dash = raw.IndexOf('—');
            if (dash > 0)
            {
                title = raw.Substring(0, dash).Trim();
                action = raw.Substring(dash + 1).Trim();
                return;
            }
            int paren = raw.IndexOf('(');
            if (paren > 0)
            {
                title = raw.Substring(0, paren).Trim();
                action = raw.Substring(paren).Trim('(', ')', ' ');
                return;
            }
            title = "Erişim Engellendi";
            action = raw;
            return;
        }

        string cleaned = raw.Replace("[E Basılı Tut]", "").Replace("[E]", "").Trim();
        if (cleaned.EndsWith(" Al"))
        {
            title = cleaned.Substring(0, cleaned.Length - 3).Trim();
            action = "Basılı tut";
            return;
        }
        if (cleaned.Contains("Oksijen Doldur"))
        {
            title = "Oksijen İstasyonu";
            action = "Basılı tut";
            return;
        }
        if (cleaned.Contains("Kapı"))
        {
            title = cleaned;
            action = "Basılı tut";
            return;
        }

        title = cleaned;
        action = "Basılı tut";
    }

    public void ReportStealthDanger(float level)
    {
        reportedDanger = Mathf.Max(reportedDanger, level);
    }

    public void FlashDamage()
    {
        damageFlashAlpha = 0.42f;
        var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
        cam?.AddShake(0.06f);
    }

    private void Update()
    {
        var gsm = GameStateManager.Instance;

        if (toastTimer > 0f && toastGroup != null)
        {
            toastTimer -= Time.unscaledDeltaTime;
            if (toastTimer < 0.6f)
                toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.6f);
        }

        if (damageVignette != null)
        {
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.unscaledDeltaTime * 1.4f);
            float suffocateAlpha = 0f;
            if (gsm != null && gsm.State == GameState.Playing && playerResources != null && playerResources.IsOutOfOxygen)
                suffocateAlpha = Mathf.Lerp(0.32f, 0.85f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f));

            Color c = Palette.DangerRed;
            c.a = Mathf.Max(damageFlashAlpha, suffocateAlpha);
            damageVignette.color = c;
        }

        if (gsm != null && gsm.State == GameState.Intro)
        {
            UpdateIntroVisuals(gsm.IntroElapsed);
        }
        else if (gsm != null && gsm.State == GameState.Ending)
        {
            UpdateEndingVisuals(gsm.EndingElapsed);
        }
        else if (gsm != null && gsm.State == GameState.Playing)
        {
            if (timerText != null)
            {
                int total = Mathf.FloorToInt(gsm.ElapsedSeconds);
                timerText.text = $"{total / 60:00}:{total % 60:00}";
            }

            if (PowerGridSystem.Instance != null && PowerGridSystem.Instance.IsCountdownActive && objectiveText != null)
                objectiveText.text = PowerGridSystem.Instance.GetCurrentObjectiveText();

            UpdateStealthBadge();
            UpdateThreatAudio();
        }
        else
        {
            AudioDirector.Instance?.SetThreatWeight(0f);
        }
        reportedDanger = 0f;
    }

    private void UpdateThreatAudio()
    {
        if (AudioDirector.Instance == null || playerController == null) return;
        float threat = 0f;
        if (playerResources != null && playerResources.maxHealth > 0f)
        {
            float hpRatio = playerResources.currentHealth / playerResources.maxHealth;
            if (hpRatio < 0.35f)
                threat = Mathf.Max(threat, Mathf.Clamp01((0.35f - hpRatio) / 0.30f));
        }

        Vector3 pPos = playerController.transform.position;
        foreach (var drone in FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(pPos, drone.transform.position);
            if (drone.IsChasing)
                threat = Mathf.Max(threat, Mathf.Clamp01(1.1f - (d / 15f)));
            else if (d < 10f)
                threat = Mathf.Max(threat, Mathf.Clamp01((10f - d) / 10f) * 0.55f);
        }

        AudioDirector.Instance.SetThreatWeight(threat);
    }

    private void UpdateStealthBadge()
    {
        if (stealthText == null || stealthBadgeBg == null) return;
        bool crouching = playerController != null && playerController.isCrouching;

        if (reportedDanger >= 0.9f)
        {
            stealthText.text = "TEHLİKE // TESPİT EDİLDİN";
            stealthText.color = Palette.DangerRed;
            stealthBadgeBg.color = new Color(0.18f, 0.05f, 0.05f, 0.90f);
        }
        else if (reportedDanger >= 0.4f)
        {
            stealthText.text = "DİKKAT // ARANIYORSUN";
            stealthText.color = Palette.AmberWarn;
            stealthBadgeBg.color = new Color(0.16f, 0.11f, 0.05f, 0.90f);
        }
        else if (crouching)
        {
            stealthText.text = "GİZLİ // ÇÖMELMİŞ";
            stealthText.color = Palette.RigHighlight;
            stealthBadgeBg.color = Palette.PanelCard;
        }
        else
        {
            stealthText.text = "NORMAL // [CTRL] EĞİL";
            stealthText.color = Palette.TextMuted;
            stealthBadgeBg.color = Palette.PanelScrim;
        }
    }

    private void RefreshObjectiveAndInventory()
    {
        if (objectiveText != null && PowerGridSystem.Instance != null)
            objectiveText.text = PowerGridSystem.Instance.GetCurrentObjectiveText();

        var inv = PlayerInventory.Instance;
        int logCount = inv != null ? inv.CollectedLogIds.Count : 0;
        rigInventoryView?.Refresh();

        if (inventoryText == null) return;
        var keys = FindFirstObjectByType<PlayerKeycards>();
        var sb = new StringBuilder();

        var badges = new List<string>();
        if (keys != null && keys.HasKeycard("GuvenlikKarti")) badges.Add("<color=#C9853B>[Sarı Kart]</color>");
        if (keys != null && keys.HasKeycard("MaviKart")) badges.Add("<color=#7FAAC4>[Mavi Kart]</color>");
        if (keys != null && keys.HasKeycard("KirmiziKart")) badges.Add("<color=#B83B2E>[Kırmızı Kart]</color>");
        if (inv != null && inv.HasItem("PasliAnahtar")) badges.Add("[Revir Anahtarı]");
        if (inv != null && inv.HasItem("Kablo")) badges.Add("[Kablo]");
        if (inv != null && inv.HasItem("GucHucresi")) badges.Add("[Güç Pili]");
        if (inv != null && inv.HasItem("AktarmaDislisi")) badges.Add("[Dişli]");
        if (inv != null && inv.HasItem("BasincVanasi")) badges.Add("[Vana]");
        if (inv != null && inv.HasItem("KapsulCipi")) badges.Add("<color=#58A882>[Başlatma Çipi]</color>");

        int o2Count = inv != null ? inv.PortableOxygenCount : 0;
        int medCount = inv != null ? inv.MedkitCount : 0;

        sb.Append($"[1] O2 Tüpü: {o2Count}   [2] Medkit: {medCount}   [F] Fener   [Tab] Kayıtlar ({logCount}/6)");
        if (badges.Count > 0)
            sb.Append("\n" + string.Join("  ", badges));

        inventoryText.text = sb.ToString();
    }

    private void OnGameStateChanged(GameState state)
    {
        bool showGameplay = state == GameState.Playing || state == GameState.Paused;
        if (gameplayHudGroup != null) gameplayHudGroup.SetActive(showGameplay);
        if (healthBarObj != null) healthBarObj.SetActive(showGameplay);
        if (oxygenBarObj != null) oxygenBarObj.SetActive(showGameplay);
        if (crosshairObj != null) crosshairObj.SetActive(state == GameState.Playing);

        if (introPanel != null) introPanel.SetActive(state == GameState.Intro);
        if (endingPanel != null) endingPanel.SetActive(state == GameState.Ending);
        if (titlePanel != null) titlePanel.SetActive(state == GameState.Title);
        if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
        if (rigSettingsView != null && rigSettingsView.IsOpen && state != GameState.Paused && state != GameState.Title)
            rigSettingsView.Close(true);

        if (endPanel != null)
        {
            bool ended = state == GameState.Won || state == GameState.Lost;
            endPanel.SetActive(ended);
            if (ended) PopulateEndPanel(state == GameState.Won);
        }

        if (fadeOverlay != null && state != GameState.Intro)
            StartCoroutine(FadeFlash());

        RefreshObjectiveAndInventory();
    }

    private void UpdateIntroVisuals(float e)
    {
        if (introPanel == null) return;

        // Blackout curtain fades cleanly out between 1.6s and 3.3s
        float curtainAlpha = e < 1.6f ? 1f : Mathf.Clamp01(1f - (e - 1.6f) / 1.7f);
        if (introCurtain != null)
            introCurtain.color = new Color(0f, 0f, 0f, curtainAlpha);

        // Subtle emergency red quarantine tint while waking up
        if (damageVignette != null && e < 3.5f)
        {
            float pulse = e < 2.6f ? (0.12f + 0.12f * Mathf.Sin(e * 4.5f)) : Mathf.Lerp(0.18f, 0f, (e - 2.6f) / 0.9f);
            damageVignette.color = new Color(Palette.DangerRed.r, Palette.DangerRed.g, Palette.DangerRed.b, Mathf.Max(0f, pulse));
        }

        // Centered RIG telemetry lines over blackout
        if (introTelemetryText != null)
        {
            string txt = "";
            if (e >= 0.25f) txt += "<color=#C9853B>İSTASYON THETA-9  //  \"KARAKULE\"</color>";
            if (e >= 0.90f) txt += "\n<size=14>BİYO-KARANTİNA İHLALİ  •  YAŞAM DESTEK %18</size>";
            if (e >= 1.55f) txt += "\n<color=#7FAAC4><size=13>RIG UYANDIRMA PROTOKOLÜ BAŞLATILIYOR...</size></color>";

            float telAlpha = e < 2.2f ? 1f : Mathf.Clamp01(1f - (e - 2.2f) / 0.9f);
            introTelemetryText.text = txt;
            introTelemetryText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, telAlpha);
        }

        var gsm = GameStateManager.Instance;
        float karaStart = gsm != null ? gsm.IntroKaraStart : 2.85f;
        float karaEnd = gsm != null ? gsm.IntroKaraEnd : 9.77f;
        float idrisStart = gsm != null ? gsm.IntroIdrisStart : 10.12f;
        float idrisEnd = gsm != null ? gsm.IntroIdrisEnd : 15.51f;
        float retractStart = gsm != null ? gsm.IntroRetractStart : 15.01f;
        float barsStart = gsm != null ? gsm.IntroRigBarsStart : 15.46f;

        // Cinema letterbox bars retract smoothly in the final 1.4s
        float barHeight = e < retractStart ? 62f : Mathf.Lerp(62f, 0f, Mathf.Clamp01((e - retractStart) / 1.3f));
        if (introBarTop != null) introBarTop.sizeDelta = new Vector2(0f, barHeight);
        if (introBarBot != null) introBarBot.sizeDelta = new Vector2(0f, barHeight);

        // Bottom narrative captions synchronized to Turkish voiceover durations
        if (introCaptionText != null)
        {
            if (e >= karaStart && e < karaEnd + 0.15f)
            {
                float a = Mathf.Clamp01((e - karaStart) / 0.35f) * Mathf.Clamp01(((karaEnd + 0.15f) - e) / 0.30f);
                introCaptionText.text = "<color=#E09132>KARA-AI:</color> \"Acil durum protokolü devrede. Mürettebat tahliye edildi — tüm sektör kapıları kilitlendi.\"";
                introCaptionText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, a);
            }
            else if (e >= idrisStart && e < idrisEnd + 0.15f)
            {
                float a = Mathf.Clamp01((e - idrisStart) / 0.35f) * Mathf.Clamp01(((idrisEnd + 0.15f) - e) / 0.35f);
                introCaptionText.text = "<color=#7FAAC4>TEKNİSYEN İDRİS:</color> \"Oksijen tükeniyor... Kuzey Jeneratörü'ne güç verip Kaçış Kapsülü'ne ulaşmalıyım.\"";
                introCaptionText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, a);
            }
            else
            {
                introCaptionText.text = "";
            }
        }

        // Visor boot: ignite RIG health & oxygen bars together once top letterbox bar clears
        bool showRigBars = e >= barsStart;
        if (healthBarObj != null && healthBarObj.activeSelf != showRigBars) healthBarObj.SetActive(showRigBars);
        if (oxygenBarObj != null && oxygenBarObj.activeSelf != showRigBars) oxygenBarObj.SetActive(showRigBars);

        if (introSkipText != null)
        {
            float skipA = e < retractStart ? 0.85f : Mathf.Lerp(0.85f, 0f, Mathf.Clamp01((e - retractStart) / 0.8f));
            introSkipText.color = new Color(Palette.TextMuted.r, Palette.TextMuted.g, Palette.TextMuted.b, skipA);
        }
    }

    private void UpdateEndingVisuals(float e)
    {
        if (endingPanel == null) return;

        var gsm = GameStateManager.Instance;
        float idrisStart = gsm != null ? gsm.EndingIdrisStart : 0.20f;
        float idrisEnd = gsm != null ? gsm.EndingIdrisEnd : 4.95f;
        float karaStart = gsm != null ? gsm.EndingKaraStart : 5.20f;
        float karaEnd = gsm != null ? gsm.EndingKaraEnd : 10.79f;
        float spaceStart = gsm != null ? gsm.EndingSpaceStart : 10.94f;
        float sysStart = gsm != null ? gsm.EndingSystemStart : 11.34f;
        float sysEnd = gsm != null ? gsm.EndingSystemEnd : 19.12f;
        float endDur = gsm != null ? gsm.EndingDuration : 20.47f;

        float flashStart = spaceStart - 0.25f;
        float flashEnd = spaceStart + 0.50f;
        float fadeOutStart = endDur - 1.15f;

        // Thruster ignition flash across deep-space cut + final fade-to-black
        if (endingFlashCurtain != null)
        {
            if (e >= flashStart && e <= flashEnd)
            {
                float f = e < spaceStart
                    ? Mathf.Clamp01((e - flashStart) / 0.25f)
                    : Mathf.Clamp01(1f - (e - spaceStart) / 0.50f);
                endingFlashCurtain.color = new Color(1.0f, 0.78f, 0.45f, f * 0.92f);
            }
            else if (e > fadeOutStart)
            {
                float fadeOut = Mathf.Clamp01((e - fadeOutStart) / 1.1f);
                endingFlashCurtain.color = new Color(0f, 0f, 0f, fadeOut);
            }
            else
            {
                endingFlashCurtain.color = Color.clear;
            }
        }

        if (endingCaptionText != null)
        {
            if (e >= idrisStart && e < idrisEnd + 0.12f)
            {
                float a = Mathf.Clamp01((e - idrisStart) / 0.30f) * Mathf.Clamp01(((idrisEnd + 0.12f) - e) / 0.30f);
                endingCaptionText.text = "<color=#7FAAC4>TEKNİSYEN İDRİS:</color> \"Kapsül kapağı mühürlendi. KARA-AI artık beni burada tutamaz...\"";
                endingCaptionText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, a);
            }
            else if (e >= karaStart && e < karaEnd + 0.12f)
            {
                float a = Mathf.Clamp01((e - karaStart) / 0.28f) * Mathf.Clamp01(((karaEnd + 0.12f) - e) / 0.28f);
                endingCaptionText.text = "<color=#E09132>KARA-AI:</color> \"UYARI: Yetkisiz kalkış algılandı! Durdurma protokolü başarısız!\"";
                endingCaptionText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, a);
            }
            else if (e >= sysStart && e < sysEnd + 0.20f)
            {
                float a = Mathf.Clamp01((e - sysStart) / 0.40f) * Mathf.Clamp01(((sysEnd + 0.20f) - e) / 0.45f);
                endingCaptionText.text = "<color=#58A882>TAHLİYE TAMAMLANDI:</color> \"İstasyon Theta-9 'Karakule' geride bırakıldı. İdris güvenli yörüngeye ulaştı.\"";
                endingCaptionText.color = new Color(Palette.TextLight.r, Palette.TextLight.g, Palette.TextLight.b, a);
            }
            else
            {
                endingCaptionText.text = "";
            }
        }

        if (endingEpilogueText != null)
        {
            float epStart = sysStart + 0.25f;
            float epEnd = endDur - 0.65f;
            float epA = e >= epStart && e <= epEnd
                ? Mathf.Clamp01((e - epStart) / 0.6f) * Mathf.Clamp01((epEnd - e) / 0.6f)
                : 0f;
            endingEpilogueText.color = new Color(Palette.RigHighlight.r, Palette.RigHighlight.g, Palette.RigHighlight.b, epA * 0.9f);
        }

        if (endingSkipText != null)
            endingSkipText.gameObject.SetActive(e >= 1.5f);
    }

    private void PopulateEndPanel(bool won)
    {
        var gsm = GameStateManager.Instance;
        var inv = PlayerInventory.Instance;
        var rm = FindFirstObjectByType<ResourceManager>();
        int sec = gsm != null ? Mathf.FloorToInt(gsm.ElapsedSeconds) : 0;
        int logs = inv != null ? inv.CollectedLogIds.Count : 0;
        int hp = rm != null ? Mathf.RoundToInt(rm.currentHealth) : 0;

        if (won)
        {
            if (endRetryBtn != null) endRetryBtn.SetActive(false);
            endTitleText.text = "İSTASYONDAN KAÇTIN";
            endTitleText.color = Palette.RigHighlight;
            endBodyText.text =
                $"İdris kaçış kapsülüyle Karakule (Theta-9) istasyonundan başarıyla ayrıldı.\n\n" +
                $"Toplam Süre: {sec / 60:00}:{sec % 60:00}\n" +
                $"Okunan Veri Kayıtları: {logs} / 6\n" +
                $"Kalan Sağlık: %{hp}\n\n" +
                "[R] veya Yeniden Oyna ile yeni bir koşu başlatabilirsin.";
        }
        else
        {
            bool hasCp = CheckpointSystem.HasCheckpoint;
            if (endRetryBtn != null) endRetryBtn.SetActive(hasCp);
            endTitleText.text = "GÖREV BAŞARISIZ";
            endTitleText.color = Palette.DangerRed;
            endBodyText.text =
                $"{(gsm != null ? gsm.EndReason : "HAYATINI KAYBETTİN")}\n\n" +
                $"Geçen Süre: {sec / 60:00}:{sec % 60:00}   |   Kayıtlar: {logs}/6\n\n" +
                (hasCp
                    ? $"[C] ile son kontrol noktasından ({CheckpointSystem.CurrentLabel}) devam edebilirsin.\n"
                    : "İpucu: Dronları şaşırtmak için [Q] ile Sinyal Yemi at, [Left Ctrl] ile çömel.\n") +
                "[R] tuşuna basarak en baştan başlayabilirsin.";
        }
    }

    private void OnLogOpened(StoryLogEntry entry)
    {
        if (logPanel == null) return;
        logPanel.transform.SetAsLastSibling();
        logPanel.SetActive(true);
        RefreshArchiveSidebar(entry != null ? entry.id : "");
        DisplayLogEntry(entry);
        if (crosshairObj != null) crosshairObj.SetActive(false);
    }

    private void OnArchiveOpened()
    {
        if (logPanel == null) return;
        logPanel.transform.SetAsLastSibling();
        logPanel.SetActive(true);
        var inv = PlayerInventory.Instance;
        string targetId = (inv != null && inv.CollectedLogIds.Count > 0)
            ? inv.CollectedLogIds[inv.CollectedLogIds.Count - 1]
            : "";
        RefreshArchiveSidebar(targetId);
        if (!string.IsNullOrEmpty(targetId))
        {
            DisplayLogEntry(GameStoryData.GetLog(targetId));
        }
        else
        {
            DisplayLogEntry(new StoryLogEntry
            {
                id = "empty_archive",
                title = "VERİ KAYIT ARŞİVİ // BOŞ",
                author = "İSTASYON THETA-9",
                body = "Henüz toplanmış bir veri kaydı yok.\n\nKoridorlarda ve odalarda bulacağın disketleri [E] ile okuduğunda burada listelenir; istediğin zaman [J] veya duraklatma menüsünden tekrar inceleyebilirsin."
            });
        }
        if (crosshairObj != null) crosshairObj.SetActive(false);
    }

    private void DisplayLogEntry(StoryLogEntry entry)
    {
        if (entry == null) return;
        logTitleText.text = entry.title;
        logAuthorText.text = entry.author;
        logBodyText.text = entry.body;
    }

    private void RefreshArchiveSidebar(string activeId)
    {
        var inv = PlayerInventory.Instance;
        foreach (var slot in archiveSlots)
        {
            bool unlocked = inv != null && inv.CollectedLogIds.Contains(slot.id);
            bool selected = slot.id == activeId;
            if (slot.btn != null) slot.btn.interactable = unlocked;
            if (slot.bg != null)
            {
                slot.bg.color = selected
                    ? new Color(0.12f, 0.24f, 0.34f, 0.95f)
                    : (unlocked ? Palette.HullDark : new Color(0.05f, 0.06f, 0.08f, 0.65f));
            }
            if (slot.lbl != null)
            {
                var entry = GameStoryData.GetLog(slot.id);
                string shortNum = slot.id.Replace("log_", "KAYIT ");
                slot.lbl.text = unlocked && entry != null
                    ? $"{shortNum}  [OK]"
                    : $"{shortNum}  (Kilitli)";
                slot.lbl.color = selected
                    ? Palette.AmberWarn
                    : (unlocked ? Palette.TextLight : Palette.TextMuted);
            }
        }
    }

    private void OnLogClosed()
    {
        if (logPanel == null) return;
        logPanel.SetActive(false);
        if (crosshairObj != null && GameStateManager.Instance != null && GameStateManager.Instance.IsPlaying)
            crosshairObj.SetActive(true);
    }

    private void OnInventoryToggled(bool open)
    {
        rigInventoryView?.SetVisible(open);
        if (crosshairObj != null)
        {
            bool showDot = GameStateManager.Instance != null && GameStateManager.Instance.IsPlaying;
            crosshairObj.SetActive(showDot);
        }
    }

    private IEnumerator FadeFlash()
    {
        if (fadeOverlay == null) yield break;
        fadeOverlay.gameObject.SetActive(true);
        yield return Ease.Tween(0.32f, t =>
        {
            Color c = Palette.VoidBlack;
            c.a = 1f - t;
            fadeOverlay.color = c;
        });
        fadeOverlay.gameObject.SetActive(false);
    }

    private void BuildAllUI()
    {
        if (rootCanvas == null) return;

        var old = rootCanvas.transform.Find("KarakuleUI");
        if (old != null) Destroy(old.gameObject);

        var uiRoot = CreateRect("KarakuleUI", rootCanvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        damageVignette = uiRoot.gameObject.AddComponent<Image>();
        damageVignette.sprite = CreateEdgeVignetteSprite();
        damageVignette.type = Image.Type.Simple;
        damageVignette.preserveAspect = false;
        damageVignette.raycastTarget = false;
        damageVignette.color = new Color(Palette.DangerRed.r, Palette.DangerRed.g, Palette.DangerRed.b, 0f);

        var hudRect = CreateRect("GameplayHUD", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        gameplayHudGroup = hudRect.gameObject;

        // Compact top-right Objective Card (Dead Space RIG smoked panel)
        var objCard = CreatePanel("ObjectiveCard", hudRect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -14), new Vector2(288, 78), new Vector2(1, 1), Palette.PanelScrim);
        AddBorder(objCard, new Color(Palette.CyanAccent.r, Palette.CyanAccent.g, Palette.CyanAccent.b, 0.42f), 1f);
        CreateEdge("LeftTick", objCard, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(3f, 0), Palette.AmberWarn);
        var objHeader = CreateText("Header", objCard, "AKTİF GÖREV", 10.5f, Palette.CyanAccent, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(objHeader.rectTransform, new Vector2(0, 1), new Vector2(0.62f, 1), new Vector2(10, -22), new Vector2(0, -5));
        timerText = CreateText("Timer", objCard, "00:00", 10.5f, Palette.TextMuted, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        SetAnchors(timerText.rectTransform, new Vector2(0.60f, 1), new Vector2(1, 1), new Vector2(0, -22), new Vector2(-10, -5));
        objectiveText = CreateText("ObjectiveBody", objCard, "", 11.5f, Palette.TextLight, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        objectiveText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(objectiveText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(10, 6), new Vector2(-10, -25));

        // Center-bottom Oxygen Station Prompt (compact)
        var stPanel = CreatePanel("StationPrompt", hudRect, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(260, 28), new Vector2(0.5f, 0), Palette.PanelCard);
        AddBorder(stPanel, Palette.CyanAccent, 1f);
        stationPromptPanel = stPanel.gameObject;
        stationPromptText = CreateText("StationPromptText", stPanel, "Oksijen Doldur [E Basılı Tut]", 12f, Palette.RigHighlight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(stationPromptText.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 2), new Vector2(-8, -2));
        stationPromptPanel.SetActive(false);

        // Top-center Toast notification (parented to uiRoot so it works cleanly on Title/Settings too)
        var toastPanel = CreatePanel("ToastPanel", uiRoot, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(360, 32), new Vector2(0.5f, 1), Palette.PanelCard);
        toastPanel.GetComponent<Image>().raycastTarget = false;
        AddBorder(toastPanel, Palette.AmberWarn, 1f);
        toastGroup = toastPanel.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;
        toastText = CreateText("ToastText", toastPanel, "", 11.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        toastText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(toastText.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 2), new Vector2(-8, -2));

        BuildHoldInteractPrompt(hudRect);

        BuildDeadSpaceTitlePanel(uiRoot);
        BuildIntroOverlay(uiRoot);
        BuildEndingOverlay(uiRoot);
        BuildLogModal(uiRoot);
        BuildPauseAndSettings(uiRoot);
        BuildEndPanel(uiRoot);
        rigInventoryView = RigInventoryView.Build(uiRoot);

        var fadeRect = CreatePanel("FadeOverlay", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Palette.VoidBlack);
        SetAnchors(fadeRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fadeOverlay = fadeRect.GetComponent<Image>();
        fadeOverlay.raycastTarget = false;
        fadeOverlay.gameObject.SetActive(false);
    }

    private void BuildIntroOverlay(RectTransform uiRoot)
    {
        var root = CreateRect("IntroOverlay", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        introPanel = root.gameObject;

        var curtainRt = CreatePanel("IntroCurtain", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Color.black);
        SetAnchors(curtainRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        introCurtain = curtainRt.GetComponent<Image>();
        introCurtain.raycastTarget = false;

        introBarTop = CreatePanel("LetterboxTop", root, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 62), new Vector2(0.5f, 1), Color.black);
        introBarTop.GetComponent<Image>().raycastTarget = false;

        introBarBot = CreatePanel("LetterboxBot", root, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 62), new Vector2(0.5f, 0), Color.black);
        introBarBot.GetComponent<Image>().raycastTarget = false;

        introTelemetryText = CreateText("IntroTelemetry", root, "", 20f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        introTelemetryText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(introTelemetryText.rectTransform, new Vector2(0.15f, 0.35f), new Vector2(0.85f, 0.65f), Vector2.zero, Vector2.zero);

        introCaptionText = CreateText("IntroCaption", root, "", 14.5f, Palette.TextLight, FontStyles.Normal, TextAlignmentOptions.Center);
        introCaptionText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(introCaptionText.rectTransform, new Vector2(0.12f, 0), new Vector2(0.88f, 0), new Vector2(0, 8), new Vector2(0, 56));

        introSkipText = CreateText("IntroSkipHint", root, "[SPACE] GEÇ", 11.5f, Palette.TextMuted, FontStyles.Bold, TextAlignmentOptions.BottomRight);
        SetAnchors(introSkipText.rectTransform, new Vector2(0.75f, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-24, 42));

        introPanel.SetActive(false);
    }

    private void BuildEndingOverlay(RectTransform uiRoot)
    {
        var root = CreateRect("EndingOverlay", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        endingPanel = root.gameObject;

        var barTop = CreatePanel("EndLetterboxTop", root, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 62), new Vector2(0.5f, 1), Color.black);
        barTop.GetComponent<Image>().raycastTarget = false;

        var barBot = CreatePanel("EndLetterboxBot", root, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 62), new Vector2(0.5f, 0), Color.black);
        barBot.GetComponent<Image>().raycastTarget = false;

        endingEpilogueText = CreateText("EndEpilogueHeader", root, "İSTASYON THETA-9  //  YÖRÜNGE TAHLİYESİ BAŞARILI", 13.5f, Palette.RigHighlight, FontStyles.Bold, TextAlignmentOptions.Top);
        SetAnchors(endingEpilogueText.rectTransform, new Vector2(0.15f, 1), new Vector2(0.85f, 1), new Vector2(0, -48), new Vector2(0, -14));

        endingCaptionText = CreateText("EndCaption", root, "", 14.5f, Palette.TextLight, FontStyles.Normal, TextAlignmentOptions.Center);
        endingCaptionText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(endingCaptionText.rectTransform, new Vector2(0.12f, 0), new Vector2(0.88f, 0), new Vector2(0, 8), new Vector2(0, 56));

        endingSkipText = CreateText("EndSkipHint", root, "[SPACE] GEÇ", 11.5f, Palette.TextMuted, FontStyles.Bold, TextAlignmentOptions.BottomRight);
        SetAnchors(endingSkipText.rectTransform, new Vector2(0.75f, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-24, 42));
        endingSkipText.gameObject.SetActive(false);

        var flashRt = CreatePanel("EndingFlash", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Color.clear);
        SetAnchors(flashRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        endingFlashCurtain = flashRt.GetComponent<Image>();
        endingFlashCurtain.raycastTarget = false;

        endingPanel.SetActive(false);
    }

    private void BuildDeadSpaceTitlePanel(RectTransform uiRoot)
    {
        // Subtle fullscreen dark atmospheric veil leaving corridor & Idris clear on the right
        var panel = CreatePanel("TitlePanel", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(0.015f, 0.022f, 0.032f, 0.10f));
        panel.GetComponent<Image>().raycastTarget = false;
        SetAnchors(panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        titlePanel = panel.gameObject;

        // Left blueprint command column (480px at 1280x720)
        var leftColumn = CreatePanel("MenuColumn", panel, new Vector2(0, 0), new Vector2(0.375f, 1), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f), new Color(0.032f, 0.052f, 0.075f, 0.88f));
        SetAnchors(leftColumn, new Vector2(0, 0), new Vector2(0.375f, 1), Vector2.zero, Vector2.zero);

        var bpOverlay = CreateRect("BlueprintOverlay", leftColumn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var bpImg = bpOverlay.gameObject.AddComponent<Image>();
        bpImg.sprite = SciFiUiSprites.BlueprintBackdropSprite;
        bpImg.color = Color.white;
        bpImg.raycastTarget = false;

        CreateEdge("RightBorder", leftColumn, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-1.5f, 0), Vector2.zero, new Color32(0x64, 0x84, 0x9E, 255));
        CreateEdge("RightDropShadow", leftColumn, new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, new Vector2(8f, 0), new Color(0f, 0f, 0f, 0.38f));

        TMP_FontAsset sciFiFont = SciFiUiSprites.GetSciFiDisplayFont();

        // Top warning micro-tag
        var topWarnGo = new GameObject("HeaderWarnIcon", typeof(RectTransform), typeof(Image));
        topWarnGo.transform.SetParent(leftColumn, false);
        var topWarnRt = topWarnGo.GetComponent<RectTransform>();
        topWarnRt.anchorMin = new Vector2(0, 1);
        topWarnRt.anchorMax = new Vector2(0, 1);
        topWarnRt.pivot = new Vector2(0, 1);
        topWarnRt.anchoredPosition = new Vector2(34f, -108f);
        topWarnRt.sizeDelta = new Vector2(14f, 14f);
        var topWarnImg = topWarnGo.GetComponent<Image>();
        topWarnImg.sprite = SciFiUiSprites.IconWarningSprite;
        topWarnImg.color = new Color32(0xD9, 0x93, 0x3B, 255);
        topWarnImg.raycastTarget = false;

        var topMicro = CreateText("HeaderSectorTag", leftColumn, "// SECTOR-09 LOCKDOWN", 8.5f, new Color32(0x73, 0x89, 0x9C, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) topMicro.font = sciFiFont;
        SetAnchors(topMicro.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(54f, -124f), new Vector2(-24f, -106f));

        // KARAKULE stencil metallic title + shadow + glow rule
        var titleShadow = CreateText("GameTitleShadow", leftColumn, "KARAKULE", 54f, new Color(0f, 0f, 0f, 0.65f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) titleShadow.font = sciFiFont;
        titleShadow.characterSpacing = 5f;
        SetAnchors(titleShadow.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34f, -196f), new Vector2(-22f, -126f));

        var title = CreateText("GameTitle", leftColumn, "KARAKULE", 54f, Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) title.font = sciFiFont;
        title.characterSpacing = 5f;
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(
            new Color32(0xF4, 0xF8, 0xFC, 255),
            new Color32(0xF4, 0xF8, 0xFC, 255),
            new Color32(0x9B, 0xAE, 0xC0, 255),
            new Color32(0x9B, 0xAE, 0xC0, 255));
        SetAnchors(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32f, -194f), new Vector2(-24f, -124f));

        // Subtle horizontal stencil cut across title strokes
        CreateEdge("TitleStencilSlice", leftColumn, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34f, -161.7f), new Vector2(-36f, -160.3f), new Color(0.032f, 0.052f, 0.075f, 0.55f));

        // Glowing amber rule underneath KARAKULE
        var glowRuleRt = CreateRect("TitleGlowRule", leftColumn, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32f, -214f), new Vector2(-32f, -196f));
        var glowRuleImg = glowRuleRt.gameObject.AddComponent<Image>();
        glowRuleImg.sprite = SciFiUiSprites.GlowRuleSprite;
        glowRuleImg.color = new Color(0.98f, 0.65f, 0.22f, 0.98f);
        glowRuleImg.raycastTarget = false;

        // Turkish subtitle (keeps LiberationSans SDF default for crisp Turkish glyphs)
        var sub = CreateText("Subtitle", leftColumn, "İSTASYON THETA-9  //  TAHLİYE PROTOKOLÜ", 13.2f, new Color32(0xDC, 0xE6, 0xEF, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34f, -244f), new Vector2(-24f, -222f));

        // Micro status brackets
        var statusLeft = CreateText("StatusLeft", leftColumn, "[ SECURE PROTOCOL ]", 8.8f, new Color32(0x60, 0x74, 0x86, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) statusLeft.font = sciFiFont;
        SetAnchors(statusLeft.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34f, -262f), new Vector2(205f, -246f));

        var statusRight = CreateText("StatusRight", leftColumn, "[ SYS.STATUS: <color=#D94436>RED</color> ]", 8.8f, new Color32(0x60, 0x74, 0x86, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) statusRight.font = sciFiFont;
        SetAnchors(statusRight.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(210f, -262f), new Vector2(420f, -246f));

        // Stacked chamfered industrial menu buttons
        CreateDeadSpaceMenuButton("PlayBtn", leftColumn, "OYUNA BAŞLA", "01 // INITIATE", -340f, true, SciFiUiSprites.IconDeltaSprite, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.StartGame();
        });

        CreateDeadSpaceMenuButton("TitleSettingsBtn", leftColumn, "AYARLAR", "02 // CONFIG", -414f, false, SciFiUiSprites.IconGearSprite, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            OpenSettings();
        });

        CreateDeadSpaceMenuButton("TitleQuitBtn", leftColumn, "ÇIKIŞ", "03 // TERMINATE", -488f, false, SciFiUiSprites.IconChevronSprite, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.QuitGame();
        });

        // Bottom technical footer (no bottom key hint bar)
        var botWarnGo = new GameObject("FooterWarnIcon", typeof(RectTransform), typeof(Image));
        botWarnGo.transform.SetParent(leftColumn, false);
        var botWarnRt = botWarnGo.GetComponent<RectTransform>();
        botWarnRt.anchorMin = Vector2.zero;
        botWarnRt.anchorMax = Vector2.zero;
        botWarnRt.pivot = Vector2.zero;
        botWarnRt.anchoredPosition = new Vector2(34f, 28f);
        botWarnRt.sizeDelta = new Vector2(18f, 18f);
        var botWarnImg = botWarnGo.GetComponent<Image>();
        botWarnImg.sprite = SciFiUiSprites.IconWarningSprite;
        botWarnImg.color = new Color32(0x6F, 0x87, 0x9C, 255);
        botWarnImg.raycastTarget = false;

        var deco1 = CreatePanel("FooterBar1", leftColumn, Vector2.zero, Vector2.zero, new Vector2(60f, 34f), new Vector2(54f, 2f), Vector2.zero, new Color(0.44f, 0.53f, 0.61f, 0.55f));
        deco1.GetComponent<Image>().raycastTarget = false;
        var deco2 = CreatePanel("FooterBar2", leftColumn, Vector2.zero, Vector2.zero, new Vector2(60f, 28f), new Vector2(32f, 1.5f), Vector2.zero, new Color(0.44f, 0.53f, 0.61f, 0.38f));
        deco2.GetComponent<Image>().raycastTarget = false;

        var footerRight = CreateText("FooterTelemetry", leftColumn, "THETA-9 // SYSTEM LOCKDOWN\nUI REV. 4.02 // SECTOR 9", 9.2f, new Color32(0x73, 0x89, 0x9C, 255), FontStyles.Bold, TextAlignmentOptions.BottomRight);
        if (sciFiFont != null) footerRight.font = sciFiFont;
        SetAnchors(footerRight.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-255f, 22f), new Vector2(-30f, 52f));
    }

    private void CreateDeadSpaceMenuButton(string name, Transform parent, string label, string subLabel, float topOffsetY, bool primary, Sprite iconSprite, System.Action onClick)
    {
        var rt = CreatePanel(name, parent, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1), Color.clear);
        SetAnchors(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34f, topOffsetY - 58f), new Vector2(-34f, topOffsetY));

        var bgRt = CreateRect("Bg", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var bgImg = bgRt.gameObject.AddComponent<Image>();
        bgImg.sprite = SciFiUiSprites.ChamferButtonBgSprite;
        bgImg.raycastTarget = false;

        var borderRt = CreateRect("Border", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var borderImg = borderRt.gameObject.AddComponent<Image>();
        borderImg.sprite = SciFiUiSprites.ChamferButtonBorderSprite;
        borderImg.raycastTarget = false;

        var textGroup = CreateRect("TextGroup", rt, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-84f, 0f));

        var titleTmp = CreateText("Label", textGroup, label, 16f, Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(titleTmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 22f), new Vector2(0f, -6f));

        var subTmp = CreateText("SubLabel", textGroup, subLabel, 9.5f, Palette.TextMuted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        TMP_FontAsset sciFiFont = SciFiUiSprites.GetSciFiDisplayFont();
        if (sciFiFont != null) subTmp.font = sciFiFont;
        SetAnchors(subTmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 8f), new Vector2(0f, -32f));

        var iconGo = new GameObject("RightIcon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(rt, false);
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(1, 0.5f);
        iconRt.anchorMax = new Vector2(1, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(-36f, 0f);
        iconRt.sizeDelta = new Vector2(26f, 26f);
        var iconImg = iconGo.GetComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.raycastTarget = false;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var hover = rt.gameObject.AddComponent<SciFiMenuButton>();
        hover.Initialize(bgImg, borderImg, iconImg, textGroup, titleTmp, subTmp, primary);
    }

    private void BuildLogModal(RectTransform uiRoot)
    {
        var scrim = CreatePanel("LogModal", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(Palette.VoidBlack.r, Palette.VoidBlack.g, Palette.VoidBlack.b, 0.80f));
        SetAnchors(scrim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        logPanel = scrim.gameObject;

        var box = CreatePanel("LogCard", scrim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 440), new Vector2(0.5f, 0.5f), Palette.PanelCard);
        AddModalBackdropGrid(box, new Color(1f, 1f, 1f, 0.35f));
        AddBorder(box, Palette.CyanAccent, 1.5f);

        // Left sidebar: Collected Data Log Archive slots
        var side = CreatePanel("ArchiveSidebar", box, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f), new Color(0.03f, 0.045f, 0.07f, 0.92f));
        SetAnchors(side, new Vector2(0, 0), new Vector2(0, 1), new Vector2(14, 18), new Vector2(194, -18));
        AddBorder(side, new Color(Palette.SteelMid.r, Palette.SteelMid.g, Palette.SteelMid.b, 0.6f), 1f);

        var sideHdr = CreateText("ArchiveHeader", side, "VERİ ARŞİVİ", 12.5f, Palette.CyanAccent, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(sideHdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(6, -34), new Vector2(-6, -8));

        archiveSlots.Clear();
        for (int i = 0; i < GameStoryData.Logs.Count; i++)
        {
            var entry = GameStoryData.Logs[i];
            float yTop = -44f - i * 54f;
            var slotRt = CreatePanel($"Slot_{entry.id}", side, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1), Palette.HullDark);
            SetAnchors(slotRt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, yTop - 44f), new Vector2(-10, yTop));
            AddBorder(slotRt, new Color(Palette.CyanAccent.r, Palette.CyanAccent.g, Palette.CyanAccent.b, 0.3f), 1f);

            var btn = slotRt.gameObject.AddComponent<Button>();
            string capturedId = entry.id;
            btn.onClick.AddListener(() =>
            {
                AudioDirector.Instance?.PlayUiClick();
                RefreshArchiveSidebar(capturedId);
                DisplayLogEntry(GameStoryData.GetLog(capturedId));
            });

            var lbl = CreateText("Label", slotRt, entry.id, 12.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
            SetAnchors(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 2), new Vector2(-6, -2));
            archiveSlots.Add((entry.id, btn, slotRt.GetComponent<Image>(), lbl));
        }

        // Right reader pane
        logTitleText = CreateText("LogTitle", box, "", 18.5f, Palette.RigHighlight, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        SetAnchors(logTitleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(214, -52), new Vector2(-24, -20));

        logAuthorText = CreateText("LogAuthor", box, "", 12.5f, Palette.AmberWarn, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        SetAnchors(logAuthorText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(214, -80), new Vector2(-24, -54));

        logBodyText = CreateText("LogBody", box, "", 15f, Palette.TextLight, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        logBodyText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(logBodyText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(214, 72), new Vector2(-24, -88));

        CreateButton("CloseLogBtn", box, "KAPAT [E / J / TAB]", new Vector2(0.63f, 0.10f), new Vector2(220, 38), Palette.SteelMid, Palette.TextLight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.CloseLogModal();
        });

        logPanel.SetActive(false);
    }

    private void BuildPauseAndSettings(RectTransform uiRoot)
    {
        var pauseScrim = CreatePanel("PausePanel", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(Palette.VoidBlack.r, Palette.VoidBlack.g, Palette.VoidBlack.b, 0.82f));
        SetAnchors(pauseScrim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        pausePanel = pauseScrim.gameObject;

        var box = CreatePanel("PauseBox", pauseScrim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 380), new Vector2(0.5f, 0.5f), Palette.PanelCard);
        AddModalBackdropGrid(box, new Color(1f, 1f, 1f, 0.35f));
        AddBorder(box, Palette.CyanAccent, 1.5f);

        var hdr = CreateText("PauseTitle", box, "DURAKLATILDI", 24, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -58), new Vector2(-20, -16));
        AddTitleGlowRule(box, -60f, new Color(Palette.CyanAccent.r, Palette.CyanAccent.g, Palette.CyanAccent.b, 0.85f));

        CreateButton("ResumeBtn", box, "DEVAM ET", new Vector2(0.5f, 0.72f), new Vector2(240, 38), Palette.SteelMid, Palette.TextLight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.ResumeGame();
        });
        CreateButton("ArchiveBtn", box, "VERİ KAYITLARI [J]", new Vector2(0.5f, 0.58f), new Vector2(240, 38), Palette.HullDark, Palette.CyanAccent, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.OpenLogArchive();
        });
        CreateButton("SettingsBtn", box, "AYARLAR", new Vector2(0.5f, 0.44f), new Vector2(240, 38), Palette.HullDark, Palette.RigHighlight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            OpenSettings();
        });
        CreateButton("RestartBtn", box, "YENİDEN BAŞLAT", new Vector2(0.5f, 0.30f), new Vector2(240, 38), Palette.HullDark, Palette.TextLight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.RestartLevel();
        });
        CreateButton("QuitBtn", box, "ÇIKIŞ", new Vector2(0.5f, 0.16f), new Vector2(240, 38), new Color(0.28f, 0.08f, 0.08f, 0.95f), Palette.TextLight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.QuitGame();
        });
        pausePanel.SetActive(false);

        rigSettingsView = RigSettingsView.Build(uiRoot, () => CloseSettings(true));
    }

    private void BuildEndPanel(RectTransform uiRoot)
    {
        var scrim = CreatePanel("EndPanel", uiRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(Palette.VoidBlack.r, Palette.VoidBlack.g, Palette.VoidBlack.b, 0.85f));
        SetAnchors(scrim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        endPanel = scrim.gameObject;

        var box = CreatePanel("EndCard", scrim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 360), new Vector2(0.5f, 0.5f), Palette.PanelCard);
        AddModalBackdropGrid(box, new Color(1f, 1f, 1f, 0.35f));
        AddBorder(box, Palette.CyanAccent, 1.5f);

        endTitleText = CreateText("EndTitle", box, "", 28, Palette.RigHighlight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(endTitleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -68), new Vector2(-20, -20));
        AddTitleGlowRule(box, -70f, new Color(Palette.AmberWarn.r, Palette.AmberWarn.g, Palette.AmberWarn.b, 0.85f));

        endBodyText = CreateText("EndBody", box, "", 16f, Palette.TextLight, FontStyles.Normal, TextAlignmentOptions.Center);
        endBodyText.textWrappingMode = TextWrappingModes.Normal;
        SetAnchors(endBodyText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 86), new Vector2(-26, -86));

        endRetryBtn = CreateButton("EndRetryCheckpointBtn", box, "SON KAYITTAN DEVAM [C]", new Vector2(0.5f, 0.27f), new Vector2(280, 40), new Color(0.11f, 0.24f, 0.34f, 0.95f), Palette.RigHighlight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.RetryFromCheckpoint();
        });
        CreateButton("EndRestartBtn", box, "YENİDEN OYNA [R]", new Vector2(0.32f, 0.12f), new Vector2(200, 40), Palette.SteelMid, Palette.TextLight, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.RestartLevel();
        });
        CreateButton("EndQuitBtn", box, "ÇIKIŞ", new Vector2(0.70f, 0.12f), new Vector2(170, 40), Palette.HullDark, Palette.TextMuted, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            GameStateManager.Instance?.QuitGame();
        });

        endPanel.SetActive(false);
    }

    private void BuildHoldInteractPrompt(RectTransform hudRect)
    {
        var card = CreatePanel("HoldInteractCard", hudRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -68), new Vector2(236, 56), new Vector2(0.5f, 0.5f), new Color(0.035f, 0.058f, 0.095f, 0.92f));
        holdPromptRoot = card.gameObject;
        holdCardBg = card.GetComponent<Image>();

        Color borderCol = new Color(0.88f, 0.57f, 0.20f, 0.80f);
        holdCardBorders.Clear();
        holdCardBorders.Add(CreateEdgeAndReturn("B_Top", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -1.2f), Vector2.zero, borderCol));
        holdCardBorders.Add(CreateEdgeAndReturn("B_Bot", card, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 1.2f), borderCol));
        holdCardBorders.Add(CreateEdgeAndReturn("B_Lft", card, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(1.2f, 0), borderCol));
        holdCardBorders.Add(CreateEdgeAndReturn("B_Rgt", card, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-1.2f, 0), Vector2.zero, borderCol));

        // Left circular ring container
        var ringSlot = CreateRect("RingSlot", card, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -22), new Vector2(56, 22));
        Sprite ringSprite = CreateRingSprite();

        var trackGo = new GameObject("RingTrack", typeof(RectTransform), typeof(Image));
        trackGo.transform.SetParent(ringSlot, false);
        var trackRt = trackGo.GetComponent<RectTransform>();
        SetAnchors(trackRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var trackImg = trackGo.GetComponent<Image>();
        trackImg.sprite = ringSprite;
        trackImg.color = new Color(0.45f, 0.30f, 0.14f, 0.55f);
        trackImg.raycastTarget = false;

        var fillGo = new GameObject("RingFill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(ringSlot, false);
        var fillRt = fillGo.GetComponent<RectTransform>();
        SetAnchors(fillRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        holdRingFill = fillGo.GetComponent<Image>();
        holdRingFill.sprite = ringSprite;
        holdRingFill.type = Image.Type.Filled;
        holdRingFill.fillMethod = Image.FillMethod.Radial360;
        holdRingFill.fillOrigin = (int)Image.Origin360.Top;
        holdRingFill.fillClockwise = true;
        holdRingFill.fillAmount = 0f;
        holdRingFill.color = new Color32(0xF0, 0x9A, 0x34, 255);
        holdRingFill.raycastTarget = false;

        // Inner keycap [E]
        var keyBox = CreatePanel("Keycap", ringSlot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22), new Vector2(0.5f, 0.5f), new Color(0.05f, 0.08f, 0.13f, 0.96f));
        AddBorder(keyBox, new Color(0.65f, 0.72f, 0.80f, 0.78f), 1f);
        holdKeyText = CreateText("KeyTxt", keyBox, "E", 13f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(holdKeyText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Right text block
        holdTitleText = CreateText("HoldTitle", card, "Erişim kartı", 11f, new Color(0.56f, 0.65f, 0.75f, 1f), FontStyles.Normal, TextAlignmentOptions.BottomLeft);
        SetAnchors(holdTitleText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(66, 1), new Vector2(-10, -7));

        holdActionText = CreateText("HoldAction", card, "Basılı tut", 13.5f, Palette.TextLight, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        SetAnchors(holdActionText.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(66, 7), new Vector2(-10, -1));

        holdPromptRoot.SetActive(false);
    }

    private static float SmoothEdge(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private Sprite CreateRingSprite()
    {
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[sz * sz];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float inner = SmoothEdge(0.70f, 0.76f, r);
                float outer = 1f - SmoothEdge(0.91f, 0.97f, r);
                float a = Mathf.Clamp01(inner * outer);
                pixels[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    private Image CreateEdgeAndReturn(string name, Transform parent, Vector2 min, Vector2 max, Vector2 oMin, Vector2 oMax, Color color)
    {
        var rt = CreateRect(name, parent, min, max, oMin, oMax);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Sprite CreateEdgeVignetteSprite()
    {
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            float ny = (y / (float)(sz - 1)) * 2f - 1f;
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float edge = Mathf.Clamp01((dist - 0.52f) / 0.88f);
                edge = edge * edge;
                byte a = (byte)Mathf.RoundToInt(edge * 255f);
                pixels[y * sz + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    private void ShrinkStatBar(GameObject barObj, Vector2 newPos, float scale)
    {
        if (barObj == null) return;
        var rt = barObj.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.localScale = Vector3.one * scale;
            rt.anchoredPosition = newPos;
        }
    }

    private RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    private RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        return rt;
    }

    private void AddBorder(RectTransform parent, Color color, float thickness)
    {
        CreateEdge("B_Top", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -thickness), Vector2.zero, color);
        CreateEdge("B_Bot", parent, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, thickness), color);
        CreateEdge("B_Lft", parent, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(thickness, 0), color);
        CreateEdge("B_Rgt", parent, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-thickness, 0), Vector2.zero, color);
    }

    private void CreateEdge(string name, Transform parent, Vector2 min, Vector2 max, Vector2 oMin, Vector2 oMax, Color color)
    {
        var rt = CreateRect(name, parent, min, max, oMin, oMax);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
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

    private void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private void AddModalBackdropGrid(RectTransform modalBox, Color gridTint)
    {
        var gridRt = CreateRect("ModalGridOverlay", modalBox, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var gridImg = gridRt.gameObject.AddComponent<Image>();
        gridImg.sprite = SciFiUiSprites.ModalGridSprite;
        gridImg.color = gridTint;
        gridImg.raycastTarget = false;
    }

    private void AddTitleGlowRule(RectTransform modalBox, float yTop, Color tint)
    {
        var ruleRt = CreateRect("ModalGlowRule", modalBox, new Vector2(0.15f, 1), new Vector2(0.85f, 1), new Vector2(0f, yTop - 12f), new Vector2(0f, yTop));
        var ruleImg = ruleRt.gameObject.AddComponent<Image>();
        ruleImg.sprite = SciFiUiSprites.GlowRuleSprite;
        ruleImg.color = tint;
        ruleImg.raycastTarget = false;
    }

    private GameObject CreateButton(string name, Transform parent, string label, Vector2 anchorPos, Vector2 size, Color bgColor, Color txtColor, System.Action onClick)
    {
        var rt = CreatePanel(name, parent, anchorPos, anchorPos, Vector2.zero, size, new Vector2(0.5f, 0.5f), bgColor);
        var bgImg = rt.GetComponent<Image>();
        bgImg.sprite = SciFiUiSprites.ChamferButtonBgSprite;

        var borderRt = CreateRect("Border", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var borderImg = borderRt.gameObject.AddComponent<Image>();
        borderImg.sprite = SciFiUiSprites.ChamferButtonBorderSprite;
        borderImg.color = new Color(Palette.CyanAccent.r, Palette.CyanAccent.g, Palette.CyanAccent.b, 0.65f);
        borderImg.raycastTarget = false;

        var btn = rt.gameObject.AddComponent<Button>();
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.22f, 1.18f, 1.12f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var tmp = CreateText("Label", rt, label, 14.5f, txtColor, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(tmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 2), new Vector2(-8, -2));
        return rt.gameObject;
    }
}
