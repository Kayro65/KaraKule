using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Oksijen dolum merkezi. Hem yakın mesafe algılamasıyla hem de crosshair (IInteractable) üzerinden çalışır.
/// E tuşuna basılı tutulduğunda (veya basıldığında kısa süre) oksijeni doldurur.
/// </summary>
public class OxygenStation : MonoBehaviour, IInteractable
{
    [Header("Dolum")]
    [SerializeField] private float refillPerSecond = 35f;
    [SerializeField] private float proximityRadius = 2.6f;
    [SerializeField] private bool limitedReserve = false;
    [SerializeField] private float reserve = 100f;

    [Header("Etkileşim")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private GameObject promptUI;

    [Header("Görsel geri bildirim")]
    [SerializeField] private Light stationLight;
    [SerializeField] private float lightBoost = 1.6f;
    [SerializeField] private GameObject canister;

    private ResourceManager playerResources;
    private OxygenSystem playerOxygen;
    private Transform playerTransform;
    private float baseLightIntensity;
    private bool refilling;
    private bool showingPrompt;
    private float hissCooldown = 0f;
    private float tapBurstTimer = 0f;

    private void Start()
    {
        if (stationLight != null)
            baseLightIntensity = stationLight.intensity;

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            if (playerResources == null)
                playerResources = playerObj.GetComponent<ResourceManager>();
        }

        SetPrompt(false);
    }

    private void OnDisable()
    {
        SetPrompt(false);
    }

    public string GetInteractPrompt()
    {
        bool hasReserve = !limitedReserve || reserve > 0f;
        if (!hasReserve) return "Oksijen Rezervi Tükendi";
        return "Oksijen Doldur [E Basılı Tut]";
    }

    public void Interact()
    {
        bool hasReserve = !limitedReserve || reserve > 0f;
        if (!hasReserve) return;
        // Tek basışta da 0.85s hızlı dolum tetikle (basılı tutunca kesintisiz devam eder)
        tapBurstTimer = 0.85f;
        Refill(Time.deltaTime > 0f ? Time.deltaTime : 0.02f);
    }

    private void Update()
    {
        bool hasReserve = !limitedReserve || reserve > 0f;
        refilling = false;
        hissCooldown -= Time.deltaTime;
        tapBurstTimer = Mathf.Max(0f, tapBurstTimer - Time.deltaTime);

        if (playerTransform == null)
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                playerResources = playerObj.GetComponent<ResourceManager>();
            }
        }

        bool inProximity = false;
        if (playerTransform != null)
        {
            Vector2 xzSelf = new Vector2(transform.position.x, transform.position.z);
            Vector2 xzPlayer = new Vector2(playerTransform.position.x, playerTransform.position.z);
            float flatDist = Vector2.Distance(xzSelf, xzPlayer);
            float dy = Mathf.Abs(transform.position.y - (playerTransform.position.y + 1.0f));
            inProximity = flatDist <= proximityRadius && dy <= 2.4f;
        }

        bool isPlaying = GameStateManager.Instance == null || GameStateManager.Instance.IsPlaying;
        if (inProximity && isPlaying)
        {
            SetPrompt(hasReserve);
            if (hasReserve && (InteractHeld() || tapBurstTimer > 0f))
                Refill(Time.deltaTime);
        }
        else
        {
            SetPrompt(false);
        }

        UpdateVisuals(hasReserve);
    }

    private void Refill(float dt)
    {
        if (playerResources == null && playerTransform != null)
            playerResources = playerTransform.GetComponent<ResourceManager>();

        float missing = 0f;
        if (playerResources != null)
            missing = playerResources.maxOxygen - playerResources.currentOxygen;
        else if (playerOxygen != null)
            missing = playerOxygen.MaxOxygen - playerOxygen.CurrentOxygen;

        if (missing <= 0.1f) return;

        float amount = Mathf.Min(refillPerSecond * dt, missing);
        if (limitedReserve)
        {
            amount = Mathf.Min(amount, reserve);
            reserve -= amount;
        }

        if (playerResources != null)
            playerResources.RefillOxygen(amount);
        else if (playerOxygen != null)
            playerOxygen.AddOxygen(amount);

        refilling = true;
        if (hissCooldown <= 0f)
        {
            hissCooldown = 1.55f;
            AudioDirector.Instance?.PlayOxygenHiss(0.42f);
        }
    }

    private void UpdateVisuals(bool hasReserve)
    {
        if (canister != null && canister.activeSelf != hasReserve)
            canister.SetActive(hasReserve);

        if (stationLight != null)
        {
            float target = !hasReserve ? 0f : (refilling ? baseLightIntensity * lightBoost : baseLightIntensity);
            stationLight.intensity = Mathf.MoveTowards(
                stationLight.intensity, target, Mathf.Max(1f, baseLightIntensity * 4f) * Time.deltaTime);
        }
    }

    private bool InteractHeld()
    {
        bool legacyHeld = Input.GetKey(interactKey);
#if ENABLE_INPUT_SYSTEM
        bool newHeld = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        return legacyHeld || newHeld;
#else
        return legacyHeld;
#endif
    }

    private void SetPrompt(bool visible)
    {
        if (promptUI != null && promptUI.activeSelf != visible)
            promptUI.SetActive(visible);

        if (showingPrompt != visible)
        {
            showingPrompt = visible;
            if (GameHUDController.Instance != null)
                GameHUDController.Instance.SetStationPrompt(visible ? "Oksijen Doldur [E Basılı Tut]" : null);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        var rm = other.GetComponentInParent<ResourceManager>();
        if (rm != null)
        {
            playerResources = rm;
            return;
        }
        var ox = other.GetComponentInParent<OxygenSystem>();
        if (ox != null)
            playerOxygen = ox;
    }

    private void OnTriggerExit(Collider other)
    {
        var rm = other.GetComponentInParent<ResourceManager>();
        if (rm != null && rm == playerResources)
            SetPrompt(false);
    }
}
