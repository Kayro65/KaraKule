using UnityEngine;

public class SecurityDrone : MonoBehaviour
{
    [Header("Devriye (Patrol) Ayarları")]
    public Transform[] waypoints;
    public float patrolSpeed = 3f;
    public float waypointReachDistance = 0.7f;
    public float hoverAmplitude = 0.10f;
    public float hoverFrequency = 2f;
    public float altitudeAdjustSpeed = 6f;

    [Header("Fiziksel Çarpışma ve Engel Kaçınma")]
    public float droneRadius = 0.28f;
    public float obstacleCheckDistance = 0.72f;
    public float maxSlopeAngle = 50f;
    public LayerMask obstacleLayers = ~0;

    [Header("Algılama ve Gizlilik Ayarları")]
    public float detectionRange = 10f;
    [Range(0.2f, 1f)]
    public float crouchDetectionMultiplier = 0.50f;
    public float loseSightRange = 13f;
    public float loseSightTime = 1.4f;
    [Range(30f, 180f)]
    public float viewAngle = 85f;
    public Light scannerLight;
    public Color patrolLightColor = Color.cyan;
    public Color alertLightColor = Color.red;

    [Header("Takip ve Saldırı Ayarları")]
    public float chaseSpeed = 4.8f;
    public float attackRange = 2.2f;
    public float damagePerSecond = 22f;
    public float rotationSpeed = 6f;

    private Transform playerTarget;
    private PlayerController playerController;
    private ResourceManager playerResources;
    private int currentWaypointIndex = 0;
    private bool isChasing = false;
    private bool isInvestigating = false;
    private Vector3 investigateTarget;
    private float investigateTimer = 0f;
    private float timeSinceLastSeen = 0f;

    private float currentBaseY;
    private float hoverHeight = 1.65f;
    private Vector3 lastProgressPos;
    private float stuckTimer = 0f;
    private float investigateHoldTimer = 0f;
    private Vector3 homePosition;
    private AudioSource humAudioSource;

    public bool IsChasing => isChasing;
    public bool IsInvestigating => isInvestigating;

    private static readonly float[] SteeringAngles = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 115f, -115f, 150f, -150f };

    void Start()
    {
        homePosition = transform.position;
        currentBaseY = transform.position.y;
        lastProgressPos = new Vector3(transform.position.x, 0f, transform.position.z);

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTarget = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
            playerResources = playerObj.GetComponent<ResourceManager>();
        }

        if (TryGetGroundHeight(transform.position, out float startGroundY))
        {
            float measuredHeight = transform.position.y - startGroundY;
            hoverHeight = Mathf.Clamp(measuredHeight, 1.25f, 1.90f);
        }

        if (scannerLight != null)
            scannerLight.color = patrolLightColor;

        SetupDroneAudio();
    }

    private void SetupDroneAudio()
    {
        humAudioSource = GetComponent<AudioSource>();
        if (humAudioSource == null)
            humAudioSource = gameObject.AddComponent<AudioSource>();

        humAudioSource.loop = true;
        humAudioSource.spatialBlend = 0.92f;
        humAudioSource.minDistance = 2.5f;
        humAudioSource.maxDistance = 22f;
        humAudioSource.volume = 0.32f * AudioDirector.SfxVolume * AudioDirector.MasterVolume;

        if (AudioDirector.Instance != null && AudioDirector.Instance.DroneHumClip != null)
        {
            humAudioSource.clip = AudioDirector.Instance.DroneHumClip;
            humAudioSource.Play();
        }
    }

    public void OnStationPowerRestored()
    {
        patrolSpeed *= 1.12f;
        detectionRange += 1.2f;
    }

    public void InvestigatePoint(Vector3 worldPos)
    {
        if (isChasing) return;
        isInvestigating = true;
        investigateTarget = worldPos;
        investigateTimer = 7.0f;
        investigateHoldTimer = 2.4f;
        if (scannerLight != null)
            scannerLight.color = Palette.AmberWarn;
    }

    public void ResetToPatrol()
    {
        isChasing = false;
        isInvestigating = false;
        timeSinceLastSeen = 0f;
        stuckTimer = 0f;
        currentWaypointIndex = 0;
        transform.position = homePosition;
        currentBaseY = homePosition.y;
        lastProgressPos = new Vector3(homePosition.x, 0f, homePosition.z);
        if (scannerLight != null)
            scannerLight.color = patrolLightColor;
    }

    void Update()
    {
        if (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying)
        {
            if (humAudioSource != null) humAudioSource.volume = 0f;
            return;
        }

        if (humAudioSource != null)
        {
            if (humAudioSource.clip == null && AudioDirector.Instance != null && AudioDirector.Instance.DroneHumClip != null)
            {
                humAudioSource.clip = AudioDirector.Instance.DroneHumClip;
                humAudioSource.Play();
            }
            float targetVol = (isChasing ? 0.56f : 0.30f) * AudioDirector.SfxVolume * AudioDirector.MasterVolume;
            humAudioSource.volume = Mathf.MoveTowards(humAudioSource.volume, targetVol, Time.unscaledDeltaTime * 2.0f);
            humAudioSource.pitch = Mathf.MoveTowards(humAudioSource.pitch, isChasing ? 1.18f : 1.0f, Time.deltaTime * 2.5f);
        }

        if (playerTarget == null) return;

        bool isPlayerCrouching = playerController != null && playerController.isCrouching;
        float activeDetectionRange = isPlayerCrouching ? detectionRange * crouchDetectionMultiplier : detectionRange;

        float distanceToPlayer = Vector3.Distance(transform.position, playerTarget.position);
        bool canSee = distanceToPlayer <= loseSightRange && CanSeePlayer(isPlayerCrouching);

        if (!isChasing)
        {
            if (distanceToPlayer <= activeDetectionRange && canSee)
            {
                StartChase();
            }
            else if (isInvestigating)
            {
                investigateTimer -= Time.deltaTime;
                float flatDist = Vector2.Distance(
                    new Vector2(transform.position.x, transform.position.z),
                    new Vector2(investigateTarget.x, investigateTarget.z));

                if (flatDist < 1.35f)
                {
                    // Scan left/right briefly at the noise origin before resuming patrol
                    investigateHoldTimer -= Time.deltaTime;
                    transform.Rotate(Vector3.up, Mathf.Sin(Time.time * 2.2f) * 55f * Time.deltaTime);
                    if (investigateHoldTimer <= 0f || investigateTimer <= 0f)
                    {
                        isInvestigating = false;
                        if (scannerLight != null) scannerLight.color = patrolLightColor;
                    }
                }
                else
                {
                    Vector3 dir = MoveSafely(investigateTarget, patrolSpeed * 1.25f);
                    if (dir.sqrMagnitude > 0.001f) RotateTowardsDirection(dir, rotationSpeed);
                    if (investigateTimer <= 0f)
                    {
                        isInvestigating = false;
                        if (scannerLight != null) scannerLight.color = patrolLightColor;
                    }
                }
            }
            else
            {
                Patrol();
            }
        }
        else
        {
            if (canSee)
                timeSinceLastSeen = 0f;
            else
                timeSinceLastSeen += Time.deltaTime;

            if (distanceToPlayer > loseSightRange || timeSinceLastSeen >= loseSightTime)
                StopChase();
            else
                ChaseAndAttack(distanceToPlayer, canSee);
        }
    }

    private bool CanSeePlayer(bool isPlayerCrouching)
    {
        Vector3 eyePos = transform.position;
        float chestY = isPlayerCrouching ? 0.45f : 1.05f;
        float headY = isPlayerCrouching ? 0.78f : 1.55f;

        Vector3 targetChest = playerTarget.position + Vector3.up * chestY;
        Vector3 dirToPlayer = (targetChest - eyePos).normalized;

        float effectiveViewAngle = isPlayerCrouching ? viewAngle * 0.75f : viewAngle;
        if (Vector3.Angle(transform.forward, dirToPlayer) > effectiveViewAngle * 0.5f)
            return false;

        return HasClearLineOfSight(eyePos, targetChest) ||
               HasClearLineOfSight(eyePos, playerTarget.position + Vector3.up * headY);
    }

    private bool HasClearLineOfSight(Vector3 origin, Vector3 targetPoint)
    {
        Vector3 delta = targetPoint - origin;
        float dist = delta.magnitude;
        if (dist <= 0.05f) return true;

        // Always check against ALL solid colliders (~0), ignoring triggers, self, and player
        RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(playerTarget))
                continue;
            return false;
        }
        return true;
    }

    private void Patrol()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        Transform targetPoint = waypoints[currentWaypointIndex];
        if (targetPoint == null) return;

        Vector3 movedDir = MoveSafely(targetPoint.position, patrolSpeed);

        if (movedDir.sqrMagnitude > 0.001f)
            RotateTowardsDirection(movedDir, rotationSpeed);
        else
            RotateTowards(targetPoint.position, rotationSpeed);

        Vector3 flatCurrent = new Vector3(transform.position.x, 0f, transform.position.z);
        Vector3 flatTarget = new Vector3(targetPoint.position.x, 0f, targetPoint.position.z);

        if (Vector3.Distance(flatCurrent, flatTarget) <= waypointReachDistance)
        {
            AdvanceWaypoint(flatCurrent);
            return;
        }

        stuckTimer += Time.deltaTime;
        if (stuckTimer >= 1.1f)
        {
            if (Vector3.Distance(flatCurrent, lastProgressPos) < 0.25f)
                AdvanceWaypoint(flatCurrent);
            else
            {
                lastProgressPos = flatCurrent;
                stuckTimer = 0f;
            }
        }
    }

    private void AdvanceWaypoint(Vector3 currentFlatPos)
    {
        currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
        lastProgressPos = currentFlatPos;
        stuckTimer = 0f;
    }

    private void StartChase()
    {
        isChasing = true;
        isInvestigating = false;
        timeSinceLastSeen = 0f;
        if (scannerLight != null)
            scannerLight.color = alertLightColor;

        AudioDirector.Instance?.PlayDroneAlertAt(transform.position);
        AudioDirector.Instance?.SetTensionLevel(0.85f);
    }

    private void StopChase()
    {
        isChasing = false;
        stuckTimer = 0f;
        lastProgressPos = new Vector3(transform.position.x, 0f, transform.position.z);
        if (scannerLight != null)
            scannerLight.color = patrolLightColor;

        if (PowerGridSystem.Instance == null || !PowerGridSystem.Instance.IsCountdownActive)
            AudioDirector.Instance?.SetTensionLevel(0f);
    }

    private void ChaseAndAttack(float distanceToPlayer, bool canSee)
    {
        if (canSee && distanceToPlayer <= attackRange)
        {
            RotateTowards(playerTarget.position, rotationSpeed * 1.5f);
            if (playerResources != null)
                playerResources.TakeDamage(damagePerSecond * Time.deltaTime);
            return;
        }

        Vector3 movedDir = MoveSafely(playerTarget.position, chaseSpeed);
        if (movedDir.sqrMagnitude > 0.001f)
            RotateTowardsDirection(movedDir, rotationSpeed * 1.4f);
        else if (canSee)
            RotateTowards(playerTarget.position, rotationSpeed * 1.5f);
    }

    private void RotateTowards(Vector3 targetPos, float turnSpeed)
    {
        Vector3 dir = new Vector3(targetPos.x - transform.position.x, 0f, targetPos.z - transform.position.z);
        RotateTowardsDirection(dir, turnSpeed);
    }

    private void RotateTowardsDirection(Vector3 dir, float turnSpeed)
    {
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion lookRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, turnSpeed * Time.deltaTime);
        }
    }

    private Vector3 MoveSafely(Vector3 targetPos, float speed)
    {
        Vector3 currentPos = new Vector3(transform.position.x, currentBaseY, transform.position.z);
        Vector3 targetFlat = new Vector3(targetPos.x, currentBaseY, targetPos.z);
        Vector3 toTarget = targetFlat - currentPos;
        float dist = toTarget.magnitude;
        Vector3 chosenDir = Vector3.zero;

        if (dist > 0.001f)
        {
            Vector3 desiredDir = toTarget.normalized;
            float moveStep = Mathf.Min(speed * Time.deltaTime, dist);
            float checkDist = Mathf.Max(obstacleCheckDistance, moveStep + 0.18f);

            foreach (float angle in SteeringAngles)
            {
                Vector3 testDir = Quaternion.Euler(0f, angle, 0f) * desiredDir;
                if (!HasWallObstacle(currentPos, testDir, checkDist))
                {
                    chosenDir = testDir;
                    currentPos += chosenDir * moveStep;
                    break;
                }
            }
        }

        if (TryGetGroundHeight(currentPos, out float groundY))
        {
            float desiredBaseY = groundY + hoverHeight;
            currentBaseY = Mathf.Lerp(currentBaseY, desiredBaseY, altitudeAdjustSpeed * Time.deltaTime);
        }

        float hoverFreq = isChasing ? hoverFrequency * 2f : hoverFrequency;
        float bobOffset = Mathf.Sin(Time.time * hoverFreq) * hoverAmplitude;
        transform.position = new Vector3(currentPos.x, currentBaseY + bobOffset, currentPos.z);

        return chosenDir;
    }

    private bool HasWallObstacle(Vector3 origin, Vector3 direction, float distance)
    {
        RaycastHit[] hits = Physics.SphereCastAll(origin, droneRadius, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (playerTarget != null && hit.transform.IsChildOf(playerTarget)) continue;
            float surfaceAngle = Vector3.Angle(hit.normal, Vector3.up);
            if (surfaceAngle > maxSlopeAngle)
                return true;
        }
        return false;
    }

    private bool TryGetGroundHeight(Vector3 pos, out float groundY)
    {
        groundY = 0f;
        Vector3 rayOrigin = new Vector3(pos.x, currentBaseY + 0.6f, pos.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 15f, ~0, QueryTriggerInteraction.Ignore);

        float highestY = float.MinValue;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (playerTarget != null && hit.transform.IsChildOf(playerTarget)) continue;
            float surfaceAngle = Vector3.Angle(hit.normal, Vector3.up);
            if (surfaceAngle <= maxSlopeAngle && hit.point.y > highestY)
            {
                highestY = hit.point.y;
                found = true;
            }
        }

        if (found)
        {
            groundY = highestY;
            return true;
        }
        return false;
    }
}
