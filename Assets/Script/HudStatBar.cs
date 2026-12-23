using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tek bir HUD barını (can, oksijen vb.) yönetir.
/// Her bar için ayrı bir kopya kullan; renkleri Inspector'dan ayarla.
/// </summary>
public class HudStatBar : MonoBehaviour
{
    [Header("Referanslar")]
    [Tooltip("Image Type: Filled, Fill Method: Horizontal")]
    [SerializeField] private Image fillImage;
    [Tooltip("Sadece sayıyı gösterir (örn. 78). % işareti ayrı bir yazı olabilir.")]
    [SerializeField] private TMP_Text valueText;

    [Header("Renkler")]
    [SerializeField] private Color normalColor = new Color32(0x5C, 0xF2, 0xA0, 255); // can: #5CF2A0
    [SerializeField] private Color lowColor = new Color32(0xFF, 0x6B, 0x4A, 255); // uyarı: #FF6B4A

    [Header("Düşük değer uyarısı")]
    [Range(0f, 1f)]
    [SerializeField] private float lowThreshold = 0.25f;
    [SerializeField] private float pulseSpeed = 6f;

    [Header("Animasyon")]
    [Tooltip("Saniyede ne kadar fill değişsin (1 = tam bar)")]
    [SerializeField] private float fillSpeed = 1.5f;

    private float targetFill = 1f;
    private float shownFill = 1f;
    private int lastShownValue = -1;

    /// <summary>Oyun kodundan çağır: healthBar.SetValue(health, maxHealth);</summary>
    public void SetValue(float current, float max)
    {
        targetFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }

    /// <summary>Değeri animasyonsuz, anında ayarlar (sahne açılışı için).</summary>
    public void SetValueInstant(float current, float max)
    {
        SetValue(current, max);
        shownFill = targetFill;
        Apply();
    }

    private void Start()
    {
        shownFill = targetFill;
        Apply();
    }

    private void Update()
    {
        // Oyun duraklatıldığında (timeScale = 0) da animasyon çalışsın diye unscaled kullanıyoruz.
        shownFill = Mathf.MoveTowards(shownFill, targetFill, fillSpeed * Time.unscaledDeltaTime);
        Apply();
    }

    private void Apply()
    {
        fillImage.fillAmount = shownFill;

        if (valueText != null)
        {
            int value = Mathf.RoundToInt(shownFill * 100f);
            if (value != lastShownValue) // her karede string üretme
            {
                lastShownValue = value;
                valueText.text = value.ToString();
            }
        }

        if (targetFill <= lowThreshold)
        {
            // Eşiğin altında kırmızıya dönüp yanıp söner.
            float t = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            Color dim = new Color(lowColor.r * 0.6f, lowColor.g * 0.6f, lowColor.b * 0.6f, 1f);
            fillImage.color = Color.Lerp(dim, lowColor, t);
        }
        else
        {
            fillImage.color = normalColor;
        }
    }
}