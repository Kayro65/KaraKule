using System.Collections.Generic;
using UnityEngine;

public class PlayerKeycards : MonoBehaviour
{
    private HashSet<string> collectedCards = new HashSet<string>();

    public void AddKeycard(string cardID)
    {
        if (!string.IsNullOrEmpty(cardID))
            collectedCards.Add(cardID);
    }

    public bool HasKeycard(string cardID)
    {
        return collectedCards.Contains(cardID);
    }

    public List<string> ExportCards() => new List<string>(collectedCards);

    public void RestoreCards(IEnumerable<string> cards)
    {
        collectedCards.Clear();
        if (cards != null) collectedCards.UnionWith(cards);
    }
}