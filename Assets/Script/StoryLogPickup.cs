using UnityEngine;

public class StoryLogPickup : MonoBehaviour, IInteractable
{
    public string logId = "log_01";
    public string label = "Veri Kaydını Oku [E]";

    private bool readOnce;

    private void Awake()
    {
        EnsureTriggerColliders();
    }

    private void Reset()
    {
        EnsureTriggerColliders();
    }

    private void EnsureTriggerColliders()
    {
        // Keep data logs non-solid so the player never steps up or bounces when walking over them.
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        foreach (Collider col in cols)
        {
            if (col != null && !col.isTrigger)
                col.isTrigger = true;
        }
    }

    public string GetInteractPrompt()
    {
        return readOnce ? $"{label} (Okundu)" : label;
    }

    public void Interact()
    {
        readOnce = true;
        PlayerInventory.Instance?.CollectLog(logId);
    }
}
