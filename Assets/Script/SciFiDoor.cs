using UnityEngine;

public class SciFiDoor : MonoBehaviour, IInteractable
{
    [Header("Kapı Kanatları (Child Objeler)")]
    public Transform leftWing;
    public Transform rightWing;

    [Header("Açılma Yönü ve Mesafesi (Local Position)")]
    public Vector3 leftOpenOffset = new Vector3(-2.4f, 0f, 0f);
    public Vector3 rightOpenOffset = new Vector3(2.4f, 0f, 0f);
    public float slideSpeed = 3.5f;

    [Header("Durum, Güç ve Kilit Ayarı")]
    public bool isOpen = false;
    public bool isLocked = false;
    public bool requiresPower = false;
    public string requiredKeycardID = "";
    public string requiredCardDisplayName = "Güvenlik Kartı";
    public string lockedPrompt = "Kapı Kilitli (Terminal Gerekli)";
    public string powerOffPrompt = "GÜÇ KESİK — Ana Jeneratörü Çalıştır";

    [Header("Görsel ve Ses")]
    public Light doorStatusLight;
    public Color lockedColor = Color.red;
    public Color unlockedColor = Color.green;
    public AudioSource doorAudio;

    private Vector3 leftClosedLocalPos;
    private Vector3 rightClosedLocalPos;
    private PlayerKeycards playerKeycards;

    private bool HasPower => !requiresPower || (PowerGridSystem.Instance != null && PowerGridSystem.Instance.IsMainPowerOn);

    void Start()
    {
        if (leftWing != null)
            leftClosedLocalPos = leftWing.localPosition;
        if (rightWing != null)
            rightClosedLocalPos = rightWing.localPosition;

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerKeycards = playerObj.GetComponent<PlayerKeycards>();

        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged += UpdateDoorLight;

        UpdateDoorLight();
    }

    private void OnDestroy()
    {
        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged -= UpdateDoorLight;
    }

    void Update()
    {
        if (leftWing != null)
        {
            Vector3 targetLeft = isOpen ? leftClosedLocalPos + leftOpenOffset : leftClosedLocalPos;
            leftWing.localPosition = Vector3.Lerp(leftWing.localPosition, targetLeft, slideSpeed * Time.deltaTime);
        }
        if (rightWing != null)
        {
            Vector3 targetRight = isOpen ? rightClosedLocalPos + rightOpenOffset : rightClosedLocalPos;
            rightWing.localPosition = Vector3.Lerp(rightWing.localPosition, targetRight, slideSpeed * Time.deltaTime);
        }
    }

    public string GetInteractPrompt()
    {
        if (!HasPower)
            return powerOffPrompt;

        if (!string.IsNullOrEmpty(requiredKeycardID) && isLocked)
        {
            if (playerKeycards != null && playerKeycards.HasKeycard(requiredKeycardID))
                return $"{requiredCardDisplayName} ile Kilidi Aç [E]";
            return $"Kilitli ({requiredCardDisplayName} Gerekli)";
        }

        if (isLocked)
            return lockedPrompt;

        return isOpen ? "Kapıyı Kapat [E]" : "Kapıyı Aç [E]";
    }

    public void Interact()
    {
        if (!HasPower)
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast("Güç kesik! Kuzey Jeneratörü'nü çalıştırmalısın.", Palette.DangerRed);
            return;
        }

        if (!string.IsNullOrEmpty(requiredKeycardID) && isLocked)
        {
            if (playerKeycards != null && playerKeycards.HasKeycard(requiredKeycardID))
            {
                AudioDirector.Instance?.PlayAccessGranted();
                GameHUDController.Instance?.ShowToast($"{requiredCardDisplayName} doğrulandı!", Palette.CyanAccent);
                UnlockDoor(true);
                return;
            }
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast($"Erişim Reddedildi: {requiredCardDisplayName} gerekli.", Palette.AmberWarn);
            return;
        }

        if (isLocked)
        {
            AudioDirector.Instance?.PlayAccessDenied();
            return;
        }

        isOpen = !isOpen;
        PlayDoorSfx();
    }

    public void UnlockDoor(bool alsoOpen = true)
    {
        isLocked = false;
        UpdateDoorLight();

        if (alsoOpen && !isOpen)
        {
            isOpen = true;
            PlayDoorSfx();
        }
    }

    public void RestoreState(bool locked, bool open)
    {
        isLocked = locked;
        isOpen = open;
        UpdateDoorLight();
    }

    private void PlayDoorSfx()
    {
        if (doorAudio != null && doorAudio.clip != null)
            doorAudio.Play();
        else
            AudioDirector.Instance?.PlayDoorSlideAt(transform.position, isOpen);
    }

    private void UpdateDoorLight()
    {
        if (doorStatusLight != null)
        {
            bool effectiveLocked = isLocked || !HasPower;
            doorStatusLight.color = effectiveLocked ? lockedColor : unlockedColor;
        }
    }
}
