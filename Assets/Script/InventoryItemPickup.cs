using UnityEngine;

public class InventoryItemPickup : MonoBehaviour, IInteractable
{
    public string itemId = "Kablo";
    public string displayName = "Yüksek Voltaj Kablosu";
    public bool alsoAddKeycard = false;
    public string keycardId = "";

    public string GetInteractPrompt() => $"{displayName} Al [E]";

    public void Interact()
    {
        PlayerInventory.Instance?.AddItem(itemId, displayName);
        if (alsoAddKeycard && !string.IsNullOrEmpty(keycardId))
        {
            var pk = FindFirstObjectByType<PlayerKeycards>();
            pk?.AddKeycard(keycardId);
        }
        AudioDirector.Instance?.PlayPickupItem();
        gameObject.SetActive(false);
    }
}
