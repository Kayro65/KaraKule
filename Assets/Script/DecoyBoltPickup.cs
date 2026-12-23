using UnityEngine;

public class DecoyBoltPickup : MonoBehaviour, IInteractable
{
    public int boltAmount = 2;

    public string GetInteractPrompt()
    {
        return $"Sinyal Yemi Al (+{boltAmount}) [E]";
    }

    public void Interact()
    {
        PlayerInventory.Instance?.AddDecoyBolts(boltAmount);
        AudioDirector.Instance?.PlayPickupItem();
        gameObject.SetActive(false);
    }
}
