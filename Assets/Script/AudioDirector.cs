using UnityEngine;

/// <summary>
/// Central audio director managing layered station ambience, adaptive tension/vitals loops,
/// randomized character Foley, 3D mechanical/scifi SFX, and persisted volume toggles.
/// </summary>
public class AudioDirector : MonoBehaviour
{
    public static AudioDirector Instance { get; private set; }

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat("Karakule_MasterVol", 1.0f);
        set { PlayerPrefs.SetFloat("Karakule_MasterVol", Mathf.Clamp01(value)); ApplyGlobalVolumes(); }
    }

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat("Karakule_MusicVol", 1.0f);
        set { PlayerPrefs.SetFloat("Karakule_MusicVol", Mathf.Clamp01(value)); ApplyGlobalVolumes(); }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat("Karakule_SfxVol", 0.85f);
        set { PlayerPrefs.SetFloat("Karakule_SfxVol", Mathf.Clamp01(value)); ApplyGlobalVolumes(); }
    }

    public static bool HeartbeatEnabled
    {
        get => PlayerPrefs.GetInt("Karakule_Heartbeat", 1) == 1;
        set { PlayerPrefs.SetInt("Karakule_Heartbeat", value ? 1 : 0); ApplyGlobalVolumes(); }
    }

    public static bool UiSfxEnabled
    {
        get => PlayerPrefs.GetInt("Karakule_UiSfx", 1) == 1;
        set => PlayerPrefs.SetInt("Karakule_UiSfx", value ? 1 : 0);
    }

    private AudioSource bgmSource;
    private AudioSource ambientBedSource;
    private AudioSource tensionLoopSource;
    private AudioSource heartbeatSource;
    private AudioSource breathSource;
    private AudioSource sfx2DSource;
    private AudioSource groanSource;
    private AudioSource voiceSource;

    // Cinematics Voiceover (Turkish VO — Intro & Ending only; Data Logs stay unvoiced)
    private AudioClip clipVoIntroKara;
    private AudioClip clipVoIntroIdris;
    private AudioClip clipVoEndingIdris;
    private AudioClip clipVoEndingKara;
    private AudioClip clipVoEndingSystem;

    // Music & Ambience
    private AudioClip clipBgmMain;
    private AudioClip clipStationBed;
    private AudioClip clipTensionBed;
    private AudioClip[] clipHorrorGroans;

    // Locomotion & Suit Foley
    private AudioClip[] clipFootsteps;
    private AudioClip clipJump;
    private AudioClip clipLand;
    private AudioClip clipCrouch;
    private AudioClip clipFlashlightOn;
    private AudioClip clipFlashlightOff;
    private AudioClip clipDamageHit;
    private AudioClip clipPlayerDeath;
    private AudioClip clipHeartbeat;
    private AudioClip clipLowO2Breath;
    private AudioClip clipMedkitUse;

    // Pickups, Doors, Terminals & UI
    private AudioClip clipPickupItem;
    private AudioClip clipPickupCard;
    private AudioClip clipLogOpen;
    private AudioClip clipUiClick;
    private AudioClip clipInvOpen;
    private AudioClip clipInvClose;
    private AudioClip clipHoldStart;
    private AudioClip clipDenied;
    private AudioClip clipGranted;
    private AudioClip clipDoorOpen;
    private AudioClip clipDoorClose;
    private AudioClip clipDoorPneumatic;
    private AudioClip clipPartInstall;
    private AudioClip clipValveTurn;

    // Machinery, Drones, Tools & Escape
    private AudioClip clipGenStart;
    private AudioClip clipGeneratorHum;
    private AudioClip clipDroneHum;
    private AudioClip clipDroneAlert;
    private AudioClip clipDecoyThrow;
    private AudioClip clipDecoyImpact;
    private AudioClip clipDecoyRing;
    private AudioClip clipWayfinderPulse;
    private AudioClip clipEscapeLaunch;
    private AudioClip[] clipPressureReleases;
    private AudioClip clipSiren;
    private AudioClip clipRumble;

    private float groanTimer = 11f;
    private float tensionWeight = 0f;
    private float targetTensionWeight = 0f;
    private float lowO2Weight = 0f;
    private float threatWeight = 0f;
    private int lastFootstepIdx = -1;
    private float lastDamageTime = -10f;
    private float voiceDuck = 1f;
    private bool voicePausedByMenu;

    public AudioClip DroneHumClip => clipDroneHum;
    public AudioClip GeneratorHumClip => clipGeneratorHum;
    public float IntroKaraDuration => clipVoIntroKara != null ? clipVoIntroKara.length : 8.50f;
    public float IntroIdrisDuration => clipVoIntroIdris != null ? clipVoIntroIdris.length : 5.86f;
    public float EndingIdrisDuration => clipVoEndingIdris != null ? clipVoEndingIdris.length : 5.26f;
    public float EndingKaraDuration => clipVoEndingKara != null ? clipVoEndingKara.length : 6.37f;
    public float EndingSystemDuration => clipVoEndingSystem != null ? clipVoEndingSystem.length : 8.41f;
    public bool IsVoicePlaying => voiceSource != null && voiceSource.isPlaying;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        LoadAllClips();
        SetupSources();
    }

    private void LoadAllClips()
    {
        clipBgmMain = LoadClip("Audio/Music/bgm_main");
        clipStationBed = LoadClip("Audio/Ambience/amb_station_bed") ?? LoadClip("Audio/Existing/background_rumble");
        clipTensionBed = LoadClip("Audio/Ambience/amb_tension_bed");
        clipHorrorGroans = new[]
        {
            LoadClip("Audio/Ambience/amb_horror_groan_01"),
            LoadClip("Audio/Ambience/amb_horror_groan_02"),
            LoadClip("Audio/Existing/background_rumble")
        };

        clipFootsteps = new[]
        {
            LoadClip("Audio/Existing/footstep"),
            LoadClip("Audio/SFX/sfx_footstep_02"),
            LoadClip("Audio/SFX/sfx_footstep_03"),
            LoadClip("Audio/SFX/sfx_footstep_04")
        };
        clipJump = LoadClip("Audio/SFX/sfx_jump");
        clipLand = LoadClip("Audio/SFX/sfx_land");
        clipCrouch = LoadClip("Audio/SFX/sfx_crouch");
        clipFlashlightOn = LoadClip("Audio/SFX/sfx_flashlight_on");
        clipFlashlightOff = LoadClip("Audio/SFX/sfx_flashlight_off");
        clipDamageHit = LoadClip("Audio/SFX/sfx_damage_hit");
        clipPlayerDeath = LoadClip("Audio/SFX/sfx_player_death");
        clipHeartbeat = LoadClip("Audio/SFX/sfx_heartbeat");
        clipLowO2Breath = LoadClip("Audio/SFX/sfx_low_o2_breath");
        clipMedkitUse = LoadClip("Audio/SFX/sfx_medkit_use");

        clipPickupItem = LoadClip("Audio/SFX/sfx_pickup_item");
        clipPickupCard = LoadClip("Audio/SFX/sfx_pickup_keycard");
        clipLogOpen = LoadClip("Audio/SFX/sfx_log_open");
        clipUiClick = LoadClip("Audio/SFX/sfx_ui_click");
        clipInvOpen = LoadClip("Audio/SFX/sfx_inv_open");
        clipInvClose = LoadClip("Audio/SFX/sfx_inv_close");
        clipHoldStart = LoadClip("Audio/SFX/sfx_hold_start");
        clipDenied = LoadClip("Audio/SFX/sfx_access_denied");
        clipGranted = LoadClip("Audio/SFX/sfx_access_granted");
        clipDoorOpen = LoadClip("Audio/SFX/sfx_door_open");
        clipDoorClose = LoadClip("Audio/SFX/sfx_door_close");
        clipDoorPneumatic = LoadClip("Audio/SFX/sfx_door_pneumatic");
        clipPartInstall = LoadClip("Audio/SFX/sfx_part_install");
        clipValveTurn = LoadClip("Audio/SFX/sfx_valve_turn");

        clipGenStart = LoadClip("Audio/Existing/enginestart");
        clipGeneratorHum = LoadClip("Audio/Existing/Fan_St");
        clipDroneHum = LoadClip("Audio/SFX/sfx_drone_hum");
        clipDroneAlert = LoadClip("Audio/SFX/sfx_drone_alert");
        clipDecoyThrow = LoadClip("Audio/SFX/sfx_decoy_throw");
        clipDecoyImpact = LoadClip("Audio/SFX/sfx_decoy_impact");
        clipDecoyRing = LoadClip("Audio/SFX/sfx_decoy_ring");
        clipWayfinderPulse = LoadClip("Audio/SFX/sfx_wayfinder_pulse");
        clipEscapeLaunch = LoadClip("Audio/SFX/sfx_escape_launch");

        clipPressureReleases = new[]
        {
            LoadClip("Audio/Existing/pressure_release_01"),
            LoadClip("Audio/Existing/pressure_release_02")
        };
        clipSiren = LoadClip("Audio/Existing/siren");
        clipRumble = LoadClip("Audio/Existing/background_rumble");

        clipVoIntroKara = LoadClip("Audio/Voice/vo_intro_kara");
        clipVoIntroIdris = LoadClip("Audio/Voice/vo_intro_idris");
        clipVoEndingIdris = LoadClip("Audio/Voice/vo_ending_idris");
        clipVoEndingKara = LoadClip("Audio/Voice/vo_ending_kara");
        clipVoEndingSystem = LoadClip("Audio/Voice/vo_ending_system");
    }

    private AudioClip LoadClip(string resourcePath) => Resources.Load<AudioClip>(resourcePath);

    private void SetupSources()
    {
        bgmSource = CreateSource("BackgroundMusic", true, 0f, 0.50f);
        ambientBedSource = CreateSource("AmbientBed", true, 0f, 0.24f);
        tensionLoopSource = CreateSource("TensionLoop", true, 0f, 0f);
        heartbeatSource = CreateSource("HeartbeatLoop", true, 0f, 0f);
        breathSource = CreateSource("BreathLoop", true, 0f, 0f);
        sfx2DSource = CreateSource("SFX2D", false, 0f, 1f);
        groanSource = CreateSource("HorrorGroan", false, 0f, 0.45f);
        voiceSource = CreateSource("Voiceover2D", false, 0f, 1f);

        StartLoop(bgmSource, clipBgmMain);
        StartLoop(ambientBedSource, clipStationBed);
        StartLoop(tensionLoopSource, clipTensionBed);
        StartLoop(heartbeatSource, clipHeartbeat);
        StartLoop(breathSource, clipLowO2Breath);
    }

    private void StartLoop(AudioSource src, AudioClip clip)
    {
        if (src != null && clip != null)
        {
            src.clip = clip;
            src.Play();
        }
    }

    private AudioSource CreateSource(string childName, bool loop, float spatialBlend, float vol)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.loop = loop;
        src.spatialBlend = spatialBlend;
        src.playOnAwake = false;
        src.volume = vol;
        return src;
    }

    public static void ApplyGlobalVolumes()
    {
        if (Instance == null) return;
        Instance.UpdateLayerVolumes();
    }

    public void SetTensionLevel(float target) => targetTensionWeight = Mathf.Clamp01(target);
    public void SetLowOxygenWeight(float weight) => lowO2Weight = Mathf.Clamp01(weight);

    public void SetThreatWeight(float weight)
    {
        threatWeight = Mathf.MoveTowards(threatWeight, Mathf.Clamp01(weight), Time.unscaledDeltaTime * 2.5f);
    }

    private void Update()
    {
        var gsm = GameStateManager.Instance;
        bool isPaused = gsm != null && gsm.State == GameState.Paused;
        if (voiceSource != null)
        {
            if (isPaused && voiceSource.isPlaying)
            {
                voiceSource.Pause();
                voicePausedByMenu = true;
            }
            else if (!isPaused && voicePausedByMenu)
            {
                voicePausedByMenu = false;
                voiceSource.UnPause();
            }
        }

        bool voiceActive = voiceSource != null && voiceSource.isPlaying && !isPaused;
        float targetDuck = voiceActive ? 0.50f : 1f;
        float duckSpeed = voiceActive ? 8f : 2.4f;
        voiceDuck = Mathf.MoveTowards(voiceDuck, targetDuck, Time.unscaledDeltaTime * duckSpeed);

        tensionWeight = Mathf.MoveTowards(tensionWeight, targetTensionWeight, Time.unscaledDeltaTime * 1.4f);
        UpdateLayerVolumes();

        if (gsm != null && gsm.State == GameState.Playing)
        {
            groanTimer -= Time.deltaTime;
            if (groanTimer <= 0f)
            {
                groanTimer = Random.Range(15f, 28f);
                AudioClip c = PickValidClip(clipHorrorGroans);
                if (c != null && groanSource != null)
                {
                    groanSource.pitch = Random.Range(0.84f, 1.00f);
                    groanSource.panStereo = Random.Range(-0.65f, 0.65f);
                    groanSource.PlayOneShot(c, 0.28f * SfxVolume * MasterVolume);
                }
            }
        }
    }

    private void UpdateLayerVolumes()
    {
        var gsm = GameStateManager.Instance;
        var st = gsm != null ? gsm.State : GameState.Playing;
        float pauseDuck = st == GameState.Paused ? 0.45f : 1f;
        bool activeVitals = st == GameState.Playing;

        float m = MusicVolume * MasterVolume * pauseDuck;
        float s = SfxVolume * MasterVolume * pauseDuck;

        if (bgmSource != null) bgmSource.volume = 0.50f * m * voiceDuck;
        if (ambientBedSource != null) ambientBedSource.volume = 0.24f * m * voiceDuck;
        if (tensionLoopSource != null)
        {
            float tensionVoiceMul = Mathf.Lerp(0.60f, 1f, Mathf.InverseLerp(0.50f, 1f, voiceDuck));
            tensionLoopSource.volume = Mathf.Max(tensionWeight, threatWeight * 0.65f) * 0.42f * m * tensionVoiceMul;
        }
        if (voiceSource != null)
            voiceSource.volume = Mathf.Clamp01(SfxVolume * 1.15f) * MasterVolume * pauseDuck;

        if (heartbeatSource != null)
        {
            float pulseWeight = activeVitals ? Mathf.Max(lowO2Weight, threatWeight) : 0f;
            heartbeatSource.volume = HeartbeatEnabled ? (pulseWeight * 0.65f * s) : 0f;
            heartbeatSource.pitch = Mathf.Lerp(0.95f, 1.24f, pulseWeight);
        }

        if (breathSource != null)
        {
            float breathWeight = activeVitals && lowO2Weight > 0.20f
                ? Mathf.Clamp01((lowO2Weight - 0.20f) / 0.60f)
                : 0f;
            breathSource.volume = breathWeight * 0.46f * s;
            breathSource.pitch = Mathf.Lerp(0.96f, 1.10f, breathWeight);
        }
    }

    public void PlayUiClick()
    {
        if (!UiSfxEnabled) return;
        Play2D(clipUiClick, 0.45f, Random.Range(0.96f, 1.04f));
    }

    public void PlayHoldStart()
    {
        if (!UiSfxEnabled) return;
        Play2D(clipHoldStart ?? clipUiClick, 0.28f, Random.Range(0.95f, 1.03f));
    }

    public void PlayInventoryToggle(bool open)
    {
        if (!UiSfxEnabled) return;
        Play2D(open ? clipInvOpen : clipInvClose, 0.45f, open ? 1.0f : 0.96f);
    }

    public void PlayPickupItem() => Play2D(clipPickupItem, 0.58f, Random.Range(0.95f, 1.05f));
    public void PlayPickupKeycard() => Play2D(clipPickupCard, 0.68f, Random.Range(0.96f, 1.04f));
    public void PlayLogOpen() => Play2D(clipLogOpen, 0.52f, 1f);
    public void PlayAccessDenied() => Play2D(clipDenied, 0.60f, 1f);
    public void PlayAccessGranted() => Play2D(clipGranted, 0.56f, 1f);
    public void PlayGeneratorStart() => Play2D(clipGenStart, 0.80f, 1f);
    public void PlayPartInstall() => Play2D(clipPartInstall ?? clipPickupItem, 0.72f, Random.Range(0.94f, 1.02f));
    public void PlayValveTurn() => Play2D(clipValveTurn ?? clipPartInstall, 0.68f, Random.Range(0.96f, 1.03f));

    public void PlayEscapeLaunch()
    {
        if (clipEscapeLaunch != null) Play2D(clipEscapeLaunch, 0.78f, 1f);
        if (clipGenStart != null) Play2D(clipGenStart, 0.55f, 0.92f);
    }

    public void PlaySiren(float vol = 0.35f) => Play2D(clipSiren, vol * 0.55f, 1f);

    public void PlayOxygenHiss(float vol = 0.45f)
    {
        AudioClip c = PickValidClip(clipPressureReleases);
        if (c != null) Play2D(c, vol * 0.85f, Random.Range(0.95f, 1.06f));
    }

    public void PlayMedkitUse()
    {
        Play2D(clipMedkitUse ?? clipGranted, 0.58f, 1.0f);
        PlayOxygenHiss(0.32f);
    }

    public void PlayWayfinderPulse() => Play2D(clipWayfinderPulse ?? clipLogOpen, 0.36f, 1.02f);

    public void PlayIntroRumble()
    {
        if (clipRumble != null) Play2D(clipRumble, 0.48f, 0.94f);
        AudioClip g = PickValidClip(clipHorrorGroans);
        if (g != null) Play2D(g, 0.36f, 0.90f);
    }

    public void PlayVoiceIntroKara() => PlayVoice(clipVoIntroKara);
    public void PlayVoiceIntroIdris() => PlayVoice(clipVoIntroIdris);
    public void PlayVoiceEndingIdris() => PlayVoice(clipVoEndingIdris);
    public void PlayVoiceEndingKara() => PlayVoice(clipVoEndingKara);
    public void PlayVoiceEndingSystem() => PlayVoice(clipVoEndingSystem);

    public void StopVoiceover()
    {
        if (voiceSource != null && voiceSource.isPlaying)
            voiceSource.Stop();
        voicePausedByMenu = false;
        voiceDuck = 1f;
        UpdateLayerVolumes();
    }

    private void PlayVoice(AudioClip clip)
    {
        if (clip == null || voiceSource == null) return;
        voiceSource.Stop();
        voicePausedByMenu = false;
        voiceSource.clip = clip;
        voiceSource.pitch = 1f;
        voiceDuck = 0.50f;
        UpdateLayerVolumes();
        voiceSource.Play();
    }

    public void PlayFlashlightToggle(bool isOn)
    {
        AudioClip c = isOn ? (clipFlashlightOn ?? clipUiClick) : (clipFlashlightOff ?? clipUiClick);
        Play2D(c, 0.52f, isOn ? Random.Range(0.98f, 1.04f) : Random.Range(0.92f, 0.98f));
    }

    public void PlayCrouchToggle(bool crouching)
    {
        if (clipCrouch == null) return;
        Play2D(clipCrouch, 0.28f, crouching ? Random.Range(0.90f, 0.96f) : Random.Range(1.02f, 1.08f));
    }

    public void PlayJump()
    {
        AudioClip c = clipJump ?? PickValidClip(clipFootsteps);
        if (c != null) Play2D(c, 0.34f, Random.Range(1.02f, 1.10f));
    }

    public void PlayLand(float impactSpeed)
    {
        if (clipLand == null) return;
        float t = Mathf.Clamp01((impactSpeed - 1.8f) / 6.5f);
        float vol = Mathf.Lerp(0.24f, 0.54f, t);
        Play2D(clipLand, vol, Random.Range(0.90f, 1.02f));
    }

    public void PlayDamageHit()
    {
        if (Time.unscaledTime - lastDamageTime < 0.24f) return;
        lastDamageTime = Time.unscaledTime;
        Play2D(clipDamageHit ?? clipLand, 0.72f, Random.Range(0.92f, 1.04f));
    }

    public void PlayPlayerDeath()
    {
        Play2D(clipPlayerDeath ?? clipDamageHit, 0.78f, 0.92f);
    }

    public void PlayDecoyThrow()
    {
        if (clipDecoyThrow != null) Play2D(clipDecoyThrow, 0.42f, Random.Range(0.96f, 1.06f));
    }

    public void PlayDecoyPingAt(Vector3 pos)
    {
        AudioClip impact = clipDecoyImpact ?? clipPickupItem;
        if (impact != null) PlayAt(impact, pos, 0.85f, Random.Range(0.96f, 1.06f));
        if (clipDecoyRing != null) PlayAt(clipDecoyRing, pos, 0.45f, 1.15f);
    }

    public void PlayFootstep(bool crouching, bool running)
    {
        if (clipFootsteps == null || clipFootsteps.Length == 0) return;

        int chosen = Random.Range(0, clipFootsteps.Length);
        if (clipFootsteps.Length > 1 && chosen == lastFootstepIdx)
            chosen = (chosen + Random.Range(1, clipFootsteps.Length)) % clipFootsteps.Length;

        AudioClip clip = clipFootsteps[chosen] ?? clipFootsteps[0];
        if (clip == null) return;
        lastFootstepIdx = chosen;

        float vol = crouching ? 0.14f : (running ? 0.44f : 0.29f);
        float pitch = crouching ? Random.Range(0.84f, 0.94f) : (running ? Random.Range(0.98f, 1.10f) : Random.Range(0.92f, 1.04f));
        Play2D(clip, vol, pitch);
    }

    public void PlayDoorSlideAt(Vector3 pos, bool opening = true)
    {
        AudioClip mainClip = opening ? (clipDoorOpen ?? clipDoorClose) : (clipDoorClose ?? clipDoorOpen);
        if (mainClip != null) PlayAt(mainClip, pos, 0.74f, Random.Range(0.95f, 1.03f));

        AudioClip hiss = opening ? PickValidClip(clipPressureReleases) : (clipDoorPneumatic ?? PickValidClip(clipPressureReleases));
        if (hiss != null) PlayAt(hiss, pos, opening ? 0.24f : 0.36f, Random.Range(0.96f, 1.04f));
    }

    public void PlayDroneAlertAt(Vector3 pos)
    {
        PlayAt(clipDroneAlert, pos, 0.72f, Random.Range(0.97f, 1.04f));
    }

    public void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || sfx2DSource == null) return;
        sfx2DSource.pitch = pitch;
        sfx2DSource.PlayOneShot(clip, volume * SfxVolume * MasterVolume);
    }

    public void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        var tempGo = new GameObject("TempAudio3D");
        tempGo.transform.position = pos;
        var src = tempGo.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 0.85f;
        src.minDistance = 2f;
        src.maxDistance = 28f;
        src.pitch = pitch;
        src.volume = volume * SfxVolume * MasterVolume;
        src.Play();
        Destroy(tempGo, clip.length / Mathf.Max(0.2f, pitch) + 0.15f);
    }

    private static AudioClip PickValidClip(AudioClip[] pool)
    {
        if (pool == null || pool.Length == 0) return null;
        for (int tries = 0; tries < 4; tries++)
        {
            var c = pool[Random.Range(0, pool.Length)];
            if (c != null) return c;
        }
        foreach (var c in pool)
            if (c != null) return c;
        return null;
    }
}
