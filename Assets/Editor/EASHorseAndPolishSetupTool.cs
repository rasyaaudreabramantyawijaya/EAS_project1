using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Setup otomatis revisi tim Project EAS:
/// 1. Konfigurasi tekstur pixel-palette Imphenzia, material URP, Generic Rig & Animator kuda (Idle/Walk/Run)
/// 2. Upgrade Player_Animator dengan state Mounted_Ride + perlambat kecepatan jalan/lari kaki pemain
/// 3. Bangun 4 prefab kuda tunggangan (Assets/Prefabs/Mounts) & spawn di Home Village
/// 4. Wire 22 WAV SFX ke CharacterAudioController pada Player
/// 5. Pasang GameUIManager (uGUI HUD + Health Bars + Pause/Audio/Telemetry) pada --- EAS_GAME_SYSTEMS ---.
/// </summary>
public static class EASHorseAndPolishSetupTool
{
    private const string MainScenePath = "Assets/Scenes/PolytopeGameEnvironment.unity";
    private const string HorseTexDir = "Assets/Free_Horses/Textures";
    private const string HorseMatDir = "Assets/Free_Horses/Materials";
    private const string HorseMatPath = HorseMatDir + "/Horse_Imphenzia_URP.mat";
    private const string HorseFbxDir = "Assets/Free_Horses/FBX";
    private const string ControllerDir = "Assets/Animations/Controllers";
    private const string HorseControllerPath = ControllerDir + "/Horse_Animator.controller";
    private const string MountPrefabDir = "Assets/Prefabs/Mounts";
    private const string SfxDir = "Assets/Audio/SFX";

    private static readonly (string fbxFile, string prefabName, string displayName)[] HorseDefs =
    {
        ("horse-01.fbx", "Horse_Mount_01", "Obsidian Steed"),
        ("horse-02.fbx", "Horse_Mount_02", "Silver Steed"),
        ("horse-03.fbx", "Horse_Mount_03", "Chestnut Steed"),
        ("horse-04.fbx", "Horse_Mount_04", "Palomino Steed")
    };

    [MenuItem("Tools/Project EAS/5. Setup Horse Mount, Audio SFX, Health Bars & RPG UI")]
    public static void SetupAllMenu()
    {
        RunSetup(isBatch: false);
    }

    public static void SetupAllBatch()
    {
        RunSetup(isBatch: true);
    }

    private static void RunSetup(bool isBatch)
    {
        Debug.Log("[EAS Step 5] Starting Horse Mount, Audio SFX, Health Bars & RPG UI setup...");
        AssetDatabase.Refresh();

        EnsureFolder("Assets/Free_Horses");
        EnsureFolder(HorseTexDir);
        EnsureFolder(HorseMatDir);
        EnsureFolder("Assets/Animations");
        EnsureFolder(ControllerDir);
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(MountPrefabDir);

        // 1. Open main game scene
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != MainScenePath)
        {
            activeScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        // 1b. Ensure MegaKit village materials & restore Unity-6.3-compatible TerrainData for all 9 scene terrains
        MegaKitPrefabAssembler.EnsureMaterials();
        int restoredTerrains = RestoreUnity6CompatibleTerrains();
        Debug.Log($"[EAS Step 5] Terrains verified/restored for Unity 6.3: {restoredTerrains}");

        // 2. Configure Imphenzia pixel palette textures & create URP material
        Material horseMat = BuildHorseUrpMaterial();

        // 3. Configure horse FBX models as Generic rig with looping Idle/Walk/Run clips
        for (int i = 0; i < HorseDefs.Length; i++)
        {
            ConfigureHorseFbx(HorseFbxDir + "/" + HorseDefs[i].fbxFile, horseMat);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. Build Horse_Animator.controller & upgrade Player/NPC/Monster animators (adds Mounted_Ride)
        AnimatorController horseCtrl = BuildHorseAnimatorController(HorseFbxDir + "/horse-01.fbx");
        EASGameSetupTool.UpgradeAnimationsOnly();

        // 5. Build 4 Horse Mount prefabs
        GameObject[] horsePrefabs = new GameObject[HorseDefs.Length];
        for (int i = 0; i < HorseDefs.Length; i++)
        {
            horsePrefabs[i] = BuildHorseMountPrefab(
                HorseFbxDir + "/" + HorseDefs[i].fbxFile,
                MountPrefabDir + "/" + HorseDefs[i].prefabName + ".prefab",
                HorseDefs[i].displayName,
                horseCtrl,
                horseMat);
        }

        // 6. Configure SFX WAV importers & wire Player movement speeds + CharacterAudioController
        ConfigureAudioImporters();
        GameObject player = WirePlayerSpeedsAndAudio();

        // 7. Spawn horses in Home Village near Player
        int spawnedHorses = SpawnVillageHorses(player, horsePrefabs);

        // 8. Wire GameUIManager on --- EAS_GAME_SYSTEMS --- & fix Build Settings
        WireGameUiSystem();
        EnsureBuildSettingsScene();

        EditorSceneManager.MarkSceneDirty(activeScene);
        EditorSceneManager.SaveScene(activeScene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[EAS Step 5] COMPLETE! Horses spawned={spawnedHorses}, HorseController='{HorseControllerPath}', Scene='{activeScene.path}' saved.");
        if (!isBatch && !Application.isBatchMode)
        {
            EditorUtility.DisplayDialog(
                "Project EAS — Revisi Selesai",
                "Setup Horse Mount, Slowed On-Foot Movement, 22 Character/Sword Audio SFX, World & HUD Health Bars, dan Action-RPG uGUI selesai disimpan!",
                "OK");
        }
    }

    private static Material BuildHorseUrpMaterial()
    {
        string baseTexPath = HorseTexDir + "/ImphenziaPixel-BaseColor.png";
        string emisTexPath = HorseTexDir + "/ImphenziaPixel-Emission.png";
        string attrTexPath = HorseTexDir + "/ImphenziaPixel-Attributes.png";

        ConfigurePaletteTexture(baseTexPath, srgb: true);
        ConfigurePaletteTexture(emisTexPath, srgb: true);
        ConfigurePaletteTexture(attrTexPath, srgb: false);

        Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
        if (baseTex == null)
        {
            Debug.LogError("[EAS Step 5] Missing horse palette texture at: " + baseTexPath);
        }
        else
        {
            baseTex.filterMode = FilterMode.Point;
            baseTex.wrapMode = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(baseTex);
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(HorseMatPath);
        bool isNew = mat == null;
        if (isNew) mat = new Material(urpLit);
        else mat.shader = urpLit;

        mat.name = "Horse_Imphenzia_URP";
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseTex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.20f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.20f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");

        if (isNew) AssetDatabase.CreateAsset(mat, HorseMatPath);
        else EditorUtility.SetDirty(mat);

        return mat;
    }

    private static void ConfigurePaletteTexture(string texPath, bool srgb)
    {
        TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (ti == null) return;

        bool dirty = false;
        if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
        if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed)
        {
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            dirty = true;
        }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }

        if (dirty) ti.SaveAndReimport();
    }

    private static void ConfigureHorseFbx(string fbxPath, Material horseMat)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[EAS Step 5] Horse FBX not found: " + fbxPath);
            return;
        }

        bool dirty = false;
        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            dirty = true;
        }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            dirty = true;
        }
        if (!importer.bakeAxisConversion)
        {
            importer.bakeAxisConversion = true;
            dirty = true;
        }
        if (!importer.importAnimation)
        {
            importer.importAnimation = true;
            dirty = true;
        }

        if (dirty) importer.SaveAndReimport();

        // Ensure Idle, Walk, Run clips loop seamlessly
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }

        bool clipsDirty = false;
        if (clips != null && clips.Length > 0)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                string n = clips[i].name ?? string.Empty;
                bool shouldLoop = n.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  n.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  n.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0;
                if (shouldLoop && !clips[i].loopTime)
                {
                    clips[i].loopTime = true;
                    clipsDirty = true;
                }
            }
        }

        if (clipsDirty)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        // Remap embedded material identifier(s) to Horse_Imphenzia_URP.mat
        if (horseMat != null)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            bool remapped = false;
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Material subMat)
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name), horseMat);
                    remapped = true;
                }
            }
            if (remapped) importer.SaveAndReimport();
        }
    }

    private static AnimatorController BuildHorseAnimatorController(string referenceHorseFbx)
    {
        AnimationClip idleClip = null;
        AnimationClip walkClip = null;
        AnimationClip runClip = null;

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(referenceHorseFbx);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                if (clip.name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0) idleClip = clip;
                else if (clip.name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0) walkClip = clip;
                else if (clip.name.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0) runClip = clip;
            }
        }

        Debug.Log($"[EAS Step 5] Horse Clips Loaded -> Idle={(idleClip != null ? $"{idleClip.name}({idleClip.length:F2}s,loop={idleClip.isLooping})" : "NULL")}, " +
                  $"Walk={(walkClip != null ? $"{walkClip.name}({walkClip.length:F2}s,loop={walkClip.isLooping})" : "NULL")}, " +
                  $"Run={(runClip != null ? $"{runClip.name}({runClip.length:F2}s,loop={runClip.isLooping})" : "NULL")}");

        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HorseControllerPath);
        if (ctrl != null) AssetDatabase.DeleteAsset(HorseControllerPath);
        ctrl = AnimatorController.CreateAnimatorControllerAtPath(HorseControllerPath);

        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

        AnimatorState state = ctrl.CreateBlendTreeInController("Horse_Locomotion", out BlendTree tree, 0);
        tree.name = "Horse_Locomotion_Tree";
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;

        if (idleClip != null) tree.AddChild(idleClip, 0.0f);
        if (walkClip != null) tree.AddChild(walkClip, 0.5f);
        if (runClip != null)
        {
            tree.AddChild(runClip, 1.0f);
            tree.AddChild(runClip, 1.5f);
        }

        ctrl.layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static GameObject BuildHorseMountPrefab(
        string fbxPath,
        string prefabPath,
        string displayName,
        AnimatorController horseCtrl,
        Material horseMat)
    {
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbxAsset == null)
        {
            Debug.LogError("[EAS Step 5] Failed to load horse FBX asset: " + fbxPath);
            return null;
        }

        // Root prefab memiliki +Z = arah kepala kuda (depan), -Z = arah ekor (belakang).
        // Karena FBX kuda Imphenzia menghadap -Z, model + Animator diputar 180° di ModelPivot.
        GameObject inst = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        GameObject modelPivot = Object.Instantiate(fbxAsset, inst.transform);
        modelPivot.name = "ModelPivot";
        modelPivot.transform.localPosition = Vector3.zero;
        modelPivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        modelPivot.transform.localScale = Vector3.one;

        // Assign URP Imphenzia material explicitly on all renderers
        Renderer[] renderers = modelPivot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            if (horseMat != null)
            {
                Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = horseMat;
                r.sharedMaterials = mats;
            }
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
            }
        }

        Animator anim = modelPivot.GetComponent<Animator>();
        if (anim == null) anim = modelPivot.GetComponentInChildren<Animator>();
        if (anim == null) anim = modelPivot.AddComponent<Animator>();
        anim.runtimeAnimatorController = horseCtrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // Physical collider while parked (auto-disabled by HorseMountController when mounted)
        CapsuleCollider col = inst.AddComponent<CapsuleCollider>();
        col.direction = 2; // Z-axis along horse body
        col.center = new Vector3(0f, 1.05f, -0.15f);
        col.radius = 0.40f;
        col.height = 1.85f;

        GameObject seatGo = new GameObject("RiderSeat");
        seatGo.transform.SetParent(inst.transform, false);
        Transform seatTf = seatGo.transform;
        Vector3 seatOffset = new Vector3(0f, 0.80f, -0.06f);
        seatTf.localPosition = seatOffset;
        seatTf.localRotation = Quaternion.identity;

        HorseMountController mount = inst.AddComponent<HorseMountController>();
        mount.horseName = displayName;
        mount.horseAnimator = anim;
        mount.modelPivot = modelPivot.transform;
        mount.riderSeat = seatTf;
        mount.riderSeatLocalOffset = seatOffset;
        mount.mountPromptRadius = 4.5f;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        return saved;
    }

    private static void ConfigureAudioImporters()
    {
        if (!AssetDatabase.IsValidFolder(SfxDir)) return;
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxDir });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
            if (ai == null) continue;
            if (!ai.forceToMono)
            {
                ai.forceToMono = true;
                ai.SaveAndReimport();
            }
        }
    }

    private static GameObject WirePlayerSpeedsAndAudio()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            ThirdPersonPlayerController existingCtrl = Object.FindFirstObjectByType<ThirdPersonPlayerController>();
            if (existingCtrl != null) player = existingCtrl.gameObject;
        }
        if (player == null)
        {
            Debug.LogError("[EAS Step 5] Player GameObject not found in scene!");
            return null;
        }

        ThirdPersonPlayerController ctrl = player.GetComponent<ThirdPersonPlayerController>();
        if (ctrl != null)
        {
            // Explicitly overwrite old scene-serialized speeds (6.2 / 11.2) -> natural slowed speeds (3.8 / 6.2)
            ctrl.walkSpeed = 3.8f;
            ctrl.sprintSpeed = 6.2f;
            ctrl.horseTrotSpeed = 9.5f;
            ctrl.horseGallopSpeed = 14.5f;
            ctrl.horseTurnSmoothSpeed = 7.5f;
            ctrl.horseJumpHeight = 2.4f;
            ctrl.horseMountRadius = 4.5f;
            EditorUtility.SetDirty(ctrl);
        }

        CharacterAudioController audio = player.GetComponent<CharacterAudioController>();
        if (audio == null) audio = player.AddComponent<CharacterAudioController>();

        audio.masterVolume = 0.85f;
        audio.swordSwings = new[]
        {
            LoadClip("SFX_Sword_Swing_01.wav"),
            LoadClip("SFX_Sword_Swing_02.wav"),
            LoadClip("SFX_Sword_Swing_03.wav")
        };
        audio.heavySlash = LoadClip("SFX_Sword_Heavy_Slash.wav");
        audio.swordHit = LoadClip("SFX_Sword_Hit_Flesh.wav");
        audio.elementalReaction = LoadClip("SFX_Elemental_Reaction.wav");

        audio.footsteps = new[]
        {
            LoadClip("SFX_Footstep_01.wav"),
            LoadClip("SFX_Footstep_02.wav"),
            LoadClip("SFX_Footstep_03.wav")
        };
        audio.jump = LoadClip("SFX_Jump.wav");
        audio.land = LoadClip("SFX_Land.wav");
        audio.dash = LoadClip("SFX_Dash.wav");
        audio.playerHurt = LoadClip("SFX_Player_Hurt.wav");
        audio.playerSwap = LoadClip("SFX_Player_Swap.wav");

        audio.horseHooves = new[]
        {
            LoadClip("SFX_Horse_Hoof_01.wav"),
            LoadClip("SFX_Horse_Hoof_02.wav")
        };
        audio.horseMount = LoadClip("SFX_Horse_Mount.wav");
        audio.horseNeigh = LoadClip("SFX_Horse_Neigh.wav");

        audio.enemyAttack = LoadClip("SFX_Enemy_Attack.wav");
        audio.enemyDeath = LoadClip("SFX_Enemy_Death.wav");
        audio.pickup = LoadClip("SFX_Pickup.wav");
        audio.uiClick = LoadClip("SFX_UI_Click.wav");

        EditorUtility.SetDirty(audio);
        EditorUtility.SetDirty(player);
        Debug.Log($"[EAS Step 5] Player updated: walkSpeed={ctrl?.walkSpeed}, sprintSpeed={ctrl?.sprintSpeed}, horseGallop={ctrl?.horseGallopSpeed}, SFX LoadedClipCount={audio.LoadedClipCount}/22");
        return player;
    }

    private static AudioClip LoadClip(string fileName)
    {
        string path = SfxDir + "/" + fileName;
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) Debug.LogError("[EAS Step 5] Missing SFX AudioClip: " + path);
        return clip;
    }

    private static int SpawnVillageHorses(GameObject player, GameObject[] horsePrefabs)
    {
        GameObject existing = GameObject.Find("--- VILLAGE_HORSES ---");
        if (existing != null) Object.DestroyImmediate(existing);

        if (horsePrefabs == null || horsePrefabs.Length == 0 || horsePrefabs[0] == null) return 0;

        GameObject root = new GameObject("--- VILLAGE_HORSES ---");
        VillageBuildRecord record = Object.FindAnyObjectByType<VillageBuildRecord>();
        Vector3 plazaCenter = record != null ? record.villageCenter : (player != null ? player.transform.position : new Vector3(10.5f, 4f, 69.2f));
        Vector3 anchor = player != null ? player.transform.position : plazaCenter;

        Vector3 toCenter = plazaCenter - anchor;
        toCenter.y = 0f;
        if (toCenter.sqrMagnitude < 0.1f) toCenter = Vector3.forward;
        toCenter.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, toCenter).normalized;

        int count = 0;

        // Horse 1: Golden Palomino Steed (horse-04) placed safely inside sunny plaza near Player, facing 3/4 towards plaza
        GameObject primaryPrefab = horsePrefabs.Length > 3 && horsePrefabs[3] != null ? horsePrefabs[3] : horsePrefabs[0];
        Vector3 spot1 = FindClearHorseSpot(anchor + toCenter * 2.2f + side * 2.1f, player != null ? player.transform : null);
        float yaw1 = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg - 135f;
        if (InstantiateHorseInScene(root.transform, primaryPrefab, "Village_Horse_Palomino", spot1, yaw1) != null) count++;

        // Horse 2: Rich Chestnut Steed (horse-03) inside plaza
        GameObject secondaryPrefab = horsePrefabs.Length > 2 && horsePrefabs[2] != null ? horsePrefabs[2] : horsePrefabs[0];
        Vector3 spot2 = FindClearHorseSpot(plazaCenter - side * 3.8f + toCenter * 1.8f, player != null ? player.transform : null);
        float yaw2 = yaw1 + 85f;
        if (InstantiateHorseInScene(root.transform, secondaryPrefab, "Village_Horse_Chestnut", spot2, yaw2) != null) count++;

        EditorUtility.SetDirty(root);
        return count;
    }

    private static GameObject InstantiateHorseInScene(Transform parent, GameObject prefab, string name, Vector3 pos, float yaw)
    {
        if (prefab == null) return null;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        EditorUtility.SetDirty(go);
        return go;
    }

    private static Vector3 FindClearHorseSpot(Vector3 desired, Transform playerTf)
    {
        Vector3 baseSpot = new Vector3(desired.x, SampleGroundY(desired), desired.z);
        if (IsHorseSpotClear(baseSpot, playerTf)) return baseSpot;

        float[] radii = { 1.4f, 2.4f, 3.4f };
        for (int r = 0; r < radii.Length; r++)
        {
            for (int a = 0; a < 8; a++)
            {
                float rad = a * 45f * Mathf.Deg2Rad;
                Vector3 cand = new Vector3(
                    desired.x + Mathf.Cos(rad) * radii[r],
                    0f,
                    desired.z + Mathf.Sin(rad) * radii[r]);
                cand.y = SampleGroundY(cand);
                if (IsHorseSpotClear(cand, playerTf)) return cand;
            }
        }
        return baseSpot;
    }

    private static bool IsHorseSpotClear(Vector3 pos, Transform playerTf)
    {
        if (playerTf != null && Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(playerTf.position.x, playerTf.position.z)) < 1.6f)
        {
            return false;
        }

        Collider[] hits = Physics.OverlapCapsule(pos + Vector3.up * 0.55f, pos + Vector3.up * 1.75f, 0.55f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null || c is TerrainCollider) continue;
            string n = c.gameObject.name;
            if (n.Contains("Floor_") || n.Contains("Terrain")) continue;
            return false;
        }
        return true;
    }

    private static float SampleGroundY(Vector3 worldPos)
    {
        float y = worldPos.y;
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position;
            Vector3 sz = t.terrainData.size;
            if (worldPos.x >= tp.x && worldPos.x <= tp.x + sz.x &&
                worldPos.z >= tp.z && worldPos.z <= tp.z + sz.z)
            {
                y = t.SampleHeight(worldPos) + tp.y;
                break;
            }
        }

        VillageBuildRecord record = Object.FindAnyObjectByType<VillageBuildRecord>();
        if (record != null)
        {
            Vector2 p2 = new Vector2(worldPos.x, worldPos.z);
            Vector2 c2 = new Vector2(record.villageCenter.x, record.villageCenter.z);
            if (Vector2.Distance(p2, c2) <= 21f)
            {
                y = Mathf.Max(y, record.baseHeight + 0.05f);
            }
        }
        return y;
    }

    private static void WireGameUiSystem()
    {
        GameObject sys = GameObject.Find("--- EAS_GAME_SYSTEMS ---");
        if (sys == null) sys = new GameObject("--- EAS_GAME_SYSTEMS ---");

        if (sys.GetComponent<GameLoopManager>() == null) sys.AddComponent<GameLoopManager>();
        if (sys.GetComponent<GameUIManager>() == null) sys.AddComponent<GameUIManager>();
        EditorUtility.SetDirty(sys);
    }

    private static void EnsureBuildSettingsScene()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainScenePath, true)
        };
    }

    /// <summary>
    /// Reconstructs Unity 6.3-compatible TerrainData assets (preserving exact 129x129 16-bit heightmaps,
    /// Polytope terrain layers, pine/broadleaf trees, and grass details) for any scene Terrain whose
    /// binary TerrainData was saved in Unity 7 alpha SerializedFile v26 format.
    /// </summary>
    private static int RestoreUnity6CompatibleTerrains()
    {
        const string refTerrainPath = "Assets/Scenes/Polytope Studio/Lowpoly_Demos/Environment_Free/Helpers/Terrain/TerrainData_445999c2-5240-4b5c-9394-4cacb62d7eec.asset";
        const string rawV26Dir = "Assets/Generated/VillageTerrainData";
        const string outU6Dir = "Assets/Generated/VillageTerrainData_U6";

        TerrainData refData = AssetDatabase.LoadAssetAtPath<TerrainData>(refTerrainPath);
        if (refData == null)
        {
            Debug.LogWarning("[EAS Step 5] Reference Polytope TerrainData not found at: " + refTerrainPath);
            return 0;
        }

        EnsureFolder("Assets/Generated");
        EnsureFolder(outU6Dir);

        // Collect 4 village clear zones (Home Village + 3 Enemy Menhir Villages) so trees/grass stay clear of stone plazas
        var clearCenters = new List<Vector2>();
        VillageBuildRecord rec = Object.FindAnyObjectByType<VillageBuildRecord>();
        if (rec != null) clearCenters.Add(new Vector2(rec.villageCenter.x, rec.villageCenter.z));
        else clearCenters.Add(new Vector2(10.5f, 69.2f));

        string[] menhirs = { "Territory_Capture_Menhir_1", "Territory_Capture_Menhir_2", "Territory_Capture_Menhir_3" };
        for (int i = 0; i < menhirs.Length; i++)
        {
            GameObject m = GameObject.Find(menhirs[i]);
            if (m != null) clearCenters.Add(new Vector2(m.transform.position.x, m.transform.position.z));
        }

        Terrain[] allTerrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        int fixedCount = 0;

        for (int i = 0; i < allTerrains.Length; i++)
        {
            Terrain t = allTerrains[i];
            if (t == null) continue;
            TerrainCollider tc = t.GetComponent<TerrainCollider>();

            // Check if already pointing to a non-U6 native Polytope terrain asset
            string existingPath = t.terrainData != null ? AssetDatabase.GetAssetPath(t.terrainData) : string.Empty;
            if (t.terrainData != null && !existingPath.StartsWith(outU6Dir, StringComparison.Ordinal))
            {
                if (tc != null && tc.terrainData != t.terrainData)
                {
                    tc.terrainData = t.terrainData;
                    EditorUtility.SetDirty(tc);
                }
                continue;
            }

            Vector3 tPos = t.transform.position;
            string rawFileName = ResolveRawVillageCopyFileName(tPos);
            string rawDiskPath = Path.Combine(Directory.GetCurrentDirectory(), rawV26Dir, rawFileName);
            string u6AssetPath = $"{outU6Dir}/{Path.GetFileNameWithoutExtension(rawFileName)}_U6.asset";

            if (AssetDatabase.LoadAssetAtPath<TerrainData>(u6AssetPath) != null)
            {
                AssetDatabase.DeleteAsset(u6AssetPath);
            }

            // Construct a brand-new TerrainData (NOT Object.Instantiate, which copies stale PhysX heightfield cache!)
            TerrainData u6Data = new TerrainData
            {
                heightmapResolution = refData.heightmapResolution,
                size = refData.size,
                alphamapResolution = refData.alphamapResolution,
                baseMapResolution = refData.baseMapResolution,
                terrainLayers = refData.terrainLayers,
                detailPrototypes = refData.detailPrototypes,
                treePrototypes = refData.treePrototypes,
                wavingGrassStrength = refData.wavingGrassStrength,
                wavingGrassSpeed = refData.wavingGrassSpeed,
                wavingGrassAmount = refData.wavingGrassAmount,
                wavingGrassTint = refData.wavingGrassTint
            };
            u6Data.SetDetailResolution(refData.detailResolution, refData.detailResolutionPerPatch);

            if (File.Exists(rawDiskPath) && TryExtractHeightmap129(File.ReadAllBytes(rawDiskPath), out float[,] heights))
            {
                u6Data.SetHeights(0, 0, heights);
            }
            if (refData.alphamapLayers > 0)
            {
                u6Data.SetAlphamaps(0, 0, refData.GetAlphamaps(0, 0, refData.alphamapWidth, refData.alphamapHeight));
            }
            u6Data.treeInstances = refData.treeInstances;
            for (int dl = 0; dl < refData.detailPrototypes.Length; dl++)
            {
                u6Data.SetDetailLayer(0, 0, dl, refData.GetDetailLayer(0, 0, refData.detailWidth, refData.detailHeight, dl));
            }

            FilterTreesAndGrassForTile(u6Data, tPos, clearCenters);
            u6Data.SyncHeightmap();
            AssetDatabase.CreateAsset(u6Data, u6AssetPath);

            t.terrainData = u6Data;
            if (tc != null)
            {
                tc.terrainData = null;
                tc.enabled = false;
                tc.terrainData = u6Data;
                tc.enabled = true;
            }
            t.Flush();
            EditorUtility.SetDirty(t);
            if (tc != null) EditorUtility.SetDirty(tc);
            fixedCount++;
        }

        AssetDatabase.SaveAssets();
        return fixedCount;
    }

    private static string ResolveRawVillageCopyFileName(Vector3 tPos)
    {
        int rx = Mathf.RoundToInt(tPos.x);
        int rz = Mathf.RoundToInt(tPos.z);
        if (rx == 0 && Mathf.Abs(tPos.z - 26.9f) < 2f)
        {
            return "Terrain_VillageCopy.asset";
        }
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Terrain_({0:F1}, 0.0, {1:F1})_VillageCopy.asset", (float)rx, rz > 100 ? 126.9f : (rz > 0 ? 26.9f : -73.1f));
    }

    private static bool TryExtractHeightmap129(byte[] bytes, out float[,] heights)
    {
        const int res = 129;
        const int count = res * res;
        heights = new float[res, res];
        if (bytes == null || bytes.Length < count * 2 + 4) return false;

        byte b0 = (byte)(count & 0xFF);
        byte b1 = (byte)((count >> 8) & 0xFF);
        byte b2 = (byte)((count >> 16) & 0xFF);
        byte b3 = (byte)((count >> 24) & 0xFF);

        int maxSearch = bytes.Length - (4 + count * 2);
        for (int pos = 0; pos <= maxSearch; pos++)
        {
            if (bytes[pos] != b0 || bytes[pos + 1] != b1 || bytes[pos + 2] != b2 || bytes[pos + 3] != b3) continue;

            bool plausible = true;
            int nonZero = 0;
            for (int k = 0; k < 32; k++)
            {
                short v = BitConverter.ToInt16(bytes, pos + 4 + k * 2);
                if (v < 0 || v > 8000) { plausible = false; break; }
                if (v > 0) nonZero++;
            }
            if (!plausible) continue;

            int dataStart = pos + 4;
            for (int z = 0; z < res; z++)
            {
                int rowOff = dataStart + z * res * 2;
                for (int x = 0; x < res; x++)
                {
                    short raw = BitConverter.ToInt16(bytes, rowOff + x * 2);
                    if (raw < 0) { plausible = false; break; }
                    heights[z, x] = Mathf.Clamp01(raw / 32766f);
                    if (raw > 0) nonZero++;
                }
                if (!plausible) break;
            }
            if (plausible && nonZero > 100) return true;
        }
        return false;
    }

    private static void FilterTreesAndGrassForTile(TerrainData data, Vector3 tPos, List<Vector2> clearCenters)
    {
        Vector3 tSize = data.size;
        TreeInstance[] trees = data.treeInstances;
        var kept = new List<TreeInstance>(trees.Length);
        for (int i = 0; i < trees.Length; i++)
        {
            TreeInstance tr = trees[i];
            float wx = tPos.x + tr.position.x * tSize.x;
            float wz = tPos.z + tr.position.z * tSize.z;
            float newH = data.GetInterpolatedHeight(tr.position.x, tr.position.z);
            if (newH < 2.85f) continue;

            Vector2 wp = new Vector2(wx, wz);
            bool insideVillage = false;
            for (int c = 0; c < clearCenters.Count; c++)
            {
                if (Vector2.Distance(wp, clearCenters[c]) <= 24f)
                {
                    insideVillage = true;
                    break;
                }
            }
            if (insideVillage) continue;

            tr.position = new Vector3(tr.position.x, newH / tSize.y, tr.position.z);
            kept.Add(tr);
        }
        data.SetTreeInstances(kept.ToArray(), false);

        int dW = data.detailWidth;
        int dH = data.detailHeight;
        int layers = data.detailPrototypes.Length;
        for (int l = 0; l < layers; l++)
        {
            int[,] map = data.GetDetailLayer(0, 0, dW, dH, l);
            bool changed = false;
            for (int z = 0; z < dH; z++)
            {
                float nz = (z + 0.5f) / dH;
                float wz = tPos.z + nz * tSize.z;
                for (int x = 0; x < dW; x++)
                {
                    if (map[z, x] == 0) continue;
                    float nx = (x + 0.5f) / dW;
                    float wx = tPos.x + nx * tSize.x;
                    float h = data.GetInterpolatedHeight(nx, nz);
                    bool clear = h < 2.8f;
                    if (!clear)
                    {
                        Vector2 wp = new Vector2(wx, wz);
                        for (int c = 0; c < clearCenters.Count; c++)
                        {
                            if (Vector2.Distance(wp, clearCenters[c]) <= 22.5f)
                            {
                                clear = true;
                                break;
                            }
                        }
                    }
                    if (clear)
                    {
                        map[z, x] = 0;
                        changed = true;
                    }
                }
            }
            if (changed) data.SetDetailLayer(0, 0, l, map);
        }
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
