using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Captures lightweight sector milestone snapshots and restores the player cleanly
/// to the last safe checkpoint on death instead of forcing a full-level restart.
/// </summary>
public static class CheckpointSystem
{
    private class Snapshot
    {
        public string label;
        public Vector3 playerPos;
        public Quaternion playerRot;
        public float oxygen;

        public List<string> items;
        public List<string> logs;
        public int o2Cans;
        public int medkits;
        public int bolts;
        public List<string> keycards;

        public bool yellowGateOpened;
        public List<string> installedParts;
        public bool mainPowerOn;
        public bool coolingPressurized;

        public readonly Dictionary<int, (bool locked, bool open)> doorStates = new Dictionary<int, (bool, bool)>();
        public readonly Dictionary<int, bool> terminalStates = new Dictionary<int, bool>();
        public readonly Dictionary<int, bool> pickupActive = new Dictionary<int, bool>();
    }

    private static Snapshot current;
    public static bool HasCheckpoint => current != null;
    public static string CurrentLabel => current != null ? current.label : "";

    public static void Clear()
    {
        current = null;
    }

    public static void SaveCheckpoint(string milestoneLabel)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var rm = Object.FindFirstObjectByType<ResourceManager>();
        var inv = PlayerInventory.Instance;
        var keys = Object.FindFirstObjectByType<PlayerKeycards>();
        var pg = PowerGridSystem.Instance;
        if (player == null || inv == null || pg == null) return;

        var snap = new Snapshot
        {
            label = milestoneLabel,
            playerPos = player.transform.position,
            playerRot = player.transform.rotation,
            oxygen = rm != null ? rm.currentOxygen : 100f,
            keycards = keys != null ? keys.ExportCards() : new List<string>()
        };

        inv.ExportSnapshot(out snap.items, out snap.logs, out snap.o2Cans, out snap.medkits, out snap.bolts);
        pg.ExportSnapshot(out snap.yellowGateOpened, out snap.installedParts, out snap.mainPowerOn, out snap.coolingPressurized);

        foreach (var d in Object.FindObjectsByType<SciFiDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            snap.doorStates[d.GetInstanceID()] = (d.isLocked, d.isOpen);

        foreach (var t in Object.FindObjectsByType<DoorTerminal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            snap.terminalStates[t.GetInstanceID()] = t.ExportActivated();

        RecordActive<AccessCard>(snap.pickupActive);
        RecordActive<InventoryItemPickup>(snap.pickupActive);
        RecordActive<PortablePickup>(snap.pickupActive);
        RecordActive<DecoyBoltPickup>(snap.pickupActive);

        current = snap;
        GameHUDController.Instance?.ShowToast($"Kontrol Noktası Kaydedildi: {milestoneLabel}", Palette.RigHighlight);
    }

    public static bool RestoreLastCheckpoint()
    {
        if (current == null) return false;
        var snap = current;

        var player = Object.FindFirstObjectByType<PlayerController>();
        var rb = player != null ? player.GetComponent<Rigidbody>() : null;
        if (player != null)
        {
            player.enabled = true;
            player.transform.SetPositionAndRotation(snap.playerPos, snap.playerRot);
            if (rb != null)
            {
                rb.position = snap.playerPos;
                rb.rotation = snap.playerRot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        var rm = Object.FindFirstObjectByType<ResourceManager>();
        rm?.ResetForCheckpoint(Mathf.Max(snap.oxygen, 70f));

        PlayerInventory.Instance?.RestoreSnapshot(snap.items, snap.logs, snap.o2Cans, snap.medkits, snap.bolts);
        Object.FindFirstObjectByType<PlayerKeycards>()?.RestoreCards(snap.keycards);
        PowerGridSystem.Instance?.RestoreSnapshot(snap.yellowGateOpened, snap.installedParts, snap.mainPowerOn, snap.coolingPressurized);

        foreach (var d in Object.FindObjectsByType<SciFiDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (snap.doorStates.TryGetValue(d.GetInstanceID(), out var st))
                d.RestoreState(st.locked, st.open);
        }

        foreach (var t in Object.FindObjectsByType<DoorTerminal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (snap.terminalStates.TryGetValue(t.GetInstanceID(), out bool act))
                t.RestoreActivated(act);
        }

        RestoreActive<AccessCard>(snap.pickupActive);
        RestoreActive<InventoryItemPickup>(snap.pickupActive);
        RestoreActive<PortablePickup>(snap.pickupActive);
        RestoreActive<DecoyBoltPickup>(snap.pickupActive);

        foreach (var drone in Object.FindObjectsByType<SecurityDrone>(FindObjectsSortMode.None))
            drone.ResetToPatrol();

        GameOverManager.Instance?.ResetGameOverState();
        AudioDirector.Instance?.SetTensionLevel(0f);
        AudioDirector.Instance?.SetLowOxygenWeight(0f);

        return true;
    }

    private static void RecordActive<T>(Dictionary<int, bool> map) where T : Component
    {
        foreach (var item in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            map[item.gameObject.GetInstanceID()] = item.gameObject.activeSelf;
    }

    private static void RestoreActive<T>(Dictionary<int, bool> map) where T : Component
    {
        foreach (var item in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (map.TryGetValue(item.gameObject.GetInstanceID(), out bool active))
                item.gameObject.SetActive(active);
        }
    }
}
