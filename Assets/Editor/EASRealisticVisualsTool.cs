using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor tool untuk:
/// 1. Memasang Poly Haven CC0 2K HDRI Skybox realistis + ReflectionProbe IBL pada PolytopeGameEnvironment.
/// 2. Meng-upgrade Terrain Layers ke tekstur PBR Photoscanned 2K (Diffuse + NormalMap + MaskMap AO/Smoothness)
///    dengan auto-blending tebing berbatu (Cliff Rock) pada lereng curam di seluruh 9 tile terrain.
/// 3. Memperbanyak kota benteng (3 -> 5 kota) beserta garison musuh yang diperkuat boss baru
///    (DreadWarlord & AbyssalArchmage) serta kuda tambahan.
/// </summary>
public static class EASRealisticVisualsTool
{
    private const string MainScenePath = "Assets/Scenes/PolytopeGameEnvironment.unity";
    private const string PbrDir = "Assets/RealisticPBR";
    private const string HdriPath = PbrDir + "/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
    private const string HdriMatPath = PbrDir + "/Realistic_Daylight_HDRI_Skybox.mat";

    private const string GroundLayer1Path = "Assets/Scenes/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/Ground_Layer_01.terrainlayer";
    private const string GroundLayer2Path = "Assets/Scenes/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/Ground_Layer_02.terrainlayer";
    private const string GroundLayer3Path = PbrDir + "/Ground_Layer_03_CliffRock.terrainlayer";

    private const string HorseMatPath = "Assets/Free_Horses/Materials/Horse_Imphenzia_URP.mat";
    private const string ExtraTownsRootName = "--- EAS_EXPANDED_TOWNS_AND_BOSSES ---";
    private const string ReflectionProbeName = "--- EAS_REALISTIC_IBL_PROBE ---";

    [MenuItem("Tools/Project EAS/8. Apply Realistic HDRI Sky, PBR Terrain & Expanded Towns")]
    public static void ApplyAllUpgradesMenu()
    {
        ApplyAllUpgrades(exitAfter: false);
    }

    public static void ApplyAllUpgradesBatch()
    {
        ApplyAllUpgrades(exitAfter: true);
    }

    private static void ApplyAllUpgrades(bool exitAfter)
    {
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Setup Photorealistic CC0 Poly Haven HDRI Skybox Material
            Material hdriSkyMat = BuildRealisticHdriSkybox();

            // 2. Setup 3 Photoscanned 2K PBR Terrain Layers (Grass, Forest Soil/Leaves, Cliff Rock)
            TerrainLayer layerGrass = UpgradePbrTerrainLayer(
                GroundLayer1Path,
                PbrDir + "/leafy_grass_diff_2k.jpg",
                PbrDir + "/leafy_grass_nor_gl_2k.jpg",
                PbrDir + "/leafy_grass_rough_2k.jpg",
                PbrDir + "/leafy_grass_mask_2k.png",
                new Vector2(9.5f, 9.5f),
                normalScale: 1.15f,
                smoothnessScale: 0.30f);

            TerrainLayer layerSoil = UpgradePbrTerrainLayer(
                GroundLayer2Path,
                PbrDir + "/brown_mud_leaves_01_diff_2k.jpg",
                PbrDir + "/brown_mud_leaves_01_nor_gl_2k.jpg",
                PbrDir + "/brown_mud_leaves_01_rough_2k.jpg",
                PbrDir + "/brown_mud_leaves_01_mask_2k.png",
                new Vector2(8.5f, 8.5f),
                normalScale: 1.25f,
                smoothnessScale: 0.36f);

            TerrainLayer layerRock = UpgradePbrTerrainLayer(
                GroundLayer3Path,
                PbrDir + "/rock_face_03_diff_2k.jpg",
                PbrDir + "/rock_face_03_nor_gl_2k.jpg",
                PbrDir + "/rock_face_03_rough_2k.jpg",
                PbrDir + "/rock_face_03_mask_2k.png",
                new Vector2(11f, 11f),
                normalScale: 1.35f,
                smoothnessScale: 0.28f);

            // 3. Polish Horse PBR material coat sheen
            PolishHorsePbrMaterial();

            // 4. Open main scene and wire skybox, IBL reflection probe, PBR terrains, and expanded towns + bosses
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            ApplySkyboxAndReflectionProbe(hdriSkyMat);
            ApplyRealisticPbrToAllTerrains(layerGrass, layerSoil, layerRock);
            int newTowns = BuildExpandedTownsAndBossGarrisons();

            GameLoopManager.ApplyVisualQualityAndLighting();
            DynamicGI.UpdateEnvironment();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[EAS Realistic Upgrade] SUCCESS! HDRI Skybox={hdriSkyMat != null}, PBR Terrain Layers=3, New Towns Built={newTowns}");
            if (exitAfter) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("[EAS Realistic Upgrade] FAILED: " + ex);
            if (exitAfter) EditorApplication.Exit(1);
        }
    }

    private static Material BuildRealisticHdriSkybox()
    {
        TextureImporter ti = AssetImporter.GetAtPath(HdriPath) as TextureImporter;
        if (ti != null)
        {
            bool dirty = false;
            if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; dirty = true; }
            if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        Texture2D hdriTex = AssetDatabase.LoadAssetAtPath<Texture2D>(HdriPath);
        if (hdriTex == null)
        {
            Debug.LogWarning("[EAS Realistic Upgrade] HDRI texture not found at " + HdriPath);
            return null;
        }

        Shader skyShader = Shader.Find("Skybox/Panoramic");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(HdriMatPath);
        bool isNew = mat == null;
        if (isNew) mat = new Material(skyShader);
        else mat.shader = skyShader;

        mat.SetTexture("_MainTex", hdriTex);
        if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(0.56f, 0.56f, 0.57f, 1f));
        if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1.12f);
        if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", 132f);
        if (mat.HasProperty("_Mapping")) mat.SetFloat("_Mapping", 1f); // Latitude Longitude Layout
        if (mat.HasProperty("_ImageType")) mat.SetFloat("_ImageType", 0f); // 360 Degrees

        if (isNew) AssetDatabase.CreateAsset(mat, HdriMatPath);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static TerrainLayer UpgradePbrTerrainLayer(
        string layerPath,
        string diffPath,
        string norPath,
        string roughPath,
        string maskOutPath,
        Vector2 tileSize,
        float normalScale,
        float smoothnessScale)
    {
        // Configure Diffuse
        TextureImporter diffImp = AssetImporter.GetAtPath(diffPath) as TextureImporter;
        if (diffImp != null)
        {
            bool d = false;
            if (!diffImp.sRGBTexture) { diffImp.sRGBTexture = true; d = true; }
            if (diffImp.maxTextureSize != 2048) { diffImp.maxTextureSize = 2048; d = true; }
            if (diffImp.anisoLevel != 8) { diffImp.anisoLevel = 8; d = true; }
            if (diffImp.wrapMode != TextureWrapMode.Repeat) { diffImp.wrapMode = TextureWrapMode.Repeat; d = true; }
            if (d) diffImp.SaveAndReimport();
        }

        // Configure NormalMap
        TextureImporter norImp = AssetImporter.GetAtPath(norPath) as TextureImporter;
        if (norImp != null)
        {
            bool d = false;
            if (norImp.textureType != TextureImporterType.NormalMap) { norImp.textureType = TextureImporterType.NormalMap; d = true; }
            if (norImp.maxTextureSize != 2048) { norImp.maxTextureSize = 2048; d = true; }
            if (norImp.anisoLevel != 8) { norImp.anisoLevel = 8; d = true; }
            if (norImp.wrapMode != TextureWrapMode.Repeat) { norImp.wrapMode = TextureWrapMode.Repeat; d = true; }
            if (d) norImp.SaveAndReimport();
        }

        // Build URP MaskMap (R=Metallic 0, G=AO, B=0, A=Smoothness from inverted roughness)
        Texture2D maskTex = EnsureUrpMaskMap(roughPath, maskOutPath, smoothnessScale);

        Texture2D diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
        Texture2D norTex = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);

        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        bool isNew = layer == null;
        if (isNew)
        {
            layer = new TerrainLayer();
            layer.name = Path.GetFileNameWithoutExtension(layerPath);
        }

        if (diffTex != null) layer.diffuseTexture = diffTex;
        if (norTex != null) layer.normalMapTexture = norTex;
        if (maskTex != null) layer.maskMapTexture = maskTex;
        layer.tileSize = tileSize;
        layer.tileOffset = Vector2.zero;
        layer.normalScale = normalScale;
        layer.metallic = 0f;
        layer.smoothness = 1f; // Driven by MaskMap alpha channel
        layer.diffuseRemapMin = Vector4.zero;
        layer.diffuseRemapMax = new Vector4(0.92f, 0.92f, 0.90f, 1f);
        layer.maskMapRemapMin = new Vector4(0f, 0.35f, 0f, 0f);
        layer.maskMapRemapMax = new Vector4(0f, 1f, 0f, 1f);

        if (isNew) AssetDatabase.CreateAsset(layer, layerPath);
        else EditorUtility.SetDirty(layer);
        return layer;
    }

    private static Texture2D EnsureUrpMaskMap(string roughPath, string maskOutPath, float smoothnessScale)
    {
        if (!File.Exists(maskOutPath))
        {
            TextureImporter rImp = AssetImporter.GetAtPath(roughPath) as TextureImporter;
            if (rImp != null)
            {
                bool d = false;
                if (!rImp.isReadable) { rImp.isReadable = true; d = true; }
                if (rImp.sRGBTexture) { rImp.sRGBTexture = false; d = true; }
                if (rImp.textureCompression != TextureImporterCompression.Uncompressed) { rImp.textureCompression = TextureImporterCompression.Uncompressed; d = true; }
                if (rImp.maxTextureSize != 1024) { rImp.maxTextureSize = 1024; d = true; }
                if (d) rImp.SaveAndReimport();
            }

            Texture2D roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath);
            if (roughTex != null)
            {
                int w = roughTex.width;
                int h = roughTex.height;
                Color32[] src = roughTex.GetPixels32();
                Color32[] dst = new Color32[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    float r = src[i].r / 255f;
                    // Smoothness = (1 - roughness) scaled for realistic outdoor matte ground/grass/stone
                    byte smooth = (byte)Mathf.Clamp(Mathf.RoundToInt((1f - r) * smoothnessScale * 255f), 8, 185);
                    // Pseudo micro-AO from roughness crevices
                    byte ao = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(0.95f, 0.55f, r) * 255f), 110, 255);
                    dst[i] = new Color32(0, ao, 0, smooth);
                }

                Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                outTex.SetPixels32(dst);
                outTex.Apply();
                File.WriteAllBytes(maskOutPath, outTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(outTex);
                AssetDatabase.ImportAsset(maskOutPath, ImportAssetOptions.ForceSynchronousImport);

                TextureImporter mImp = AssetImporter.GetAtPath(maskOutPath) as TextureImporter;
                if (mImp != null)
                {
                    mImp.sRGBTexture = false;
                    mImp.anisoLevel = 8;
                    mImp.wrapMode = TextureWrapMode.Repeat;
                    mImp.SaveAndReimport();
                }
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(maskOutPath);
    }

    private static void PolishHorsePbrMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(HorseMatPath);
        if (mat == null) return;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.34f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.34f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
        EditorUtility.SetDirty(mat);
    }

    private static void ApplySkyboxAndReflectionProbe(Material hdriSkyMat)
    {
        if (hdriSkyMat != null)
        {
            RenderSettings.skybox = hdriSkyMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.96f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.05f;

            DayNightCycleManager dnc = UnityEngine.Object.FindAnyObjectByType<DayNightCycleManager>();
            if (dnc != null)
            {
                dnc.daySkybox = hdriSkyMat;
                EditorUtility.SetDirty(dnc);
            }
        }

        GameObject oldProbe = GameObject.Find(ReflectionProbeName);
        if (oldProbe != null) UnityEngine.Object.DestroyImmediate(oldProbe);

        GameObject probeGo = new GameObject(ReflectionProbeName);
        probeGo.transform.position = new Vector3(15f, 14f, 65f);
        ReflectionProbe rp = probeGo.AddComponent<ReflectionProbe>();
        rp.mode = ReflectionProbeMode.Realtime;
        rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        rp.resolution = 256;
        rp.size = new Vector3(320f, 140f, 320f);
        rp.boxProjection = true;
        rp.intensity = 1.0f;
        rp.hdr = true;
        rp.farClipPlane = 450f;
    }

    private static void ApplyRealisticPbrToAllTerrains(TerrainLayer grass, TerrainLayer soil, TerrainLayer rock)
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        TerrainLayer[] layers = (rock != null)
            ? new[] { grass, soil, rock }
            : new[] { grass, soil };

        for (int ti = 0; ti < terrains.Length; ti++)
        {
            Terrain t = terrains[ti];
            if (t == null || t.terrainData == null) continue;
            TerrainData data = t.terrainData;

            data.terrainLayers = layers;
            if (layers.Length == 3)
            {
                int w = data.alphamapWidth;
                int h = data.alphamapHeight;
                float[,,] alpha = data.GetAlphamaps(0, 0, w, h);

                for (int y = 0; y < h; y++)
                {
                    float ny = y / (float)(h - 1);
                    for (int x = 0; x < w; x++)
                    {
                        float nx = x / (float)(w - 1);
                        float steep = data.GetSteepness(nx, ny);
                        float worldX = t.transform.position.x + nx * data.size.x;
                        float worldZ = t.transform.position.z + ny * data.size.z;

                        float g = alpha[y, x, 0];
                        float s = alpha[y, x, 1];
                        float r = 0f;

                        // Steep hillsides reveal realistic cliff rock (>22 deg)
                        if (steep > 22f)
                        {
                            r = Mathf.Clamp01((steep - 22f) / 16f);
                        }

                        // Subtle organic Perlin variation of forest soil/leaves on meadows
                        float noise = Mathf.PerlinNoise(worldX * 0.032f + 11.4f, worldZ * 0.032f + 7.2f);
                        float organicSoil = Mathf.Clamp01((noise - 0.56f) * 1.45f) * 0.52f;
                        s = Mathf.Clamp01(Mathf.Max(s, organicSoil));

                        float nonRock = 1f - r;
                        float gsSum = Mathf.Max(0.0001f, g + s);
                        alpha[y, x, 0] = (g / gsSum) * nonRock;
                        alpha[y, x, 1] = (s / gsSum) * nonRock;
                        alpha[y, x, 2] = r;
                    }
                }
                data.SetAlphamaps(0, 0, alpha);
            }

            t.heightmapPixelError = 2.5f;
            t.basemapDistance = 1200f;
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(t);
        }
    }

    private static int BuildExpandedTownsAndBossGarrisons()
    {
        GameObject oldRoot = GameObject.Find(ExtraTownsRootName);
        if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

        GameObject root = new GameObject(ExtraTownsRootName);

        // Load village architectural prefabs & monster prefabs
        GameObject manor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Manor_Overhang.prefab");
        GameObject tavern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Tavern_Hall.prefab");
        GameObject smithy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Blacksmith_Shop.prefab");
        GameObject tower = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Watchtower.prefab");
        GameObject longhouse = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Longhouse.prefab");
        GameObject skybridge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Skybridge_Complex.prefab");
        GameObject cottage2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Cottage_TwoStory.prefab");
        GameObject barn = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Village/Village_Barn_Granary.prefab");

        GameObject scoutPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monsters/Monster_Imp_Scout.prefab");
        GameObject casterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monsters/Monster_Imp_Caster.prefab");
        GameObject brutePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monsters/Monster_Puglin_Brute.prefab");
        GameObject elitePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Monsters/Monster_Puglin_Elite.prefab");
        GameObject horsePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Mounts/Horse_Mount_03.prefab");

        // 1. Add challenging Boss Commanders (DreadWarlord / AbyssalArchmage) to the 3 existing strongholds
        TerritoryCaptureZone[] existingZones = UnityEngine.Object.FindObjectsByType<TerritoryCaptureZone>(FindObjectsSortMode.None);
        for (int i = 0; i < existingZones.Length; i++)
        {
            TerritoryCaptureZone z = existingZones[i];
            if (z == null) continue;
            bool makeWarlord = (i % 2 == 0);
            Vector3 bossPos = SampleTerrainPoint(z.transform.position + new Vector3(4.5f, 0f, 3.5f));
            SpawnBossEnemy(root.transform, makeWarlord ? elitePrefab : casterPrefab, bossPos,
                makeWarlord ? EnemyAIController.EnemyArchetype.DreadWarlord : EnemyAIController.EnemyArchetype.AbyssalArchmage,
                z);
        }

        // 2. Build Town 4: Westmoor Citadel (West) — search dry flat western coordinates
        int builtTowns = 0;
        Vector3[] westCandidates =
        {
            new Vector3(-56f, 0f, 112f),
            new Vector3(-48f, 0f, 30f),
            new Vector3(-68f, 0f, 18f),
            new Vector3(-38f, 0f, 134f),
            new Vector3(-76f, 0f, 128f),
            new Vector3(-42f, 0f, -18f)
        };
        if (TryFindDryFlatTownSite(westCandidates, out Vector3 westCenter))
        {
            BuildFortifiedTown(
                root.transform,
                "Town_Westmoor_Citadel",
                "Westmoor Citadel (West)",
                westCenter,
                new[] { manor, tavern, smithy, tower, tower, cottage2 },
                scoutPrefab, casterPrefab, brutePrefab, elitePrefab,
                primaryBoss: EnemyAIController.EnemyArchetype.DreadWarlord,
                secondaryBoss: EnemyAIController.EnemyArchetype.AbyssalArchmage);

            // Extra mountable frontier horse near Westmoor entrance
            if (horsePrefab != null)
            {
                Vector3 horsePos = SampleTerrainPoint(westCenter + new Vector3(17f, 0f, -6f));
                GameObject h = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, root.transform);
                h.name = "Horse_Westmoor_Charger";
                h.transform.position = horsePos;
                h.transform.rotation = Quaternion.Euler(0f, 75f, 0f);
                HorseMountController hc = h.GetComponent<HorseMountController>();
                if (hc != null) hc.horseName = "Westmoor Charger";
            }
            builtTowns++;
        }

        // 3. Build Town 5: Ironcrest Keep (Northeast) at (88, Z=148)
        Vector3 northEastCenter = SampleTerrainPoint(new Vector3(88f, 0f, 148f));
        if (northEastCenter.y > 3.2f)
        {
            BuildFortifiedTown(
                root.transform,
                "Town_Ironcrest_Keep",
                "Ironcrest Keep (Northeast)",
                northEastCenter,
                new[] { skybridge, longhouse, barn, tower, tower, smithy },
                scoutPrefab, casterPrefab, brutePrefab, elitePrefab,
                primaryBoss: EnemyAIController.EnemyArchetype.AbyssalArchmage,
                secondaryBoss: EnemyAIController.EnemyArchetype.DreadWarlord);
            builtTowns++;
        }

        return builtTowns;
    }

    private static void BuildFortifiedTown(
        Transform parent,
        string containerName,
        string territoryTitle,
        Vector3 center,
        GameObject[] buildingPrefabs,
        GameObject scoutPrefab,
        GameObject casterPrefab,
        GameObject brutePrefab,
        GameObject elitePrefab,
        EnemyAIController.EnemyArchetype primaryBoss,
        EnemyAIController.EnemyArchetype secondaryBoss)
    {
        GameObject townGo = new GameObject(containerName);
        townGo.transform.SetParent(parent, false);
        townGo.transform.position = center;

        // Place 6 buildings in a fortified medieval ring facing the central square
        float radius = 15.5f;
        for (int i = 0; i < buildingPrefabs.Length; i++)
        {
            if (buildingPrefabs[i] == null) continue;
            float ang = (i / (float)buildingPrefabs.Length) * Mathf.PI * 2f + 0.35f;
            Vector3 offset = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
            Vector3 pos = SampleTerrainPoint(center + offset);
            pos.y -= 0.12f; // Seat foundations cleanly into sloped ground

            GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(buildingPrefabs[i], townGo.transform);
            b.name = $"{containerName}_Bldg_{i + 1}";
            b.transform.position = pos;
            Vector3 lookCenter = center - pos;
            lookCenter.y = 0f;
            if (lookCenter.sqrMagnitude > 0.01f)
            {
                b.transform.rotation = Quaternion.LookRotation(lookCenter.normalized, Vector3.up);
            }
        }

        // Central Territory Capture Menhir / Beacon Pillar + Warm Town Torch Light
        GameObject menhir = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        menhir.name = "Territory_Capture_" + containerName;
        menhir.transform.SetParent(townGo.transform, false);
        menhir.transform.position = center + Vector3.up * 1.45f;
        menhir.transform.localScale = new Vector3(1.1f, 1.6f, 1.1f);

        Material pillarMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        pillarMat.SetColor("_BaseColor", new Color(0.24f, 0.22f, 0.20f, 1f));
        pillarMat.SetFloat("_Smoothness", 0.30f);
        pillarMat.EnableKeyword("_EMISSION");
        pillarMat.SetColor("_EmissionColor", new Color(0.65f, 0.20f, 0.08f, 1f));
        menhir.GetComponent<MeshRenderer>().sharedMaterial = pillarMat;

        Light beacon = new GameObject("TownTorchLight").AddComponent<Light>();
        beacon.transform.SetParent(menhir.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        beacon.type = LightType.Point;
        beacon.color = new Color(1.0f, 0.62f, 0.28f, 1f);
        beacon.range = 18f;
        beacon.intensity = 2.8f;

        TerritoryCaptureZone zone = menhir.AddComponent<TerritoryCaptureZone>();
        zone.territoryName = territoryTitle;
        zone.captureRadius = 7.5f;

        // Challenging Garrison: 1 DreadWarlord + 1 AbyssalArchmage + 2 Puglin Brutes + 2 Imp Casters + 2 Imp Scouts
        SpawnBossEnemy(townGo.transform, primaryBoss == EnemyAIController.EnemyArchetype.DreadWarlord ? elitePrefab : casterPrefab,
            SampleTerrainPoint(center + new Vector3(4.5f, 0f, 3.5f)), primaryBoss, zone);
        SpawnBossEnemy(townGo.transform, secondaryBoss == EnemyAIController.EnemyArchetype.DreadWarlord ? elitePrefab : casterPrefab,
            SampleTerrainPoint(center + new Vector3(-5.0f, 0f, 4.0f)), secondaryBoss, zone);

        SpawnTownGuard(townGo.transform, brutePrefab, SampleTerrainPoint(center + new Vector3(7.5f, 0f, -4.5f)), zone);
        SpawnTownGuard(townGo.transform, brutePrefab, SampleTerrainPoint(center + new Vector3(-7.0f, 0f, -5.5f)), zone);
        SpawnTownGuard(townGo.transform, casterPrefab, SampleTerrainPoint(center + new Vector3(0.5f, 0f, -8.0f)), zone);
        SpawnTownGuard(townGo.transform, casterPrefab, SampleTerrainPoint(center + new Vector3(-2.5f, 0f, 8.2f)), zone);
        SpawnTownGuard(townGo.transform, scoutPrefab, SampleTerrainPoint(center + new Vector3(9.0f, 0f, 5.5f)), zone);
        SpawnTownGuard(townGo.transform, scoutPrefab, SampleTerrainPoint(center + new Vector3(-9.0f, 0f, 2.0f)), zone);
    }

    private static void SpawnBossEnemy(Transform parent, GameObject prefab, Vector3 pos, EnemyAIController.EnemyArchetype bossType, TerritoryCaptureZone zone)
    {
        if (prefab == null) return;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        EnemyAIController ai = go.GetComponent<EnemyAIController>();
        if (ai != null)
        {
            PCGWorldEcosystemManager.ConfigureBossVariant(go, ai, bossType);
            ai.ownerTerritory = zone;
            ai.patrolRadius = 13f;
        }
    }

    private static void SpawnTownGuard(Transform parent, GameObject prefab, Vector3 pos, TerritoryCaptureZone zone)
    {
        if (prefab == null) return;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        EnemyAIController ai = go.GetComponent<EnemyAIController>();
        if (ai != null)
        {
            ai.ownerTerritory = zone;
            ai.patrolRadius = 14f;
        }
    }

    private static bool TryFindDryFlatTownSite(Vector3[] candidates, out Vector3 result)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 p = SampleTerrainPoint(candidates[i]);
            if (p.y > 3.5f)
            {
                result = p;
                return true;
            }
        }
        result = Vector3.zero;
        return false;
    }

    private static Vector3 SampleTerrainPoint(Vector3 pos)
    {
        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position;
            Vector3 sz = t.terrainData.size;
            if (pos.x >= tp.x && pos.x <= tp.x + sz.x && pos.z >= tp.z && pos.z <= tp.z + sz.z)
            {
                float y = t.SampleHeight(pos) + tp.y;
                return new Vector3(pos.x, y, pos.z);
            }
        }
        return new Vector3(pos.x, 4f, pos.z);
    }
}
