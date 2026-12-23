using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Title,
    Intro,
    Ending,
    Playing,
    Paused,
    Won,
    Lost
}

/// <summary>
/// Single owner of run state, pause/log modals, run timer, and win/loss transitions.
/// </summary>
public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    public GameState State { get; private set; } = GameState.Title;
    public bool IsLogModalOpen { get; private set; }
    public bool IsInventoryOpen { get; private set; }
    public bool IsPlaying => State == GameState.Playing && !IsLogModalOpen;
    public float ElapsedSeconds { get; private set; }
    public float IntroElapsed { get; private set; }
    public float IntroDuration { get; private set; } = 18.66f;
    public float IntroProgress => Mathf.Clamp01(IntroElapsed / Mathf.Max(0.1f, IntroDuration));
    public float IntroKaraStart { get; private set; } = 2.85f;
    public float IntroKaraEnd { get; private set; } = 11.35f;
    public float IntroIdrisStart { get; private set; } = 11.90f;
    public float IntroIdrisEnd { get; private set; } = 17.76f;
    public float IntroVisorBootTime { get; private set; } = 16.81f;
    public float IntroRetractStart { get; private set; } = 17.26f;
    public float IntroRigBarsStart { get; private set; } = 17.71f;

    public float EndingElapsed { get; private set; }
    public float EndingDuration { get; private set; } = 22.59f;
    public float EndingProgress => Mathf.Clamp01(EndingElapsed / Mathf.Max(0.1f, EndingDuration));
    public float EndingIdrisStart { get; private set; } = 0.20f;
    public float EndingIdrisEnd { get; private set; } = 5.46f;
    public float EndingKaraStart { get; private set; } = 5.91f;
    public float EndingKaraEnd { get; private set; } = 12.28f;
    public float EndingIgnitionStart { get; private set; } = 5.76f;
    public float EndingLiftoffStart { get; private set; } = 10.13f;
    public float EndingSpaceStart { get; private set; } = 12.43f;
    public float EndingSystemStart { get; private set; } = 12.83f;
    public float EndingSystemEnd { get; private set; } = 21.24f;
    public string EndReason { get; private set; } = "";

    private bool introRumbleCueDone;
    private bool introHissCueDone;
    private bool introKaraCueDone;
    private bool introIdrisCueDone;
    private bool introVisorCueDone;
    private bool endingIdrisCueDone;
    private bool endingKaraCueDone;
    private bool endingSystemCueDone;

    public event Action<GameState> StateChanged;
    public event Action<StoryLogEntry> LogModalOpened;
    public event Action ArchiveOpened;
    public event Action LogModalClosed;
    public event Action<bool> InventoryToggled;

    private float storedSensitivity = 2.0f;

    public float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat("Karakule_Sensitivity", 2.0f);
        set
        {
            storedSensitivity = Mathf.Clamp(value, 0.5f, 6.0f);
            PlayerPrefs.SetFloat("Karakule_Sensitivity", storedSensitivity);
            var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
            if (cam != null) cam.mouseSensitivity = storedSensitivity;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Time.timeScale = 1f;
        storedSensitivity = MouseSensitivity;
        if (WayfinderLocator.Instance == null && FindFirstObjectByType<WayfinderLocator>() == null)
            gameObject.AddComponent<WayfinderLocator>();
    }

    private void Start()
    {
        var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
        if (cam != null) cam.mouseSensitivity = storedSensitivity;
        EnterTitle();
    }

    private void Update()
    {
        if (State == GameState.Title)
        {
            if (GameHUDController.Instance != null && GameHUDController.Instance.IsSettingsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    AudioDirector.Instance?.PlayUiClick();
                    GameHUDController.Instance.CloseSettings(true);
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            {
                AudioDirector.Instance?.PlayUiClick();
                StartGame();
            }
            return;
        }

        if (State == GameState.Intro)
        {
            IntroElapsed += Time.deltaTime;

            if (!introRumbleCueDone && IntroElapsed >= 0.15f)
            {
                introRumbleCueDone = true;
                AudioDirector.Instance?.PlayIntroRumble();
                AudioDirector.Instance?.PlaySiren(0.32f);
                AudioDirector.Instance?.SetTensionLevel(0.65f);
            }
            if (!introHissCueDone && IntroElapsed >= 2.3f)
            {
                introHissCueDone = true;
                AudioDirector.Instance?.PlayOxygenHiss(0.75f);
            }
            if (!introKaraCueDone && IntroElapsed >= IntroKaraStart)
            {
                introKaraCueDone = true;
                AudioDirector.Instance?.PlayVoiceIntroKara();
            }
            if (!introIdrisCueDone && IntroElapsed >= IntroIdrisStart)
            {
                introIdrisCueDone = true;
                AudioDirector.Instance?.PlayVoiceIntroIdris();
            }
            if (!introVisorCueDone && IntroElapsed >= IntroVisorBootTime)
            {
                introVisorCueDone = true;
                AudioDirector.Instance?.PlayAccessGranted();
            }

            if (IntroElapsed >= IntroDuration || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))
            {
                if (IntroElapsed < IntroDuration) AudioDirector.Instance?.PlayUiClick();
                FinishIntro();
            }
            return;
        }

        if (State == GameState.Playing)
        {
            if (IsLogModalOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.E))
                    CloseLogModal();
                return;
            }

            ElapsedSeconds += Time.deltaTime;

            if (IsInventoryOpen && Input.GetKeyDown(KeyCode.Return))
            {
                AudioDirector.Instance?.PlayUiClick();
                CloseInventory();
                OpenLogArchive();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                AudioDirector.Instance?.PlayUiClick();
                PauseGame();
                return;
            }

            if (Input.GetKeyDown(KeyCode.J))
            {
                AudioDirector.Instance?.PlayUiClick();
                CloseInventory();
                OpenLogArchive();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                AudioDirector.Instance?.PlayInventoryToggle(!IsInventoryOpen);
                ToggleInventory();
                return;
            }

            // Tactical tools & consumables
            var inv = PlayerInventory.Instance;
            var rm = FindFirstObjectByType<ResourceManager>();
            if (Input.GetKeyDown(KeyCode.Alpha1))
                inv?.UseOxygenCanister(rm);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                inv?.UseMedkit(rm);
            else if (Input.GetKeyDown(KeyCode.Q))
                TryThrowDecoyBolt();
            else if (Input.GetKeyDown(KeyCode.V))
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) WayfinderLocator.Instance?.PulseToCurrentObjective(pc.transform);
            }
        }
        else if (State == GameState.Ending)
        {
            EndingElapsed += Time.deltaTime;
            if (!endingIdrisCueDone && EndingElapsed >= EndingIdrisStart)
            {
                endingIdrisCueDone = true;
                AudioDirector.Instance?.PlayVoiceEndingIdris();
            }
            if (!endingKaraCueDone && EndingElapsed >= EndingKaraStart)
            {
                endingKaraCueDone = true;
                AudioDirector.Instance?.PlayVoiceEndingKara();
            }
            if (!endingSystemCueDone && EndingElapsed >= EndingSystemStart)
            {
                endingSystemCueDone = true;
                AudioDirector.Instance?.PlayVoiceEndingSystem();
            }
            if (EndingElapsed >= EndingDuration ||
                (EndingElapsed > 1.5f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))))
            {
                if (EndingElapsed < EndingDuration) AudioDirector.Instance?.PlayUiClick();
                TriggerVictory();
            }
            return;
        }
        else if (State == GameState.Paused)
        {
            if (GameHUDController.Instance != null && GameHUDController.Instance.IsSettingsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    AudioDirector.Instance?.PlayUiClick();
                    GameHUDController.Instance.CloseSettings(true);
                }
                return;
            }
            if (IsLogModalOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.E))
                    CloseLogModal();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                AudioDirector.Instance?.PlayUiClick();
                ResumeGame();
            }
        }
        else if (State == GameState.Lost || State == GameState.Won)
        {
            if (State == GameState.Lost && CheckpointSystem.HasCheckpoint && Input.GetKeyDown(KeyCode.C))
            {
                AudioDirector.Instance?.PlayUiClick();
                RetryFromCheckpoint();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                AudioDirector.Instance?.PlayUiClick();
                RestartLevel();
            }
        }
    }

    public void EnterTitle()
    {
        State = GameState.Title;
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        AudioDirector.Instance?.StopVoiceover();
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StateChanged?.Invoke(State);
    }

    private void ComputeIntroTimeline()
    {
        var ad = AudioDirector.Instance;
        float karaDur = ad != null ? ad.IntroKaraDuration : 8.50f;
        float idrisDur = ad != null ? ad.IntroIdrisDuration : 5.86f;

        IntroKaraStart = 2.85f;
        IntroKaraEnd = IntroKaraStart + karaDur;
        IntroIdrisStart = IntroKaraEnd + 0.55f;
        IntroIdrisEnd = IntroIdrisStart + idrisDur;
        IntroDuration = IntroIdrisEnd + 0.90f;
        IntroRetractStart = Mathf.Max(IntroKaraEnd + 0.35f, IntroDuration - 1.40f);
        IntroVisorBootTime = Mathf.Max(IntroKaraEnd + 0.15f, IntroRetractStart - 0.45f);
        IntroRigBarsStart = IntroRetractStart + 0.45f;
    }

    private void ComputeEndingTimeline()
    {
        var ad = AudioDirector.Instance;
        float idrisDur = ad != null ? ad.EndingIdrisDuration : 5.26f;
        float karaDur = ad != null ? ad.EndingKaraDuration : 6.37f;
        float sysDur = ad != null ? ad.EndingSystemDuration : 8.41f;

        EndingIdrisStart = 0.20f;
        EndingIdrisEnd = EndingIdrisStart + idrisDur;
        EndingKaraStart = EndingIdrisEnd + 0.45f;
        EndingKaraEnd = EndingKaraStart + karaDur;
        EndingIgnitionStart = Mathf.Max(2.2f, EndingKaraStart - 0.15f);
        EndingSpaceStart = Mathf.Max(EndingIgnitionStart + 3.3f, EndingKaraEnd + 0.15f);
        EndingLiftoffStart = EndingSpaceStart - 2.30f;
        EndingSystemStart = EndingSpaceStart + 0.40f;
        EndingSystemEnd = EndingSystemStart + sysDur;
        EndingDuration = EndingSystemEnd + 1.35f;
    }

    public void StartGame()
    {
        bool playIntro = PlayerPrefs.GetInt("Karakule_PlayIntro", 1) == 1;
        if (!playIntro)
        {
            FinishIntro();
            return;
        }

        // Play cinematic RIG wake-up sequence from Title screen
        ComputeIntroTimeline();
        State = GameState.Intro;
        IntroElapsed = 0f;
        introRumbleCueDone = false;
        introHissCueDone = false;
        introKaraCueDone = false;
        introIdrisCueDone = false;
        introVisorCueDone = false;
        AudioDirector.Instance?.StopVoiceover();
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StateChanged?.Invoke(State);
    }

    public void FinishIntro()
    {
        if (State != GameState.Intro && State != GameState.Title) return;
        State = GameState.Playing;
        AudioDirector.Instance?.StopVoiceover();
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        AudioDirector.Instance?.SetTensionLevel(0f);
        var fl = FindFirstObjectByType<HelmetFlashlight>();
        fl?.EnsureLightMatchesState();
        StateChanged?.Invoke(State);
        GameHUDController.Instance?.ShowToast("KARA-AI KARANTİNASI AKTİF — Çıkış için Sarı Kartı bul", Palette.AmberWarn);
    }

    public void ToggleInventory()
    {
        if (State != GameState.Playing) return;
        if (IsInventoryOpen) CloseInventory();
        else OpenInventory();
    }

    public void OpenInventory()
    {
        if (State != GameState.Playing || IsLogModalOpen) return;
        IsInventoryOpen = true;
        InventoryToggled?.Invoke(true);
    }

    public void CloseInventory(bool keepPaused = false)
    {
        if (!IsInventoryOpen) return;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
    }

    public void PauseGame()
    {
        if (State != GameState.Playing) return;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        State = GameState.Paused;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioDirector.ApplyGlobalVolumes();
        StateChanged?.Invoke(State);
    }

    public void ResumeGame()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        AudioDirector.ApplyGlobalVolumes();
        StateChanged?.Invoke(State);
    }

    public void OpenLogModal(StoryLogEntry entry)
    {
        if (State != GameState.Playing || entry == null) return;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        IsLogModalOpen = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        LogModalOpened?.Invoke(entry);
    }

    public void OpenLogArchive()
    {
        if (State != GameState.Playing && State != GameState.Paused) return;
        IsLogModalOpen = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ArchiveOpened?.Invoke();
    }

    private void TryThrowDecoyBolt()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;
        if (!inv.ConsumeDecoyBolt())
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast("Sinyal Yemi kalmadı!", Palette.AmberWarn);
            return;
        }
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
            DecoyBolt.ThrowFromPlayer(pc.transform, Camera.main);
    }

    public void OpenLatestLogOrBriefing()
    {
        var inv = PlayerInventory.Instance;
        var keys = FindFirstObjectByType<PlayerKeycards>();
        var itemsList = new System.Collections.Generic.List<string>();
        if (keys != null && keys.HasKeycard("GuvenlikKarti")) itemsList.Add("Sarı Güvenlik Kartı");
        if (keys != null && keys.HasKeycard("MaviKart")) itemsList.Add("Mavi Güvenlik Kartı");
        if (keys != null && keys.HasKeycard("KirmiziKart")) itemsList.Add("Kırmızı Komuta Kartı");
        if (inv != null && inv.HasItem("PasliAnahtar")) itemsList.Add("Revir Anahtarı");
        if (inv != null && inv.HasItem("Kablo")) itemsList.Add("Yüksek Voltaj Kablosu");
        if (inv != null && inv.HasItem("GucHucresi")) itemsList.Add("Güç Çekirdeği Pili");
        if (inv != null && inv.HasItem("AktarmaDislisi")) itemsList.Add("Aktarma Dişlisi");
        if (inv != null && inv.HasItem("BasincVanasi")) itemsList.Add("Basınç Vanası");
        if (inv != null && inv.HasItem("KapsulCipi")) itemsList.Add("Kapsül Başlatma Çipi");

        string invLine = $"Oksijen Tüpü [1]: {inv?.PortableOxygenCount ?? 0}  |  Medkit [2]: {inv?.MedkitCount ?? 0}  |  Sinyal Yemi [Q]: {inv?.DecoyBoltCount ?? 0}" +
                         (itemsList.Count > 0 ? $"\nEşyalar: {string.Join(", ", itemsList)}" : "\nEşyalar: Henüz yok");

        StoryLogEntry entry = null;
        if (inv != null && inv.CollectedLogIds.Count > 0)
        {
            var last = GameStoryData.GetLog(inv.CollectedLogIds[inv.CollectedLogIds.Count - 1]);
            if (last != null)
            {
                entry = new StoryLogEntry
                {
                    id = last.id,
                    title = last.title,
                    author = last.author,
                    body = $"{last.body}\n\n--- ENVANTER ---\n{invLine}"
                };
            }
        }

        entry ??= new StoryLogEntry
        {
            id = "briefing",
            title = "GÖREV ÖZETİ & ENVANTER // KARAKULE",
            author = "TEKNİSYEN TERMİNALİ",
            body = $"AKTİF GÖREV:\n{PowerGridSystem.Instance?.GetCurrentObjectiveText()}\n\n" +
                   $"ENVANTER:\n{invLine}\n\n" +
                   "KONTROLLER:\n" +
                   "• [WASD] Hareket  • [Shift] Koş  • [Left Ctrl] Eğil  • [Space] Zıpla\n" +
                   "• [E] Etkileşim  • [Q] Sinyal Yemi  • [V] Yol İzi  • [F] Fener  • [J] Kayıt Arşivi\n" +
                   "• [1] O2 Tüpü  • [2] Medkit  • [Esc] Duraklat"
        };

        OpenLogModal(entry);
    }

    public void CloseLogModal()
    {
        if (!IsLogModalOpen) return;
        IsLogModalOpen = false;
        if (State == GameState.Playing)
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        LogModalClosed?.Invoke();
    }

    public void StartEndingSequence()
    {
        if (State == GameState.Ending || State == GameState.Won) return;
        ComputeEndingTimeline();
        State = GameState.Ending;
        EndingElapsed = 0f;
        endingIdrisCueDone = false;
        endingKaraCueDone = false;
        endingSystemCueDone = false;
        AudioDirector.Instance?.StopVoiceover();
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StateChanged?.Invoke(State);
    }

    public void TriggerVictory()
    {
        if (State == GameState.Won || State == GameState.Lost) return;
        State = GameState.Won;
        AudioDirector.Instance?.StopVoiceover();
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioDirector.Instance?.SetTensionLevel(0f);
        AudioDirector.Instance?.SetLowOxygenWeight(0f);
        StateChanged?.Invoke(State);
    }

    public void TriggerGameOver(string reason = "İSTASYONDA HAYATINI KAYBETTİN")
    {
        if (State == GameState.Won || State == GameState.Lost) return;
        State = GameState.Lost;
        AudioDirector.Instance?.StopVoiceover();
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        EndReason = reason;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        AudioDirector.Instance?.PlayPlayerDeath();
        AudioDirector.Instance?.SetTensionLevel(0f);
        AudioDirector.Instance?.SetLowOxygenWeight(0f);
        StateChanged?.Invoke(State);
    }

    public void RetryFromCheckpoint()
    {
        if (!CheckpointSystem.HasCheckpoint)
        {
            RestartLevel();
            return;
        }

        if (!CheckpointSystem.RestoreLastCheckpoint())
        {
            RestartLevel();
            return;
        }

        State = GameState.Playing;
        IsLogModalOpen = false;
        IsInventoryOpen = false;
        InventoryToggled?.Invoke(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StateChanged?.Invoke(State);
        GameHUDController.Instance?.ShowToast($"Kontrol Noktasından Devam Edildi: {CheckpointSystem.CurrentLabel}", Palette.CyanAccent);
    }

    public void RestartLevel()
    {
        AudioDirector.Instance?.StopVoiceover();
        CheckpointSystem.Clear();
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
