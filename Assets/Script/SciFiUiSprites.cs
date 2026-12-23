using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Procedural SDF sprite generator, font loader, and hover controller for the industrial blueprint UI.
/// </summary>
public static class SciFiUiSprites
{
    private static TMP_FontAsset cachedSciFiFont;

    private static Sprite blueprintBackdropSprite;
    private static Sprite modalGridSprite;
    private static Sprite chamferButtonBgSprite;
    private static Sprite chamferButtonBorderSprite;
    private static Sprite glowRuleSprite;
    private static Sprite iconDeltaSprite;
    private static Sprite iconGearSprite;
    private static Sprite iconChevronSprite;
    private static Sprite iconWarningSprite;
    private static Sprite fullSettingsGridSprite;
    private static Sprite hardwareDiagGridSprite;
    private static Sprite tabBgSprite;
    private static Sprite tabBorderSprite;
    private static Sprite doubleChamferBgSprite;
    private static Sprite doubleChamferBorderSprite;
    private static Sprite settingsRowSprite;
    private static Sprite togglePillTrackSprite;
    private static Sprite togglePillBorderSprite;
    private static Sprite toggleKnobSprite;
    private static Sprite amberSliderFillSprite;
    private static Sprite amberGlowHaloSprite;

    public static Sprite BlueprintBackdropSprite => blueprintBackdropSprite ??= CreateBlueprintBackdrop(480, 720);
    public static Sprite ModalGridSprite => modalGridSprite ??= CreateModalGrid(512, 512);
    public static Sprite ChamferButtonBgSprite => chamferButtonBgSprite ??= CreateChamferButtonBg(512, 88);
    public static Sprite ChamferButtonBorderSprite => chamferButtonBorderSprite ??= CreateChamferButtonBorder(512, 88);
    public static Sprite GlowRuleSprite => glowRuleSprite ??= CreateGlowRule(400, 24);
    public static Sprite IconDeltaSprite => iconDeltaSprite ??= CreateIconDelta(96, 96);
    public static Sprite IconGearSprite => iconGearSprite ??= CreateIconGear(96, 96);
    public static Sprite IconChevronSprite => iconChevronSprite ??= CreateIconChevron(96, 96);
    public static Sprite IconWarningSprite => iconWarningSprite ??= CreateIconWarning(64, 64);
    public static Sprite FullSettingsGridSprite => fullSettingsGridSprite ??= CreateFullSettingsGrid(1280, 720);
    public static Sprite HardwareDiagGridSprite => hardwareDiagGridSprite ??= CreateHardwareDiagGrid(372, 188);
    public static Sprite TabBgSprite => tabBgSprite ??= CreateTabBg(200, 48);
    public static Sprite TabBorderSprite => tabBorderSprite ??= CreateTabBorder(200, 48);
    public static Sprite DoubleChamferBgSprite => doubleChamferBgSprite ??= CreateDoubleChamferBg(220, 48);
    public static Sprite DoubleChamferBorderSprite => doubleChamferBorderSprite ??= CreateDoubleChamferBorder(220, 48);
    public static Sprite SettingsRowSprite => settingsRowSprite ??= CreateSettingsRow(728, 54);
    public static Sprite TogglePillTrackSprite => togglePillTrackSprite ??= CreateTogglePillTrack(128, 40);
    public static Sprite TogglePillBorderSprite => togglePillBorderSprite ??= CreateTogglePillBorder(128, 40);
    public static Sprite ToggleKnobSprite => toggleKnobSprite ??= CreateToggleKnob(32, 32);
    public static Sprite AmberSliderFillSprite => amberSliderFillSprite ??= CreateAmberSliderFill(256, 20);
    public static Sprite AmberGlowHaloSprite => amberGlowHaloSprite ??= CreateAmberGlowHalo(260, 88);

    public static float SmoothEdge(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    public static TMP_FontAsset GetSciFiDisplayFont()
    {
        if (cachedSciFiFont != null) return cachedSciFiFont;

        try
        {
            var rawFont = Resources.Load<Font>("Fonts/zekton_free");
            if (rawFont != null)
            {
                var created = TMP_FontAsset.CreateFontAsset(rawFont);
                if (created != null)
                {
                    if (TMP_Settings.defaultFontAsset != null)
                    {
                        created.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                        created.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset);
                    }
                    cachedSciFiFont = created;
                    return cachedSciFiFont;
                }
            }
        }
        catch (Exception)
        {
            // Fall through cleanly to packaged SDF fallback
        }

        cachedSciFiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Oswald Bold SDF") ?? TMP_Settings.defaultFontAsset;
        return cachedSciFiFont;
    }

    private static Sprite BuildSprite(int w, int h, Func<int, int, Color32> evalPixel)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                px[y * w + x] = evalPixel(x, y);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    // Signed distance to rectangle [0..w-1, 0..h-1] with a 45-degree chamfer cut on bottom-right corner
    private static float SdChamferRect(float x, float y, int w, int h, float cut)
    {
        float dLeft = -x;
        float dRight = x - (w - 1);
        float dBottom = -y;
        float dTop = y - (h - 1);
        float boxSdf = Mathf.Max(Mathf.Max(dLeft, dRight), Mathf.Max(dBottom, dTop));

        // Bottom-right corner is (w-1, 0); cut plane: (w - 1 - x) + y >= cut
        float chamferSdf = (cut - ((w - 1 - x) + y)) * 0.70710678f;
        return Mathf.Max(boxSdf, chamferSdf);
    }

    private static Sprite CreateBlueprintBackdrop(int w, int h)
    {
        Color32 baseCol = new Color32(0x7E, 0xA8, 0xC4, 255);
        return BuildSprite(w, h, (x, y) =>
        {
            float a = 0f;

            // Faint 60px blueprint grid lines
            int gx = x % 60;
            int gy = y % 60;
            if (gx == 0 || gy == 0)
                a = Mathf.Max(a, 0.06f);

            // Tiny '+' calibration reticles at intersections inside inset region
            int nearX = Mathf.RoundToInt(x / 60f) * 60;
            int nearY = Mathf.RoundToInt(y / 60f) * 60;
            if (nearX >= 60 && nearX <= w - 60 && nearY >= 60 && nearY <= h - 60)
            {
                int dx = Mathf.Abs(x - nearX);
                int dy = Mathf.Abs(y - nearY);
                if ((dx == 0 && dy <= 4) || (dy == 0 && dx <= 4))
                    a = Mathf.Max(a, 0.24f);
            }

            // Inset technical border frame at 16px margin
            const int m = 16;
            bool onHFrame = (y == m || y == h - 1 - m) && x >= m && x <= w - 1 - m;
            bool onVFrame = (x == m || x == w - 1 - m) && y >= m && y <= h - 1 - m;
            if (onHFrame || onVFrame)
                a = Mathf.Max(a, 0.24f);

            // Brighter L-shaped corner brackets (20px arms, 2px thick)
            const int arm = 20;
            bool inBracket =
                (x >= m && x < m + 2 && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (x > w - 1 - m - 2 && x <= w - 1 - m && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (y >= m && y < m + 2 && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m)) ||
                (y > h - 1 - m - 2 && y <= h - 1 - m && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m));
            if (inBracket)
                a = Mathf.Max(a, 0.58f);

            // Diagonal 45-degree hazard hatch stripes top-right & bottom-left
            bool topHatch = x >= 240 && x <= 420 && y >= 700 && y <= 712;
            bool botHatch = x >= 110 && x <= 260 && y >= 8 && y <= 20;
            if ((topHatch || botHatch) && ((x + y) % 12 < 5))
                a = Mathf.Max(a, 0.20f);

            return new Color32(baseCol.r, baseCol.g, baseCol.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateModalGrid(int w, int h)
    {
        Color32 baseCol = new Color32(0x7E, 0xA8, 0xC4, 255);
        return BuildSprite(w, h, (x, y) =>
        {
            float a = 0f;
            if (x % 64 == 0 || y % 64 == 0)
                a = Mathf.Max(a, 0.055f);

            int nearX = Mathf.RoundToInt(x / 64f) * 64;
            int nearY = Mathf.RoundToInt(y / 64f) * 64;
            if (nearX >= 64 && nearX <= w - 64 && nearY >= 64 && nearY <= h - 64)
            {
                int dx = Mathf.Abs(x - nearX);
                int dy = Mathf.Abs(y - nearY);
                if ((dx == 0 && dy <= 4) || (dy == 0 && dx <= 4))
                    a = Mathf.Max(a, 0.20f);
            }

            const int m = 14;
            const int arm = 18;
            bool onFrame = ((y == m || y == h - 1 - m) && x >= m && x <= w - 1 - m) ||
                           ((x == m || x == w - 1 - m) && y >= m && y <= h - 1 - m);
            if (onFrame) a = Mathf.Max(a, 0.20f);

            bool inBracket =
                (x >= m && x < m + 2 && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (x > w - 1 - m - 2 && x <= w - 1 - m && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (y >= m && y < m + 2 && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m)) ||
                (y > h - 1 - m - 2 && y <= h - 1 - m && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m));
            if (inBracket) a = Mathf.Max(a, 0.50f);

            return new Color32(baseCol.r, baseCol.g, baseCol.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateChamferButtonBg(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdChamferRect(x, y, w, h, 20f);
            float insideAlpha = 1f - SmoothEdge(-1.1f, 0.9f, sdf);
            if (insideAlpha <= 0.001f)
                return new Color32(255, 255, 255, 0);

            float u = x / (float)(w - 1);
            float shade = Mathf.Lerp(1.0f, 0.72f, u);

            // Slanted right icon chamber: x > 422 + (y - 44) * 0.35f
            float splitX = 422f + (y - 44f) * 0.35f;
            if (x > splitX)
                shade *= 0.78f;

            // Subtle slanted separator highlight right along the split line
            float distSplit = Mathf.Abs(x - splitX);
            float sepBoost = (1f - SmoothEdge(0.2f, 1.4f, distSplit)) * 0.14f;
            float finalShade = Mathf.Clamp01(shade + sepBoost);
            byte rgb = (byte)Mathf.RoundToInt(finalShade * 255f);
            byte a = (byte)Mathf.RoundToInt(insideAlpha * 255f);
            return new Color32(rgb, rgb, rgb, a);
        });
    }

    private static Sprite CreateChamferButtonBorder(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdChamferRect(x, y, w, h, 20f);
            // Only trace boundary inside & along edge (1.8px crisp stroke)
            float edge = (1f - SmoothEdge(0.5f, 2.2f, Mathf.Abs(sdf))) * (1f - SmoothEdge(-0.5f, 1.2f, sdf));

            // 5px solid left accent bar
            bool inBounds = sdf <= 0.8f;
            float leftBar = inBounds ? (1f - SmoothEdge(4.2f, 5.6f, x)) : 0f;

            // 3px top-right specular bar (x: 280..410, top y: h-4..h-1)
            float topBar = 0f;
            if (x >= 280 && x <= 410 && inBounds)
            {
                float dTop = (h - 1) - y;
                float lenMask = SmoothEdge(280f, 290f, x) * (1f - SmoothEdge(400f, 410f, x));
                topBar = (1f - SmoothEdge(2.0f, 3.6f, dTop)) * lenMask;
            }

            float alpha = Mathf.Clamp01(Mathf.Max(edge * 0.85f, Mathf.Max(leftBar, topBar)));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        });
    }

    private static Sprite CreateGlowRule(int w, int h)
    {
        float midY = (h - 1) * 0.5f;
        return BuildSprite(w, h, (x, y) =>
        {
            float dy = Mathf.Abs(y - midY);
            float a = 0f;

            if (x <= 235)
            {
                float core = 1f - SmoothEdge(1.3f, 2.3f, dy);
                float halo = (1f - SmoothEdge(1.5f, 10.5f, dy)) * 0.42f;
                float endTaper = 1f - SmoothEdge(225f, 235f, x);
                a = Mathf.Max(core, halo) * Mathf.Lerp(0.5f, 1f, endTaper);
            }
            if (x >= 225 && x <= 378)
            {
                float thinCore = 1f - SmoothEdge(0.4f, 1.2f, dy);
                float thinMask = SmoothEdge(225f, 235f, x) * (1f - SmoothEdge(370f, 378f, x));
                a = Mathf.Max(a, thinCore * 0.78f * thinMask);
            }
            if (x >= 382 && x <= 398)
            {
                float dashCore = 1f - SmoothEdge(0.6f, 1.5f, dy);
                float dashMask = SmoothEdge(382f, 385f, x) * (1f - SmoothEdge(395f, 398f, x));
                a = Mathf.Max(a, dashCore * 0.90f * dashMask);
            }

            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateIconDelta(int w, int h)
    {
        // Futuristic 3-sided notched delta insignia pointing upward
        return BuildSprite(w, h, (x, y) =>
        {
            float nx = (x / (float)(w - 1)) * 2f - 1f;
            float ny = (y / (float)(h - 1)) * 2f - 1f;
            const float aa = 0.045f;

            // Outer upright triangle bounds: apex (0, 0.70), base (-0.64, -0.52)..(0.64, -0.52)
            float tY = ny - (-0.52f);
            float halfW = Mathf.Lerp(0.64f, 0f, Mathf.Clamp01(tY / 1.22f));
            bool inOuter = ny >= -0.52f && ny <= 0.70f && Mathf.Abs(nx) <= halfW;

            // Bottom curved/triangular cutout notch: apex (0, -0.10), base (-0.42, -0.56)..(0.42, -0.56)
            float cutW = Mathf.Lerp(0.42f, 0f, Mathf.Clamp01((ny - (-0.56f)) / 0.46f));
            bool inNotch = ny <= -0.10f && Mathf.Abs(nx) <= cutW;

            // Inner glowing core triangle: apex (0, 0.34), base (-0.18, -0.02)
            float coreW = Mathf.Lerp(0.18f, 0f, Mathf.Clamp01((ny - (-0.02f)) / 0.36f));
            bool inCore = ny >= -0.02f && ny <= 0.34f && Mathf.Abs(nx) <= coreW;

            float dOuter = Mathf.Max(Mathf.Abs(nx) - halfW, Mathf.Max(-0.52f - ny, ny - 0.70f));
            float outerAlpha = 1f - SmoothEdge(-aa, aa, dOuter);

            if (inNotch) outerAlpha *= 0.10f;

            // Slanted side ribs cut near core
            float dRing = Mathf.Abs(Mathf.Abs(nx) - Mathf.Lerp(0.32f, 0f, Mathf.Clamp01((ny + 0.14f) / 0.62f)));
            if (ny > -0.16f && ny < 0.48f && dRing < 0.06f && !inCore)
                outerAlpha *= 0.25f;

            float a = inCore ? 1f : (inOuter ? outerAlpha * 0.92f : outerAlpha * 0.65f);
            if (ny < -0.55f || ny > 0.73f) a = 0f;
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateIconGear(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float nx = (x / (float)(w - 1)) * 2f - 1f;
            float ny = (y / (float)(h - 1)) * 2f - 1f;
            float r = Mathf.Sqrt(nx * nx + ny * ny);
            float ang = Mathf.Atan2(ny, nx);

            // 8 teeth modulation
            float toothWave = Mathf.Cos(ang * 8f);
            float outerR = 0.56f + 0.14f * SmoothEdge(-0.25f, 0.35f, toothWave);
            const float innerHole = 0.24f;
            const float midRingInner = 0.36f;
            const float midRingOuter = 0.46f;

            float aa = 0.038f;
            float gearSolid = (1f - SmoothEdge(outerR - aa, outerR + aa, r)) * SmoothEdge(midRingInner - aa, midRingInner + aa, r);
            float innerRing = (1f - SmoothEdge(innerHole + 0.06f, innerHole + 0.09f, r)) * SmoothEdge(innerHole - aa, innerHole + aa, r);
            float innerDiscCut = SmoothEdge(midRingOuter - aa, midRingOuter + aa, r);
            float wireOuter = Mathf.Max(gearSolid * (1f - 0.55f * (1f - innerDiscCut)), innerRing);

            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(wireOuter) * 255f));
        });
    }

    private static Sprite CreateIconChevron(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float nx = (x / (float)(w - 1)) * 2f - 1f;
            float ny = (y / (float)(h - 1)) * 2f - 1f;

            // Thick right chevron '>' centered near x = 0.05
            float centerX = 0.26f - Mathf.Abs(ny) * 0.72f;
            float dx = Mathf.Abs(nx - centerX);
            float boundY = 1f - SmoothEdge(0.50f, 0.58f, Mathf.Abs(ny));
            float stroke = (1f - SmoothEdge(0.11f, 0.17f, dx)) * boundY;
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(stroke) * 255f));
        });
    }

    private static Sprite CreateIconWarning(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float nx = (x / (float)(w - 1)) * 2f - 1f;
            float ny = (y / (float)(h - 1)) * 2f - 1f;
            const float aa = 0.05f;

            // Equilateral-ish upright triangle: base ny = -0.60, apex ny = +0.72
            float t = (ny - (-0.60f)) / 1.32f;
            float halfW = Mathf.Lerp(0.76f, 0f, Mathf.Clamp01(t));
            float dSides = Mathf.Abs(nx) - halfW;
            float dBot = -0.60f - ny;
            float dTop = ny - 0.72f;
            float triSdf = Mathf.Max(dSides, Mathf.Max(dBot, dTop));
            float triOutline = 1f - SmoothEdge(0.055f, 0.12f, Mathf.Abs(triSdf));
            if (triSdf > 0.12f) triOutline = 0f;

            // Exclamation mark inside
            float exBar = (1f - SmoothEdge(0.045f, 0.095f, Mathf.Abs(nx))) *
                          SmoothEdge(-0.16f - aa, -0.16f + aa, ny) *
                          (1f - SmoothEdge(0.28f - aa, 0.28f + aa, ny));
            float exDot = 1f - SmoothEdge(0.06f, 0.11f, Vector2.Distance(new Vector2(nx, ny), new Vector2(0f, -0.36f)));

            float a = Mathf.Clamp01(Mathf.Max(triOutline, Mathf.Max(exBar, exDot)));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        });
    }

    private static float SdDoubleChamferRect(float x, float y, int w, int h, float cut)
    {
        float dLeft = -x;
        float dRight = x - (w - 1);
        float dBottom = -y;
        float dTop = y - (h - 1);
        float boxSdf = Mathf.Max(Mathf.Max(dLeft, dRight), Mathf.Max(dBottom, dTop));
        float brChamfer = (cut - ((w - 1 - x) + y)) * 0.70710678f;
        float tlChamfer = (cut - (x + (h - 1 - y))) * 0.70710678f;
        return Mathf.Max(boxSdf, Mathf.Max(brChamfer, tlChamfer));
    }

    private static float SdCapsule(float x, float y, int w, int h)
    {
        float r = h * 0.5f - 2f;
        float cy = (h - 1) * 0.5f;
        float leftCx = r + 2f;
        float rightCx = (w - 1) - r - 2f;
        float clampedX = Mathf.Clamp(x, leftCx, rightCx);
        return Vector2.Distance(new Vector2(x, y), new Vector2(clampedX, cy)) - r;
    }

    private static Sprite CreateFullSettingsGrid(int w, int h)
    {
        Color32 baseCol = new Color32(0x7E, 0xA8, 0xC4, 255);
        return BuildSprite(w, h, (x, y) =>
        {
            float a = 0f;

            // 64px blueprint grid
            if (x % 64 == 0 || y % 64 == 0)
                a = Mathf.Max(a, 0.055f);

            // '+' calibration reticles at grid intersections
            int nearX = Mathf.RoundToInt(x / 64f) * 64;
            int nearY = Mathf.RoundToInt(y / 64f) * 64;
            if (nearX >= 64 && nearX <= w - 64 && nearY >= 64 && nearY <= h - 64)
            {
                int dx = Mathf.Abs(x - nearX);
                int dy = Mathf.Abs(y - nearY);
                if ((dx == 0 && dy <= 4) || (dy == 0 && dx <= 4))
                    a = Mathf.Max(a, 0.22f);
            }

            // 18px outer technical border
            const int m = 18;
            bool onHFrame = (y == m || y == h - 1 - m) && x >= m && x <= w - 1 - m;
            bool onVFrame = (x == m || x == w - 1 - m) && y >= m && y <= h - 1 - m;
            if (onHFrame || onVFrame)
                a = Mathf.Max(a, 0.24f);

            // 22px L-shaped corner brackets (2px thick)
            const int arm = 22;
            bool inBracket =
                (x >= m && x < m + 2 && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (x > w - 1 - m - 2 && x <= w - 1 - m && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (y >= m && y < m + 2 && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m)) ||
                (y > h - 1 - m - 2 && y <= h - 1 - m && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m));
            if (inBracket)
                a = Mathf.Max(a, 0.58f);

            // Top-right & bottom-left 45-degree hatch strips
            bool topHatch = x >= 1090 && x <= 1185 && y >= 702 && y <= 710;
            bool botHatch = x >= 50 && x <= 145 && y >= 10 && y <= 18;
            if ((topHatch || botHatch) && ((x + y) % 12 < 5))
                a = Mathf.Max(a, 0.24f);

            return new Color32(baseCol.r, baseCol.g, baseCol.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateHardwareDiagGrid(int w, int h)
    {
        Color32 baseCol = new Color32(0x7E, 0xA8, 0xC4, 255);
        return BuildSprite(w, h, (x, y) =>
        {
            float a = 0f;

            // Left column vertical hairline + faint micro telemetry ticks
            if (x == 64 && y >= 14 && y <= h - 14)
                a = Mathf.Max(a, 0.24f);

            if (x >= 14 && x <= 56 && y >= 16 && y <= h - 16)
            {
                if ((y % 6 == 0) && x <= 14 + (((y * 7) % 5) * 8 + 10))
                    a = Mathf.Max(a, 0.16f);
            }

            // Inner L-corner brackets on left diagnostic pane
            const int m = 8;
            const int arm = 12;
            bool inCorner =
                (x >= m && x < m + 2 && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (x > w - 1 - m - 2 && x <= w - 1 - m && (y >= m && y < m + arm || y > h - 1 - m - arm && y <= h - 1 - m)) ||
                (y >= m && y < m + 2 && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m)) ||
                (y > h - 1 - m - 2 && y <= h - 1 - m && (x >= m && x < m + arm || x > w - 1 - m - arm && x <= w - 1 - m));
            if (inCorner)
                a = Mathf.Max(a, 0.36f);

            // Lower-half 3D perspective wireframe floor grid (horizon at y = 92, vanishing x = 196)
            if (y >= 8 && y <= 92 && x >= 12 && x <= w - 12)
            {
                float vRatio = (92f - y) / 84f; // 0 at horizon, 1 at foreground bottom
                float halfSpan = Mathf.Lerp(38f, 178f, vRatio);
                if (Mathf.Abs(x - 196f) <= halfSpan)
                {
                    float u = (x - 196f) / Mathf.Max(1f, halfSpan); // -1..1
                    float colDist = Mathf.Abs(Mathf.Repeat(u * 5f + 50f, 1f) - 0.5f) * 2f;
                    // SmoothEdge peaks AT colDist == 1 (the grid line) rather than filling cells
                    float radialLine = SmoothEdge(0.88f, 0.99f, colDist);
                    float perspectiveRow = Mathf.Sqrt(Mathf.Max(0.001f, vRatio)) * 7f;
                    float rowDist = Mathf.Abs(Mathf.Repeat(perspectiveRow, 1f) - 0.5f) * 2f;
                    float horizLine = SmoothEdge(0.89f, 0.99f, rowDist);

                    float fadeHoriz = SmoothEdge(0.02f, 0.45f, vRatio);
                    float gridAlpha = Mathf.Max(radialLine, horizLine) * 0.24f * fadeHoriz;
                    a = Mathf.Max(a, gridAlpha);
                }

                // Horizon crisp thin hairline
                if (y == 92 && Mathf.Abs(x - 196f) <= 130f)
                    a = Mathf.Max(a, 0.20f);
            }

            return new Color32(baseCol.r, baseCol.g, baseCol.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
        });
    }

    private static Sprite CreateTabBg(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdChamferRect(x, y, w, h, 12f);
            float inside = 1f - SmoothEdge(-1.0f, 0.8f, sdf);
            if (inside <= 0.001f) return new Color32(255, 255, 255, 0);

            float u = x / (float)(w - 1);
            float shade = Mathf.Lerp(1.0f, 0.78f, u);
            byte c = (byte)Mathf.RoundToInt(shade * 255f);
            return new Color32(c, c, c, (byte)Mathf.RoundToInt(inside * 255f));
        });
    }

    private static Sprite CreateTabBorder(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdChamferRect(x, y, w, h, 12f);
            float edge = (1f - SmoothEdge(0.4f, 1.9f, Mathf.Abs(sdf))) * (1f - SmoothEdge(-0.4f, 1.0f, sdf));

            // 4 tiny indicator dots bottom-left
            float dots = 0f;
            if (y >= 6 && y <= 8 && (x == 14 || x == 21 || x == 28 || x == 35))
                dots = 0.75f;

            float alpha = Mathf.Clamp01(Mathf.Max(edge * 0.90f, dots));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        });
    }

    private static Sprite CreateDoubleChamferBg(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdDoubleChamferRect(x, y, w, h, 11f);
            float inside = 1f - SmoothEdge(-1.0f, 0.8f, sdf);
            if (inside <= 0.001f) return new Color32(255, 255, 255, 0);

            float v = y / (float)(h - 1);
            float shade = Mathf.Lerp(0.84f, 1.0f, v);
            byte c = (byte)Mathf.RoundToInt(shade * 255f);
            return new Color32(c, c, c, (byte)Mathf.RoundToInt(inside * 255f));
        });
    }

    private static Sprite CreateDoubleChamferBorder(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdDoubleChamferRect(x, y, w, h, 11f);
            float edge = (1f - SmoothEdge(0.5f, 2.0f, Mathf.Abs(sdf))) * (1f - SmoothEdge(-0.4f, 1.0f, sdf));

            // Bottom-left 4 tiny indicator dots like UYGULA button in mockup
            float dots = 0f;
            if (y >= 5 && y <= 7 && (x == 16 || x == 22 || x == 28 || x == 34))
                dots = 0.82f;

            float alpha = Mathf.Clamp01(Mathf.Max(edge * 0.92f, dots));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        });
    }

    private static Sprite CreateSettingsRow(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdChamferRect(x, y, w, h, 10f);
            float inside = 1f - SmoothEdge(-0.9f, 0.8f, sdf);
            if (inside <= 0.001f) return new Color32(0, 0, 0, 0);

            float edge = (1f - SmoothEdge(0.35f, 1.65f, Mathf.Abs(sdf))) * (1f - SmoothEdge(-0.4f, 0.9f, sdf));
            bool isTopSpec = (h - 1 - y) <= 2 && x >= 14 && x <= 140;
            bool isStatusDot = (h - 1 - y) >= 5 && (h - 1 - y) <= 7 && (x == w - 16 || x == w - 22 || x == w - 28);

            // Base dark metallic glass fill with slight horizontal gradient
            float u = x / (float)(w - 1);
            Color fillCol = Color.Lerp(new Color(0.082f, 0.125f, 0.172f, 0.80f), new Color(0.055f, 0.088f, 0.128f, 0.78f), u);
            Color rimCol = new Color(0.38f, 0.52f, 0.64f, 0.82f);

            float rimWeight = Mathf.Clamp01(Mathf.Max(edge, isTopSpec ? 0.45f : (isStatusDot ? 0.72f : 0f)));
            Color outCol = Color.Lerp(fillCol, rimCol, rimWeight);
            outCol.a = Mathf.Max(fillCol.a * inside, rimWeight);

            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(outCol.r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(outCol.g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(outCol.b) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(outCol.a) * 255f)
            );
        });
    }

    private static Sprite CreateTogglePillTrack(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdCapsule(x, y, w, h);
            float inside = 1f - SmoothEdge(-0.9f, 0.9f, sdf);
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(inside) * 255f));
        });
    }

    private static Sprite CreateTogglePillBorder(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            float sdf = SdCapsule(x, y, w, h);
            float edge = (1f - SmoothEdge(0.5f, 2.0f, Mathf.Abs(sdf))) * (1f - SmoothEdge(-0.4f, 1.0f, sdf));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(edge) * 255f));
        });
    }

    private static Sprite CreateToggleKnob(int w, int h)
    {
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float maxR = w * 0.38f;
        return BuildSprite(w, h, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            float solid = 1f - SmoothEdge(maxR - 1.2f, maxR + 0.8f, d);
            float bloom = (1f - SmoothEdge(maxR * 0.6f, maxR + 4.5f, d)) * 0.42f;
            float a = Mathf.Clamp01(Mathf.Max(solid, bloom));
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        });
    }

    private static Sprite CreateAmberSliderFill(int w, int h)
    {
        float midY = (h - 1) * 0.5f;
        return BuildSprite(w, h, (x, y) =>
        {
            float dy = Mathf.Abs(y - midY);
            float core = 1f - SmoothEdge(1.6f, 2.7f, dy);
            float bloom = (1f - SmoothEdge(2.0f, 8.5f, dy)) * 0.40f;
            float a = Mathf.Clamp01(Mathf.Max(core, bloom));
            // Slightly brighter warm white center on core
            byte c = (byte)Mathf.RoundToInt(Mathf.Lerp(215f, 255f, core));
            return new Color32(c, c, c, (byte)Mathf.RoundToInt(a * 255f));
        });
    }

    private static Sprite CreateAmberGlowHalo(int w, int h)
    {
        return BuildSprite(w, h, (x, y) =>
        {
            // Inner rectangle spans [18..w-18, 18..h-18]; smooth outer glow falloff
            float dx = Mathf.Max(0f, Mathf.Max(18f - x, x - (w - 19f)));
            float dy = Mathf.Max(0f, Mathf.Max(18f - y, y - (h - 19f)));
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float glow = (1f - SmoothEdge(0f, 18f, dist)) * 0.62f;
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(glow) * 255f));
        });
    }
}

/// <summary>
/// Lightweight pointer hover color tint helper for industrial tabs, steppers, and footer buttons.
/// </summary>
public class SciFiHoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Graphic targetGraphic;
    private Color normalColor;
    private Color hoverColor;

    public void Init(Graphic target, Color normal, Color hover)
    {
        targetGraphic = target;
        normalColor = normal;
        hoverColor = hover;
        if (targetGraphic != null) targetGraphic.color = normalColor;
    }

    public void UpdateColors(Color normal, Color hover, bool applyImmediately = false)
    {
        normalColor = normal;
        hoverColor = hover;
        if (applyImmediately && targetGraphic != null)
            targetGraphic.color = normalColor;
    }

    private void OnDisable()
    {
        if (targetGraphic != null) targetGraphic.color = normalColor;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (targetGraphic != null) targetGraphic.color = hoverColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (targetGraphic != null) targetGraphic.color = normalColor;
    }
}

/// <summary>
/// Interactive hover/press animator for chamfered industrial menu buttons.
/// </summary>
public class SciFiMenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Image bgImg;
    private Image borderImg;
    private Image iconImg;
    private RectTransform textContainer;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subText;
    private bool isPrimary;

    private bool hovered;
    private bool pressed;

    private Color currentBg;
    private Color currentBorder;
    private Color currentIcon;
    private float currentShift;
    private Vector2 baseTextPos;

    public void Initialize(Image bg, Image border, Image icon, RectTransform textGroup, TextMeshProUGUI title, TextMeshProUGUI sub, bool primary)
    {
        bgImg = bg;
        borderImg = border;
        iconImg = icon;
        textContainer = textGroup;
        baseTextPos = textGroup != null ? textGroup.anchoredPosition : Vector2.zero;
        titleText = title;
        subText = sub;
        isPrimary = primary;

        GetTargetColors(false, false, out currentBg, out currentBorder, out currentIcon);
        ApplyVisuals();
    }

    private void OnEnable()
    {
        hovered = false;
        pressed = false;
        GetTargetColors(false, false, out currentBg, out currentBorder, out currentIcon);
        currentShift = 0f;
        ApplyVisuals();
    }

    private void GetTargetColors(bool isHover, bool isPress, out Color bg, out Color border, out Color icon)
    {
        if (isPrimary)
        {
            bg = isHover ? new Color(0.34f, 0.22f, 0.10f, 0.95f) : new Color(0.24f, 0.16f, 0.08f, 0.88f);
            border = isHover ? new Color(1.0f, 0.74f, 0.34f, 1.0f) : new Color(0.95f, 0.62f, 0.22f, 0.95f);
            icon = new Color32(0xF2, 0xA7, 0x44, 255);
        }
        else
        {
            bg = isHover ? new Color(0.22f, 0.16f, 0.09f, 0.92f) : new Color(0.085f, 0.135f, 0.185f, 0.86f);
            border = isHover ? new Color(0.94f, 0.62f, 0.24f, 0.96f) : new Color(0.42f, 0.56f, 0.68f, 0.78f);
            icon = isHover ? new Color32(0xF4, 0xA9, 0x40, 255) : new Color32(0x8C, 0xA5, 0xBA, 255);
        }

        if (isPress)
        {
            bg = new Color(bg.r * 0.82f, bg.g * 0.82f, bg.b * 0.82f, bg.a);
        }
    }

    private void Update()
    {
        GetTargetColors(hovered, pressed, out Color targetBg, out Color targetBorder, out Color targetIcon);
        float dt = Time.unscaledDeltaTime * 12f;

        currentBg = Color.Lerp(currentBg, targetBg, dt);
        currentBorder = Color.Lerp(currentBorder, targetBorder, dt);
        currentIcon = Color.Lerp(currentIcon, targetIcon, dt);
        currentShift = Mathf.Lerp(currentShift, hovered ? 4f : 0f, dt);

        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        if (bgImg != null) bgImg.color = currentBg;
        if (borderImg != null) borderImg.color = currentBorder;
        if (iconImg != null) iconImg.color = currentIcon;
        if (textContainer != null)
            textContainer.anchoredPosition = baseTextPos + new Vector2(currentShift, 0f);
        if (titleText != null)
            titleText.color = (hovered || isPrimary) ? new Color32(0xF4, 0xF8, 0xFC, 255) : new Color32(0xD8, 0xE2, 0xEC, 255);
        if (subText != null)
            subText.color = hovered ? new Color32(0xD6, 0xA8, 0x6E, 255) : new Color32(0x8B, 0x9E, 0xB0, 255);
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData eventData) => pressed = true;
    public void OnPointerUp(PointerEventData eventData) => pressed = false;
}
