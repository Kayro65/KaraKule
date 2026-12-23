using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks puzzle items, consumables (portable oxygen & medkits), keycards, and discovered story logs.
/// </summary>
public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    private readonly HashSet<string> items = new HashSet<string>();
    private readonly List<string> collectedLogIds = new List<string>();

    public int PortableOxygenCount { get; private set; }
    public int MedkitCount { get; private set; }
    public int DecoyBoltCount { get; private set; } = 3;

    public event Action InventoryChanged;
    public event Action<StoryLogEntry> LogCollected;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    public void AddItem(string itemId, string displayName = null)
    {
        if (string.IsNullOrEmpty(itemId)) return;
        items.Add(itemId);
        InventoryChanged?.Invoke();
        if (!string.IsNullOrEmpty(displayName))
            GameHUDController.Instance?.ShowToast($"+ {displayName} Alındı", Palette.CyanAccent);
    }

    public bool HasItem(string itemId) => !string.IsNullOrEmpty(itemId) && items.Contains(itemId);

    public bool ConsumeItem(string itemId)
    {
        if (!HasItem(itemId)) return false;
        items.Remove(itemId);
        InventoryChanged?.Invoke();
        return true;
    }

    public void AddOxygenCanister(int count = 1)
    {
        PortableOxygenCount += count;
        InventoryChanged?.Invoke();
        GameHUDController.Instance?.ShowToast($"+ Taşınabilir Oksijen Tüpü ([1] ile kullan)", Palette.CyanAccent);
    }

    public void AddMedkit(int count = 1)
    {
        MedkitCount += count;
        InventoryChanged?.Invoke();
        GameHUDController.Instance?.ShowToast($"+ İlk Yardım Kiti ([2] ile kullan)", Palette.HealthGreen);
    }

    public void AddDecoyBolts(int count = 2)
    {
        DecoyBoltCount += count;
        InventoryChanged?.Invoke();
        GameHUDController.Instance?.ShowToast($"+ {count} Sinyal Yemi ([Q] ile fırlat)", Palette.AmberWarn);
    }

    public bool ConsumeDecoyBolt()
    {
        if (DecoyBoltCount <= 0) return false;
        DecoyBoltCount--;
        InventoryChanged?.Invoke();
        return true;
    }

    public void ExportSnapshot(out List<string> outItems, out List<string> outLogs, out int o2, out int med, out int bolts)
    {
        outItems = new List<string>(items);
        outLogs = new List<string>(collectedLogIds);
        o2 = PortableOxygenCount;
        med = MedkitCount;
        bolts = DecoyBoltCount;
    }

    public void RestoreSnapshot(IEnumerable<string> savedItems, IEnumerable<string> savedLogs, int o2, int med, int bolts)
    {
        items.Clear();
        if (savedItems != null) items.UnionWith(savedItems);
        collectedLogIds.Clear();
        if (savedLogs != null) collectedLogIds.AddRange(savedLogs);
        PortableOxygenCount = o2;
        MedkitCount = med;
        DecoyBoltCount = bolts;
        InventoryChanged?.Invoke();
    }

    public bool UseOxygenCanister(ResourceManager resources)
    {
        if (PortableOxygenCount <= 0 || resources == null || resources.IsDead) return false;
        if (resources.currentOxygen >= resources.maxOxygen - 1f)
        {
            GameHUDController.Instance?.ShowToast("Oksijen zaten dolu!", Palette.AmberWarn);
            return false;
        }
        PortableOxygenCount--;
        resources.RefillOxygen(55f);
        AudioDirector.Instance?.PlayOxygenHiss(0.7f);
        InventoryChanged?.Invoke();
        GameHUDController.Instance?.ShowToast("Oksijen Tüpü Kullanıldı (+55 O2)", Palette.CyanAccent);
        return true;
    }

    public bool UseMedkit(ResourceManager resources)
    {
        if (MedkitCount <= 0 || resources == null || resources.IsDead) return false;
        if (resources.currentHealth >= resources.maxHealth - 1f)
        {
            GameHUDController.Instance?.ShowToast("Canın zaten tam!", Palette.AmberWarn);
            return false;
        }
        MedkitCount--;
        resources.Heal(50f);
        AudioDirector.Instance?.PlayMedkitUse();
        InventoryChanged?.Invoke();
        GameHUDController.Instance?.ShowToast("İlk Yardım Kiti Kullanıldı (+50 Can)", Palette.HealthGreen);
        return true;
    }

    public void CollectLog(string logId)
    {
        if (string.IsNullOrEmpty(logId)) return;
        var entry = GameStoryData.GetLog(logId);
        if (entry == null) return;
        if (!collectedLogIds.Contains(logId))
            collectedLogIds.Add(logId);

        AudioDirector.Instance?.PlayLogOpen();
        InventoryChanged?.Invoke();
        LogCollected?.Invoke(entry);
        GameStateManager.Instance?.OpenLogModal(entry);
    }

    public IReadOnlyList<string> CollectedLogIds => collectedLogIds;
}
