using UnityEngine;
using UnityEngine.UI;

public class ResourceManager : MonoBehaviour
{
    [Header("Can (Health) Ayarları")]
    public float maxHealth = 100f;
    public float currentHealth;
    public Slider healthSlider;
    public Image healthFillImage;

    [Header("Oksijen (Oxygen) Ayarları")]
    public float maxOxygen = 100f;
    public float currentOxygen;
    public float oxygenDrainRate = 0.45f;
    public float suffocationDamagePerSecond = 6.5f;
    public Slider oxygenSlider;
    public Image oxygenFillImage;

    [Header("Yeni HUD Barları (HudStatBar)")]
    public HudStatBar healthBar;
    public HudStatBar oxygenBar;

    private bool isDead = false;
    private PlayerController playerController;

    public bool IsDead => isDead;
    public bool IsOutOfOxygen => !isDead && currentOxygen <= 0f;

    void Start()
    {
        playerController = GetComponent<PlayerController>();
        currentHealth = maxHealth;
        currentOxygen = maxOxygen;

        if (healthBar != null) healthBar.SetValueInstant(currentHealth, maxHealth);
        if (oxygenBar != null) oxygenBar.SetValueInstant(currentOxygen, maxOxygen);

        UpdateUI();
    }

    void Update()
    {
        if (isDead) return;
        if (GameStateManager.Instance != null && !GameStateManager.Instance.IsPlaying)
            return;

        if (oxygenDrainRate > 0f)
        {
            float mult = (playerController != null && playerController.IsRunningNow) ? 1.35f : 1.0f;
            currentOxygen = Mathf.Clamp(currentOxygen - (oxygenDrainRate * mult * Time.deltaTime), 0f, maxOxygen);
        }

        // Oksijen bitince direkt ölme: koşmayı kilitle, kırmızı uyarıyı yak ve canı yavaşça azalt
        if (currentOxygen <= 0f)
        {
            currentHealth = Mathf.Clamp(currentHealth - (suffocationDamagePerSecond * Time.deltaTime), 0f, maxHealth);
        }

        if (AudioDirector.Instance != null)
        {
            float ratio = maxOxygen > 0f ? currentOxygen / maxOxygen : 1f;
            float lowWeight = ratio < 0.30f ? Mathf.Clamp01((0.30f - ratio) / 0.25f) : 0f;
            AudioDirector.Instance.SetLowOxygenWeight(lowWeight);
        }

        UpdateUI();
        CheckDeath(currentOxygen <= 0f
            ? "OKSİJENSİZLİKTEN BOĞULARAK HAYATINI KAYBETTİN"
            : "GÜVENLİK SİSTEMİ TARAFINDAN ETKİSİZ HALE GETİRİLDİN");
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;
        if (GameStateManager.Instance != null && GameStateManager.Instance.State != GameState.Playing)
            return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        AudioDirector.Instance?.PlayDamageHit();
        GameHUDController.Instance?.FlashDamage();
        UpdateUI();
        CheckDeath("GÜVENLİK SİSTEMİ TARAFINDAN ETKİSİZ HALE GETİRİLDİN");
    }

    public void Heal(float amount)
    {
        if (isDead) return;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
        UpdateUI();
    }

    public void RefillOxygen(float amount)
    {
        if (isDead) return;
        currentOxygen = Mathf.Clamp(currentOxygen + amount, 0f, maxOxygen);
        UpdateUI();
    }

    public void ResetForCheckpoint(float oxygenValue)
    {
        isDead = false;
        currentHealth = maxHealth;
        currentOxygen = Mathf.Clamp(oxygenValue, 0f, maxOxygen);
        if (healthBar != null) healthBar.SetValueInstant(currentHealth, maxHealth);
        if (oxygenBar != null) oxygenBar.SetValueInstant(currentOxygen, maxOxygen);
        UpdateUI();
    }

    private void CheckDeath(string reason)
    {
        if (!isDead && currentHealth <= 0f)
        {
            isDead = true;

            if (GameStateManager.Instance != null)
                GameStateManager.Instance.TriggerGameOver(reason);
            else if (GameOverManager.Instance != null)
                GameOverManager.Instance.TriggerGameOver();
        }
    }

    private void UpdateUI()
    {
        if (healthBar != null) healthBar.SetValue(currentHealth, maxHealth);
        if (oxygenBar != null) oxygenBar.SetValue(currentOxygen, maxOxygen);

        if (healthSlider != null)
        {
            healthSlider.maxValue = maxHealth;
            healthSlider.value = currentHealth;
        }
        if (healthFillImage != null && maxHealth > 0f)
            healthFillImage.fillAmount = currentHealth / maxHealth;

        if (oxygenSlider != null)
        {
            oxygenSlider.maxValue = maxOxygen;
            oxygenSlider.value = currentOxygen;
        }
        if (oxygenFillImage != null && maxOxygen > 0f)
            oxygenFillImage.fillAmount = currentOxygen / maxOxygen;
    }
}
