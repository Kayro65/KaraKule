using UnityEngine;

public enum PortableType
{
    OxygenCanister,
    Medkit
}

public class PortablePickup : MonoBehaviour, IInteractable
{
    public PortableType pickupType = PortableType.OxygenCanister;

    public string GetInteractPrompt()
    {
        return pickupType == PortableType.OxygenCanister
            ? "Oksijen Tüpü Al [E]"
            : "İlk Yardım Kiti Al [E]";
    }

    public void Interact()
    {
        if (pickupType == PortableType.OxygenCanister)
            PlayerInventory.Instance?.AddOxygenCanister(1);
        else
            PlayerInventory.Instance?.AddMedkit(1);

        AudioDirector.Instance?.PlayPickupItem();
        gameObject.SetActive(false);
    }
}
