using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages station-wide power state, cooling pressure, escape chip, and dynamic objective progression.
/// </summary>
public class PowerGridSystem : MonoBehaviour
{
    public static PowerGridSystem Instance { get; private set; }

    public bool IsMainPowerOn { get; private set; }
    public bool IsCoolingPressurized { get; private set; }
    public bool IsYellowGateOpened { get; private set; }
    public bool IsCountdownActive { get; private set; }
    public bool IsPodReadyToBoard { get; private set; }
    public float CountdownRemaining { get; private set; }

    public int InstalledGeneratorParts => installedParts.Count;
    public const int RequiredGeneratorParts = 3;

    private readonly HashSet<string> installedParts = new HashSet<string>();
    private readonly List<Light> stationStatusLights = new List<Light>();

    public event Action StateChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    public void RegisterPowerLight(Light light)
    {
        if (light != null && !stationStatusLights.Contains(light))
            stationStatusLights.Add(light);
    }

    public void MarkYellowGateOpened()
    {
        if (IsYellowGateOpened) return;
        IsYellowGateOpened = true;
        StateChanged?.Invoke();
        CheckpointSystem.SaveCheckpoint("Sektör A Geçidi");
    }

    public bool InstallGeneratorPart(string partId)
    {
        if (string.IsNullOrEmpty(partId) || installedParts.Contains(partId))
            return false;

        installedParts.Add(partId);
        if (installedParts.Count < RequiredGeneratorParts)
            AudioDirector.Instance?.PlayPartInstall();

        if (installedParts.Count >= RequiredGeneratorParts)
        {
            ActivateMainPower();
        }
        else
        {
            GameHUDController.Instance?.ShowToast(
                $"Jeneratör Parçası Takıldı ({installedParts.Count}/{RequiredGeneratorParts})",
                Palette.AmberWarn);
            StateChanged?.Invoke();
            CheckpointSystem.SaveCheckpoint($"Jeneratör ({installedParts.Count}/3)");
        }
        return true;
    }

    public void ActivateMainPower()
    {
        if (IsMainPowerOn) return;
        IsMainPowerOn = true;
        AudioDirector.Instance?.PlayGeneratorStart();

        foreach (var l in stationStatusLights)
        {
            if (l != null)
            {
                l.color = Palette.CyanAccent;
                l.intensity *= 1.35f;
            }
        }

        // Alert security drones slightly faster / higher awareness after power surge
        foreach (var drone in FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
        {
            drone.OnStationPowerRestored();
        }

        GameHUDController.Instance?.ShowToast(
            "ANA JENERATÖR AKTİF! Güç kesik odaların kilidi açıldı.",
            Palette.CyanAccent);
        StateChanged?.Invoke();
        CheckpointSystem.SaveCheckpoint("Ana Güç Açık");
    }

    public void ActivateCoolingPressure()
    {
        if (IsCoolingPressurized) return;
        IsCoolingPressurized = true;
        AudioDirector.Instance?.PlayOxygenHiss(0.9f);
        AudioDirector.Instance?.PlayAccessGranted();
        GameHUDController.Instance?.ShowToast(
            "SOĞUTMA VE YAKIT BASINCI DENGELENDİ!",
            Palette.CyanAccent);
        StateChanged?.Invoke();
        CheckpointSystem.SaveCheckpoint("Soğutma Basıncı Hazır");
    }

    public void ExportSnapshot(out bool yellowGate, out List<string> parts, out bool mainPower, out bool cooling)
    {
        yellowGate = IsYellowGateOpened;
        parts = new List<string>(installedParts);
        mainPower = IsMainPowerOn;
        cooling = IsCoolingPressurized;
    }

    public void RestoreSnapshot(bool yellowGate, IEnumerable<string> parts, bool mainPower, bool cooling)
    {
        IsYellowGateOpened = yellowGate;
        installedParts.Clear();
        if (parts != null) installedParts.UnionWith(parts);
        IsMainPowerOn = mainPower;
        IsCoolingPressurized = cooling;
        IsCountdownActive = false;
        IsPodReadyToBoard = false;
        CountdownRemaining = 0f;
        StateChanged?.Invoke();
    }

    public void StartEvacuationCountdown(float duration = 30f)
    {
        if (IsCountdownActive || IsPodReadyToBoard) return;
        IsCountdownActive = true;
        CountdownRemaining = duration;
        AudioDirector.Instance?.PlaySiren(0.85f);
        AudioDirector.Instance?.SetTensionLevel(1f);

        // Converge drones toward Escape Pod Hangar
        var pod = FindFirstObjectByType<EscapePodController>();
        if (pod != null)
        {
            foreach (var drone in FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
            {
                drone.InvestigatePoint(pod.transform.position);
            }
        }

        GameHUDController.Instance?.ShowToast(
            "TAHLİYE BAŞLATILDI! Kapsül kilidi açılana kadar hayatta kal!",
            Palette.DangerRed);
        StateChanged?.Invoke();
    }

    private float sirenTimer = 0f;

    private void Update()
    {
        if (!IsCountdownActive) return;
        if (GameStateManager.Instance != null && GameStateManager.Instance.State != GameState.Playing) return;

        CountdownRemaining -= Time.deltaTime;
        sirenTimer -= Time.deltaTime;
        if (sirenTimer <= 0f)
        {
            sirenTimer = 5.5f;
            AudioDirector.Instance?.PlaySiren(0.65f);
        }

        if (CountdownRemaining <= 0f)
        {
            CountdownRemaining = 0f;
            IsCountdownActive = false;
            IsPodReadyToBoard = true;
            AudioDirector.Instance?.PlayAccessGranted();
            GameHUDController.Instance?.ShowToast(
                "KAÇIŞ KAPSÜLÜ HAZIR! Hemen kapsüle bin!",
                Palette.HealthGreen);
            StateChanged?.Invoke();
        }
    }

    public string GetCurrentObjectiveText()
    {
        if (IsPodReadyToBoard)
            return "KAÇIŞ KAPSÜLÜNE BİN! ([E] ile istasyonu terk et)";
        if (IsCountdownActive)
            return $"KAPSÜL KİLİDİ AÇILIYOR: {Mathf.CeilToInt(CountdownRemaining)} sn — Hayatta Kal!";

        if (!IsYellowGateOpened)
            return "Sektör A'dan çık: Sarı Güvenlik Kartı'nı bul ve ana kapı terminalini aç.";

        if (!IsMainPowerOn)
        {
            int parts = InstalledGeneratorParts;
            return $"Kuzey Jeneratörü'nü çalıştır ({parts}/3 parça takıldı): Kablo (KB Depo), Güç Pili (Revir), Dişli (Doğu Hangar).";
        }

        var inv = PlayerInventory.Instance;
        var keys = FindFirstObjectByType<PlayerKeycards>();
        bool hasRedCard = keys != null && keys.HasKeycard("KirmiziKart");
        bool hasChip = inv != null && inv.HasItem("KapsulCipi");

        if (!hasRedCard)
            return "Güç geldi! Kuzey Mühendislik Kontrol Odası'na gir ve Kırmızı Komuta Kartı'nı al.";

        if (!IsCoolingPressurized || !hasChip)
            return "Doğu Soğutma Salonu'na (Mavi Kart) git: Basınç Vanası'nı aç ve Kapsül Başlatma Çipi'ni al.";

        return "Batı Üst Güverte'ye çık! Kırmızı Kart ile Kapsül Hangarı'nı aç ve tahliyeyi başlat.";
    }
}
