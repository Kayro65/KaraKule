using UnityEngine;

public class AccessCard : MonoBehaviour, IInteractable
{
    public string keycardID = "GuvenlikKarti";
    public string cardName = "Güvenlik Kartı";
    public AudioSource pickupAudio;

    public string GetInteractPrompt()
    {
        return $"{cardName} Al [E]";
    }

    public void Interact()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            PlayerKeycards keycards = playerObj.GetComponent<PlayerKeycards>();
            if (keycards != null)
                keycards.AddKeycard(keycardID);
        }

        PlayerInventory.Instance?.AddItem($"Card_{keycardID}", cardName);

        if (pickupAudio != null && pickupAudio.clip != null)
            AudioSource.PlayClipAtPoint(pickupAudio.clip, transform.position);
        else
            AudioDirector.Instance?.PlayPickupKeycard();

        gameObject.SetActive(false);

        if (keycardID == "KirmiziKart")
            CheckpointSystem.SaveCheckpoint("Kırmızı Komuta Kartı");
    }
}
