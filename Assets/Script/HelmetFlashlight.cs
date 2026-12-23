using UnityEngine;

public class HelmetFlashlight : MonoBehaviour
{
    [Header("Fener ve Tuş Ayarları")]
    public Light helmetLight;
    public KeyCode toggleKey = KeyCode.F;
    public bool startTurnedOn = true;

    [Header("Nişan Noktası (Crosshair) Hizalama")]
    public float aimSmoothSpeed = 16f;
    public float maxAimDistance = 30f;
    public LayerMask aimLayerMask = ~0;

    [Header("Eğilme (Crouch) Yükseklik Ayarı")]
    public bool adjustHeightOnCrouch = true;
    public float crouchYOffset = -0.55f;
    public float heightTransitionSpeed = 12f;

    [Header("Ses Efekti (İsteğe Bağlı)")]
    public AudioSource audioSource;
    public AudioClip toggleSound;

    private PlayerController playerController;
    private Camera mainCam;
    private Vector3 initialLocalPos;
    private bool isLightOn;

    void Start()
    {
        if (helmetLight == null)
            helmetLight = GetComponentInChildren<Light>();

        if (helmetLight != null)
        {
            startTurnedOn = PlayerPrefs.GetInt("Karakule_FlashlightStart", startTurnedOn ? 1 : 0) == 1;
            initialLocalPos = helmetLight.transform.localPosition;
            isLightOn = startTurnedOn;
            helmetLight.enabled = isLightOn;
        }

        playerController = GetComponentInParent<PlayerController>();
        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

        mainCam = Camera.main;
    }

    public void EnsureLightMatchesState()
    {
        isLightOn = startTurnedOn;
        if (helmetLight != null)
            helmetLight.enabled = isLightOn;
    }

    void Update()
    {
        if (Time.timeScale == 0f || helmetLight == null)
            return;

        var gsm = GameStateManager.Instance;
        if (gsm != null && gsm.State == GameState.Intro)
        {
            float e = gsm.IntroElapsed;
            float bootT = gsm.IntroVisorBootTime;
            float flickerStart = bootT - 0.50f;
            if (e < flickerStart)
                helmetLight.enabled = false;
            else if (e < bootT)
                helmetLight.enabled = Mathf.Sin(e * 48f) > 0f;
            else
                helmetLight.enabled = startTurnedOn;
            return;
        }

        if (gsm != null && !gsm.IsPlaying)
            return;

        if (Input.GetKeyDown(toggleKey))
        {
            isLightOn = !isLightOn;
            helmetLight.enabled = isLightOn;

            if (audioSource != null && toggleSound != null)
                audioSource.PlayOneShot(toggleSound);
            else
                AudioDirector.Instance?.PlayFlashlightToggle(isLightOn);
        }
    }

    void LateUpdate()
    {
        if (helmetLight == null)
            return;

        if (mainCam == null)
            mainCam = Camera.main;

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

        // 1. Eğilme durumunda ışığı dünya ekseninde aşağı indir (parent ölçeğinden bağımsız)
        if (adjustHeightOnCrouch && playerController != null)
        {
            Vector3 worldDrop = playerController.isCrouching ? Vector3.up * crouchYOffset : Vector3.zero;
            Vector3 localDrop = helmetLight.transform.parent != null
                ? helmetLight.transform.parent.InverseTransformVector(worldDrop)
                : worldDrop;

            Vector3 targetLocalPos = initialLocalPos + localDrop;
            helmetLight.transform.localPosition = Vector3.Lerp(
                helmetLight.transform.localPosition,
                targetLocalPos,
                heightTransitionSpeed * Time.deltaTime
            );
        }

        // 2. Işık hüzmesini ekran ortasındaki nişan noktasına yumuşakça hizala
        if (mainCam != null)
        {
            Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = centerRay.GetPoint(maxAimDistance);

            RaycastHit[] hits = Physics.RaycastAll(centerRay, maxAimDistance, aimLayerMask, QueryTriggerInteraction.Ignore);
            float closestDist = maxAimDistance;

            foreach (RaycastHit hit in hits)
            {
                if (playerController != null && hit.collider.transform.IsChildOf(playerController.transform))
                    continue;

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    targetPoint = centerRay.GetPoint(Mathf.Max(1.5f, hit.distance));
                }
            }

            Vector3 aimDirection = targetPoint - helmetLight.transform.position;
            if (aimDirection.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(aimDirection.normalized);
                helmetLight.transform.rotation = Quaternion.Slerp(
                    helmetLight.transform.rotation,
                    targetRotation,
                    aimSmoothSpeed * Time.deltaTime
                );
            }
        }
    }
}