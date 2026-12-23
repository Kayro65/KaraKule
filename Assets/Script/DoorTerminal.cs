using UnityEngine;

public class DoorTerminal : MonoBehaviour, IInteractable
{
    [Header("Bağlı Kapılar")]
    public SciFiDoor[] targetDoors;
    public bool openDoorsOnUnlock = true;

    [Header("Güç ve Erişim Kartı Şartı")]
    public bool requiresPower = false;
    public string requiredKeycardID = "";
    public string cardDisplayName = "Güvenlik Kartı";
    public bool marksYellowGateObjective = false;

    [Header("Terminal Işık ve Ses")]
    public Light terminalLight;
    public Color lockedColor = Color.red;
    public Color unlockedColor = Color.cyan;
    public AudioSource terminalAudio;

    private bool isActivated = false;
    private PlayerKeycards playerKeycards;

    private bool HasPower => !requiresPower || (PowerGridSystem.Instance != null && PowerGridSystem.Instance.IsMainPowerOn);

    void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerKeycards = playerObj.GetComponent<PlayerKeycards>();

        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged += UpdateTerminalVisuals;

        UpdateTerminalVisuals();
    }

    private void OnDestroy()
    {
        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged -= UpdateTerminalVisuals;
    }

    public string GetInteractPrompt()
    {
        if (isActivated)
            return "Terminal Aktif (Kilit Açıldı)";

        if (!HasPower)
            return "TERMİNAL GÜÇSÜZ (Ana Jeneratörü Çalıştır)";

        if (!string.IsNullOrEmpty(requiredKeycardID))
        {
            if (playerKeycards == null || !playerKeycards.HasKeycard(requiredKeycardID))
                return $"Erişim Reddedildi ({cardDisplayName} Gerekli)";
        }

        return "Kapı Kilidini Aç [E]";
    }

    public void Interact()
    {
        if (isActivated) return;

        if (!HasPower)
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast("Terminalde güç yok! Ana Jeneratörü çalıştır.", Palette.DangerRed);
            return;
        }

        if (!string.IsNullOrEmpty(requiredKeycardID))
        {
            if (playerKeycards == null || !playerKeycards.HasKeycard(requiredKeycardID))
            {
                AudioDirector.Instance?.PlayAccessDenied();
                GameHUDController.Instance?.ShowToast($"Erişim Reddedildi ({cardDisplayName} gerekli)", Palette.AmberWarn);
                return;
            }
        }

        isActivated = true;
        UpdateTerminalVisuals();

        if (terminalAudio != null && terminalAudio.clip != null)
            terminalAudio.Play();
        else
            AudioDirector.Instance?.PlayAccessGranted();

        if (marksYellowGateObjective || requiredKeycardID == "GuvenlikKarti")
            PowerGridSystem.Instance?.MarkYellowGateOpened();

        GameHUDController.Instance?.ShowToast("Kapı kilidi açıldı!", Palette.CyanAccent);

        if (targetDoors != null)
        {
            foreach (SciFiDoor door in targetDoors)
            {
                if (door != null)
                    door.UnlockDoor(openDoorsOnUnlock);
            }
        }
    }

    private void UpdateTerminalVisuals()
    {
        if (terminalLight != null)
            terminalLight.color = (isActivated || (HasPower && string.IsNullOrEmpty(requiredKeycardID))) ? unlockedColor : lockedColor;
    }

    public bool ExportActivated() => isActivated;

    public void RestoreActivated(bool activated)
    {
        isActivated = activated;
        UpdateTerminalVisuals();
    }
}
