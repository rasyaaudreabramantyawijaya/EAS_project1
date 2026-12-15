using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sistem UI prosedural bergaya Dark Fantasy Ornate RPG (terinspirasi Baldur's Gate 3):
/// menghasilkan sprite 9-slice berbingkai emas antik/obsidian, keycap badge, medali potret,
/// garis pemisah memudar, dan ikon skill RPG anti-aliased secara prosedural tanpa prefab eksternal.
/// </summary>
public static class RuntimeUI
{
    private static Font _bodyFont;
    private static Font _serifFont;

    private static Sprite _ornatePanelSprite;
    private static Sprite _subPanelSprite;
    private static Sprite _slotFrameSprite;
    private static Sprite _slotActiveSprite;
    private static Sprite _keycapSprite;
    private static Sprite _bannerRibbonSprite;
    private static Sprite _medallionSprite;
    private static Sprite _fadingRuleSprite;
    private static Sprite _barFillSprite;
    private static Sprite _buttonSprite;
    private static Sprite _pipCircleSprite;
    private static Sprite _pipTriangleSprite;
    private static Sprite _pipDiamondSprite;
    private static readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

    public static Font Font
    {
        get
        {
            if (_bodyFont == null)
            {
                _bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _bodyFont;
        }
    }

    public static Font SerifFont
    {
        get
        {
            if (_serifFont == null)
            {
                try
                {
                    string[] installed = Font.GetOSInstalledFontNames();
                    if (installed != null && installed.Length > 0)
                    {
                        string[] preferred = { "Georgia", "Palatino", "Baskerville", "Times New Roman", "Cambria", "Garamond", "Liberation Serif" };
                        for (int p = 0; p < preferred.Length; p++)
                        {
                            for (int i = 0; i < installed.Length; i++)
                            {
                                if (string.Equals(installed[i], preferred[p], StringComparison.OrdinalIgnoreCase))
                                {
                                    _serifFont = Font.CreateDynamicFontFromOSFont(installed[i], 20);
                                    if (_serifFont != null) return _serifFont;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Fallback aman ke font bawaan Unity
                }
                _serifFont = Font;
            }
            return _serifFont;
        }
    }

    // Palet Dark Fantasy Obsidian & Antique Bronze/Gold (BG3 aesthetic)
    public static readonly Color PanelBg = new Color(0.085f, 0.072f, 0.065f, 0.94f);
    public static readonly Color PanelBgSolid = new Color(0.078f, 0.066f, 0.060f, 0.98f);
    public static readonly Color PanelSubBg = new Color(0.055f, 0.048f, 0.044f, 0.92f);
    public static readonly Color FooterPlum = new Color(0.145f, 0.105f, 0.145f, 0.94f);
    public static readonly Color Border = new Color(0.04f, 0.032f, 0.028f, 0.98f);
    public static readonly Color BronzeDim = new Color(0.45f, 0.36f, 0.25f, 0.92f);
    public static readonly Color BronzeRim = new Color(0.66f, 0.54f, 0.36f, 1f);
    public static readonly Color Gold = new Color(0.90f, 0.76f, 0.46f, 1f);
    public static readonly Color GoldBright = new Color(0.98f, 0.88f, 0.62f, 1f);
    public static readonly Color TextMain = new Color(0.94f, 0.90f, 0.82f, 1f);
    public static readonly Color TextDim = new Color(0.68f, 0.61f, 0.52f, 1f);
    public static readonly Color HpRed = new Color(0.76f, 0.18f, 0.18f, 1f);
    public static readonly Color HpGreen = new Color(0.24f, 0.64f, 0.36f, 1f);
    public static readonly Color StaminaYellow = new Color(0.84f, 0.63f, 0.20f, 1f);
    public static readonly Color EnergyBlue = new Color(0.24f, 0.56f, 0.84f, 1f);
    public static readonly Color Trail = new Color(0.95f, 0.78f, 0.36f, 0.95f);
    public static readonly Color Pyro = new Color(0.88f, 0.36f, 0.14f, 1f);
    public static readonly Color Hydro = new Color(0.20f, 0.62f, 0.84f, 1f);
    public static readonly Color Electro = new Color(0.68f, 0.34f, 0.88f, 1f);

    public static Sprite OrnatePanelSprite => _ornatePanelSprite ??= BuildOrnatePanelSprite(false);
    public static Sprite SubPanelSprite => _subPanelSprite ??= BuildOrnatePanelSprite(true);
    public static Sprite SlotFrameSprite => _slotFrameSprite ??= BuildSlotSprite(false);
    public static Sprite SlotActiveSprite => _slotActiveSprite ??= BuildSlotSprite(true);
    public static Sprite KeycapSprite => _keycapSprite ??= BuildKeycapSprite();
    public static Sprite BannerRibbonSprite => _bannerRibbonSprite ??= BuildBannerRibbonSprite();
    public static Sprite MedallionSprite => _medallionSprite ??= BuildMedallionSprite();
    public static Sprite FadingRuleSprite => _fadingRuleSprite ??= BuildFadingRuleSprite();
    public static Sprite BarFillSprite => _barFillSprite ??= BuildBarFillSprite();
    public static Sprite ButtonSprite => _buttonSprite ??= BuildButtonSprite();
    public static Sprite PipCircleSprite => _pipCircleSprite ??= BuildPipSprite(0);
    public static Sprite PipTriangleSprite => _pipTriangleSprite ??= BuildPipSprite(1);
    public static Sprite PipDiamondSprite => _pipDiamondSprite ??= BuildPipSprite(2);

    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    public static Image Img(string name, Transform parent, Color c)
    {
        RectTransform rt = Rect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    public static Image SlicedImg(string name, Transform parent, Sprite sprite, Color tint)
    {
        Image img = Img(name, parent, tint);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        return img;
    }

    public static Image SimpleImg(string name, Transform parent, Sprite sprite, Color tint)
    {
        Image img = Img(name, parent, tint);
        img.sprite = sprite;
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        return img;
    }

    public static Text Txt(string name, Transform parent, string s, int size, Color c, TextAnchor anchor, FontStyle style = FontStyle.Normal, bool shadow = true, bool serif = false)
    {
        RectTransform rt = Rect(name, parent);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = serif ? SerifFont : Font;
        t.text = s;
        t.fontSize = size;
        t.color = c;
        t.alignment = anchor;
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        if (shadow)
        {
            Shadow sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.02f, 0.015f, 0.01f, 0.88f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
        }
        return t;
    }

    public static void Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    /// <summary>Place dengan anchor == pivot (anchoredPosition relatif ke anchor).</summary>
    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>Panel obsidian berbingkai emas antik ganda + ornamen sudut (BG3 style).</summary>
    public static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, bool accent = true)
    {
        Image bg = SlicedImg(name, parent, OrnatePanelSprite, Color.white);
        Place(bg.rectTransform, anchor, pos, size);
        if (accent)
        {
            // Filigree top center diamond accent
            Image topGem = SimpleImg("TopCrestDiamond", bg.transform, PipDiamondSprite, new Color(Gold.r, Gold.g, Gold.b, 0.82f));
            Place(topGem.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(10f, 10f));
        }
        return bg.rectTransform;
    }

    /// <summary>Sub-panel cekung gelap untuk grup konten/kartu di dalam panel utama.</summary>
    public static RectTransform SubPanel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Image bg = SlicedImg(name, parent, SubPanelSprite, Color.white);
        Place(bg.rectTransform, anchor, pos, size);
        return bg.rectTransform;
    }

    /// <summary>Garis pemisah emas tipis yang memudar halus ke kanan dan kiri (signature BG3).</summary>
    public static Image Divider(string name, Transform parent, Vector2 anchor, Vector2 pos, float width, float alpha = 0.72f)
    {
        Image line = SimpleImg(name, parent, FadingRuleSprite, new Color(Gold.r, Gold.g, Gold.b, alpha));
        line.preserveAspect = false;
        Place(line.rectTransform, anchor, pos, new Vector2(width, 3f));
        return line;
    }

    /// <summary>Keycap badge bergaya BG3 ([T], [F], [LMB], [ESC]).</summary>
    public static RectTransform Keycap(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, float width, float height = 22f, int fontSize = 11)
    {
        Image cap = SlicedImg(name, parent, KeycapSprite, Color.white);
        Place(cap.rectTransform, anchor, pos, new Vector2(width, height));
        Text txt = Txt("KeyTxt", cap.transform, label, fontSize, TextMain, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
        Stretch(txt.rectTransform);
        return cap.rectTransform;
    }

    /// <summary>Pita banner meruncing gelap berbingkai emas untuk jam atas & prompt konteks.</summary>
    public static RectTransform Banner(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Image bg = SlicedImg(name, parent, BannerRibbonSprite, Color.white);
        Place(bg.rectTransform, anchor, pos, size);
        return bg.rectTransform;
    }

    // =========================================================================
    // PROCEDURAL 9-SLICE SPRITE GENERATORS (DARK OBSIDIAN + ANTIQUE GOLD)
    // =========================================================================

    private static Texture2D MakeTex(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    private static float RoundedBoxSdf(float x, float y, float w, float h, float r)
    {
        float cx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float cy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ax = Mathf.Max(cx, 0f);
        float ay = Mathf.Max(cy, 0f);
        return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(cx, cy), 0f) - r;
    }

    private static Sprite BuildOrnatePanelSprite(bool subtleSub)
    {
        const int sz = 64;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];

        float radius = subtleSub ? 6f : 9f;
        float pad = subtleSub ? 1.5f : 2.5f;

        Color topFill = subtleSub ? new Color(0.068f, 0.058f, 0.052f, 0.90f) : new Color(0.110f, 0.092f, 0.080f, 0.94f);
        Color midFill = subtleSub ? new Color(0.052f, 0.045f, 0.041f, 0.92f) : new Color(0.072f, 0.062f, 0.056f, 0.95f);
        Color botFill = subtleSub ? new Color(0.064f, 0.050f, 0.058f, 0.92f) : new Color(0.115f, 0.082f, 0.112f, 0.95f);

        Color outerRimTop = subtleSub ? new Color(0.46f, 0.38f, 0.27f, 0.85f) : new Color(0.76f, 0.62f, 0.41f, 1f);
        Color outerRimBot = subtleSub ? new Color(0.32f, 0.26f, 0.19f, 0.80f) : new Color(0.49f, 0.39f, 0.25f, 0.98f);
        Color innerRim = subtleSub ? new Color(0.22f, 0.18f, 0.14f, 0.55f) : new Color(0.34f, 0.27f, 0.19f, 0.78f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            Color grad = v > 0.32f
                ? Color.Lerp(midFill, topFill, (v - 0.32f) / 0.68f)
                : Color.Lerp(botFill, midFill, v / 0.32f);
            Color rimCol = Color.Lerp(outerRimBot, outerRimTop, v);

            for (int x = 0; x < sz; x++)
            {
                float d = RoundedBoxSdf(x + 0.5f, y + 0.5f, sz - pad * 2f, sz - pad * 2f, radius)
                    + 0f;
                // Re-center coordinates to account for pad
                d = RoundedBoxSdf(x + 0.5f - pad, y + 0.5f - pad, sz - pad * 2f, sz - pad * 2f, radius);

                Color c = Color.clear;

                // Soft dark outer drop shadow
                if (d > 0f && d < 2.8f)
                {
                    float shA = Mathf.Clamp01(1f - d / 2.8f) * 0.68f;
                    c = new Color(0.01f, 0.008f, 0.006f, shA);
                }

                // Interior fill
                if (d <= 0.5f)
                {
                    float edgeAA = Mathf.Clamp01(0.5f - d);
                    Color inside = grad;

                    // Subtle vignette darkening near horizontal edges
                    float edgeX = Mathf.Abs((x + 0.5f) / sz - 0.5f) * 2f;
                    inside.r *= Mathf.Lerp(1f, 0.86f, edgeX * edgeX);
                    inside.g *= Mathf.Lerp(1f, 0.86f, edgeX * edgeX);
                    inside.b *= Mathf.Lerp(1f, 0.88f, edgeX * edgeX);

                    // Outer dark bezel line right at d in [-1.0, 0]
                    if (d > -1.1f)
                    {
                        float t = Mathf.Clamp01((d + 1.1f) / 1.1f);
                        inside = Color.Lerp(inside, new Color(0.03f, 0.025f, 0.02f, 0.98f), t);
                    }

                    // Primary antique-gold metallic border d in [-2.6, -1.0]
                    float goldBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.75f) / 0.95f);
                    if (goldBand > 0f)
                    {
                        inside = Color.Lerp(inside, rimCol, goldBand);
                    }

                    // Secondary hairline inner bevel for primary ornate panels
                    if (!subtleSub)
                    {
                        float innerBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 4.3f) / 0.65f);
                        if (innerBand > 0f)
                        {
                            inside = Color.Lerp(inside, innerRim, innerBand * 0.72f);
                        }

                        // Filigree corner ornament dots & tiny scroll L-flourish inside the 4 corners
                        float cx = Mathf.Min(x, sz - 1 - x);
                        float cy = Mathf.Min(y, sz - 1 - y);
                        if (cx < 15f && cy < 15f && d < -3.0f)
                        {
                            // Diagonal corner filigree dot at (8,8)
                            float dd = Mathf.Sqrt((cx - 8.2f) * (cx - 8.2f) + (cy - 8.2f) * (cy - 8.2f));
                            float dot = Mathf.Clamp01(1.35f - dd);
                            // Delicate L-filigree brackets along cx==6 or cy==6 from 8..13
                            float armH = (cx >= 8f && cx <= 13.5f) ? Mathf.Clamp01(0.85f - Mathf.Abs(cy - 6.2f)) * Mathf.Clamp01((13.8f - cx) * 0.45f) : 0f;
                            float armV = (cy >= 8f && cy <= 13.5f) ? Mathf.Clamp01(0.85f - Mathf.Abs(cx - 6.2f)) * Mathf.Clamp01((13.8f - cy) * 0.45f) : 0f;
                            float flourish = Mathf.Clamp01(Mathf.Max(dot, Mathf.Max(armH, armV)));
                            if (flourish > 0f)
                            {
                                inside = Color.Lerp(inside, new Color(0.84f, 0.70f, 0.46f, 1f), flourish * 0.65f);
                            }
                        }
                    }

                    inside.a *= edgeAA;
                    c = AlphaBlend(c, inside);
                }

                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        int border = subtleSub ? 10 : 18;
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    private static Sprite BuildSlotSprite(bool active)
    {
        const int sz = 64;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];

        Color rimTop = active ? new Color(0.98f, 0.85f, 0.50f, 1f) : new Color(0.66f, 0.54f, 0.37f, 0.98f);
        Color rimBot = active ? new Color(0.76f, 0.58f, 0.25f, 1f) : new Color(0.38f, 0.30f, 0.21f, 0.96f);
        Color fillTop = active ? new Color(0.24f, 0.17f, 0.08f, 0.96f) : new Color(0.115f, 0.100f, 0.090f, 0.95f);
        Color fillBot = active ? new Color(0.14f, 0.10f, 0.05f, 0.97f) : new Color(0.068f, 0.058f, 0.054f, 0.97f);

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            Color rim = Color.Lerp(rimBot, rimTop, v);
            Color fill = Color.Lerp(fillBot, fillTop, v);

            for (int x = 0; x < sz; x++)
            {
                float d = RoundedBoxSdf(x + 0.5f - 2f, y + 0.5f - 2f, sz - 4f, sz - 4f, 6f);
                Color c = Color.clear;
                if (d > 0f && d < 2.2f)
                {
                    c = new Color(0.01f, 0.008f, 0.006f, Mathf.Clamp01(1f - d / 2.2f) * 0.72f);
                }
                if (d <= 0.5f)
                {
                    float aa = Mathf.Clamp01(0.5f - d);
                    Color inside = fill;

                    // Subtle inset shadow along top/left & faint warm sheen
                    if (d > -5.5f && d < -2.2f)
                    {
                        float inset = Mathf.Clamp01((d + 5.5f) / 3.3f);
                        inside = Color.Lerp(inside, new Color(0.02f, 0.015f, 0.012f, 0.98f), inset * 0.55f);
                    }

                    // Crisp metallic bevel rim
                    float rimBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.5f) / 1.15f);
                    if (rimBand > 0f) inside = Color.Lerp(inside, rim, rimBand);

                    // Bright corner rivet sparkle
                    float cx = Mathf.Min(x, sz - 1 - x);
                    float cy = Mathf.Min(y, sz - 1 - y);
                    if (cx < 8f && cy < 8f && d < -1.0f && d > -4.0f)
                    {
                        float glow = Mathf.Clamp01(1f - Mathf.Sqrt((cx - 4f) * (cx - 4f) + (cy - 4f) * (cy - 4f)) / 3.2f);
                        inside = Color.Lerp(inside, GoldBright, glow * (active ? 0.65f : 0.32f));
                    }

                    inside.a *= aa;
                    c = AlphaBlend(c, inside);
                }
                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
    }

    private static Sprite BuildKeycapSprite()
    {
        const int sz = 32;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            Color fill = Color.Lerp(new Color(0.06f, 0.055f, 0.05f, 0.97f), new Color(0.145f, 0.130f, 0.115f, 0.97f), v);
            Color rim = Color.Lerp(new Color(0.40f, 0.34f, 0.27f, 0.95f), new Color(0.68f, 0.60f, 0.48f, 0.98f), v);

            for (int x = 0; x < sz; x++)
            {
                float d = RoundedBoxSdf(x + 0.5f - 1f, y + 0.5f - 1f, sz - 2f, sz - 2f, 4f);
                Color c = Color.clear;
                if (d <= 0.5f)
                {
                    float aa = Mathf.Clamp01(0.5f - d);
                    Color inside = fill;
                    float rimBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.1f) / 0.85f);
                    if (rimBand > 0f) inside = Color.Lerp(inside, rim, rimBand);
                    inside.a *= aa;
                    c = inside;
                }
                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(7, 7, 7, 7));
    }

    private static Sprite BuildBannerRibbonSprite()
    {
        const int w = 96;
        const int h = 40;
        Texture2D tex = MakeTex(w, h);
        Color[] px = new Color[w * h];

        float halfH = h * 0.5f;
        float halfW = w * 0.5f;

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float dy = Mathf.Abs(y + 0.5f - halfH);
            Color fill = Color.Lerp(new Color(0.065f, 0.055f, 0.050f, 0.94f), new Color(0.125f, 0.105f, 0.090f, 0.94f), v);
            Color rim = Color.Lerp(new Color(0.50f, 0.40f, 0.26f, 0.98f), new Color(0.80f, 0.66f, 0.44f, 1f), v);

            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - halfW);
                // Hexagonal / pointed medieval ribbon SDF
                float slant = Mathf.Max(0f, dx - (halfW - 16f));
                float maxHalfY = Mathf.Max(0f, (halfH - 2.5f) - slant * 0.85f);
                float dY = dy - maxHalfY;
                float dX = dx - (halfW - 2.5f);
                float d = Mathf.Max(dY, dX);

                Color c = Color.clear;
                if (d > 0f && d < 2.2f)
                {
                    c = new Color(0.01f, 0.008f, 0.006f, Mathf.Clamp01(1f - d / 2.2f) * 0.65f);
                }
                if (d <= 0.5f)
                {
                    float aa = Mathf.Clamp01(0.5f - d);
                    Color inside = fill;
                    float rimBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.4f) / 1.0f);
                    if (rimBand > 0f) inside = Color.Lerp(inside, rim, rimBand);
                    inside.a *= aa;
                    c = AlphaBlend(c, inside);
                }
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 10, 24, 10));
    }

    private static Sprite BuildMedallionSprite()
    {
        const int sz = 96;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];
        float half = (sz - 1) * 0.5f;

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            Color goldGrad = Color.Lerp(new Color(0.46f, 0.35f, 0.21f, 1f), new Color(0.92f, 0.78f, 0.48f, 1f), v);
            for (int x = 0; x < sz; x++)
            {
                float dx = x - half;
                float dy = y - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);

                Color c = Color.clear;
                // Outer drop shadow
                if (r > 43.5f && r < 47.5f)
                {
                    c = new Color(0.01f, 0.008f, 0.006f, Mathf.Clamp01(1f - (r - 43.5f) / 4f) * 0.72f);
                }
                if (r <= 44.5f)
                {
                    float aa = Mathf.Clamp01(44.5f - r);
                    // Radial obsidian backing
                    float normR = Mathf.Clamp01(r / 39f);
                    Color inside = Color.Lerp(new Color(0.15f, 0.12f, 0.10f, 0.98f), new Color(0.055f, 0.045f, 0.042f, 0.99f), normR * normR);

                    // Inner bronze ring
                    float innerRing = 1f - Mathf.Clamp01(Mathf.Abs(r - 36.5f) / 1.4f);
                    inside = Color.Lerp(inside, new Color(0.48f, 0.38f, 0.24f, 1f), innerRing * 0.85f);

                    // Dark channel between rings
                    float channel = 1f - Mathf.Clamp01(Mathf.Abs(r - 39.0f) / 1.3f);
                    inside = Color.Lerp(inside, new Color(0.03f, 0.025f, 0.02f, 1f), channel);

                    // Primary thick antique-gold bezel ring
                    float outerRing = 1f - Mathf.Clamp01(Mathf.Abs(r - 42.0f) / 2.1f);
                    inside = Color.Lerp(inside, goldGrad, outerRing);

                    // 4 cardinal diamond notches (N/S/E/W)
                    float card = Mathf.Max(Mathf.Abs(Mathf.Cos(ang)), Mathf.Abs(Mathf.Sin(ang)));
                    if (card > 0.985f && r > 38.5f && r < 44.2f)
                    {
                        inside = Color.Lerp(inside, GoldBright, 0.75f);
                    }

                    inside.a *= aa;
                    c = AlphaBlend(c, inside);
                }
                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite BuildFadingRuleSprite()
    {
        const int w = 128;
        const int h = 6;
        Texture2D tex = MakeTex(w, h);
        Color[] px = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            float dy = Mathf.Abs(y - 2.5f);
            float lineMask = Mathf.Clamp01(1.1f - dy);
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float fade = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.4f);
                // Center tiny diamond knot
                float dxCenter = Mathf.Abs(x - (w - 1) * 0.5f);
                float diamond = Mathf.Clamp01(1f - (dxCenter * 0.45f + dy * 0.55f) / 2.2f);
                float a = Mathf.Clamp01(Mathf.Max(lineMask * fade * 0.85f, diamond));
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite BuildBarFillSprite()
    {
        const int sz = 32;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float v = y / (float)(sz - 1);
            // Rich metallic RPG bar shading: subtle highlight near top, deep tone at bottom
            float lum = v > 0.62f
                ? Mathf.Lerp(1.04f, 1.28f, (v - 0.62f) / 0.38f)
                : Mathf.Lerp(0.64f, 1.04f, v / 0.62f);
            for (int x = 0; x < sz; x++)
            {
                float edge = Mathf.Clamp01(Mathf.Min(x, sz - 1 - x) / 2f);
                float l = lum * Mathf.Lerp(0.85f, 1f, edge);
                px[y * sz + x] = new Color(Mathf.Clamp01(l), Mathf.Clamp01(l), Mathf.Clamp01(l), 1f);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
    }

    private static Sprite BuildButtonSprite()
    {
        const int w = 64;
        const int h = 48;
        Texture2D tex = MakeTex(w, h);
        Color[] px = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float bodyShade = Mathf.Lerp(0.72f, 1.12f, v);
            Color rimCol = Color.Lerp(new Color(0.52f, 0.42f, 0.28f, 1f), new Color(0.92f, 0.78f, 0.50f, 1f), v);

            for (int x = 0; x < w; x++)
            {
                float d = RoundedBoxSdf(x + 0.5f - 2f, y + 0.5f - 2f, w - 4f, h - 4f, 6f);
                Color c = Color.clear;
                if (d <= 0.5f)
                {
                    float aa = Mathf.Clamp01(0.5f - d);
                    Color inside = new Color(bodyShade, bodyShade, bodyShade, 0.96f);
                    float rimBand = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.5f) / 1.15f);
                    if (rimBand > 0f) inside = Color.Lerp(inside, rimCol, rimBand);
                    inside.a *= aa;
                    c = inside;
                }
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 10, 12, 10));
    }

    private static Sprite BuildPipSprite(int shape)
    {
        const int sz = 32;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];
        float half = (sz - 1) * 0.5f;

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x - half) / 12f;
                float ny = (y - half) / 12f;
                float d;
                if (shape == 0) // Circle (BG3 Action)
                {
                    d = Mathf.Sqrt(nx * nx + ny * ny) - 0.92f;
                }
                else if (shape == 1) // Triangle pointing up (BG3 Bonus Action)
                {
                    float k = Mathf.Sqrt(3f);
                    float ax = Mathf.Abs(nx) - 0.95f;
                    float py = ny + 0.55f;
                    if (ax + k * py > 0f)
                    {
                        float tx = (ax - k * py) * 0.5f;
                        float ty = (-k * ax - py) * 0.5f;
                        ax = tx;
                        py = ty;
                    }
                    ax -= Mathf.Clamp(ax, -1.9f, 0f);
                    d = -Mathf.Sqrt(ax * ax + py * py) * Mathf.Sign(py);
                }
                else // Diamond (BG3 Resource / Crest)
                {
                    d = Mathf.Abs(nx) + Mathf.Abs(ny) - 0.98f;
                }

                float a = Mathf.Clamp01(0.12f - d * 6f);
                float glow = Mathf.Clamp01(1f - Mathf.Max(0f, d) * 3.5f) * 0.35f;
                float highlight = Mathf.Clamp01(0.85f + ny * 0.25f);
                px[y * sz + x] = new Color(highlight, highlight, highlight, Mathf.Max(a, glow));
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
    }

    // =========================================================================
    // PROCEDURAL ANTI-ALIASED FANTASY RPG SKILL & CREST ICONS (96x96 SDF)
    // =========================================================================

    public static Sprite GetIcon(string key)
    {
        if (_iconCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        Sprite sp = BuildIconSprite(key);
        _iconCache[key] = sp;
        return sp;
    }

    private static float SegSdf(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static Sprite BuildIconSprite(string key)
    {
        const int sz = 96;
        Texture2D tex = MakeTex(sz, sz);
        Color[] px = new Color[sz * sz];

        // Choose painterly warm RPG icon tint palette per skill/crest
        Color primary = new Color(0.95f, 0.87f, 0.68f, 1f);
        Color accent = new Color(0.96f, 0.52f, 0.18f, 1f);
        Color bgGlow = new Color(0.42f, 0.24f, 0.12f, 0.55f);

        switch (key)
        {
            case "sword":
                primary = new Color(0.92f, 0.93f, 0.96f, 1f);
                accent = new Color(0.96f, 0.62f, 0.24f, 1f);
                bgGlow = new Color(0.45f, 0.24f, 0.10f, 0.50f);
                break;
            case "cavalry":
                primary = new Color(0.98f, 0.88f, 0.64f, 1f);
                accent = new Color(1.0f, 0.48f, 0.16f, 1f);
                bgGlow = new Color(0.52f, 0.24f, 0.08f, 0.55f);
                break;
            case "heavy":
            case "charge":
                primary = new Color(1.0f, 0.84f, 0.42f, 1f);
                accent = new Color(0.98f, 0.34f, 0.12f, 1f);
                bgGlow = new Color(0.62f, 0.20f, 0.06f, 0.62f);
                break;
            case "dash":
                primary = new Color(0.76f, 0.94f, 1.0f, 1f);
                accent = new Color(0.32f, 0.78f, 0.96f, 1f);
                bgGlow = new Color(0.10f, 0.32f, 0.48f, 0.55f);
                break;
            case "shot":
                primary = new Color(0.98f, 0.86f, 0.56f, 1f);
                accent = new Color(0.36f, 0.84f, 1.0f, 1f);
                bgGlow = new Color(0.16f, 0.34f, 0.52f, 0.55f);
                break;
            case "horse":
                primary = new Color(0.94f, 0.78f, 0.46f, 1f);
                accent = new Color(0.78f, 0.54f, 0.24f, 1f);
                bgGlow = new Color(0.44f, 0.28f, 0.10f, 0.52f);
                break;
            case "ally":
                primary = new Color(0.62f, 0.94f, 0.70f, 1f);
                accent = new Color(0.92f, 0.78f, 0.42f, 1f);
                bgGlow = new Color(0.12f, 0.38f, 0.22f, 0.52f);
                break;
            case "menu":
                primary = new Color(0.88f, 0.76f, 0.52f, 1f);
                accent = new Color(0.66f, 0.54f, 0.36f, 1f);
                bgGlow = new Color(0.28f, 0.22f, 0.16f, 0.48f);
                break;
            case "pyro_crest":
                primary = new Color(1.0f, 0.74f, 0.32f, 1f);
                accent = new Color(0.94f, 0.32f, 0.12f, 1f);
                bgGlow = new Color(0.60f, 0.18f, 0.06f, 0.72f);
                break;
            case "hydro_crest":
                primary = new Color(0.72f, 0.94f, 1.0f, 1f);
                accent = new Color(0.18f, 0.62f, 0.94f, 1f);
                bgGlow = new Color(0.08f, 0.28f, 0.52f, 0.72f);
                break;
            case "enemy_crest":
                primary = new Color(0.96f, 0.44f, 0.34f, 1f);
                accent = new Color(0.96f, 0.76f, 0.38f, 1f);
                bgGlow = new Color(0.50f, 0.10f, 0.10f, 0.68f);
                break;
            case "sun":
                primary = new Color(0.98f, 0.84f, 0.44f, 1f);
                accent = new Color(1.0f, 0.68f, 0.24f, 1f);
                bgGlow = new Color(0.52f, 0.34f, 0.08f, 0.40f);
                break;
            case "crown":
                primary = new Color(0.96f, 0.80f, 0.40f, 1f);
                accent = new Color(0.94f, 0.36f, 0.24f, 1f);
                bgGlow = new Color(0.40f, 0.26f, 0.08f, 0.35f);
                break;
        }

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / sz * 2f - 1f, (y + 0.5f) / sz * 2f - 1f);
                float r = p.magnitude;

                // Soft painterly radial aura inside slot
                float aura = Mathf.Clamp01(1f - r / 0.92f);
                aura = aura * aura;
                Color c = new Color(bgGlow.r, bgGlow.g, bgGlow.b, bgGlow.a * aura);

                float mainD = 10f;
                float accD = 10f;

                switch (key)
                {
                    case "sword":
                        // Diagonal greatsword blade + crossguard + hilt + crescent arc
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.36f, -0.36f), new Vector2(0.58f, 0.58f)) - 0.075f,
                            SegSdf(p, new Vector2(-0.48f, -0.02f), new Vector2(-0.02f, -0.48f)) - 0.055f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.62f, -0.62f), new Vector2(-0.30f, -0.30f)) - 0.055f);
                        // Sweeping slash arc
                        float arcR = Mathf.Abs((p - new Vector2(-0.08f, -0.08f)).magnitude - 0.66f);
                        if (p.x + p.y > 0.05f) accD = arcR - 0.045f;
                        break;

                    case "cavalry":
                        // Curved cavalry saber + double sweeping motion lines
                        float saberR = Mathf.Abs((p - new Vector2(0.15f, -0.25f)).magnitude - 0.72f);
                        if (p.y > -0.28f && p.x < 0.68f) mainD = saberR - 0.068f;
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.56f, -0.34f), new Vector2(-0.26f, -0.60f)) - 0.055f);
                        accD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.68f, 0.36f), new Vector2(0.18f, 0.56f)) - 0.032f,
                            SegSdf(p, new Vector2(-0.60f, 0.14f), new Vector2(0.06f, 0.30f)) - 0.025f);
                        break;

                    case "heavy":
                        // Vertical blazing greatsword + shockwave starburst
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(0f, -0.24f), new Vector2(0f, 0.72f)) - 0.085f,
                            SegSdf(p, new Vector2(-0.32f, -0.24f), new Vector2(0.32f, -0.24f)) - 0.055f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(0f, -0.66f), new Vector2(0f, -0.24f)) - 0.055f);
                        float ring1 = Mathf.Abs(r - 0.56f) - 0.045f;
                        float burst = Mathf.Min(
                            SegSdf(p, new Vector2(-0.60f, 0.42f), new Vector2(-0.24f, 0.18f)) - 0.035f,
                            SegSdf(p, new Vector2(0.60f, 0.42f), new Vector2(0.24f, 0.18f)) - 0.035f);
                        accD = Mathf.Min(ring1, burst);
                        break;

                    case "charge":
                        // Double forward war-chevrons + flame trail
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.20f, 0.56f), new Vector2(0.46f, 0f)) - 0.075f,
                            SegSdf(p, new Vector2(-0.20f, -0.56f), new Vector2(0.46f, 0f)) - 0.075f);
                        accD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.62f, 0.46f), new Vector2(-0.04f, 0f)) - 0.055f,
                            SegSdf(p, new Vector2(-0.62f, -0.46f), new Vector2(-0.04f, 0f)) - 0.055f);
                        break;

                    case "dash":
                        // Sweeping wind streaks & swift crescent silhouette
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.64f, 0.34f), new Vector2(0.54f, 0.34f)) - 0.065f,
                            SegSdf(p, new Vector2(-0.42f, 0.0f), new Vector2(0.66f, 0.0f)) - 0.072f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.56f, -0.34f), new Vector2(0.38f, -0.34f)) - 0.055f);
                        accD = Mathf.Min(
                            SegSdf(p, new Vector2(0.26f, 0.54f), new Vector2(0.68f, 0.0f)) - 0.050f,
                            SegSdf(p, new Vector2(0.26f, -0.54f), new Vector2(0.68f, 0.0f)) - 0.050f);
                        break;

                    case "shot":
                        // Aimed elemental arrow/bolt piercing a targeting ring
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.62f, -0.56f), new Vector2(0.62f, 0.56f)) - 0.058f,
                            Mathf.Min(
                                SegSdf(p, new Vector2(0.62f, 0.56f), new Vector2(0.26f, 0.54f)) - 0.055f,
                                SegSdf(p, new Vector2(0.62f, 0.56f), new Vector2(0.56f, 0.20f)) - 0.055f));
                        accD = Mathf.Abs(r - 0.46f) - 0.038f;
                        accD = Mathf.Min(accD, Mathf.Min(
                            SegSdf(p, new Vector2(-0.64f, 0f), new Vector2(-0.34f, 0f)) - 0.025f,
                            SegSdf(p, new Vector2(0.34f, 0f), new Vector2(0.64f, 0f)) - 0.025f));
                        break;

                    case "horse":
                        // Heraldic stylized horse head & arched neck crest
                        mainD = SegSdf(p, new Vector2(-0.24f, -0.56f), new Vector2(-0.10f, 0.36f)) - 0.18f;
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.08f, 0.34f), new Vector2(0.46f, 0.06f)) - 0.13f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.18f, 0.38f), new Vector2(-0.02f, 0.68f)) - 0.065f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.40f, -0.58f), new Vector2(0.28f, -0.58f)) - 0.06f);
                        // Flowing mane accent
                        accD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.36f, 0.44f), new Vector2(-0.48f, -0.18f)) - 0.055f,
                            SegSdf(p, new Vector2(-0.26f, 0.52f), new Vector2(-0.42f, 0.16f)) - 0.045f);
                        break;

                    case "ally":
                        // Heraldic knight shield + inner cross emblem
                        float shieldBox = RoundedBoxSdf((p.x + 1f) * 0.5f, (p.y + 1f) * 0.5f, 1f, 1f, 0.15f);
                        float shW = Mathf.Lerp(0.52f, 0.10f, Mathf.Clamp01((-p.y + 0.1f) / 0.85f));
                        float shD = Mathf.Max(Mathf.Abs(p.x) - shW, Mathf.Max(p.y - 0.58f, -p.y - 0.64f));
                        mainD = Mathf.Abs(shD) - 0.065f;
                        accD = Mathf.Min(
                            SegSdf(p, new Vector2(0f, -0.44f), new Vector2(0f, 0.40f)) - 0.055f,
                            SegSdf(p, new Vector2(-0.28f, 0.10f), new Vector2(0.28f, 0.10f)) - 0.055f);
                        if (shieldBox < -999f) mainD = 0f;
                        break;

                    case "menu":
                        // Ornate medieval grimoire / 3 balanced bars framed by diamond crest
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.42f, 0.34f), new Vector2(0.42f, 0.34f)) - 0.062f,
                            Mathf.Min(
                                SegSdf(p, new Vector2(-0.48f, 0.0f), new Vector2(0.48f, 0.0f)) - 0.062f,
                                SegSdf(p, new Vector2(-0.42f, -0.34f), new Vector2(0.42f, -0.34f)) - 0.062f));
                        accD = Mathf.Abs(Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.74f) - 0.032f;
                        break;

                    case "pyro_crest":
                        // Stylized twin flame crest
                        float f1 = (new Vector2(p.x * 1.15f, (p.y + 0.12f) * 0.82f)).magnitude - 0.50f;
                        float fTip = SegSdf(p, new Vector2(0f, -0.15f), new Vector2(0.06f, 0.68f)) - Mathf.Lerp(0.24f, 0.03f, Mathf.Clamp01((p.y + 0.15f) / 0.85f));
                        accD = Mathf.Min(f1, fTip);
                        mainD = SegSdf(p, new Vector2(0f, -0.30f), new Vector2(-0.02f, 0.34f)) - Mathf.Lerp(0.18f, 0.03f, Mathf.Clamp01((p.y + 0.30f) / 0.65f));
                        break;

                    case "hydro_crest":
                        // Stylized crystalline water droplet + wave ring
                        float drop = (new Vector2(p.x * 1.12f, p.y + 0.18f)).magnitude - 0.42f;
                        float tip = SegSdf(p, new Vector2(0f, -0.05f), new Vector2(0f, 0.64f)) - Mathf.Lerp(0.24f, 0.02f, Mathf.Clamp01((p.y + 0.05f) / 0.70f));
                        accD = Mathf.Min(drop, tip);
                        mainD = Mathf.Abs((p - new Vector2(-0.10f, -0.16f)).magnitude - 0.22f) - 0.045f;
                        break;

                    case "enemy_crest":
                        // Horned fiend/imp crest silhouette (inspired by BG3 imp icon)
                        mainD = (new Vector2(p.x * 1.05f, p.y + 0.10f)).magnitude - 0.38f;
                        // Sweeping horns
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(-0.26f, 0.18f), new Vector2(-0.56f, 0.64f)) - 0.075f);
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(0.26f, 0.18f), new Vector2(0.56f, 0.64f)) - 0.075f);
                        // Glowing eyes
                        accD = Mathf.Min(
                            (p - new Vector2(-0.16f, -0.04f)).magnitude - 0.08f,
                            (p - new Vector2(0.16f, -0.04f)).magnitude - 0.08f);
                        break;

                    case "sun":
                        mainD = r - 0.32f;
                        float aAng = Mathf.Atan2(p.y, p.x);
                        float rayWave = Mathf.Abs(Mathf.Sin(aAng * 4f));
                        if (r > 0.42f && r < 0.76f) accD = (0.28f - rayWave) * 0.22f;
                        break;

                    case "crown":
                        mainD = Mathf.Min(
                            SegSdf(p, new Vector2(-0.52f, -0.34f), new Vector2(0.52f, -0.34f)) - 0.09f,
                            Mathf.Min(
                                SegSdf(p, new Vector2(-0.52f, -0.30f), new Vector2(-0.46f, 0.38f)) - 0.07f,
                                SegSdf(p, new Vector2(0.52f, -0.30f), new Vector2(0.46f, 0.38f)) - 0.07f));
                        mainD = Mathf.Min(mainD, Mathf.Min(
                            SegSdf(p, new Vector2(-0.44f, 0.36f), new Vector2(0f, -0.04f)) - 0.06f,
                            SegSdf(p, new Vector2(0.44f, 0.36f), new Vector2(0f, -0.04f)) - 0.06f));
                        mainD = Mathf.Min(mainD, SegSdf(p, new Vector2(0f, -0.18f), new Vector2(0f, 0.52f)) - 0.075f);
                        accD = (p - new Vector2(0f, -0.14f)).magnitude - 0.11f;
                        break;
                }

                // Draw crisp dark outline + glowing accent + metallic top-lit primary icon
                float accAlpha = Mathf.Clamp01(0.035f - accD) / 0.035f;
                if (accAlpha > 0f)
                {
                    Color ac = Color.Lerp(accent, GoldBright, Mathf.Clamp01((p.y + 0.6f) * 0.4f));
                    ac.a = accAlpha;
                    c = AlphaBlend(c, ac);
                }

                // Dark crisp stroke behind primary icon for high legibility
                float outlineAlpha = Mathf.Clamp01(0.09f - mainD) / 0.09f;
                if (outlineAlpha > 0f)
                {
                    c = AlphaBlend(c, new Color(0.03f, 0.02f, 0.015f, outlineAlpha * 0.85f));
                }

                float mainAlpha = Mathf.Clamp01(0.035f - mainD) / 0.035f;
                if (mainAlpha > 0f)
                {
                    float shade = Mathf.Lerp(0.76f, 1.15f, Mathf.Clamp01((p.y + 0.8f) * 0.62f));
                    Color mc = new Color(Mathf.Clamp01(primary.r * shade), Mathf.Clamp01(primary.g * shade), Mathf.Clamp01(primary.b * shade), mainAlpha);
                    c = AlphaBlend(c, mc);
                }

                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Color AlphaBlend(Color dst, Color src)
    {
        float outA = src.a + dst.a * (1f - src.a);
        if (outA <= 0.0001f) return Color.clear;
        float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
        float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
        float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
        return new Color(r, g, b, outA);
    }
}

/// <summary>Health/Stamina/Energy bar uGUI berbingkai perunggu antik dengan delayed damage trail.</summary>
public class UIBar
{
    public RectTransform Root;
    public Image FillImage;
    public Text Label;

    private RectTransform _fill;
    private RectTransform _trail;
    private float _value = 1f;
    private float _trailValue = 1f;
    private float _hold;

    public float DisplayValue => _value;
    public float TrailValue => _trailValue;

    public static UIBar Create(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fillColor, int fontSize = 0, bool withTrail = true)
    {
        UIBar b = new UIBar();

        // Outer antique-bronze rim + recessed dark channel
        Image outerRim = RuntimeUI.Img(name, parent, RuntimeUI.BronzeDim);
        RuntimeUI.Place(outerRim.rectTransform, anchor, pos, size);
        b.Root = outerRim.rectTransform;

        Image border = RuntimeUI.Img("InnerBorder", outerRim.transform, RuntimeUI.Border);
        RuntimeUI.Stretch(border.rectTransform, 1, 1, 1, 1);

        Image bg = RuntimeUI.Img("Bg", border.transform, new Color(0.08f, 0.068f, 0.062f, 0.96f));
        RuntimeUI.Stretch(bg.rectTransform, 1, 1, 1, 1);

        Image trail = RuntimeUI.SlicedImg("Trail", bg.transform, RuntimeUI.BarFillSprite, RuntimeUI.Trail);
        RuntimeUI.Stretch(trail.rectTransform);
        trail.enabled = withTrail;
        b._trail = trail.rectTransform;

        Image fill = RuntimeUI.SlicedImg("Fill", bg.transform, RuntimeUI.BarFillSprite, fillColor);
        RuntimeUI.Stretch(fill.rectTransform);
        b._fill = fill.rectTransform;
        b.FillImage = fill;

        // Delicate metallic top highlight hairline
        Image gloss = RuntimeUI.Img("Gloss", fill.transform, new Color(1f, 0.96f, 0.86f, 0.14f));
        gloss.rectTransform.anchorMin = new Vector2(0f, 0.62f);
        gloss.rectTransform.anchorMax = new Vector2(1f, 1f);
        gloss.rectTransform.offsetMin = Vector2.zero;
        gloss.rectTransform.offsetMax = Vector2.zero;

        if (fontSize > 0)
        {
            b.Label = RuntimeUI.Txt("Label", outerRim.transform, string.Empty, fontSize, RuntimeUI.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUI.Stretch(b.Label.rectTransform);
        }
        return b;
    }

    public void SetImmediate(float v01)
    {
        _value = _trailValue = Mathf.Clamp01(v01);
        Apply();
    }

    public void Tick(float target01, float dt)
    {
        target01 = Mathf.Clamp01(target01);
        _value = Mathf.Lerp(_value, target01, 1f - Mathf.Exp(-20f * dt));
        if (Mathf.Abs(_value - target01) < 0.0005f) _value = target01;

        if (target01 >= _trailValue)
        {
            _trailValue = target01;
            _hold = 0f;
        }
        else
        {
            _hold += dt;
            if (_hold > 0.45f) _trailValue = Mathf.MoveTowards(_trailValue, target01, 0.6f * dt);
        }
        Apply();
    }

    private void Apply()
    {
        _fill.anchorMax = new Vector2(_value, 1f);
        _trail.anchorMax = new Vector2(Mathf.Max(_trailValue, _value), 1f);
    }
}
