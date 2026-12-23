using UnityEngine;

/// <summary>
/// Rotating ceiling security camera that sweeps a corridor and alerts nearby drones if Idris is spotted.
/// </summary>
public class SecurityCameraHazard : MonoBehaviour
{
    public float sweepAngle = 52f;
    public float sweepSpeed = 0.85f;
    public float detectionRange = 11f;
    public float viewAngle = 42f;
    public float alertTimeRequired = 1.2f;
    public Light cameraLight;
    public LayerMask obstacleLayers = ~0;

    private Quaternion baseRotation;
    private Transform playerTarget;
    private PlayerController playerController;
    private float exposureTimer = 0f;
    private float alarmCooldown = 0f;

    private void Start()
    {
        baseRotation = transform.localRotation;
        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTarget = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
        }
        if (cameraLight != null)
            cameraLight.color = Palette.AmberWarn;
    }

    private void Update()
    {
        if (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying)
            return;

        alarmCooldown -= Time.deltaTime;
        float yawOffset = Mathf.Sin(Time.time * sweepSpeed) * sweepAngle;
        transform.localRotation = baseRotation * Quaternion.Euler(0f, yawOffset, 0f);

        bool spotted = CheckSpotPlayer();
        if (spotted)
        {
            exposureTimer += Time.deltaTime;
            if (cameraLight != null) cameraLight.color = Palette.DangerRed;
            GameHUDController.Instance?.ReportStealthDanger(0.65f);

            if (exposureTimer >= alertTimeRequired && alarmCooldown <= 0f)
            {
                alarmCooldown = 8f;
                exposureTimer = 0f;
                TriggerCameraAlarm();
            }
        }
        else
        {
            exposureTimer = Mathf.Max(0f, exposureTimer - Time.deltaTime * 1.5f);
            if (cameraLight != null) cameraLight.color = Palette.AmberWarn;
        }
    }

    private bool CheckSpotPlayer()
    {
        if (playerTarget == null) return false;
        bool crouching = playerController != null && playerController.isCrouching;
        float range = crouching ? detectionRange * 0.65f : detectionRange;

        Vector3 eyePos = transform.position;
        Vector3 targetPos = playerTarget.position + Vector3.up * (crouching ? 0.5f : 1.15f);
        Vector3 toTarget = targetPos - eyePos;
        float dist = toTarget.magnitude;
        if (dist > range) return false;

        Vector3 dir = toTarget / dist;
        if (Vector3.Angle(transform.forward, dir) > viewAngle * 0.5f) return false;

        RaycastHit[] hits = Physics.RaycastAll(eyePos, dir, dist, obstacleLayers, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (!h.transform.IsChildOf(transform) && !h.transform.IsChildOf(playerTarget))
                return false;
        }
        return true;
    }

    private void TriggerCameraAlarm()
    {
        AudioDirector.Instance?.PlayDroneAlertAt(transform.position);
        GameHUDController.Instance?.ShowToast("GÜVENLİK KAMERASI SENİ TESPİT ETTİ! Dronlar yaklaşıyor!", Palette.DangerRed);

        SecurityDrone nearest = null;
        float bestDist = float.MaxValue;
        foreach (var d in FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
        {
            float dist = Vector3.Distance(d.transform.position, playerTarget.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                nearest = d;
            }
        }
        if (nearest != null)
            nearest.InvestigatePoint(playerTarget.position);
    }
}
