using UnityEngine;

public class ValveStation : MonoBehaviour, IInteractable
{
    public Light statusLight;

    private void Start()
    {
        if (statusLight != null) statusLight.color = Palette.DangerRed;
    }

    public string GetInteractPrompt()
    {
        var pg = PowerGridSystem.Instance;
        if (pg != null && pg.IsCoolingPressurized)
            return "Yakıt & Soğutma Basıncı DENGELİ";

        var inv = PlayerInventory.Instance;
        if (inv != null && inv.HasItem("BasincVanasi"))
            return "Basınç Vanasını Tak ve Aç [E]";

        return "Basınç Sıfır — Soğutma Vanası Gerekli";
    }

    public void Interact()
    {
        var pg = PowerGridSystem.Instance;
        var inv = PlayerInventory.Instance;
        if (pg == null || inv == null || pg.IsCoolingPressurized) return;

        if (!inv.HasItem("BasincVanasi"))
        {
            AudioDirector.Instance?.PlayAccessDenied();
            GameHUDController.Instance?.ShowToast("Basınç Vanası bulunmalı!", Palette.AmberWarn);
            return;
        }

        inv.ConsumeItem("BasincVanasi");
        AudioDirector.Instance?.PlayValveTurn();
        pg.ActivateCoolingPressure();
        if (statusLight != null) statusLight.color = Palette.CyanAccent;
    }
}
