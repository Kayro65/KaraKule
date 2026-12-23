using UnityEngine;

/// <summary>
/// Grounded industrial sci-fi color source inspired by Dead Space (cold RIG ice-blue,
/// weathered amber, rust crimson, and smoked gunmetal).
/// </summary>
public static class Palette
{
    public static readonly Color VoidBlack = Hex(0x07, 0x09, 0x0C);
    public static readonly Color HullDark = Hex(0x10, 0x14, 0x1A);
    public static readonly Color SteelMid = Hex(0x28, 0x30, 0x3A);
    public static readonly Color CyanAccent = Hex(0x7F, 0xAA, 0xC4); // Cold RIG ice-blue (muted, non-neon)
    public static readonly Color RigHighlight = Hex(0xB9, 0xD4, 0xE6);
    public static readonly Color AmberWarn = Hex(0xC9, 0x85, 0x3B);
    public static readonly Color DangerRed = Hex(0xB8, 0x3B, 0x2E);
    public static readonly Color HealthGreen = Hex(0x58, 0xA8, 0x82);
    public static readonly Color TextLight = Hex(0xD8, 0xE0, 0xE8);
    public static readonly Color TextMuted = Hex(0x7E, 0x8B, 0x99);
    public static readonly Color PanelScrim = new Color(0.039f, 0.051f, 0.071f, 0.84f);
    public static readonly Color PanelCard = new Color(0.063f, 0.078f, 0.106f, 0.92f);

    private static Color Hex(byte r, byte g, byte b, byte a = 255)
    {
        return new Color32(r, g, b, a);
    }
}
