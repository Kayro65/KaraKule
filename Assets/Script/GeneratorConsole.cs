using UnityEngine;

public class GeneratorConsole : MonoBehaviour, IInteractable
{
    public Light generatorLight;
    public ParticleSystem sparkVfx;
    public SciFiDoor[] unlockOnPower;

    private readonly (string id, string label)[] requiredParts =
    {
        ("Kablo", "Yüksek Voltaj Kablosu"),
        ("GucHucresi", "Güç Çekirdeği Pili"),
        ("AktarmaDislisi", "Aktarma Dişlisi")
    };

    private AudioSource humSource;

    private void Start()
    {
        if (generatorLight != null)
            generatorLight.color = Palette.AmberWarn;
    }

    public string GetInteractPrompt()
    {
        var pg = PowerGridSystem.Instance;
        if (pg != null && pg.IsMainPowerOn)
            return "Ana Jeneratör ÇALIŞIYOR (Güç Aktif)";

        int count = pg != null ? pg.InstalledGeneratorParts : 0;
        var inv = PlayerInventory.Instance;
        if (inv != null)
        {
            foreach (var p in requiredParts)
            {
                if (inv.HasItem(p.id))
                    return $"Jeneratöre {p.label} Tak [E] ({count}/3)";
            }
        }
        return $"Ana Jeneratör Çevrimdışı ({count}/3 Parça Takıldı — Kablo, Güç Pili, Dişli Gerekli)";
    }

    public void Interact()
    {
        var pg = PowerGridSystem.Instance;
        var inv = PlayerInventory.Instance;
        if (pg == null || inv == null || pg.IsMainPowerOn) return;

        bool installedAny = false;
        foreach (var p in requiredParts)
        {
            if (inv.HasItem(p.id))
            {
                if (pg.InstallGeneratorPart(p.id))
                {
                    inv.ConsumeItem(p.id);
                    installedAny = true;
                }
            }
        }

        if (!installedAny)
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast(
                "Jeneratör parçası yok! Kablo, Güç Pili ve Dişli'yi bul.",
                Palette.AmberWarn);
            return;
        }

        if (pg.IsMainPowerOn)
        {
            if (generatorLight != null)
            {
                generatorLight.color = Palette.CyanAccent;
                generatorLight.intensity = 6f;
            }
            if (sparkVfx != null) sparkVfx.Play();

            if (unlockOnPower != null)
            {
                foreach (var d in unlockOnPower)
                {
                    if (d != null) d.UnlockDoor(true);
                }
            }

            if (humSource == null)
            {
                humSource = gameObject.AddComponent<AudioSource>();
                humSource.loop = true;
                humSource.spatialBlend = 0.85f;
                humSource.minDistance = 3f;
                humSource.maxDistance = 24f;
                humSource.clip = AudioDirector.Instance?.GeneratorHumClip ?? AudioDirector.Instance?.DroneHumClip;
                humSource.pitch = 0.85f;
                humSource.volume = 0.36f * AudioDirector.SfxVolume * AudioDirector.MasterVolume;
                if (humSource.clip != null) humSource.Play();
            }
        }
    }

    private void Update()
    {
        if (humSource == null) return;
        bool active = GameStateManager.Instance == null || GameStateManager.Instance.IsPlaying;
        float targetVol = active ? (0.36f * AudioDirector.SfxVolume * AudioDirector.MasterVolume) : 0f;
        humSource.volume = Mathf.MoveTowards(humSource.volume, targetVol, Time.unscaledDeltaTime * 1.5f);
    }
}
