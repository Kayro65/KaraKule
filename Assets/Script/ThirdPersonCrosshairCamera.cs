using UnityEngine;

public class ThirdPersonCrosshairCamera : MonoBehaviour
{
    [Header("Hedef Karakter")]
    public Transform playerTarget;

    [Header("Dead Space Omuz Kadrajı")]
    public float heightOffset = 1.40f;
    public float shoulderOffsetX = 0.58f;
    public float distance = 1.45f;
    public float wallBuffer = 0.18f;

    [Header("Sinematik Lens (FOV)")]
    public bool applyDeadSpaceFOV = true;
    [Range(40f, 75f)] public float cameraFOV = 52f;

    [Header("Fare Hassasiyeti ve Dikey Sınır")]
    public float mouseSensitivity = 2.0f;
    public bool invertMouseY = false;
    public bool cameraShakeEnabled = true;
    public float minPitch = -30f;
    public float maxPitch = 45f;

    [Header("Takip Yumuşatma")]
    public float pivotSmoothTime = 0f;

    private float yaw;
    private float pitch = 6f;
    private float titleOrbitAngle = 165f;
    private float shakeIntensity = 0f;
    private Vector3 smoothedTargetPos;
    private Vector3 pivotVelocity;
    private Camera cam;

    private Transform cutsceneTarget;

    public void AddShake(float amount)
    {
        if (!cameraShakeEnabled) return;
        shakeIntensity = Mathf.Max(shakeIntensity, amount);
    }

    public void SetCutsceneTarget(Transform target)
    {
        cutsceneTarget = target;
    }

    void Start()
    {
        if (transform.parent != null)
            transform.SetParent(null);

        float savedHorizFov = PlayerPrefs.GetFloat("Karakule_HorizFOV", 84f);
        cameraFOV = Mathf.Clamp(savedHorizFov * 0.62f, 44f, 70f);
        invertMouseY = PlayerPrefs.GetInt("Karakule_InvertY", 0) == 1;
        cameraShakeEnabled = PlayerPrefs.GetInt("Karakule_CamShake", 1) == 1;

        cam = GetComponent<Camera>();
        if (cam != null && applyDeadSpaceFOV)
            cam.fieldOfView = cameraFOV;

        if (playerTarget == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTarget = p.transform;
        }

        if (playerTarget != null)
        {
            yaw = playerTarget.eulerAngles.y;
            smoothedTargetPos = playerTarget.position;
        }
    }

    void LateUpdate()
    {
        var gsm = GameStateManager.Instance;
        if (cam != null && applyDeadSpaceFOV)
        {
            float targetFov = (gsm != null && gsm.State == GameState.Ending) ? 64f : cameraFOV;
            if (Mathf.Abs(cam.fieldOfView - targetFov) > 0.1f)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.unscaledDeltaTime * 6f);
        }

        if (gsm != null && gsm.State == GameState.Ending && cutsceneTarget != null)
        {
            float e = gsm.EndingElapsed;
            float spaceStart = gsm.EndingSpaceStart;
            if (e < spaceStart)
            {
                // Wide elevated hangar entrance angle framing full pod, flames & bay
                Vector3 baseSpot = new Vector3(-35.0f, 8.65f, 30.85f);
                Vector3 dollyTarget = new Vector3(-35.4f, 9.15f, 30.15f);
                Vector3 desiredPos = Vector3.Lerp(baseSpot, dollyTarget, Mathf.Clamp01(e / Mathf.Max(0.1f, spaceStart - 0.3f)));
                if (shakeIntensity > 0.001f)
                {
                    desiredPos += Random.insideUnitSphere * shakeIntensity;
                    shakeIntensity = Mathf.MoveTowards(shakeIntensity, 0f, Time.unscaledDeltaTime * 0.14f);
                }
                transform.position = desiredPos;
                transform.LookAt(cutsceneTarget.position + Vector3.up * 0.7f);
            }
            else
            {
                // Wide exterior deep-space framing showing entire escape pod streaking past stars
                Vector3 desiredPos = cutsceneTarget.position
                    - cutsceneTarget.forward * 16.5f
                    + cutsceneTarget.right * 5.8f
                    + Vector3.up * 3.8f;
                transform.position = desiredPos;
                transform.LookAt(cutsceneTarget.position + cutsceneTarget.forward * 1.2f);
            }
            return;
        }

        if (cutsceneTarget != null)
        {
            Vector3 desired = cutsceneTarget.position + new Vector3(-3.5f, 2.2f, 4.5f);
            transform.position = Vector3.Lerp(transform.position, desired, Time.unscaledDeltaTime * 3.0f);
            transform.LookAt(cutsceneTarget.position + Vector3.up * 0.8f);
            return;
        }

        if (playerTarget == null) return;

        if (gsm != null && gsm.State == GameState.Title)
        {
            // Industrial Dead Space over-the-shoulder framing with Idris centered in right viewport
            float swayYaw = Mathf.Sin(Time.unscaledTime * 0.28f) * 1.8f;
            float swayPitch = Mathf.Sin(Time.unscaledTime * 0.21f) * 0.8f;
            float baseYaw = playerTarget.eulerAngles.y + 4f + swayYaw;
            Quaternion q = Quaternion.Euler(3f + swayPitch, baseYaw, 0f);
            Vector3 spineFocus = playerTarget.position + Vector3.up * 1.24f;
            Vector3 desired = spineFocus - (q * Vector3.forward * 2.02f) + (q * Vector3.left * 0.48f);
            if (CastIgnoringPlayer(spineFocus, (desired - spineFocus).normalized, Vector3.Distance(spineFocus, desired), out float safeDist))
                desired = spineFocus + (desired - spineFocus).normalized * Mathf.Max(0.75f, safeDist - wallBuffer);
            transform.position = desired;
            transform.rotation = q;
            return;
        }

        if (gsm != null && gsm.State == GameState.Intro)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            float p = gsm.IntroProgress;
            float smooth = p * p * (3f - 2f * p);

            float targetYaw = playerTarget.eulerAngles.y;
            float targetPitch = 6f;
            yaw = targetYaw;
            pitch = targetPitch;

            // Orbit smoothly from front-right establishing shot around Idris to exact OTS gameplay camera
            float orbitYaw = targetYaw + Mathf.Lerp(148f, 0f, smooth);
            float orbitPitch = Mathf.Lerp(-4f, targetPitch, smooth);
            float orbitDist = Mathf.Lerp(2.15f, distance, smooth);
            float lateral = Mathf.Lerp(0.28f, shoulderOffsetX, smooth);
            float hOff = Mathf.Lerp(1.22f, heightOffset, smooth);

            Quaternion orbitRot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 pivot = playerTarget.position + Vector3.up * hOff + Quaternion.Euler(0f, orbitYaw, 0f) * new Vector3(lateral, 0f, 0f);
            Vector3 desired = pivot - (orbitRot * Vector3.forward * orbitDist);
            Vector3 rayDir = desired - pivot;
            if (rayDir.sqrMagnitude > 0.001f && CastIgnoringPlayer(pivot, rayDir.normalized, rayDir.magnitude, out float safeIntroDist))
                desired = pivot + rayDir.normalized * Mathf.Max(0.45f, safeIntroDist - wallBuffer);

            transform.position = desired;
            transform.rotation = orbitRot;
            smoothedTargetPos = playerTarget.position;
            return;
        }

        if (Time.timeScale == 0f || (gsm != null && !gsm.IsPlaying))
        {
            if (Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        float yDir = invertMouseY ? 1f : -1f;
        pitch += Input.GetAxis("Mouse Y") * mouseSensitivity * yDir;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        Quaternion camRotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.rotation = camRotation;

        if (pivotSmoothTime > 0.0001f)
            smoothedTargetPos = Vector3.SmoothDamp(smoothedTargetPos, playerTarget.position, ref pivotVelocity, pivotSmoothTime);
        else
            smoothedTargetPos = playerTarget.position;

        Vector3 spineCenter = smoothedTargetPos + Vector3.up * heightOffset;
        Vector3 desiredRightOffset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(shoulderOffsetX, 0f, 0f);

        Vector3 shoulderPivot = spineCenter + desiredRightOffset;
        if (desiredRightOffset.sqrMagnitude > 0.001f)
        {
            float rightDist = desiredRightOffset.magnitude;
            if (CastIgnoringPlayer(spineCenter, desiredRightOffset.normalized, rightDist, out float safeRightDist))
                shoulderPivot = spineCenter + desiredRightOffset.normalized * Mathf.Max(0.15f, safeRightDist - wallBuffer);
        }

        Vector3 desiredCamPos = shoulderPivot - (camRotation * Vector3.forward * distance);
        Vector3 backDir = desiredCamPos - shoulderPivot;
        float targetBackDist = backDir.magnitude;

        if (targetBackDist > 0.01f && CastIgnoringPlayer(shoulderPivot, backDir.normalized, targetBackDist, out float safeBackDist))
            desiredCamPos = shoulderPivot + backDir.normalized * Mathf.Max(0.35f, safeBackDist - wallBuffer);

        if (shakeIntensity > 0.001f)
        {
            desiredCamPos += Random.insideUnitSphere * shakeIntensity;
            shakeIntensity = Mathf.MoveTowards(shakeIntensity, 0f, Time.deltaTime * 0.25f);
        }

        transform.position = desiredCamPos;
    }

    private bool CastIgnoringPlayer(Vector3 origin, Vector3 direction, float maxDistance, out float closestDistance)
    {
        closestDistance = maxDistance;
        bool hitWall = false;

        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            0.14f,
            direction,
            maxDistance,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(playerTarget))
                continue;

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                hitWall = true;
            }
        }

        return hitWall;
    }
}
