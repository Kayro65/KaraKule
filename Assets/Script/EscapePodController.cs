using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class EscapePodController : MonoBehaviour, IInteractable
{
    public Light podBeaconLight;
    public Transform podVisualRoot;
    public float countdownDuration = 30f;

    private bool launchStarted = false;

    private GameObject spaceEffectsRoot;
    private Volume savedSkyVolume;
    private VolumeComponent savedSkyComp;
    private VolumeComponent savedFogComp;
    private HDAdditionalCameraData savedHdCam;
    private HDAdditionalCameraData.ClearColorMode prevClearMode;
    private Color prevBgColor;

    private void Start()
    {
        if (podBeaconLight != null) podBeaconLight.color = Palette.AmberWarn;
    }

    private void OnDestroy()
    {
        RestoreAtmosphereIfChanged();
    }

    private void Update()
    {
        if (podBeaconLight == null) return;
        var pg = PowerGridSystem.Instance;
        if (pg == null) return;

        if (pg.IsCountdownActive)
        {
            podBeaconLight.color = Palette.DangerRed;
            podBeaconLight.intensity = 4f + Mathf.PingPong(Time.time * 18f, 8f);
        }
        else if (pg.IsPodReadyToBoard && !launchStarted)
        {
            podBeaconLight.color = Palette.HealthGreen;
            podBeaconLight.intensity = 8f + Mathf.Sin(Time.time * 6f) * 2f;
        }
    }

    public string GetInteractPrompt()
    {
        if (launchStarted) return "Kapsül Fırlatılıyor...";

        var pg = PowerGridSystem.Instance;
        var inv = PlayerInventory.Instance;
        if (pg == null) return "";

        if (pg.IsPodReadyToBoard)
            return "KAÇIŞ KAPSÜLÜNE BİN VE KAÇ [E]";

        if (pg.IsCountdownActive)
            return $"Kapsül Kilidi Açılıyor: {Mathf.CeilToInt(pg.CountdownRemaining)} sn — Hayatta Kal!";

        if (!pg.IsMainPowerOn)
            return "Kapsül Güçsüz — Ana Jeneratörü Çalıştır";

        if (!pg.IsCoolingPressurized)
            return "Yakıt Basıncı Yok — Doğu Soğutma Vanasını Aç";

        if (inv == null || !inv.HasItem("KapsulCipi"))
            return "Kapsül Başlatma Çipi Gerekli (Doğu Soğutma Odası)";

        return "Tahliye Sekansını Başlat [E]";
    }

    public void Interact()
    {
        if (launchStarted) return;
        var pg = PowerGridSystem.Instance;
        var inv = PlayerInventory.Instance;
        if (pg == null) return;

        if (pg.IsPodReadyToBoard)
        {
            launchStarted = true;
            StartCoroutine(LaunchSequence());
            return;
        }

        if (pg.IsCountdownActive) return;

        if (!pg.IsMainPowerOn || !pg.IsCoolingPressurized || inv == null || !inv.HasItem("KapsulCipi"))
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast("Tüm sistemler hazır değil! (Güç + Basınç + Başlatma Çipi)", Palette.DangerRed);
            return;
        }

        inv.ConsumeItem("KapsulCipi");
        pg.StartEvacuationCountdown(countdownDuration);
    }

    private IEnumerator LaunchSequence()
    {
        var gsm = GameStateManager.Instance;
        gsm?.StartEndingSequence();

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;
            foreach (var r in player.GetComponentsInChildren<Renderer>())
                r.enabled = false;
        }

        Transform vessel = podVisualRoot != null ? podVisualRoot : transform;
        Vector3 hangarStartPos = vessel.position;

        var cam = FindFirstObjectByType<ThirdPersonCrosshairCamera>();
        if (cam != null)
            cam.SetCutsceneTarget(vessel);

        // Beat 1 (0..2.5s): Hatch lock & pressurization
        AudioDirector.Instance?.PlayDoorSlideAt(vessel.position);
        AudioDirector.Instance?.PlayOxygenHiss(0.8f);
        AudioDirector.Instance?.PlayGeneratorStart();
        if (podBeaconLight != null)
        {
            podBeaconLight.color = Palette.CyanAccent;
            podBeaconLight.intensity = 12f;
        }

        var thrusterLightGo = new GameObject("PodThrusterLight");
        thrusterLightGo.transform.SetParent(vessel, false);
        thrusterLightGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
        var thrusterLight = thrusterLightGo.AddComponent<Light>();
        thrusterLight.type = LightType.Point;
        thrusterLight.color = new Color(1.0f, 0.55f, 0.16f);
        thrusterLight.range = 18f;
        thrusterLight.intensity = 0f;

        // Native HDRP emissive thruster plume meshes (no incompatible built-in particle shader)
        var plumeMat = MakeHdrpUnlitMat(new Color(2.8f, 1.3f, 0.35f, 1f));
        var coreMat = MakeHdrpUnlitMat(new Color(3.5f, 2.6f, 1.5f, 1f));
        Transform plumeRoot = CreateThrusterPlume(vessel, plumeMat, coreMat);
        plumeRoot.gameObject.SetActive(false);

        bool ignitionFired = false;
        bool spaceEntered = false;

        while (gsm != null && gsm.State == GameState.Ending)
        {
            float e = gsm.EndingElapsed;
            float ignStart = gsm.EndingIgnitionStart;
            float liftStart = gsm.EndingLiftoffStart;
            float spaceStart = gsm.EndingSpaceStart;
            float ignSpan = Mathf.Max(0.1f, spaceStart - ignStart);
            float liftSpan = Mathf.Max(0.1f, spaceStart - liftStart);

            // Beat 2: Hangar thruster ignition & liftoff
            if (!ignitionFired && e >= ignStart)
            {
                ignitionFired = true;
                AudioDirector.Instance?.PlayEscapeLaunch();
                AudioDirector.Instance?.PlaySiren(0.40f);
                AudioDirector.Instance?.SetTensionLevel(0.90f);
                plumeRoot.gameObject.SetActive(true);
                cam?.AddShake(0.20f);
            }

            if (e >= ignStart && e < spaceStart)
            {
                float ignT = (e - ignStart) / ignSpan;
                thrusterLight.intensity = Mathf.Lerp(12f, 45f, ignT) + Mathf.Sin(e * 38f) * 5f;
                float flicker = 0.85f + 0.30f * Mathf.Sin(e * 45f);
                plumeRoot.localScale = new Vector3(1f, Mathf.Lerp(0.45f, 1.35f, ignT) * flicker, 1f);

                if (e < liftStart)
                {
                    vessel.position = hangarStartPos + Random.insideUnitSphere * 0.04f;
                }
                else
                {
                    float liftNorm = Mathf.Clamp01((e - liftStart) / liftSpan);
                    float liftEase = liftNorm * liftNorm;
                    vessel.position = hangarStartPos + Vector3.up * (liftEase * 4.4f);
                    if (e < spaceStart - 0.8f) cam?.AddShake(0.08f);
                }
            }

            // Beat 3: Deep space orbit cruise
            if (!spaceEntered && e >= spaceStart)
            {
                spaceEntered = true;
                EnterDeepSpaceStage(vessel, thrusterLight, plumeRoot, plumeMat, coreMat);
            }

            if (spaceEntered)
            {
                vessel.position += vessel.forward * 10.5f * Time.unscaledDeltaTime;
                thrusterLight.intensity = 24f + Mathf.Sin(e * 24f) * 4f;
                float pulse = 0.90f + 0.18f * Mathf.Sin(e * 36f);
                plumeRoot.localScale = new Vector3(1.1f, 1.45f * pulse, 1.1f);
            }

            yield return null;
        }

        if (spaceEffectsRoot != null) Destroy(spaceEffectsRoot);
        RestoreAtmosphereIfChanged();
    }

    private void EnterDeepSpaceStage(Transform vessel, Light thrusterLight, Transform plumeRoot, Material plumeMat, Material coreMat)
    {
        var skyVol = GameObject.Find("Sky and Fog Volume")?.GetComponent<Volume>();
        if (skyVol != null && skyVol.profile != null)
        {
            savedSkyVolume = skyVol;
            if (skyVol.profile.TryGet<PhysicallyBasedSky>(out var pSky) && pSky.active)
            {
                savedSkyComp = pSky;
                pSky.active = false;
            }
            if (skyVol.profile.TryGet<Fog>(out var fog) && fog.active)
            {
                savedFogComp = fog;
                fog.active = false;
            }
        }

        var mainCam = Camera.main;
        if (mainCam != null)
        {
            var hd = mainCam.GetComponent<HDAdditionalCameraData>();
            if (hd != null)
            {
                savedHdCam = hd;
                prevClearMode = hd.clearColorMode;
                prevBgColor = hd.backgroundColorHDR;
                hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
                hd.backgroundColorHDR = new Color(0.002f, 0.004f, 0.010f, 1f);
            }
        }

        vessel.position = new Vector3(0f, 260f, 0f);
        vessel.rotation = Quaternion.Euler(-14f, 36f, -5f);

        // Aim exhaust plume cleanly behind the aft (-forward) of the pod
        plumeRoot.localPosition = new Vector3(0f, 0.25f, -1.55f);
        plumeRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        SetHdrpUnlitColor(plumeMat, new Color(0.28f, 0.95f, 1.45f, 1f));
        SetHdrpUnlitColor(coreMat, new Color(1.1f, 1.6f, 2.0f, 1f));
        thrusterLight.color = new Color(0.35f, 0.82f, 1.0f);
        thrusterLight.transform.localPosition = new Vector3(0f, 0.25f, -2.0f);

        spaceEffectsRoot = new GameObject("DeepSpaceBackdrop");
        spaceEffectsRoot.transform.position = new Vector3(0f, 260f, 0f);

        var sunRimGo = new GameObject("DistantStarRimLight");
        sunRimGo.transform.SetParent(spaceEffectsRoot.transform, false);
        sunRimGo.transform.localPosition = new Vector3(14f, 10f, 12f);
        var rimLight = sunRimGo.AddComponent<Light>();
        rimLight.type = LightType.Point;
        rimLight.color = new Color(0.92f, 0.95f, 1.0f);
        rimLight.range = 90f;
        rimLight.intensity = 18f;

        CreateHdrpStarfield(spaceEffectsRoot.transform);
    }

    private void RestoreAtmosphereIfChanged()
    {
        if (savedSkyComp != null)
        {
            savedSkyComp.active = true;
            savedSkyComp = null;
        }
        if (savedFogComp != null)
        {
            savedFogComp.active = true;
            savedFogComp = null;
        }
        savedSkyVolume = null;
        if (savedHdCam != null)
        {
            savedHdCam.clearColorMode = prevClearMode;
            savedHdCam.backgroundColorHDR = prevBgColor;
            savedHdCam = null;
        }
    }

    private static Material MakeHdrpUnlitMat(Color color)
    {
        var sh = Shader.Find("HDRP/Unlit") ?? Shader.Find("Unlit/Color");
        var m = new Material(sh);
        SetHdrpUnlitColor(m, color);
        return m;
    }

    private static void SetHdrpUnlitColor(Material m, Color color)
    {
        if (m == null) return;
        if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", color);
        else m.color = color;
    }

    private static Transform CreateThrusterPlume(Transform vessel, Material outerMat, Material innerMat)
    {
        var root = new GameObject("ThrusterPlumeRoot").transform;
        root.SetParent(vessel, false);
        root.localPosition = new Vector3(0f, -0.35f, 0f);

        var outer = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        outer.name = "OuterFlame";
        Object.Destroy(outer.GetComponent<Collider>());
        outer.transform.SetParent(root, false);
        outer.transform.localPosition = new Vector3(0f, -0.9f, 0f);
        outer.transform.localScale = new Vector3(0.85f, 1.15f, 0.85f);
        outer.GetComponent<Renderer>().sharedMaterial = outerMat;

        var inner = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        inner.name = "InnerCore";
        Object.Destroy(inner.GetComponent<Collider>());
        inner.transform.SetParent(root, false);
        inner.transform.localPosition = new Vector3(0f, -0.6f, 0f);
        inner.transform.localScale = new Vector3(0.45f, 0.80f, 0.45f);
        inner.GetComponent<Renderer>().sharedMaterial = innerMat;

        return root;
    }

    private static void CreateHdrpStarfield(Transform parent)
    {
        var starMatBright = MakeHdrpUnlitMat(new Color(2.4f, 2.6f, 3.0f, 1f));
        var starMatWarm = MakeHdrpUnlitMat(new Color(2.8f, 2.1f, 1.3f, 1f));

        for (int i = 0; i < 130; i++)
        {
            var star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            star.name = $"Star_{i}";
            Object.Destroy(star.GetComponent<Collider>());
            star.transform.SetParent(parent, false);
            Vector3 dir = Random.onUnitSphere;
            float dist = Random.Range(32f, 88f);
            star.transform.localPosition = dir * dist;
            float sz = Random.Range(0.11f, 0.34f);
            star.transform.localScale = Vector3.one * sz;
            star.GetComponent<Renderer>().sharedMaterial = (i % 4 == 0) ? starMatWarm : starMatBright;
        }
    }
}
