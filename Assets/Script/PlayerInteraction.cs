using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerInteraction : MonoBehaviour
{
    [Header("Nokta (Crosshair) Hedefleme Ayarları")]
    public float interactRange = 3.0f;
    public float maxCameraRayDistance = 8f;
    public float aimRadius = 0.14f;
    public KeyCode interactKey = KeyCode.E;
    public float holdDuration = 0.65f;
    public LayerMask interactableLayer = ~0;

    [Header("Crosshair Nokta Görünümü")]
    public Image crosshairDot;
    [Range(0f, 1f)] public float idleDotAlpha = 0.15f;
    [Range(0f, 1f)] public float activeDotAlpha = 0.95f;
    public float idleDotScale = 0.7f;
    public float activeDotScale = 1.25f;
    public float dotTransitionSpeed = 16f;

    [Header("Arayüz (UI) Bağlantıları")]
    public GameObject promptUI;
    public TextMeshProUGUI promptText;

    private IInteractable currentInteractable;
    private IInteractable lastInteractable;
    private Camera mainCam;
    private float holdTimer;
    private bool waitForKeyRelease;

    void Start()
    {
        holdDuration = Mathf.Clamp(PlayerPrefs.GetFloat("Karakule_HoldDuration", holdDuration), 0.25f, 1.5f);
        mainCam = Camera.main;

        if (crosshairDot != null)
        {
            Color c = crosshairDot.color;
            c.a = idleDotAlpha;
            crosshairDot.color = c;
            crosshairDot.enabled = true;
        }

        HidePrompt();
    }

    void Update()
    {
        if (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying)
        {
            currentInteractable = null;
            holdTimer = 0f;
            waitForKeyRelease = false;
            HidePrompt();
            return;
        }

        FindCrosshairTarget();
        UpdateCrosshairVisual();

        if (currentInteractable != lastInteractable)
        {
            holdTimer = 0f;
            waitForKeyRelease = false;
            lastInteractable = currentInteractable;
        }

        if (currentInteractable != null)
        {
            string prompt = currentInteractable.GetInteractPrompt();
            if (!string.IsNullOrEmpty(prompt))
            {
                if (waitForKeyRelease && !Input.GetKey(interactKey))
                    waitForKeyRelease = false;

                bool isOxygenStation = currentInteractable is OxygenStation;
                bool isBlocked = IsPromptBlocked(prompt);

                if (isOxygenStation)
                {
                    bool held = Input.GetKey(interactKey);
                    if (held) currentInteractable.Interact();
                    ShowRadialPrompt(prompt, held ? 1f : 0f, false);
                }
                else if (isBlocked)
                {
                    holdTimer = Mathf.Max(0f, holdTimer - Time.deltaTime * 4f);
                    if (Input.GetKeyDown(interactKey))
                        currentInteractable.Interact(); // trigger denied feedback toast/sfx
                    ShowRadialPrompt(prompt, 0f, true);
                }
                else
                {
                    if (!waitForKeyRelease && Input.GetKey(interactKey))
                    {
                        if (holdTimer <= 0.001f && Input.GetKeyDown(interactKey))
                            AudioDirector.Instance?.PlayHoldStart();
                        holdTimer += Time.deltaTime;
                        if (holdTimer >= holdDuration)
                        {
                            holdTimer = 0f;
                            waitForKeyRelease = true;
                            currentInteractable.Interact();
                        }
                    }
                    else
                    {
                        holdTimer = Mathf.Max(0f, holdTimer - Time.deltaTime * 4f);
                    }

                    float progress = holdDuration > 0.001f ? Mathf.Clamp01(holdTimer / holdDuration) : 1f;
                    ShowRadialPrompt(prompt, progress, false);
                }
            }
            else
            {
                holdTimer = 0f;
                HidePrompt();
            }
        }
        else
        {
            holdTimer = 0f;
            waitForKeyRelease = false;
            HidePrompt();
        }
    }

    private static bool IsPromptBlocked(string prompt)
    {
        if (string.IsNullOrEmpty(prompt)) return false;
        // Prompts without [E] indicate locked/unpowered/already active states
        return !prompt.Contains("[E");
    }

    private void FindCrosshairTarget()
    {
        currentInteractable = null;

        if (mainCam == null)
        {
            mainCam = Camera.main;
            if (mainCam == null) return;
        }

        Ray ray = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.SphereCastAll(
            ray,
            aimRadius,
            maxCameraRayDistance,
            interactableLayer,
            QueryTriggerInteraction.Collide
        );

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        Vector3 playerChest = transform.position + Vector3.up * 1.15f;

        foreach (RaycastHit hit in hits)
        {
            Collider col = hit.collider;
            if (col.transform.IsChildOf(transform))
                continue;

            IInteractable interactable = col.GetComponent<IInteractable>();
            if (interactable == null)
                interactable = col.GetComponentInParent<IInteractable>();
            if (interactable == null)
                interactable = col.GetComponentInChildren<IInteractable>();

            if (interactable != null)
            {
                if (Vector3.Distance(playerChest, hit.point) <= interactRange)
                    currentInteractable = interactable;
                break;
            }

            if (!col.isTrigger)
                break;
        }
    }

    private void UpdateCrosshairVisual()
    {
        if (crosshairDot == null) return;

        bool hasTarget = currentInteractable != null;
        float targetAlpha = hasTarget ? activeDotAlpha : idleDotAlpha;

        Color c = crosshairDot.color;
        c.a = Mathf.Lerp(c.a, targetAlpha, dotTransitionSpeed * Time.deltaTime);
        crosshairDot.color = c;
        crosshairDot.enabled = c.a > 0.01f || hasTarget;

        float targetScale = hasTarget ? activeDotScale : idleDotScale;
        crosshairDot.rectTransform.localScale = Vector3.Lerp(
            crosshairDot.rectTransform.localScale,
            Vector3.one * targetScale,
            dotTransitionSpeed * Time.deltaTime
        );
    }

    private void ShowRadialPrompt(string rawPrompt, float progress, bool blocked)
    {
        // Hide old plain text prompt if GameHUDController radial prompt is active
        if (GameHUDController.Instance != null)
        {
            HideLegacyPromptOnly();
            GameHUDController.Instance.SetHoldInteractPrompt(rawPrompt, progress, blocked);
            return;
        }

        if (promptUI != null && !promptUI.activeSelf)
            promptUI.SetActive(true);
        else if (promptUI == null && promptText != null && !promptText.gameObject.activeSelf)
            promptText.gameObject.SetActive(true);

        if (promptText != null)
            promptText.text = rawPrompt;
    }

    private void HidePrompt()
    {
        GameHUDController.Instance?.HideHoldInteractPrompt();
        HideLegacyPromptOnly();
    }

    private void HideLegacyPromptOnly()
    {
        if (promptUI != null && promptUI.activeSelf)
            promptUI.SetActive(false);
        else if (promptUI == null && promptText != null && promptText.gameObject.activeSelf)
            promptText.gameObject.SetActive(false);
    }
}
