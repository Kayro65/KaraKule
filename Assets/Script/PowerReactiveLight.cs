using UnityEngine;

[RequireComponent(typeof(Light))]
public class PowerReactiveLight : MonoBehaviour
{
    public bool allowFlicker = true;

    private Light targetLight;
    private float baseIntensity;
    private float nextFlickerTime;
    private float flickerEndTime;
    private bool subtleFlickerCapable;

    private void Start()
    {
        targetLight = GetComponent<Light>();
        if (targetLight == null) return;

        baseIntensity = targetLight.intensity;
        // Deterministically assign atmospheric flicker to roughly 1 in 3 lights
        subtleFlickerCapable = allowFlicker && (Mathf.Abs(gameObject.GetInstanceID()) % 3 == 0);
        nextFlickerTime = Time.time + Random.Range(2.5f, 8.5f);

        if (PowerGridSystem.Instance != null)
        {
            PowerGridSystem.Instance.RegisterPowerLight(targetLight);
            PowerGridSystem.Instance.StateChanged += RefreshBaseIntensity;
        }
    }

    private void OnDestroy()
    {
        if (PowerGridSystem.Instance != null)
            PowerGridSystem.Instance.StateChanged -= RefreshBaseIntensity;
    }

    private void RefreshBaseIntensity()
    {
        if (targetLight != null && PowerGridSystem.Instance != null && PowerGridSystem.Instance.IsMainPowerOn)
            baseIntensity = targetLight.intensity;
    }

    private void Update()
    {
        if (!subtleFlickerCapable || targetLight == null) return;
        if (GameStateManager.Instance != null && GameStateManager.Instance.State != GameState.Playing) return;

        var pg = PowerGridSystem.Instance;
        bool emergencyPhase = pg != null && (!pg.IsMainPowerOn || pg.IsCountdownActive);
        if (!emergencyPhase)
        {
            if (targetLight.intensity != baseIntensity)
                targetLight.intensity = baseIntensity;
            return;
        }

        if (Time.time < flickerEndTime)
        {
            float pulse = Mathf.PingPong(Time.time * 28f, 1f);
            targetLight.intensity = baseIntensity * Mathf.Lerp(0.22f, 1.02f, pulse);
        }
        else
        {
            targetLight.intensity = baseIntensity;
            if (Time.time >= nextFlickerTime)
            {
                flickerEndTime = Time.time + Random.Range(0.14f, 0.36f);
                nextFlickerTime = Time.time + Random.Range(3.5f, 10.5f);
            }
        }
    }
}
