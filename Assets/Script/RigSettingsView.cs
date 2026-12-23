using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

/// <summary>
/// Full-screen Dead Space inspired industrial RIG Settings interface with 4 tabs
/// (GÖRÜNTÜ, SES, KONTROLLER, OYNANIŞ), live hardware diagnostics, previewable sliders/toggles,
/// and persisted PlayerPrefs settings.
/// </summary>
public class RigSettingsView : MonoBehaviour
{
    private const string KeyResW = "Karakule_ResW";
    private const string KeyResH = "Karakule_ResH";
    private const string KeyScreenMode = "Karakule_ScreenMode";
    private const string KeyQuality = "Karakule_QualityIdx"; // 0=DÜŞÜK(2), 1=ORTA(1), 2=YÜKSEK(0)
    private const string KeyVSync = "Karakule_VSync";
    private const string KeyBrightness = "Karakule_Brightness";
    private const string KeyHorizFov = "Karakule_HorizFOV";
    private const string KeyInvertY = "Karakule_InvertY";
    private const string KeyCamShake = "Karakule_CamShake";
    private const string KeyHoldDur = "Karakule_HoldDuration";
    private const string KeyFlashStart = "Karakule_FlashlightStart";
    private const string KeyPlayIntro = "Karakule_PlayIntro";
    private const string KeyAudioRecovery = "Karakule_AudioFixV1";

    private static readonly Color AmberBorder = new Color(0.98f, 0.65f, 0.24f, 0.98f);
    private static readonly Color AmberFill = new Color(0.38f, 0.24f, 0.10f, 0.88f);
    private static readonly Color AmberGlow = new Color(1.00f, 0.68f, 0.25f, 1.00f);
    private static readonly Color SlateFill = new Color(0.082f, 0.132f, 0.184f, 0.84f);
    private static readonly Color SlateBorder = new Color(0.38f, 0.51f, 0.63f, 0.78f);
    private static readonly Color GlassPanelBg = new Color(0.036f, 0.058f, 0.088f, 0.78f);

    private struct SettingsData
    {
        public int resIndex;
        public int screenModeIndex; // 0=TAM EKRAN, 1=ÇERÇEVESİZ, 2=PENCERELİ
        public int qualityDisplayIdx; // 0=DÜŞÜK (Unity 2), 1=ORTA (Unity 1), 2=YÜKSEK (Unity 0)
        public bool vsync;
        public float brightness; // 0.25..1.25 (default 0.75 => HDRP EV 1.18)
        public int horizFov; // 70..105 (default 84 => Vertical ~52)

        public float masterVol;
        public float musicVol;
        public float sfxVol;
        public bool heartbeat;
        public bool uiSfx;

        public float sensitivity;
        public bool invertY;

        public bool camShake;
        public int holdIndex; // 0=HIZLI (0.45s), 1=NORMAL (0.65s), 2=YAVAŞ (0.90s)
        public bool flashStart;
        public bool playIntro;
    }

    private struct TabVisual
    {
        public Image bg;
        public Image border;
        public Image leftAccent;
        public Image chevron;
        public TextMeshProUGUI label;
        public GameObject page;
    }

    private readonly List<TabVisual> tabs = new List<TabVisual>();
    private readonly List<(int w, int h, string label)> resolutions = new List<(int, int, string)>();
    private static readonly string[] ScreenModeLabels = { "TAM EKRAN", "ÇERÇEVESİZ", "PENCERELİ" };
    private static readonly string[] QualityLabels = { "DÜŞÜK", "ORTA", "YÜKSEK" };
    private static readonly int[] QualityUnityMap = { 2, 1, 0 }; // Performant=2, Balanced=1, High Fidelity=0
    private static readonly string[] HoldLabels = { "HIZLI (0.45 sn)", "NORMAL (0.65 sn)", "YAVAŞ (0.90 sn)" };
    private static readonly float[] HoldDurations = { 0.45f, 0.65f, 0.90f };

    private Action onRequestClose;
    private SettingsData snapshot;
    private SettingsData draft;
    private int activeTabIndex;

    // UI references refreshed on Open / edit
    private Action refreshAllControls;

    // Hardware status UI
    private TextMeshProUGUI gpuLoadText;
    private RectTransform gpuLoadFill;
    private TextMeshProUGUI vramText;
    private RectTransform vramFill;
    private TextMeshProUGUI fpsText;
    private RectTransform fpsFill;
    private float diagTimer;
    private float accumDelta;
    private int accumFrames;

    public bool IsOpen => gameObject.activeSelf;

    public static void ApplySavedStartupSettings()
    {
        if (PlayerPrefs.GetInt(KeyAudioRecovery, 0) == 0)
        {
            if (AudioDirector.MasterVolume <= 0.001f && AudioDirector.MusicVolume <= 0.001f && AudioDirector.SfxVolume <= 0.001f)
            {
                AudioDirector.MasterVolume = 1.0f;
                AudioDirector.MusicVolume = 1.0f;
                AudioDirector.SfxVolume = 0.85f;
                AudioDirector.HeartbeatEnabled = true;
                AudioDirector.UiSfxEnabled = true;
            }
            if (PlayerPrefs.GetFloat("Karakule_Sensitivity", 2.0f) < 0.5f)
            {
                PlayerPrefs.SetFloat("Karakule_Sensitivity", 2.0f);
                if (GameStateManager.Instance != null)
                    GameStateManager.Instance.MouseSensitivity = 2.0f;
            }
            if (PlayerPrefs.GetFloat(KeyBrightness, 0.75f) < 0.25f)
                PlayerPrefs.SetFloat(KeyBrightness, 0.75f);
            if (PlayerPrefs.GetFloat(KeyHorizFov, 84f) < 70f)
                PlayerPrefs.SetFloat(KeyHorizFov, 84f);

            PlayerPrefs.SetInt(KeyAudioRecovery, 1);
            PlayerPrefs.Save();
        }

        int qDisplay = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, 2), 0, 2);
        int targetUnityQuality = QualityUnityMap[Mathf.Clamp(qDisplay, 0, QualityUnityMap.Length - 1)];
        if (targetUnityQuality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != targetUnityQuality)
            QualitySettings.SetQualityLevel(targetUnityQuality, true);

        bool vsync = PlayerPrefs.GetInt(KeyVSync, 1) == 1;
        QualitySettings.vSyncCount = vsync ? 1 : 0;

        float brightness = Mathf.Clamp(PlayerPrefs.GetFloat(KeyBrightness, 0.75f), 0.25f, 1.25f);
        ApplyLiveBrightness(brightness);

        float horizFov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyHorizFov, 84f), 70f, 105f);
        ApplyLiveFov(horizFov);

        if (!Application.isEditor)
        {
            int rw = PlayerPrefs.GetInt(KeyResW, 0);
            int rh = PlayerPrefs.GetInt(KeyResH, 0);
            int sm = Mathf.Clamp(PlayerPrefs.GetInt(KeyScreenMode, 0), 0, 2);
            if (rw >= 800 && rh >= 600)
                Screen.SetResolution(rw, rh, ToFullScreenMode(sm));
        }

        AudioDirector.ApplyGlobalVolumes();
    }

    public static RigSettingsView Build(RectTransform uiRoot, Action onCloseRequested)
    {
        var rootGo = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
        rootGo.transform.SetParent(uiRoot, false);
        var rootRt = rootGo.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        var scrimImg = rootGo.GetComponent<Image>();
        scrimImg.color = new Color(0.022f, 0.036f, 0.056f, 0.42f);

        var view = rootGo.AddComponent<RigSettingsView>();
        view.onRequestClose = onCloseRequested;
        view.BuildResolutions();
        view.snapshot = view.LoadPersisted();
        view.draft = view.snapshot;
        view.BuildLayout(rootRt);
        rootGo.SetActive(false);
        return view;
    }

    public void Open()
    {
        snapshot = LoadPersisted();
        draft = snapshot;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        SelectTab(0);
        refreshAllControls?.Invoke();
        RefreshDiagnosticsImmediate();
    }

    public void Close(bool revertUnapplied)
    {
        if (!gameObject.activeSelf) return;

        if (revertUnapplied)
        {
            draft = snapshot;
            ApplyLivePreview(snapshot);
        }
        gameObject.SetActive(false);
    }

    public void SelectTab(int index)
    {
        activeTabIndex = Mathf.Clamp(index, 0, tabs.Count - 1);
        for (int i = 0; i < tabs.Count; i++)
        {
            bool active = i == activeTabIndex;
            var t = tabs[i];
            t.bg.color = active ? AmberFill : SlateFill;
            t.border.color = active ? AmberBorder : SlateBorder;
            t.leftAccent.color = active ? AmberGlow : new Color(0.45f, 0.60f, 0.72f, 0.40f);
            t.chevron.gameObject.SetActive(active);
            t.label.color = active ? new Color32(0xFF, 0xF5, 0xE6, 255) : new Color32(0xC6, 0xD6, 0xE4, 255);
            t.label.rectTransform.offsetMin = new Vector2(active ? 10f : 8f, 0f);
            t.label.rectTransform.offsetMax = new Vector2(active ? -24f : -8f, 0f);
            t.page.SetActive(active);
        }
    }

    private void Update()
    {
        if (!gameObject.activeSelf) return;

        accumDelta += Time.unscaledDeltaTime;
        accumFrames++;
        diagTimer += Time.unscaledDeltaTime;
        if (diagTimer >= 0.45f)
        {
            float fps = accumDelta > 0.001f ? accumFrames / accumDelta : 60f;
            UpdateDiagnosticsUi(fps);
            diagTimer = 0f;
            accumDelta = 0f;
            accumFrames = 0;
        }
    }

    private void RefreshDiagnosticsImmediate()
    {
        diagTimer = 0f;
        accumDelta = 0f;
        accumFrames = 0;
        float fps = Time.unscaledDeltaTime > 0.0005f ? Mathf.Clamp(1f / Time.unscaledDeltaTime, 15f, 240f) : 60f;
        UpdateDiagnosticsUi(fps);
    }

    private void UpdateDiagnosticsUi(float currentFps)
    {
        int roundedFps = Mathf.Clamp(Mathf.RoundToInt(currentFps), 1, 240);
        int targetFps = draft.vsync ? 60 : 120;
        float frameMs = currentFps > 0.5f ? (1000f / currentFps) : 16.6f;
        int gpuLoadPct = Mathf.Clamp(Mathf.RoundToInt((frameMs / 16.67f) * (draft.qualityDisplayIdx == 2 ? 72f : draft.qualityDisplayIdx == 1 ? 56f : 42f)), 18, 98);

        float totalVramGb = Mathf.Max(2.0f, SystemInfo.graphicsMemorySize / 1024f);
        float allocGb = Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024f * 1024f * 1024f);
        float usedVramGb = Mathf.Clamp(allocGb > 0.2f ? allocGb : totalVramGb * 0.45f, 0.4f, totalVramGb * 0.95f);

        if (gpuLoadText != null) gpuLoadText.text = $"GPU LOAD: {gpuLoadPct}%";
        if (gpuLoadFill != null) gpuLoadFill.anchorMax = new Vector2(Mathf.Clamp01(gpuLoadPct / 100f), 1f);

        if (vramText != null) vramText.text = $"VRAM: {usedVramGb:0.0} GB / {totalVramGb:0.0} GB";
        if (vramFill != null) vramFill.anchorMax = new Vector2(Mathf.Clamp01(usedVramGb / totalVramGb), 1f);

        if (fpsText != null) fpsText.text = $"FPS: {roundedFps} / {targetFps}";
        if (fpsFill != null) fpsFill.anchorMax = new Vector2(Mathf.Clamp01(roundedFps / (float)Mathf.Max(30, targetFps)), 1f);
    }

    private void BuildResolutions()
    {
        resolutions.Clear();
        (int w, int h)[] presets =
        {
            (1280, 720),
            (1600, 900),
            (1920, 1080),
            (2560, 1440)
        };
        foreach (var p in presets)
            resolutions.Add((p.w, p.h, $"{p.w} x {p.h}"));

        int dw = Display.main != null ? Display.main.systemWidth : Screen.width;
        int dh = Display.main != null ? Display.main.systemHeight : Screen.height;
        bool exists = false;
        foreach (var r in resolutions)
        {
            if (r.w == dw && r.h == dh) { exists = true; break; }
        }
        if (!exists && dw >= 1024 && dh >= 576)
            resolutions.Add((dw, dh, $"{dw} x {dh}"));

        resolutions.Sort((a, b) => a.w != b.w ? a.w.CompareTo(b.w) : a.h.CompareTo(b.h));
    }

    private SettingsData LoadPersisted()
    {
        int defaultW = 1920;
        int defaultH = 1080;
        int savedW = PlayerPrefs.GetInt(KeyResW, defaultW);
        int savedH = PlayerPrefs.GetInt(KeyResH, defaultH);
        int rIdx = FindResolutionIndex(savedW, savedH);

        float savedHold = PlayerPrefs.GetFloat(KeyHoldDur, 0.65f);
        int hIdx = 1;
        float bestDiff = float.MaxValue;
        for (int i = 0; i < HoldDurations.Length; i++)
        {
            float d = Mathf.Abs(HoldDurations[i] - savedHold);
            if (d < bestDiff) { bestDiff = d; hIdx = i; }
        }

        float sens = GameStateManager.Instance != null
            ? GameStateManager.Instance.MouseSensitivity
            : PlayerPrefs.GetFloat("Karakule_Sensitivity", 2.0f);

        return new SettingsData
        {
            resIndex = rIdx,
            screenModeIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyScreenMode, 0), 0, 2),
            qualityDisplayIdx = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, 2), 0, 2),
            vsync = PlayerPrefs.GetInt(KeyVSync, 1) == 1,
            brightness = Mathf.Clamp(PlayerPrefs.GetFloat(KeyBrightness, 0.75f), 0.25f, 1.25f),
            horizFov = Mathf.Clamp(Mathf.RoundToInt(PlayerPrefs.GetFloat(KeyHorizFov, 84f)), 70, 105),
            masterVol = AudioDirector.MasterVolume,
            musicVol = AudioDirector.MusicVolume,
            sfxVol = AudioDirector.SfxVolume,
            heartbeat = AudioDirector.HeartbeatEnabled,
            uiSfx = AudioDirector.UiSfxEnabled,
            sensitivity = Mathf.Clamp(sens, 0.5f, 6.0f),
            invertY = PlayerPrefs.GetInt(KeyInvertY, 0) == 1,
            camShake = PlayerPrefs.GetInt(KeyCamShake, 1) == 1,
            holdIndex = hIdx,
            flashStart = PlayerPrefs.GetInt(KeyFlashStart, 1) == 1,
            playIntro = PlayerPrefs.GetInt(KeyPlayIntro, 1) == 1
        };
    }

    private int FindResolutionIndex(int w, int h)
    {
        for (int i = 0; i < resolutions.Count; i++)
            if (resolutions[i].w == w && resolutions[i].h == h)
                return i;
        for (int i = 0; i < resolutions.Count; i++)
            if (resolutions[i].w == 1920 && resolutions[i].h == 1080)
                return i;
        return Mathf.Max(0, resolutions.Count - 1);
    }

    private void CommitDraftAndSave()
    {
        var chosenRes = resolutions[Mathf.Clamp(draft.resIndex, 0, resolutions.Count - 1)];
        PlayerPrefs.SetInt(KeyResW, chosenRes.w);
        PlayerPrefs.SetInt(KeyResH, chosenRes.h);
        PlayerPrefs.SetInt(KeyScreenMode, draft.screenModeIndex);
        PlayerPrefs.SetInt(KeyQuality, draft.qualityDisplayIdx);
        PlayerPrefs.SetInt(KeyVSync, draft.vsync ? 1 : 0);
        PlayerPrefs.SetFloat(KeyBrightness, draft.brightness);
        PlayerPrefs.SetFloat(KeyHorizFov, draft.horizFov);

        AudioDirector.MasterVolume = draft.masterVol;
        AudioDirector.MusicVolume = draft.musicVol;
        AudioDirector.SfxVolume = draft.sfxVol;
        AudioDirector.HeartbeatEnabled = draft.heartbeat;
        AudioDirector.UiSfxEnabled = draft.uiSfx;

        if (GameStateManager.Instance != null)
            GameStateManager.Instance.MouseSensitivity = draft.sensitivity;
        else
            PlayerPrefs.SetFloat("Karakule_Sensitivity", draft.sensitivity);

        PlayerPrefs.SetInt(KeyInvertY, draft.invertY ? 1 : 0);
        PlayerPrefs.SetInt(KeyCamShake, draft.camShake ? 1 : 0);
        PlayerPrefs.SetFloat(KeyHoldDur, HoldDurations[Mathf.Clamp(draft.holdIndex, 0, HoldDurations.Length - 1)]);
        PlayerPrefs.SetInt(KeyFlashStart, draft.flashStart ? 1 : 0);
        PlayerPrefs.SetInt(KeyPlayIntro, draft.playIntro ? 1 : 0);
        PlayerPrefs.Save();

        int unityQuality = QualityUnityMap[Mathf.Clamp(draft.qualityDisplayIdx, 0, QualityUnityMap.Length - 1)];
        if (unityQuality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != unityQuality)
            QualitySettings.SetQualityLevel(unityQuality, true);

        QualitySettings.vSyncCount = draft.vsync ? 1 : 0;

        if (!Application.isEditor)
            Screen.SetResolution(chosenRes.w, chosenRes.h, ToFullScreenMode(draft.screenModeIndex));

        ApplyLivePreview(draft);
        snapshot = draft;

        if (AudioDirector.Instance != null)
            AudioDirector.Instance.PlayAccessGranted();

        GameHUDController.Instance?.ShowToast("Ayarlar uygulandı ve kaydedildi.", AmberGlow);
    }

    private void ApplyLivePreview(SettingsData data)
    {
        ApplyLiveBrightness(Mathf.Clamp(data.brightness, 0.25f, 1.25f));
        ApplyLiveFov(Mathf.Clamp(data.horizFov, 70, 105));

        AudioDirector.MasterVolume = Mathf.Clamp01(data.masterVol);
        AudioDirector.MusicVolume = Mathf.Clamp01(data.musicVol);
        AudioDirector.SfxVolume = Mathf.Clamp01(data.sfxVol);
        AudioDirector.HeartbeatEnabled = data.heartbeat;
        AudioDirector.UiSfxEnabled = data.uiSfx;

        var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
        if (cam != null)
        {
            cam.mouseSensitivity = Mathf.Clamp(data.sensitivity, 0.5f, 6.0f);
            cam.invertMouseY = data.invertY;
            cam.cameraShakeEnabled = data.camShake;
        }

        var pi = FindFirstObjectByType<PlayerInteraction>();
        if (pi != null)
            pi.holdDuration = HoldDurations[Mathf.Clamp(data.holdIndex, 0, HoldDurations.Length - 1)];

        var fl = FindFirstObjectByType<HelmetFlashlight>();
        if (fl != null)
            fl.startTurnedOn = data.flashStart;
    }

    private static void ApplyLiveBrightness(float brightness)
    {
        if (!Application.isPlaying) return;
        var volGo = GameObject.Find("Sky and Fog Volume");
        var vol = volGo != null ? volGo.GetComponent<Volume>() : null;
        if (vol != null && vol.profile != null && vol.profile.TryGet<Exposure>(out var exp))
        {
            exp.fixedExposure.overrideState = true;
            // Higher fixedExposure = darker scene; default 0.75 maps exactly to calibrated 1.18f
            exp.fixedExposure.value = 1.18f - (brightness - 0.75f) * 2.0f;
        }
    }

    private static void ApplyLiveFov(float horizFov)
    {
        var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
        if (cam != null)
            cam.cameraFOV = Mathf.Clamp(horizFov * 0.62f, 44f, 70f);
    }

    private static FullScreenMode ToFullScreenMode(int modeIdx)
    {
        return modeIdx switch
        {
            1 => FullScreenMode.FullScreenWindow,
            2 => FullScreenMode.Windowed,
            _ => FullScreenMode.ExclusiveFullScreen
        };
    }

    private void BuildLayout(RectTransform root)
    {
        TMP_FontAsset sciFiFont = SciFiUiSprites.GetSciFiDisplayFont();

        // 1. Fullscreen blueprint overlay grid
        var gridRt = CreateRect("BlueprintGridOverlay", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var gridImg = gridRt.gameObject.AddComponent<Image>();
        gridImg.sprite = SciFiUiSprites.FullSettingsGridSprite;
        gridImg.color = Color.white;
        gridImg.raycastTarget = false;

        // 2. Top-left Title + System Config Telemetry
        var titleGlow = CreateText("SettingsTitleGlow", root, "AYARLAR", 36f, new Color(1.0f, 0.78f, 0.45f, 0.22f), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) titleGlow.font = sciFiFont;
        titleGlow.characterSpacing = 3.5f;
        SetAnchors(titleGlow.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(51f, -81f), new Vector2(280f, -31f));

        var title = CreateText("SettingsTitle", root, "AYARLAR", 36f, new Color32(0xF6, 0xEE, 0xE2, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) title.font = sciFiFont;
        title.characterSpacing = 3.5f;
        SetAnchors(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50f, -80f), new Vector2(280f, -32f));

        // Micro telemetry tag right next to AYARLAR
        var sysBadge = CreateText("SysConfigBadge", root, "[  SYS.CONFIG // SECTOR 9  ]", 7.8f, new Color32(0x7B, 0x97, 0xAC, 255), FontStyles.Bold, TextAlignmentOptions.TopLeft);
        if (sciFiFont != null) sysBadge.font = sciFiFont;
        SetAnchors(sysBadge.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(246f, -66f), new Vector2(430f, -38f));

        var warnGo = new GameObject("SysWarnIcon", typeof(RectTransform), typeof(Image));
        warnGo.transform.SetParent(root, false);
        var warnRt = warnGo.GetComponent<RectTransform>();
        warnRt.anchorMin = new Vector2(0, 1);
        warnRt.anchorMax = new Vector2(0, 1);
        warnRt.pivot = new Vector2(0, 1);
        warnRt.anchoredPosition = new Vector2(256f, -54f);
        warnRt.sizeDelta = new Vector2(13f, 13f);
        var warnImg = warnGo.GetComponent<Image>();
        warnImg.sprite = SciFiUiSprites.IconWarningSprite;
        warnImg.color = new Color32(0x88, 0xA4, 0xBA, 220);
        warnImg.raycastTarget = false;

        CreateSolidEdge("SysMicroLine1", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(274f, -60f), new Vector2(316f, -58.5f), new Color(0.45f, 0.60f, 0.72f, 0.50f));
        CreateSolidEdge("SysMicroLine2", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(274f, -64f), new Vector2(302f, -62.5f), new Color(0.45f, 0.60f, 0.72f, 0.35f));

        var subtitle = CreateText("SettingsSubtitle", root, "// SİSTEM YAPILANDIRMASI", 12.5f, new Color32(0x98, 0xAE, 0xC0, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(52f, -104f), new Vector2(380f, -80f));

        // 3. Category Tabs (4 tabs aligned over left container)
        string[] tabNames = { "GÖRÜNTÜ", "SES", "KONTROLLER", "OYNANIŞ" };
        tabs.Clear();

        // Main Left Container
        var containerRt = CreatePanel("SettingsMainContainer", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50f, -204f), new Vector2(762f, 404f), new Vector2(0, 1), GlassPanelBg);
        containerRt.GetComponent<Image>().raycastTarget = false;
        AddBoxBorderAndBrackets(containerRt, new Color(0.36f, 0.49f, 0.60f, 0.65f), new Color(0.58f, 0.75f, 0.88f, 0.85f));

        for (int i = 0; i < tabNames.Length; i++)
        {
            float x = 50f + i * 194f;
            var tabRt = CreateRect($"Tab_{i}", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -176f), new Vector2(x + 180f, -134f));

            var bgImg = AddChildImage("Bg", tabRt, SciFiUiSprites.TabBgSprite, SlateFill, false);
            var borderImg = AddChildImage("Border", tabRt, SciFiUiSprites.TabBorderSprite, SlateBorder, true);
            var accentRt = CreateRect("LeftAccent", tabRt, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1f, 3f), new Vector2(5.5f, -3f));
            var accentImg = accentRt.gameObject.AddComponent<Image>();
            accentImg.color = AmberGlow;
            accentImg.raycastTarget = false;

            var lbl = CreateText("Label", tabRt, tabNames[i], 13.8f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            SetAnchors(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));

            var chevGo = new GameObject("Chevron", typeof(RectTransform), typeof(Image));
            chevGo.transform.SetParent(tabRt, false);
            var chevRt = chevGo.GetComponent<RectTransform>();
            chevRt.anchorMin = new Vector2(1f, 0.5f);
            chevRt.anchorMax = new Vector2(1f, 0.5f);
            chevRt.pivot = new Vector2(0.5f, 0.5f);
            chevRt.anchoredPosition = new Vector2(-18f, 0f);
            chevRt.sizeDelta = new Vector2(12f, 12f);
            var chevImg = chevGo.GetComponent<Image>();
            chevImg.sprite = SciFiUiSprites.IconChevronSprite;
            chevImg.color = AmberGlow;
            chevImg.raycastTarget = false;

            var pageRt = CreateRect($"Page_{i}", containerRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            int capturedIdx = i;
            var btn = tabRt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            btn.targetGraphic = bgImg;
            btn.onClick.AddListener(() =>
            {
                AudioDirector.Instance?.PlayUiClick();
                SelectTab(capturedIdx);
            });

            tabs.Add(new TabVisual
            {
                bg = bgImg,
                border = borderImg,
                leftAccent = accentImg,
                chevron = chevImg,
                label = lbl,
                page = pageRt.gameObject
            });
        }

        // Build content of the 4 pages
        BuildDisplayPage(tabs[0].page.GetComponent<RectTransform>(), sciFiFont);
        BuildAudioPage(tabs[1].page.GetComponent<RectTransform>(), sciFiFont);
        BuildControlsPage(tabs[2].page.GetComponent<RectTransform>(), sciFiFont);
        BuildGameplayPage(tabs[3].page.GetComponent<RectTransform>(), sciFiFont);

        // 4. Right Hardware Diagnostics Card
        BuildHardwareCard(root, sciFiFont);

        // 5. Bottom Footer (< GERİ DÖN, Telemetry, UYGULA)
        BuildFooter(root, sciFiFont);
    }

    private void BuildDisplayPage(RectTransform page, TMP_FontAsset sciFiFont)
    {
        float y = -18f;
        const float stepY = 63f;

        AddStepperRow(page, y, "ÇÖZÜNÜRLÜK", sciFiFont,
            () => resolutions[Mathf.Clamp(draft.resIndex, 0, resolutions.Count - 1)].label,
            dir =>
            {
                draft.resIndex = (draft.resIndex + dir + resolutions.Count) % resolutions.Count;
            });
        y -= stepY;

        AddStepperRow(page, y, "GÖRÜNTÜ MODU", null,
            () => ScreenModeLabels[Mathf.Clamp(draft.screenModeIndex, 0, ScreenModeLabels.Length - 1)],
            dir =>
            {
                draft.screenModeIndex = (draft.screenModeIndex + dir + ScreenModeLabels.Length) % ScreenModeLabels.Length;
            });
        y -= stepY;

        AddStepperRow(page, y, "GRAFİK KALİTESİ", null,
            () => QualityLabels[Mathf.Clamp(draft.qualityDisplayIdx, 0, QualityLabels.Length - 1)],
            dir =>
            {
                draft.qualityDisplayIdx = (draft.qualityDisplayIdx + dir + QualityLabels.Length) % QualityLabels.Length;
            });
        y -= stepY;

        AddToggleRow(page, y, "V-SYNC",
            () => draft.vsync,
            v => draft.vsync = v);
        y -= stepY;

        AddSliderRow(page, y, "PARLAKLIK", 0.25f, 1.25f, sciFiFont,
            () => draft.brightness,
            v =>
            {
                draft.brightness = v;
                ApplyLiveBrightness(v);
            },
            v => $"{Mathf.RoundToInt(v * 100f)}%");
        y -= stepY;

        AddSliderRow(page, y, "GÖRÜŞ ALANI (FOV)", 70f, 105f, sciFiFont,
            () => draft.horizFov,
            v =>
            {
                draft.horizFov = Mathf.RoundToInt(v);
                ApplyLiveFov(draft.horizFov);
            },
            v => $"{Mathf.RoundToInt(v)}°",
            true);
    }

    private void BuildAudioPage(RectTransform page, TMP_FontAsset sciFiFont)
    {
        float y = -18f;
        const float stepY = 63f;

        AddSliderRow(page, y, "ANA SES DÜZEYİ", 0f, 1f, sciFiFont,
            () => draft.masterVol,
            v =>
            {
                draft.masterVol = v;
                AudioDirector.MasterVolume = v;
            },
            v => $"{Mathf.RoundToInt(v * 100f)}%");
        y -= stepY;

        AddSliderRow(page, y, "ORTAM / GERİLİM MÜZİĞİ", 0f, 1f, sciFiFont,
            () => draft.musicVol,
            v =>
            {
                draft.musicVol = v;
                AudioDirector.MusicVolume = v;
            },
            v => $"{Mathf.RoundToInt(v * 100f)}%");
        y -= stepY;

        AddSliderRow(page, y, "SES EFEKTLERİ (SFX)", 0f, 1f, sciFiFont,
            () => draft.sfxVol,
            v =>
            {
                draft.sfxVol = v;
                AudioDirector.SfxVolume = v;
            },
            v => $"{Mathf.RoundToInt(v * 100f)}%");
        y -= stepY;

        AddToggleRow(page, y, "GERİLİM KALP ATIŞI",
            () => draft.heartbeat,
            v =>
            {
                draft.heartbeat = v;
                AudioDirector.HeartbeatEnabled = v;
            });
        y -= stepY;

        AddToggleRow(page, y, "MENÜ SESLERİ",
            () => draft.uiSfx,
            v =>
            {
                draft.uiSfx = v;
                AudioDirector.UiSfxEnabled = v;
            });
    }

    private void BuildControlsPage(RectTransform page, TMP_FontAsset sciFiFont)
    {
        AddSliderRow(page, -18f, "FARE HASSASİYETİ", 0.5f, 6.0f, sciFiFont,
            () => draft.sensitivity,
            v =>
            {
                draft.sensitivity = v;
                var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
                if (cam != null) cam.mouseSensitivity = v;
            },
            v => $"{v:0.0}x");

        AddToggleRow(page, -81f, "DİKEY EKSENİ TERS ÇEVİR (Y)",
            () => draft.invertY,
            v =>
            {
                draft.invertY = v;
                var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
                if (cam != null) cam.invertMouseY = v;
            });

        CreateSolidEdge("CtrlSepLine", page, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22f, -142f), new Vector2(-22f, -141f), new Color(0.38f, 0.52f, 0.64f, 0.45f));

        var hdr = CreateText("KeybindsTitle", page, "TUŞ ATAMALARI  //  KONTROL REHBERİ", 10.5f, new Color32(0x88, 0xB4, 0xD0, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22f, -166f), new Vector2(-22f, -146f));

        (string key, string desc)[] leftBinds =
        {
            ("W A S D", "Hareket Et"),
            ("SHIFT", "Koş"),
            ("CTRL", "Eğilme (Gizlilik)"),
            ("SPACE", "Zıpla"),
            ("E (Basılı Tut)", "Etkileşim / Eşya Al"),
            ("F", "Kask Fenerini Aç / Kapat")
        };
        (string key, string desc)[] rightBinds =
        {
            ("Q", "Sinyal Yemi Fırlat"),
            ("V", "Yol İzini Göster"),
            ("TAB", "Holografik Envanter"),
            ("J", "Veri Kayıt Arşivi"),
            ("1  /  2", "O2 Tüpü / Medkit Kullan"),
            ("ESC", "Duraklat / Geri")
        };

        for (int i = 0; i < leftBinds.Length; i++)
        {
            float yTop = -172f - i * 36f;
            BuildKeybindChip(page, leftBinds[i].key, leftBinds[i].desc, 22f, yTop, 352f);
            BuildKeybindChip(page, rightBinds[i].key, rightBinds[i].desc, 388f, yTop, 352f);
        }
    }

    private void BuildGameplayPage(RectTransform page, TMP_FontAsset sciFiFont)
    {
        float y = -18f;
        const float stepY = 63f;

        AddToggleRow(page, y, "KAMERA SARSINTISI",
            () => draft.camShake,
            v =>
            {
                draft.camShake = v;
                var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
                if (cam != null) cam.cameraShakeEnabled = v;
            });
        y -= stepY;

        AddStepperRow(page, y, "ETKİLEŞİM BASILI TUTMA", null,
            () => HoldLabels[Mathf.Clamp(draft.holdIndex, 0, HoldLabels.Length - 1)],
            dir =>
            {
                draft.holdIndex = (draft.holdIndex + dir + HoldLabels.Length) % HoldLabels.Length;
                var pi = FindFirstObjectByType<PlayerInteraction>();
                if (pi != null) pi.holdDuration = HoldDurations[draft.holdIndex];
            });
        y -= stepY;

        AddToggleRow(page, y, "KASK FENERİ BAŞLANGIÇ",
            () => draft.flashStart,
            v =>
            {
                draft.flashStart = v;
                var fl = FindFirstObjectByType<HelmetFlashlight>();
                if (fl != null) fl.startTurnedOn = v;
            });
        y -= stepY;

        AddToggleRow(page, y, "GİRİŞ SİNEMATİĞİ",
            () => draft.playIntro,
            v => draft.playIntro = v);
    }

    private RectTransform CreateRowShell(RectTransform page, float yTop, string label)
    {
        var rowRt = CreateRect($"Row_{label}", page, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20f, yTop - 51f), new Vector2(742f, yTop));
        var rowBg = rowRt.gameObject.AddComponent<Image>();
        rowBg.sprite = SciFiUiSprites.SettingsRowSprite;
        rowBg.color = Color.white;
        rowBg.raycastTarget = false;

        var lbl = CreateText("RowLabel", rowRt, label, 13.5f, new Color32(0xE2, 0xEA, 0xF2, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(lbl.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(20f, 0f), new Vector2(335f, 0f));
        return rowRt;
    }

    private void AddStepperRow(RectTransform page, float yTop, string label, TMP_FontAsset valueFont, Func<string> getValue, Action<int> stepDir)
    {
        var row = CreateRowShell(page, yTop, label);

        var valTxt = CreateText("Value", row, getValue(), 13.8f, new Color32(0xEB, 0xF2, 0xF8, 255), FontStyles.Bold, TextAlignmentOptions.Center);
        if (valueFont != null) valTxt.font = valueFont;
        SetAnchors(valTxt.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(382f, 0f), new Vector2(664f, 0f));

        CreateArrowBtn("PrevBtn", row, new Vector2(360f, 0f), true, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            stepDir(-1);
            valTxt.text = getValue();
        });

        CreateArrowBtn("NextBtn", row, new Vector2(686f, 0f), false, () =>
        {
            AudioDirector.Instance?.PlayUiClick();
            stepDir(+1);
            valTxt.text = getValue();
        });

        refreshAllControls += () => valTxt.text = getValue();
    }

    private void CreateArrowBtn(string name, RectTransform parent, Vector2 anchoredPos, bool flipLeft, Action onClick)
    {
        var rt = CreatePanel(name, parent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), anchoredPos, new Vector2(36f, 36f), new Vector2(0.5f, 0.5f), Color.clear);
        var chevGo = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
        chevGo.transform.SetParent(rt, false);
        var chevRt = chevGo.GetComponent<RectTransform>();
        chevRt.anchorMin = new Vector2(0.5f, 0.5f);
        chevRt.anchorMax = new Vector2(0.5f, 0.5f);
        chevRt.sizeDelta = new Vector2(16f, 16f);
        if (flipLeft) chevRt.localRotation = Quaternion.Euler(0f, 0f, 180f);

        var img = chevGo.GetComponent<Image>();
        img.sprite = SciFiUiSprites.IconChevronSprite;
        Color norm = new Color32(0x9C, 0xB4, 0xC8, 255);
        Color hov = AmberGlow;

        var hover = rt.gameObject.AddComponent<SciFiHoverTint>();
        hover.Init(img, norm, hov);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => onClick?.Invoke());
    }

    private void AddToggleRow(RectTransform page, float yTop, string label, Func<bool> getVal, Action<bool> setVal)
    {
        var row = CreateRowShell(page, yTop, label);

        var pillRt = CreateRect("TogglePill", row, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-118f, -15f), new Vector2(-18f, 15f));
        var trackImg = pillRt.gameObject.AddComponent<Image>();
        trackImg.sprite = SciFiUiSprites.TogglePillTrackSprite;

        var borderImg = AddChildImage("Border", pillRt, SciFiUiSprites.TogglePillBorderSprite, AmberBorder, true);

        var stateTxt = CreateText("StateText", pillRt, "", 11.2f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);

        var knobGo = new GameObject("Knob", typeof(RectTransform), typeof(Image));
        knobGo.transform.SetParent(pillRt, false);
        var knobRt = knobGo.GetComponent<RectTransform>();
        knobRt.anchorMin = new Vector2(0.5f, 0.5f);
        knobRt.anchorMax = new Vector2(0.5f, 0.5f);
        knobRt.sizeDelta = new Vector2(22f, 22f);
        var knobImg = knobGo.GetComponent<Image>();
        knobImg.sprite = SciFiUiSprites.ToggleKnobSprite;
        knobImg.raycastTarget = false;

        void SyncVisual()
        {
            bool on = getVal();
            trackImg.color = on ? new Color(0.72f, 0.42f, 0.12f, 0.45f) : new Color(0.08f, 0.13f, 0.18f, 0.85f);
            borderImg.color = on ? new Color(1.0f, 0.65f, 0.24f, 0.95f) : new Color(0.36f, 0.49f, 0.60f, 0.78f);
            knobImg.color = on ? new Color(1.0f, 0.68f, 0.25f, 1.0f) : new Color(0.48f, 0.61f, 0.72f, 0.95f);
            knobRt.anchoredPosition = on ? new Vector2(33f, 0f) : new Vector2(-33f, 0f);
            stateTxt.text = on ? "AÇIK" : "KAPALI";
            stateTxt.color = on ? new Color32(0xFF, 0xEA, 0xCB, 255) : new Color32(0x98, 0xB0, 0xC4, 255);
            SetAnchors(stateTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(on ? 10f : 26f, 0f), new Vector2(on ? -28f : -8f, 0f));
        }

        SyncVisual();
        refreshAllControls += SyncVisual;

        var btn = pillRt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            AudioDirector.Instance?.PlayUiClick();
            setVal(!getVal());
            SyncVisual();
        });
    }

    private void AddSliderRow(RectTransform page, float yTop, string label, float min, float max, TMP_FontAsset valFont, Func<float> getVal, Action<float> setVal, Func<float, string> formatVal, bool wholeNumbers = false)
    {
        var row = CreateRowShell(page, yTop, label);

        var readout = CreateText("Readout", row, formatVal(getVal()), 13.5f, new Color32(0xE8, 0xF0, 0xF6, 255), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        if (valFont != null) readout.font = valFont;
        SetAnchors(readout.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-88f, 0f), new Vector2(-18f, 0f));

        var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Image), typeof(Slider));
        sliderGo.transform.SetParent(row, false);
        var srt = sliderGo.GetComponent<RectTransform>();
        SetAnchors(srt, new Vector2(0, 0), new Vector2(1, 1), new Vector2(348f, 6f), new Vector2(-94f, -6f));

        var hitImg = sliderGo.GetComponent<Image>();
        hitImg.color = Color.clear;
        hitImg.raycastTarget = true;

        // Dark recessed track groove
        var groove = CreatePanel("Groove", srt, new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(0, 5f), new Vector2(0.5f, 0.5f), new Color(0.03f, 0.05f, 0.08f, 0.92f));
        SetAnchors(groove, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -2.5f), new Vector2(0, 2.5f));
        groove.GetComponent<Image>().raycastTarget = false;

        // Glowing amber fill
        var fillArea = CreateRect("FillArea", srt, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -9f), new Vector2(0, 9f));
        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(fillArea, false);
        var fillRt = fillGo.GetComponent<RectTransform>();
        SetAnchors(fillRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var fillImg = fillGo.GetComponent<Image>();
        fillImg.sprite = SciFiUiSprites.AmberSliderFillSprite;
        fillImg.color = new Color(1.0f, 0.64f, 0.22f, 0.95f);
        fillImg.raycastTarget = false;

        // Slim vertical amber handle tick
        var handleArea = CreateRect("HandleArea", srt, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
        var handleRt = CreatePanel("Handle", handleArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 21f), new Vector2(0.5f, 0.5f), new Color32(0xFF, 0xD2, 0x8C, 255));
        var handleImg = handleRt.GetComponent<Image>();
        handleImg.raycastTarget = true;

        var slider = sliderGo.GetComponent<Slider>();
        slider.transition = Selectable.Transition.ColorTint;
        slider.targetGraphic = handleImg;
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = wholeNumbers;

        bool suppress = false;
        void SyncSlider()
        {
            suppress = true;
            float v = Mathf.Clamp(getVal(), min, max);
            slider.value = v;
            readout.text = formatVal(v);
            suppress = false;
        }

        SyncSlider();
        refreshAllControls += SyncSlider;

        slider.onValueChanged.AddListener(v =>
        {
            if (suppress) return;
            setVal(v);
            readout.text = formatVal(v);
        });
    }

    private void BuildKeybindChip(RectTransform page, string keyLabel, string actionDesc, float x, float yTop, float width)
    {
        var row = CreatePanel($"Chip_{keyLabel}", page, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, yTop), new Vector2(width, 31f), new Vector2(0, 1), new Color(0.06f, 0.095f, 0.135f, 0.76f));
        row.GetComponent<Image>().raycastTarget = false;
        AddSimpleBorder(row, new Color(0.32f, 0.45f, 0.56f, 0.45f), 1f);

        var badge = CreatePanel("KeyBadge", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(7f, 0f), new Vector2(104f, 21f), new Vector2(0, 0.5f), new Color(0.11f, 0.08f, 0.045f, 0.90f));
        badge.GetComponent<Image>().raycastTarget = false;
        AddSimpleBorder(badge, new Color(0.95f, 0.62f, 0.22f, 0.62f), 1f);

        var kTxt = CreateText("Key", badge, keyLabel, 10.2f, AmberGlow, FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(kTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f));

        var dTxt = CreateText("Desc", row, actionDesc, 11.8f, new Color32(0xDF, 0xE9, 0xF2, 255), FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        SetAnchors(dTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(120f, 0f), new Vector2(-8f, 0f));
    }

    private void BuildHardwareCard(RectTransform root, TMP_FontAsset sciFiFont)
    {
        var card = CreatePanel("HardwareStatusCard", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(858f, -204f), new Vector2(372f, 188f), new Vector2(0, 1), new Color(0.036f, 0.062f, 0.092f, 0.72f));
        card.GetComponent<Image>().raycastTarget = false;
        AddBoxBorderAndBrackets(card, new Color(0.36f, 0.49f, 0.60f, 0.62f), new Color(0.58f, 0.75f, 0.88f, 0.82f));

        AddChildImage("DiagGrid", card, SciFiUiSprites.HardwareDiagGridSprite, Color.white, true);

        // Subtle left-column telemetry labels (matching mockup atmosphere)
        var leftMicro = CreateText("LeftDiagMicro", card,
            "ALLOC PROTOCOL\n\nMEMORY BUFFER\n\nSENSOR ARRAY",
            6.5f, new Color32(0x6D, 0x8C, 0xA6, 175), FontStyles.Bold, TextAlignmentOptions.TopLeft);
        if (sciFiFont != null) leftMicro.font = sciFiFont;
        SetAnchors(leftMicro.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(74f, -86f), new Vector2(190f, -14f));

        // Right diagnostics header
        var hdr = CreateText("DiagHeader", card, "DONANIM DURUMU", 9.5f, new Color32(0xDF, 0xEB, 0xF5, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        SetAnchors(hdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(218f, -26f), new Vector2(-12f, -10f));

        var subHdr = CreateText("DiagSub", card, "// HARDWARE STATUS", 7.4f, new Color32(0x75, 0x95, 0xAE, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) subHdr.font = sciFiFont;
        SetAnchors(subHdr.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(218f, -40f), new Vector2(-12f, -26f));

        (gpuLoadText, gpuLoadFill) = CreateDiagMeter(card, -48f, sciFiFont, new Color(0.86f, 0.68f, 0.36f, 0.92f));
        (vramText, vramFill) = CreateDiagMeter(card, -75f, sciFiFont, new Color(0.45f, 0.72f, 0.90f, 0.92f));
        (fpsText, fpsFill) = CreateDiagMeter(card, -102f, sciFiFont, new Color(0.48f, 0.78f, 0.65f, 0.92f));

        var cardStamp = CreateText("CardStamp", card, "THETA-9 // SYSTEM LOCKDOWN\nUI REV. 4.02 // SECTOR 9", 6.4f, new Color32(0x6C, 0x87, 0x9C, 210), FontStyles.Bold, TextAlignmentOptions.BottomRight);
        if (sciFiFont != null) cardStamp.font = sciFiFont;
        SetAnchors(cardStamp.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(140f, 8f), new Vector2(-12f, 34f));
    }

    private (TextMeshProUGUI label, RectTransform fillRt) CreateDiagMeter(RectTransform card, float yTop, TMP_FontAsset sciFiFont, Color barColor)
    {
        var txt = CreateText("MetricTxt", card, "---", 8.2f, new Color32(0xB4, 0xC8, 0xD8, 255), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        if (sciFiFont != null) txt.font = sciFiFont;
        SetAnchors(txt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(218f, yTop - 13f), new Vector2(-12f, yTop));

        var track = CreatePanel("Track", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(218f, yTop - 16f), new Vector2(132f, 4f), new Vector2(0, 1), new Color(0.08f, 0.13f, 0.18f, 0.90f));
        track.GetComponent<Image>().raycastTarget = false;

        var fillRt = CreatePanel("Fill", track, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f), barColor);
        SetAnchors(fillRt, Vector2.zero, new Vector2(0.6f, 1f), Vector2.zero, Vector2.zero);
        fillRt.GetComponent<Image>().raycastTarget = false;

        return (txt, fillRt);
    }

    private void BuildFooter(RectTransform root, TMP_FontAsset sciFiFont)
    {
        // Bottom-left < GERİ DÖN
        var backRt = CreateRect("BackButton", root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(50f, 26f), new Vector2(246f, 68f));
        var backBg = AddChildImage("Bg", backRt, SciFiUiSprites.DoubleChamferBgSprite, SlateFill, false);
        var backBorder = AddChildImage("Border", backRt, SciFiUiSprites.DoubleChamferBorderSprite, new Color(0.42f, 0.56f, 0.68f, 0.85f), true);

        var leftChevGo = new GameObject("BackChevron", typeof(RectTransform), typeof(Image));
        leftChevGo.transform.SetParent(backRt, false);
        var lcRt = leftChevGo.GetComponent<RectTransform>();
        lcRt.anchorMin = new Vector2(0, 0.5f);
        lcRt.anchorMax = new Vector2(0, 0.5f);
        lcRt.pivot = new Vector2(0.5f, 0.5f);
        lcRt.anchoredPosition = new Vector2(24f, 0f);
        lcRt.sizeDelta = new Vector2(15f, 15f);
        lcRt.localRotation = Quaternion.Euler(0f, 0f, 180f);
        var lcImg = leftChevGo.GetComponent<Image>();
        lcImg.sprite = SciFiUiSprites.IconChevronSprite;
        lcImg.color = new Color32(0x9A, 0xB2, 0xC6, 255);
        lcImg.raycastTarget = false;

        var backTxt = CreateText("Label", backRt, "GERİ DÖN", 14.2f, new Color32(0xE0, 0xEA, 0xF2, 255), FontStyles.Bold, TextAlignmentOptions.Center);
        SetAnchors(backTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(30f, 0f), new Vector2(-10f, 0f));

        var backHover = backRt.gameObject.AddComponent<SciFiHoverTint>();
        backHover.Init(backBorder, new Color(0.42f, 0.56f, 0.68f, 0.85f), AmberBorder);

        var backBtn = backRt.gameObject.AddComponent<Button>();
        backBtn.transition = Selectable.Transition.ColorTint;
        backBtn.targetGraphic = backBg;
        backBtn.onClick.AddListener(() =>
        {
            AudioDirector.Instance?.PlayUiClick();
            onRequestClose?.Invoke();
        });

        // Bottom-center-left telemetry stamp
        var footerStamp = CreateText("FooterTelemetry", root, "THETA-9 // SYSTEM LOCKDOWN\nUI REV. 4.02 // SECTOR 9", 9.0f, new Color32(0x6C, 0x84, 0x98, 255), FontStyles.Bold, TextAlignmentOptions.BottomLeft);
        if (sciFiFont != null) footerStamp.font = sciFiFont;
        SetAnchors(footerStamp.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(276f, 24f), new Vector2(540f, 58f));

        // Bottom-right glowing amber UYGULA button
        var applyRt = CreateRect("ApplyButton", root, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-250f, 26f), new Vector2(-50f, 70f));

        var haloGo = new GameObject("GlowHalo", typeof(RectTransform), typeof(Image));
        haloGo.transform.SetParent(applyRt, false);
        var haloRt = haloGo.GetComponent<RectTransform>();
        haloRt.anchorMin = Vector2.zero;
        haloRt.anchorMax = Vector2.one;
        haloRt.offsetMin = new Vector2(-18f, -18f);
        haloRt.offsetMax = new Vector2(18f, 18f);
        var haloImg = haloGo.GetComponent<Image>();
        haloImg.sprite = SciFiUiSprites.AmberGlowHaloSprite;
        haloImg.color = new Color(1.0f, 0.58f, 0.14f, 0.65f);
        haloImg.raycastTarget = false;

        var applyBg = AddChildImage("Bg", applyRt, SciFiUiSprites.DoubleChamferBgSprite, new Color(0.44f, 0.26f, 0.10f, 0.92f), false);
        var applyBorder = AddChildImage("Border", applyRt, SciFiUiSprites.DoubleChamferBorderSprite, AmberGlow, true);

        var applyTxt = CreateText("Label", applyRt, "UYGULA", 15.5f, new Color32(0xFF, 0xF6, 0xE6, 255), FontStyles.Bold, TextAlignmentOptions.Center);
        if (sciFiFont != null) applyTxt.font = sciFiFont;
        applyTxt.characterSpacing = 2.5f;
        SetAnchors(applyTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));

        var applyHover = applyRt.gameObject.AddComponent<SciFiHoverTint>();
        applyHover.Init(haloImg, new Color(1.0f, 0.58f, 0.14f, 0.65f), new Color(1.0f, 0.70f, 0.25f, 0.95f));

        var applyBtn = applyRt.gameObject.AddComponent<Button>();
        applyBtn.transition = Selectable.Transition.ColorTint;
        applyBtn.targetGraphic = applyBg;
        applyBtn.onClick.AddListener(CommitDraftAndSave);
    }

    private Image AddChildImage(string name, RectTransform parent, Sprite sprite, Color color, bool fullStretch)
    {
        var rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (fullStretch) img.raycastTarget = false;
        return img;
    }

    private void AddBoxBorderAndBrackets(RectTransform parent, Color borderColor, Color bracketColor)
    {
        AddSimpleBorder(parent, borderColor, 1.2f);
        const float len = 14f;
        const float th = 2f;
        // Top-left
        CreateSolidEdge("TL_H", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -th), new Vector2(len, 0), bracketColor);
        CreateSolidEdge("TL_V", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -len), new Vector2(th, 0), bracketColor);
        // Top-right
        CreateSolidEdge("TR_H", parent, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-len, -th), new Vector2(0, 0), bracketColor);
        CreateSolidEdge("TR_V", parent, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-th, -len), new Vector2(0, 0), bracketColor);
        // Bottom-left
        CreateSolidEdge("BL_H", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(len, th), bracketColor);
        CreateSolidEdge("BL_V", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(th, len), bracketColor);
        // Bottom-right
        CreateSolidEdge("BR_H", parent, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-len, 0), new Vector2(0, th), bracketColor);
        CreateSolidEdge("BR_V", parent, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-th, 0), new Vector2(0, len), bracketColor);
    }

    private void AddSimpleBorder(RectTransform parent, Color color, float th)
    {
        CreateSolidEdge("B_Top", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -th), Vector2.zero, color);
        CreateSolidEdge("B_Bot", parent, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, th), color);
        CreateSolidEdge("B_Lft", parent, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(th, 0), color);
        CreateSolidEdge("B_Rgt", parent, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-th, 0), Vector2.zero, color);
    }

    private RectTransform CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        return rt;
    }

    private RectTransform CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.GetComponent<Image>().color = color;
        return rt;
    }

    private void CreateSolidEdge(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
    {
        var rt = CreateRect(name, parent, aMin, aMax, oMin, oMax);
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

    private void SetAnchors(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
    }
}
