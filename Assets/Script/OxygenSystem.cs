using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Oyuncunun oksijenini zamanla azaltır ve HUD barını günceller.
/// Oyuncu objesine ekle. Oksijen dolumu OxygenStation veya AddOxygen() ile yapılır.
/// </summary>
[DisallowMultipleComponent]
public class OxygenSystem : MonoBehaviour
{
    [Header("Oksijen")]
    [SerializeField] private float maxOxygen = 100f;
    [Tooltip("Saniyede ne kadar azalsın. 1 = 100 saniyede biter.")]
    [SerializeField] private float drainPerSecond = 1f;

    [Header("Boğulma")]
    [Tooltip("Oksijen bitince saniyede verilecek hasar.")]
    [SerializeField] private float suffocationDamagePerSecond = 5f;
    [Tooltip("Oksijen 0 iken her karede çağrılır. Can script'indeki hasar fonksiyonunu bağla.")]
    [SerializeField] private UnityEvent<float> onSuffocating = new UnityEvent<float>();

    [Header("UI")]
    [SerializeField] private HudStatBar oxygenBar;

    private float currentOxygen;

    public float CurrentOxygen => currentOxygen;
    public float MaxOxygen => maxOxygen;
    public bool IsEmpty => currentOxygen <= 0f;

    private void Awake()
    {
        currentOxygen = maxOxygen;
    }

    private void Start()
    {
        if (oxygenBar != null)
            oxygenBar.SetValueInstant(currentOxygen, maxOxygen);
    }

    private void Update()
    {
        currentOxygen = Mathf.Clamp(currentOxygen - drainPerSecond * Time.deltaTime, 0f, maxOxygen);

        if (oxygenBar != null)
            oxygenBar.SetValue(currentOxygen, maxOxygen);

        if (IsEmpty)
            onSuffocating.Invoke(suffocationDamagePerSecond * Time.deltaTime);
    }

    /// <summary>Oksijen ekler (veya eksi değerle azaltır). Örn: oxygenSystem.AddOxygen(30f);</summary>
    public void AddOxygen(float amount)
    {
        currentOxygen = Mathf.Clamp(currentOxygen + amount, 0f, maxOxygen);
    }

    private void OnValidate()
    {
        maxOxygen = Mathf.Max(1f, maxOxygen);
        drainPerSecond = Mathf.Max(0f, drainPerSecond);
        suffocationDamagePerSecond = Mathf.Max(0f, suffocationDamagePerSecond);
    }
}