using UnityEngine;
using UnityEngine.Rendering;

public enum ElementType
{
    None,
    Pyro,
    Hydro,
    Electro
}

public interface IDamageable
{
    bool IsDead { get; }
    Transform Transform { get; }
    void TakeDamage(float amount, ElementType element, Vector3 hitSourcePos, bool isPlayerAttack = false);
}

/// <summary>
/// Utilitas VFX tempur & reaksi elemen ala Action RPG:
/// - Floating damage text dengan drop shadow & animasi pop
/// - Procedural glowing shockwave ring (tanpa silinder solid kuning)
/// - Crescent sword slash arc VFX & blade trail
/// - Hit impact sparks & ground dust puffs
/// </summary>
public static class CombatFXHelper
{
    private static Texture2D _softGlowTex;
    private static Texture2D _ringTex;
    private static Material _cachedAdditiveParticleMat;
    private static Material _cachedAlphaParticleMat;

    public static Color GetElementColor(ElementType elem)
    {
        switch (elem)
        {
            case ElementType.Pyro: return new Color(1.0f, 0.44f, 0.14f, 1f);
            case ElementType.Hydro: return new Color(0.22f, 0.78f, 1.0f, 1f);
            case ElementType.Electro: return new Color(0.76f, 0.42f, 1.0f, 1f);
            default: return new Color(1.0f, 0.90f, 0.55f, 1f);
        }
    }

    public static float EvaluateElementalReaction(
        ElementType currentAura,
        ElementType incoming,
        out string reactionLabel,
        out ElementType remainingAura)
    {
        reactionLabel = string.Empty;
        remainingAura = incoming != ElementType.None ? incoming : currentAura;

        if (currentAura == ElementType.None || incoming == ElementType.None || currentAura == incoming)
        {
            return 1f;
        }

        // Pyro + Hydro = Vaporize (1.75x)
        if ((currentAura == ElementType.Pyro && incoming == ElementType.Hydro) ||
            (currentAura == ElementType.Hydro && incoming == ElementType.Pyro))
        {
            reactionLabel = "VAPORIZE!";
            remainingAura = ElementType.None;
            return 1.75f;
        }

        // Electro + Pyro = Overloaded (1.5x + ledakan AoE di pemanggil)
        if ((currentAura == ElementType.Electro && incoming == ElementType.Pyro) ||
            (currentAura == ElementType.Pyro && incoming == ElementType.Electro))
        {
            reactionLabel = "OVERLOADED!";
            remainingAura = ElementType.None;
            return 1.5f;
        }

        // Electro + Hydro = Electro-Charged (1.35x)
        if ((currentAura == ElementType.Electro && incoming == ElementType.Hydro) ||
            (currentAura == ElementType.Hydro && incoming == ElementType.Electro))
        {
            reactionLabel = "ELECTRO-CHARGED!";
            remainingAura = ElementType.None;
            return 1.35f;
        }

        return 1f;
    }

    private static Texture2D GetSoftGlowTexture()
    {
        if (_softGlowTex != null) return _softGlowTex;
        const int sz = 64;
        _softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        _softGlowTex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[sz * sz];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        _softGlowTex.SetPixels(px);
        _softGlowTex.Apply();
        return _softGlowTex;
    }

    private static Texture2D GetRingTexture()
    {
        if (_ringTex != null) return _ringTex;
        const int sz = 128;
        _ringTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        _ringTex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[sz * sz];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.11f, 2f));
                if (r > 0.98f) band = 0f;
                px[y * sz + x] = new Color(1f, 1f, 1f, band);
            }
        }
        _ringTex.SetPixels(px);
        _ringTex.Apply();
        return _ringTex;
    }

    private static Shader FindTransparentParticleShader()
    {
        return Shader.Find("EAS/RealisticVFX")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit");
    }

    private static Color AdaptColorToEnvironmentLight(Color c)
    {
        Light sun = RenderSettings.sun;
        Color envTint = sun != null ? Color.Lerp(Color.white, sun.color, 0.28f) : Color.white;
        float amb = Mathf.Clamp(RenderSettings.ambientIntensity, 0.55f, 1.25f);
        float scale = Mathf.Lerp(1.12f, 0.92f, Mathf.InverseLerp(0.55f, 1.25f, amb));
        return new Color(
            Mathf.Clamp01(c.r * envTint.r * scale),
            Mathf.Clamp01(c.g * envTint.g * scale),
            Mathf.Clamp01(c.b * envTint.b * scale),
            c.a);
    }

    public static Material GetSoftParticleMaterial(Color tint, bool additive)
    {
        if (additive && _cachedAdditiveParticleMat != null && tint == Color.white) return _cachedAdditiveParticleMat;
        if (!additive && _cachedAlphaParticleMat != null && tint == Color.white) return _cachedAlphaParticleMat;

        Shader sh = FindTransparentParticleShader();
        Material m = new Material(sh);
        Texture2D tex = GetSoftGlowTexture();
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);

        if (m.HasProperty("_SrcBlend") && m.HasProperty("_DstBlend") && !m.HasProperty("_Surface"))
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_LightResponse")) m.SetFloat("_LightResponse", additive ? 0.30f : 0.62f);
            if (m.HasProperty("_EmissiveBoost")) m.SetFloat("_EmissiveBoost", additive ? 1.18f : 0.95f);
        }
        else if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        m.renderQueue = 3000;

        if (tint == Color.white)
        {
            if (additive) _cachedAdditiveParticleMat = m;
            else _cachedAlphaParticleMat = m;
        }
        return m;
    }

    private static Material CreateAdditiveUnlitMaterial(Color color, Texture2D tex)
    {
        Shader sh = FindTransparentParticleShader();
        Material m = new Material(sh);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);

        if (m.HasProperty("_SrcBlend") && m.HasProperty("_DstBlend") && !m.HasProperty("_Surface"))
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_LightResponse")) m.SetFloat("_LightResponse", 0.36f);
            if (m.HasProperty("_EmissiveBoost")) m.SetFloat("_EmissiveBoost", 1.15f);
        }
        else if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        m.renderQueue = 3100;
        return m;
    }

    public static void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scale = 1f)
    {
        GameObject go = new GameObject("FloatingDamageText");
        go.transform.position = worldPos + Vector3.up * 1.75f + new Vector3(Random.Range(-0.22f, 0.22f), 0f, Random.Range(-0.22f, 0.22f));

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 44;
        tm.fontStyle = FontStyle.Bold;
        tm.characterSize = 0.062f * scale;
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = color;

        // Crisp dark outline/shadow text behind main numbers for contrast against bright sky/grass
        GameObject shGo = new GameObject("Shadow");
        shGo.transform.SetParent(go.transform, false);
        shGo.transform.localPosition = new Vector3(0.03f, -0.03f, 0.02f);
        TextMesh sh = shGo.AddComponent<TextMesh>();
        sh.text = text;
        sh.fontSize = 44;
        sh.fontStyle = FontStyle.Bold;
        sh.characterSize = 0.062f * scale;
        sh.alignment = TextAlignment.Center;
        sh.anchor = TextAnchor.MiddleCenter;
        sh.color = new Color(0.04f, 0.04f, 0.06f, 0.9f);

        FloatingTextBehavior fx = go.AddComponent<FloatingTextBehavior>();
        fx.Init(color, sh);
    }

    /// <summary>
    /// Shockwave cincin energi transparan bercahaya (menggantikan silinder solid kuning lama) + spark burst.
    /// </summary>
    public static void SpawnBurstRing(Vector3 center, float radius, Color color, float duration = 0.42f)
    {
        color = AdaptColorToEnvironmentLight(color);
        GameObject root = new GameObject("ShockwaveFX");
        root.transform.position = center + Vector3.up * 0.14f;

        GameObject quad = new GameObject("RingQuad");
        quad.transform.SetParent(root.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = Vector3.one * 0.6f;

        MeshFilter qmf = quad.AddComponent<MeshFilter>();
        qmf.sharedMesh = BuildColoredQuadMesh(Color.Lerp(color, Color.white, 0.15f));

        Material ringMat = CreateAdditiveUnlitMaterial(new Color(color.r, color.g, color.b, 0.92f), GetRingTexture());
        MeshRenderer r = quad.AddComponent<MeshRenderer>();
        r.sharedMaterial = ringMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        // Dynamic quick flash light
        GameObject lgo = new GameObject("FlashLight");
        lgo.transform.SetParent(root.transform, false);
        lgo.transform.localPosition = Vector3.up * 0.55f;
        Light fl = lgo.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.color = color;
        fl.range = Mathf.Max(4f, radius * 1.9f);
        fl.intensity = 3.2f;

        // Radial spark particles
        SpawnBurstParticles(center + Vector3.up * 0.28f, color, 16, radius * 2.4f, 0.36f);

        ExpandRingBehavior fx = root.AddComponent<ExpandRingBehavior>();
        fx.Init(quad.transform, ringMat, fl, radius * 2.15f, duration);
    }

    /// <summary>
    /// Crescent glowing sword slash arc (tebasan pedang melengkung bercahaya).
    /// </summary>
    public static void SpawnSlashArc(Vector3 origin, Vector3 forward, float radius, float rollTiltDeg, Color color, bool reverseSweep = false)
    {
        Vector3 flatFwd = forward;
        flatFwd.y = 0f;
        if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
        flatFwd.Normalize();

        GameObject go = new GameObject("SwordSlashArcFX");
        go.transform.position = origin + Vector3.up * 1.05f + flatFwd * 0.30f;
        go.transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(0f, 0f, rollTiltDeg);

        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        float outerR = Mathf.Clamp(radius * 0.58f, 1.35f, 2.25f);
        float innerR = outerR * 0.62f;
        Mesh mesh = BuildCrescentArcMesh(innerR, outerR, 140f, 20, color);
        mf.sharedMesh = mesh;

        Color arcTint = Color.Lerp(color, Color.white, 0.10f);
        arcTint.a = 0.92f;
        Material mat = CreateAdditiveUnlitMaterial(arcTint, GetSoftGlowTexture());
        mr.sharedMaterial = mat;

        SlashArcBehavior fx = go.AddComponent<SlashArcBehavior>();
        fx.Init(mat, reverseSweep ? -1f : 1f, 0.22f);
    }

    /// <summary>Percikan impact tajam saat pedang atau proyektil mengenai target.</summary>
    public static void SpawnHitImpact(Vector3 worldPos, Color color, bool isReaction = false)
    {
        SpawnBurstParticles(worldPos + Vector3.up * 0.95f, color, isReaction ? 26 : 14, isReaction ? 7.2f : 4.8f, isReaction ? 0.42f : 0.28f);
        if (isReaction)
        {
            SpawnBurstRing(worldPos, 2.4f, color, 0.38f);
        }
    }

    /// <summary>Debu tanah lembut untuk Dash, Jump Landing, atau Horse Dismount.</summary>
    public static void SpawnDustPuff(Vector3 worldPos, int count = 8, float speedScale = 1f)
    {
        GameObject go = new GameObject("DustPuffFX");
        go.transform.position = worldPos + Vector3.up * 0.12f;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * speedScale, 2.2f * speedScale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
        main.startColor = new Color(0.76f, 0.70f, 0.56f, 0.48f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.04f;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.32f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.85f, 0.80f, 0.68f), 0f), new GradientColorKey(new Color(0.75f, 0.70f, 0.60f), 1f) },
            new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null) psr.material = GetSoftParticleMaterial(new Color(0.86f, 0.80f, 0.68f, 0.65f), additive: false);

        ps.Emit(count);
        Object.Destroy(go, 0.9f);
    }

    public static TrailRenderer EnsureBladeTrail(GameObject weaponOwnerRoot, Color color)
    {
        if (weaponOwnerRoot == null) return null;
        Transform existing = FindDeepChild(weaponOwnerRoot.transform, "BladeTrailTip");
        if (existing != null)
        {
            TrailRenderer trExisting = existing.GetComponent<TrailRenderer>();
            if (trExisting != null)
            {
                SetTrailColor(trExisting, color);
                return trExisting;
            }
        }

        Transform grip = FindDeepChild(weaponOwnerRoot.transform, "WeaponGrip_RightHand");
        if (grip == null) return null;

        // Cari ujung bilah terjauh dari pangkal genggaman dalam ruang lokal grip
        Vector3 tipLocal = new Vector3(0f, 0f, 0.82f);
        MeshFilter[] filters = grip.GetComponentsInChildren<MeshFilter>(true);
        float bestDistSq = 0.04f;
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i] == null || filters[i].sharedMesh == null) continue;
            Bounds b = filters[i].sharedMesh.bounds;
            Vector3 c = b.center;
            Vector3 e = b.extents;
            Matrix4x4 toGrip = grip.worldToLocalMatrix * filters[i].transform.localToWorldMatrix;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 pt = toGrip.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                if (pt.sqrMagnitude > bestDistSq)
                {
                    bestDistSq = pt.sqrMagnitude;
                    tipLocal = pt;
                }
            }
        }

        GameObject tipGo = new GameObject("BladeTrailTip");
        tipGo.transform.SetParent(grip, false);
        tipGo.transform.localPosition = tipLocal * 0.92f;

        TrailRenderer tr = tipGo.AddComponent<TrailRenderer>();
        tr.time = 0.16f;
        tr.minVertexDistance = 0.04f;
        tr.startWidth = 0.14f;
        tr.endWidth = 0.01f;
        tr.numCornerVertices = 2;
        tr.numCapVertices = 2;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.material = CreateAdditiveUnlitMaterial(Color.white, GetSoftGlowTexture());
        tr.emitting = false;
        SetTrailColor(tr, color);
        return tr;
    }

    public static void SetTrailColor(TrailRenderer tr, Color color)
    {
        if (tr == null) return;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.45f), 0f), new GradientColorKey(color, 0.5f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
    }

    private static Transform FindDeepChild(Transform root, string targetName)
    {
        if (root == null) return null;
        if (string.Equals(root.name, targetName, System.StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform res = FindDeepChild(root.GetChild(i), targetName);
            if (res != null) return res;
        }
        return null;
    }

    private static void SpawnBurstParticles(Vector3 pos, Color color, int count, float speed, float lifetime)
    {
        GameObject go = new GameObject("SparkBurstFX");
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = lifetime + 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime * 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = Color.Lerp(color, Color.white, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.35f;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.4f), 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null) psr.material = GetSoftParticleMaterial(Color.white, additive: true);

        ps.Emit(count);
        Object.Destroy(go, lifetime + 0.4f);
    }

    private static Mesh BuildColoredQuadMesh(Color tint)
    {
        Mesh m = new Mesh();
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };
        m.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        m.colors = new[] { tint, tint, tint, tint };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCrescentArcMesh(float innerRadius, float outerRadius, float arcDeg, int segments, Color tint)
    {
        Mesh m = new Mesh();
        int vertsCount = (segments + 1) * 2;
        Vector3[] verts = new Vector3[vertsCount];
        Vector2[] uvs = new Vector2[vertsCount];
        Color[] colors = new Color[vertsCount];
        int[] tris = new int[segments * 6];

        Color hotEdge = Color.Lerp(tint, Color.white, 0.28f);
        float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = Mathf.Lerp(-halfRad, halfRad, t);
            float sinA = Mathf.Sin(ang);
            float cosA = Mathf.Cos(ang);

            // Taper crescent thickness towards tips
            float edgeTaper = Mathf.Sin(t * Mathf.PI);
            float rIn = Mathf.Lerp(outerRadius, innerRadius, edgeTaper);
            float rOut = outerRadius;

            Vector3 dir = new Vector3(sinA, 0f, cosA);
            verts[i * 2] = dir * rIn;
            verts[i * 2 + 1] = dir * rOut;

            uvs[i * 2] = new Vector2(t, 0.1f);
            uvs[i * 2 + 1] = new Vector2(t, 0.9f);

            Color cIn = new Color(tint.r, tint.g, tint.b, edgeTaper * 0.30f);
            Color cOut = new Color(hotEdge.r, hotEdge.g, hotEdge.b, edgeTaper * 0.95f);
            colors[i * 2] = cIn;
            colors[i * 2 + 1] = cOut;

            if (i < segments)
            {
                int b = i * 2;
                int ti = i * 6;
                tris[ti] = b;
                tris[ti + 1] = b + 1;
                tris[ti + 2] = b + 2;
                tris[ti + 3] = b + 2;
                tris[ti + 4] = b + 1;
                tris[ti + 5] = b + 3;
            }
        }

        m.vertices = verts;
        m.uv = uvs;
        m.colors = colors;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}

public class FloatingTextBehavior : MonoBehaviour
{
    private float _elapsed;
    private const float Duration = 0.95f;
    private TextMesh _tm;
    private TextMesh _shadow;
    private Color _baseColor;
    private Vector3 _baseScale;

    public void Init(Color c, TextMesh shadow = null)
    {
        _tm = GetComponent<TextMesh>();
        _shadow = shadow;
        _baseColor = c;
        _baseScale = transform.localScale;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / Duration);

        // Quick pop-in scale, then smooth rise
        float pop = t < 0.18f ? Mathf.Lerp(0.65f, 1.25f, t / 0.18f) : Mathf.Lerp(1.25f, 0.95f, (t - 0.18f) / 0.82f);
        transform.localScale = _baseScale * pop;
        transform.position += Vector3.up * (Mathf.Lerp(1.8f, 0.55f, t) * Time.deltaTime);

        if (Camera.main != null)
        {
            transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
        }

        float alpha = t < 0.55f ? 1f : Mathf.Clamp01(1f - (t - 0.55f) / 0.45f);
        if (_tm != null)
        {
            Color c = _baseColor;
            c.a = alpha;
            _tm.color = c;
        }
        if (_shadow != null)
        {
            Color sc = _shadow.color;
            sc.a = alpha * 0.9f;
            _shadow.color = sc;
        }
        if (_elapsed >= Duration) Destroy(gameObject);
    }
}

public class ExpandRingBehavior : MonoBehaviour
{
    private Transform _ringTf;
    private Material _mat;
    private Color _baseColor;
    private Light _flash;
    private float _startLightIntensity;
    private float _targetDiameter;
    private float _duration;
    private float _elapsed;

    public void Init(Transform ringTf, Material mat, Light flash, float targetDiameter, float duration)
    {
        _ringTf = ringTf;
        _mat = mat;
        _baseColor = Color.white;
        if (mat != null)
        {
            if (mat.HasProperty("_BaseColor")) _baseColor = mat.GetColor("_BaseColor");
            else if (mat.HasProperty("_Color")) _baseColor = mat.GetColor("_Color");
        }
        _flash = flash;
        _startLightIntensity = flash != null ? flash.intensity : 0f;
        _targetDiameter = targetDiameter;
        _duration = Mathf.Max(0.12f, duration);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float easeOut = 1f - Mathf.Pow(1f - t, 3f);

        if (_ringTf != null)
        {
            float d = Mathf.Lerp(0.45f, _targetDiameter, easeOut);
            _ringTf.localScale = new Vector3(d, d, 1f);
        }
        if (_mat != null)
        {
            Color c = _baseColor;
            c.a = (1f - t) * (1f - t) * _baseColor.a;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
            if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
        }
        if (_flash != null)
        {
            _flash.intensity = _startLightIntensity * Mathf.Clamp01(1f - t * 2.2f);
        }
        if (_elapsed >= _duration)
        {
            if (_ringTf != null)
            {
                MeshFilter mf = _ringTf.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            }
            if (_mat != null) Destroy(_mat);
            Destroy(gameObject);
        }
    }
}

public class SlashArcBehavior : MonoBehaviour
{
    private Material _mat;
    private Color _baseColor;
    private float _sweepSign;
    private float _duration;
    private float _elapsed;
    private Quaternion _startRot;

    public void Init(Material mat, float sweepSign, float duration)
    {
        _mat = mat;
        _baseColor = Color.white;
        if (mat != null)
        {
            if (mat.HasProperty("_BaseColor")) _baseColor = mat.GetColor("_BaseColor");
            else if (mat.HasProperty("_Color")) _baseColor = mat.GetColor("_Color");
        }
        _sweepSign = sweepSign;
        _duration = Mathf.Max(0.1f, duration);
        _startRot = transform.localRotation;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float ease = 1f - Mathf.Pow(1f - t, 2.5f);

        transform.localRotation = _startRot * Quaternion.Euler(0f, _sweepSign * Mathf.Lerp(-28f, 22f, ease), 0f);
        float scl = Mathf.Lerp(0.88f, 1.18f, ease);
        transform.localScale = new Vector3(scl, 1f, scl);

        if (_mat != null)
        {
            Color c = _baseColor;
            c.a = Mathf.Clamp01(1f - t * t) * _baseColor.a;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
            if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
        }

        if (_elapsed >= _duration)
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            if (_mat != null) Destroy(_mat);
            Destroy(gameObject);
        }
    }
}
