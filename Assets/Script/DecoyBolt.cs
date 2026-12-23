using UnityEngine;

/// <summary>
/// Acoustic distraction bolt thrown with [Q]. On impact it rings out and lures nearby SecurityDrones.
/// </summary>
public class DecoyBolt : MonoBehaviour
{
    public float noiseRadius = 16.5f;
    public float lifetime = 4.5f;

    private float spawnTime;
    private bool triggered;
    private Light glowLight;
    private static Material cachedBoltMat;
    private static Material cachedRingMat;

    public static void ThrowFromPlayer(Transform player, Camera cam)
    {
        if (player == null) return;
        Vector3 forward = cam != null ? cam.transform.forward : player.forward;
        Vector3 right = cam != null ? cam.transform.right : player.right;

        Vector3 spawnPos = player.position + Vector3.up * 1.42f + right * 0.24f + forward * 0.45f;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "DecoyBolt_Active";
        go.transform.position = spawnPos;
        go.transform.localScale = new Vector3(0.07f, 0.14f, 0.07f);
        go.transform.rotation = Quaternion.LookRotation(forward) * Quaternion.Euler(90f, 0f, 0f);

        // Replace capsule collider with clean small sphere collider
        var oldCol = go.GetComponent<Collider>();
        if (oldCol != null) Object.Destroy(oldCol);
        var sc = go.AddComponent<SphereCollider>();
        sc.radius = 0.09f;

        // Ignore collisions with the player collider
        var playerCol = player.GetComponent<Collider>();
        if (playerCol != null) Physics.IgnoreCollision(sc, playerCol, true);

        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            if (cachedBoltMat == null)
            {
                var sh = Shader.Find("HDRP/Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                cachedBoltMat = new Material(sh);
                cachedBoltMat.color = new Color32(0xF0, 0x9A, 0x34, 255);
                if (cachedBoltMat.HasProperty("_EmissiveColor"))
                {
                    cachedBoltMat.EnableKeyword("_EMISSION");
                    cachedBoltMat.SetColor("_EmissiveColor", new Color(1.0f, 0.55f, 0.12f) * 4f);
                }
            }
            rend.sharedMaterial = cachedBoltMat;
        }

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.28f;
        trail.startWidth = 0.055f;
        trail.endWidth = 0.005f;
        trail.material = cachedBoltMat;
        trail.startColor = new Color(0.95f, 0.60f, 0.20f, 0.9f);
        trail.endColor = new Color(0.95f, 0.60f, 0.20f, 0f);

        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color32(0xF0, 0x9A, 0x34, 255);
        l.range = 3.2f;
        l.intensity = 3.5f;

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.25f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Vector3 launchVel = (forward.normalized * 11.5f) + Vector3.up * 2.6f;
        rb.linearVelocity = launchVel;
        rb.angularVelocity = new Vector3(12f, 8f, -9f);

        var bolt = go.AddComponent<DecoyBolt>();
        bolt.glowLight = l;
        AudioDirector.Instance?.PlayDecoyThrow();
    }

    private void Awake()
    {
        spawnTime = Time.time;
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        if (!triggered && Time.time - spawnTime > 1.8f)
            TriggerNoise(transform.position);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (triggered) return;
        if (Time.time - spawnTime < 0.05f) return;
        if (collision.transform.CompareTag("Player")) return;

        Vector3 hitPos = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        TriggerNoise(hitPos);
    }

    private void TriggerNoise(Vector3 pos)
    {
        triggered = true;
        AudioDirector.Instance?.PlayDecoyPingAt(pos);
        SpawnPingRing(pos);

        int alerted = 0;
        foreach (var drone in FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
        {
            if (drone == null) continue;
            float dist = Vector3.Distance(drone.transform.position, pos);
            if (dist <= noiseRadius)
            {
                drone.InvestigatePoint(pos);
                alerted++;
            }
        }

        if (alerted > 0)
            GameHUDController.Instance?.ShowToast("Sinyal yemi dronu üzerine çekti!", Palette.AmberWarn);

        if (glowLight != null)
            glowLight.intensity = 6f;
    }

    private static void SpawnPingRing(Vector3 pos)
    {
        var ringGo = new GameObject("DecoyAcousticRing");
        ringGo.transform.position = pos + Vector3.up * 0.08f;
        var lr = ringGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.widthMultiplier = 0.05f;
        const int segs = 32;
        lr.positionCount = segs;
        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
        }

        if (cachedRingMat == null)
        {
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            cachedRingMat = new Material(sh);
        }
        lr.sharedMaterial = cachedRingMat;
        ringGo.AddComponent<DecoyRingVisual>();
    }
}

public class DecoyRingVisual : MonoBehaviour
{
    private LineRenderer lr;
    private float age;
    private const float Duration = 0.75f;

    private void Awake()
    {
        lr = GetComponent<LineRenderer>();
        transform.localScale = Vector3.one * 0.25f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / Duration);
        float radius = Mathf.Lerp(0.25f, 3.6f, 1f - (1f - t) * (1f - t));
        transform.localScale = new Vector3(radius, 1f, radius);
        if (lr != null)
        {
            Color c = new Color(0.95f, 0.62f, 0.22f, (1f - t) * 0.9f);
            lr.startColor = c;
            lr.endColor = c;
        }
        if (t >= 1f) Destroy(gameObject);
    }
}
