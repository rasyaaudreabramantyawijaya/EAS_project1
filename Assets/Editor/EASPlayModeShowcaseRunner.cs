using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Automated PlayMode verifier & razor-sharp 1920x1080 screenshot showcase generator untuk revisi tim Project EAS:
/// 1. On-Foot Slowed Speed (3.8 / 6.2 m/s) + Golden Palomino Horse in Home Village + Action-RPG uGUI HUD
/// 2. Mounted Horse Riding & Gallop Animation (14.5 m/s, metarig|Run + Mounted_Ride pose) across sunlit meadow
/// 3. Sword Combat Animations + 22 SFX Audio Verification + Enemy/Ally World-Space Health Bars + Player HUD Trail
/// 4. Pause / SFX Volume / Controls Modal + EAS Live Telemetry UI.
/// </summary>
[InitializeOnLoad]
public static class EASPlayModeShowcaseRunner
{
    private const string FlagFilePath = "Temp/eas_playmode_showcase.flag";
    private const string MainScenePath = "Assets/Scenes/PolytopeGameEnvironment.unity";
    private const string DefaultOutputDir = "/Users/rasyaaudreabramantyawijaya/.gemini/antigravity/brain/962fab5f-2257-4f9c-aff0-5626606e54a0/screenshots";

    private static bool _driverSpawned;

    static EASPlayModeShowcaseRunner()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    [MenuItem("Tools/Project EAS/6. Run Automated PlayMode Verification & Capture Screenshots")]
    public static void StartShowcase()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Directory.CreateDirectory("Temp");
        Directory.CreateDirectory(DefaultOutputDir);
        File.WriteAllText(FlagFilePath, DefaultOutputDir);

        Scene active = SceneManager.GetActiveScene();
        if (active.path != MainScenePath)
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        Debug.Log("[EAS Showcase] Entering PlayMode for automated verification & 1080p screenshot capture...");
        EditorApplication.isPlaying = true;
    }

    private static void OnEditorUpdate()
    {
        if (!File.Exists(FlagFilePath)) return;
        if (!EditorApplication.isPlaying) return;
        if (_driverSpawned) return;

        _driverSpawned = true;
        ShaderUtil.allowAsyncCompilation = false;
        string outDir = File.ReadAllText(FlagFilePath).Trim();
        if (string.IsNullOrEmpty(outDir)) outDir = DefaultOutputDir;

        GameObject go = new GameObject("__EAS_Showcase_Runtime_Driver__");
        UnityEngine.Object.DontDestroyOnLoad(go);
        EASShowcaseDriverBehaviour driver = go.AddComponent<EASShowcaseDriverBehaviour>();
        driver.Begin(outDir, FlagFilePath);
    }
}

public class EASShowcaseDriverBehaviour : MonoBehaviour
{
    private string _outputDir;
    private string _flagPath;

    public void Begin(string outputDir, string flagPath)
    {
        _outputDir = outputDir;
        _flagPath = flagPath;
        StartCoroutine(RunRoutine());
    }

    private IEnumerator RunRoutine()
    {
        int exitCode = 1;
        IEnumerator inner = RunShowcaseSteps();
        while (true)
        {
            bool hasMore;
            try
            {
                hasMore = inner.MoveNext();
            }
            catch (Exception ex)
            {
                Debug.LogError("[EAS Showcase] FAILED with exception: " + ex);
                exitCode = 1;
                break;
            }

            if (!hasMore)
            {
                exitCode = 0;
                break;
            }
            yield return inner.Current;
        }

        Time.timeScale = 1f;
        if (File.Exists(_flagPath)) File.Delete(_flagPath);
        int codeToExit = exitCode;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.Exit(codeToExit);
            }
        };
        EditorApplication.isPlaying = false;
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(codeToExit);
        }
    }

    private IEnumerator RunShowcaseSteps()
    {
        Directory.CreateDirectory(_outputDir);
        Time.timeScale = 1f;
        ShaderUtil.allowAsyncCompilation = false;

        // Wait for Awake/Start, NavMesh, PCG, NPCs, Horses, UI, and synchronous URP shader compilation
        for (int i = 0; i < 35; i++) yield return null;
        while (ShaderUtil.anythingCompiling) yield return null;

        if (DayNightCycleManager.Instance != null)
        {
            DayNightCycleManager.Instance.autoCycle = false;
            DayNightCycleManager.Instance.SetPhase(DayNightCycleManager.TimePhase.Day);
        }

        // Warmup render pass so all visible URP Lit & Terrain shader variants compile synchronously before Shot 1
        if (Camera.main != null)
        {
            Camera.main.Render();
            while (ShaderUtil.anythingCompiling) yield return null;
        }
        for (int i = 0; i < 10; i++) yield return null;

        ThirdPersonPlayerController player = ThirdPersonPlayerController.Instance;
        ThirdPersonCamera tpCam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        CharacterAudioController audio = CharacterAudioController.Instance;
        GameUIManager ui = GameUIManager.Instance;

        AssertCond(player != null, "ThirdPersonPlayerController.Instance must exist");
        AssertCond(tpCam != null, "ThirdPersonCamera on Main Camera must exist");
        AssertCond(audio != null, "CharacterAudioController.Instance must exist");
        AssertCond(ui != null, "GameUIManager.Instance must exist");
        AssertCond(audio.LoadedClipCount == 22, $"Expected 22 SFX clips loaded, got {audio.LoadedClipCount}");
        AssertCond(Mathf.Abs(player.walkSpeed - 3.8f) < 0.05f, $"Expected walkSpeed=3.8, got {player.walkSpeed}");
        AssertCond(Mathf.Abs(player.sprintSpeed - 6.2f) < 0.05f, $"Expected sprintSpeed=6.2, got {player.sprintSpeed}");
        AssertCond(Mathf.Abs(player.horseGallopSpeed - 14.5f) < 0.05f, $"Expected horseGallopSpeed=14.5, got {player.horseGallopSpeed}");
        AssertCond(HorseMountController.AllHorses.Count >= 2, $"Expected >=2 horses in scene, got {HorseMountController.AllHorses.Count}");

        // =================================================================
        // SHOT 1: On-Foot Slowed Speed + Palomino Horse in Home Village + RPG HUD
        // =================================================================
        int validTerrainCount = 0;
        foreach (Terrain tr in Terrain.activeTerrains) if (tr != null && tr.terrainData != null) validTerrainCount++;
        Debug.Log($"[EAS Verify 0] Active Valid Terrains={validTerrainCount}/{Terrain.activeTerrains.Length}, PlayerStartPos={player.transform.position}");
        AssertCond(validTerrainCount >= 9, $"Expected all 9 terrains loaded, got {validTerrainCount}");

        VillageBuildRecord rec = FindFirstObjectByType<VillageBuildRecord>();
        Vector3 plazaCenter = rec != null ? rec.villageCenter : player.transform.position;
        TeleportPlayerSafely(player, plazaCenter + new Vector3(-2.5f, 0f, -3.0f), Quaternion.identity);
        for (int i = 0; i < 6; i++) yield return null;

        // Walk using frame-accurate loop (~36 frames at 60fps equivalent) so footsteps & speed are 100% deterministic in batchmode
        player.SetSimulatedMoveInput(new Vector2(0f, 1f), sprint: false);
        float walkedElapsed = 0f;
        int safetyFrames = 0;
        while (walkedElapsed < 0.75f && safetyFrames < 180)
        {
            yield return null;
            walkedElapsed += Time.deltaTime;
            safetyFrames++;
        }
        float measuredWalkSpeed = player.CurrentPlanarSpeed;
        int footstepsPlayed = audio.LastPlayedCount;
        player.ClearSimulatedMoveInput();

        Debug.Log($"[EAS Verify 1] On-Foot Walk Speed={measuredWalkSpeed:F2} m/s (target 3.80), Sprint Cap={player.sprintSpeed:F2} m/s, WalkElapsed={walkedElapsed:F2}s ({safetyFrames} frames), PlayerPos={player.transform.position}, Footstep SFX Count={footstepsPlayed}");
        AssertCond(measuredWalkSpeed > 3.0f && measuredWalkSpeed < 4.2f, $"Walk speed out of range: {measuredWalkSpeed}");
        AssertCond(footstepsPlayed >= 1, "Footstep audio should trigger while walking");

        HorseMountController nearHorse = HorseMountController.FindNearestAvailableHorse(plazaCenter, 40f);
        AssertCond(nearHorse != null, "Nearest horse in Home Village must exist");

        // Frame Player & Golden Palomino Horse right in the sunny Home Village plaza away from foreground NPC labels
        float plazaY = SampleSafeGroundY(plazaCenter);

        // Temporarily nudge nearby plaza NPCs >= 5.5m away from shot 1 camera foreground so TextMesh doesn't photobomb the horse
        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            VillageNPCController npc = VillageNPCController.AllNpcs[i];
            if (npc == null) continue;
            float d = Vector2.Distance(new Vector2(npc.transform.position.x, npc.transform.position.z), new Vector2(plazaCenter.x + 3.2f, plazaCenter.z + 2.5f));
            if (d < 5.5f)
            {
                Vector3 shifted = new Vector3(plazaCenter.x - 5.5f - (i * 0.9f), plazaY, plazaCenter.z + 3.5f);
                WarpAgentSafely(npc.GetComponent<NavMeshAgent>(), npc.transform, shifted, Quaternion.Euler(0f, 135f, 0f));
            }
        }

        Vector3 horsePlazaPos = new Vector3(plazaCenter.x + 4.4f, plazaY, plazaCenter.z + 3.6f);
        horsePlazaPos.y = SampleSafeGroundY(horsePlazaPos);
        // With +Z = head forward, +65 deg shows Palomino horse in clean 3/4 side-front profile facing right-forward
        nearHorse.transform.SetPositionAndRotation(horsePlazaPos, Quaternion.Euler(0f, 125f, 0f));

        Vector3 playerPlazaPos = new Vector3(plazaCenter.x + 2.0f, plazaY, plazaCenter.z + 1.5f);
        TeleportPlayerSafely(player, playerPlazaPos, Quaternion.LookRotation((horsePlazaPos - playerPlazaPos).normalized, Vector3.up));
        if (player.activeAnimator != null)
        {
            player.activeAnimator.Play("Locomotion", 0, 0f);
            player.activeAnimator.SetFloat("Speed", 0f);
            player.activeAnimator.Update(0f);
        }

        tpCam.distance = 4.5f;
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y - 12f, 14f);
        tpCam.SnapPivotToTarget();
        for (int i = 0; i < 14; i++) yield return null;
        while (ShaderUtil.anythingCompiling) yield return null;
        ui.RefreshAll(snapBars: true);
        yield return null;

        string shot1 = Path.Combine(_outputDir, "01_onfoot_hud_and_horse.png");
        Capture1080pWithHud(shot1);
        Debug.Log("[EAS Screenshot 1] Saved: " + shot1);

        // =================================================================
        // SHOT 2: Mounted Horse Gallop (Forward +Z Verified!) + Mounted Combat & VFX
        // =================================================================
        int preMountSfx = audio.LastPlayedCount;
        player.ToggleMountOrSummonHorse();
        yield return null;
        AssertCond(player.IsMounted && player.ActiveHorse != null, "Player should be mounted after ToggleMountOrSummonHorse");
        AssertCond(audio.LastPlayedCount > preMountSfx, "Mount SFX should play when mounting horse");

        // Verify horse orientation mathematically: head MUST be ahead of tail along horse.transform.forward!
        Transform horseHeadTf = FindChildRecursive(player.ActiveHorse.transform, "head");
        Transform horseTailTf = FindChildRecursive(player.ActiveHorse.transform, "tail.005_end") ?? FindChildRecursive(player.ActiveHorse.transform, "tail.001");
        AssertCond(horseHeadTf != null && horseTailTf != null, "Horse head and tail bones must exist");
        float headAhead = Vector3.Dot(horseHeadTf.position - horseTailTf.position, player.ActiveHorse.transform.forward);
        Transform riderVisualTf = player.pyroVisual != null && player.pyroVisual.activeSelf ? player.pyroVisual.transform : player.transform;
        float riderAligned = Vector3.Dot(riderVisualTf.forward, player.ActiveHorse.transform.forward);
        Debug.Log($"[EAS Orientation Check] HeadAheadOfTail={headAhead:F3}m (>1.5 expected), RiderAlignedWithHorse={riderAligned:F3} (>0.9 expected)");
        AssertCond(headAhead > 1.5f, $"Horse is still backwards! headAhead={headAhead:F3}");
        AssertCond(riderAligned > 0.9f, $"Rider is not facing horse forward! riderAligned={riderAligned:F3}");

        // Find a wide, flat, sunny open meadow runway well above water level with zero trees blocking camera!
        FindOpenMeadowRunway(plazaCenter, out Vector3 meadowStart, out Vector3 meadowDir);
        TeleportPlayerSafely(player, meadowStart, Quaternion.LookRotation(meadowDir, Vector3.up));
        player.ActiveHorse.UpdateMountedPose(player.transform.position, player.transform.eulerAngles.y, 0f, 0f, false);

        float meadowYaw = Quaternion.LookRotation(meadowDir, Vector3.up).eulerAngles.y;
        tpCam.SetOrbitAngles(meadowYaw, 13f);
        tpCam.SnapPivotToTarget();
        for (int i = 0; i < 4; i++) yield return null;

        // Place an enemy slightly ahead-right of the gallop path to demonstrate Mounted Cavalry Slash + Mounted Elemental Shot!
        EnemyAIController mountedTarget = PickEnemyByArchetype(EnemyAIController.EnemyArchetype.ImpScout);
        if (mountedTarget != null)
        {
            Vector3 mRight = Vector3.Cross(Vector3.up, meadowDir).normalized;
            Vector3 targetSpot = meadowStart + meadowDir * 11.2f + mRight * 2.1f;
            WarpAgentSafely(mountedTarget.GetComponent<NavMeshAgent>(), mountedTarget.transform, targetSpot, Quaternion.LookRotation(-meadowDir, Vector3.up));
        }

        // Gallop forward across the sunlit meadow at 14.5 m/s!
        player.SetSimulatedMoveInput(new Vector2(0f, 1f), sprint: true);
        yield return new WaitForSeconds(0.45f);

        float gallopSpeed = player.CurrentPlanarSpeed;
        Animator horseAnim = player.ActiveHorse.horseAnimator;
        string horseClipName = GetDominantClipName(horseAnim);
        string riderClipName = GetDominantClipName(player.activeAnimator);
        Transform pelvisTf = FindChildRecursive(player.pyroVisual != null ? player.pyroVisual.transform : player.transform, "pelvis");
        float horseBaseY = player.ActiveHorse.transform.position.y;
        float seatWorldY = player.ActiveHorse.RiderSeat.position.y;
        float pelvisWorldY = pelvisTf != null ? pelvisTf.position.y : -1f;

        // Fire Mounted Cavalry Slash & Mounted Elemental Bolt while still mounted & galloping!
        player.TriggerPrimaryAttack();
        yield return new WaitForSeconds(0.08f);
        player.TriggerMountedRangedAttack();
        yield return new WaitForSeconds(0.06f);
        AssertCond(player.IsMounted, "Player must remain mounted when attacking on horseback");
        string riderBaseClipAfterAttack = GetDominantClipName(player.activeAnimator);

        float horseGroundY = SampleSafeGroundY(player.ActiveHorse.transform.position);
        Debug.Log($"[EAS Verify 2] Mounted Gallop Speed={gallopSpeed:F2} m/s (target 14.50), HorseClip={horseClipName}, RiderBaseClip={riderClipName}->{riderBaseClipAfterAttack}, " +
                  $"HorseY={horseBaseY:F2} (GroundY={horseGroundY:F2}), SeatY={seatWorldY:F2}, PelvisY={pelvisWorldY:F2} (aboveGround={(pelvisWorldY - horseBaseY):F2}m), TotalSFX={audio.LastPlayedCount}");
        AssertCond(gallopSpeed > 13.0f, $"Expected gallop speed ~14.5 m/s, got {gallopSpeed}");
        AssertCond(Mathf.Abs(horseBaseY - horseGroundY) < 0.35f, $"Horse hooves must rest on terrain surface (HorseY={horseBaseY:F2}, GroundY={horseGroundY:F2})");
        AssertCond(riderBaseClipAfterAttack.Contains("Driving"), $"Rider legs must stay in seated Driving_Loop on Base Layer during mounted attack, got {riderBaseClipAfterAttack}");

        // Clear any extra stray enemies except mountedTarget so scene stays clean
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e != null && e != mountedTarget && Vector3.Distance(e.transform.position, player.transform.position) < 20f)
            {
                WarpAgentSafely(e.GetComponent<NavMeshAgent>(), e.transform, player.transform.position - meadowDir * 28f, Quaternion.identity);
            }
        }
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 42f, 13f);
        tpCam.SnapPivotToTarget();
        for (int i = 0; i < 3; i++) yield return null;
        ui.RefreshAll(snapBars: false);

        string shot2 = Path.Combine(_outputDir, "02_mounted_horse_gallop.png");
        Capture1080pWithHud(shot2);
        Debug.Log("[EAS Screenshot 2] Saved: " + shot2);

        player.ClearSimulatedMoveInput();
        player.DismountHorse();
        for (int i = 0; i < 6; i++) yield return null;
        AssertCond(!player.IsMounted, "Player should dismount cleanly");

        // =================================================================
        // SHOT 3: Sword Combat + SFX + Enemy & Ally World Health Bars + HUD Trail
        // =================================================================
        // Park horse safely out of combat shot
        nearHorse.transform.position = horsePlazaPos;

        // Recruit 1 villager companion to showcase Ally emerald WorldHealthBar + Companion HUD
        VillageNPCController ally = null;
        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            if (VillageNPCController.AllNpcs[i] != null)
            {
                ally = VillageNPCController.AllNpcs[i];
                break;
            }
        }
        if (ally != null && !ally.IsRecruited)
        {
            ally.Recruit();
        }

        // Stage combat in the open sunlit meadow clearing (zero tree trunks blocking camera!)
        Vector3 arenaCenter = meadowStart + meadowDir * 6.0f;
        arenaCenter.y = SampleSafeGroundY(arenaCenter);

        EnemyAIController scoutEnemy = null;
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e != null && !e.IsDead && e != mountedTarget && e.archetype == EnemyAIController.EnemyArchetype.ImpScout)
            {
                scoutEnemy = e;
                break;
            }
        }
        if (scoutEnemy == null) scoutEnemy = PickEnemyByArchetype(EnemyAIController.EnemyArchetype.ImpScout);
        EnemyAIController bruteEnemy = PickEnemyByArchetype(EnemyAIController.EnemyArchetype.PuglinBrute);
        if (scoutEnemy == null) scoutEnemy = bruteEnemy;

        AssertCond(scoutEnemy != null, "Must have an active EnemyAIController for combat showcase");

        Vector3 fightFwd = meadowDir;
        Vector3 fightRight = Vector3.Cross(Vector3.up, fightFwd).normalized;

        Vector3 fighterPos = arenaCenter;
        TeleportPlayerSafely(player, fighterPos, Quaternion.LookRotation(fightFwd, Vector3.up));

        // Primary target ImpScout 2.8m in front-left (eye-level WorldHealthBar clearly visible below top-center HUD!)
        Vector3 scoutPos = arenaCenter + fightFwd * 2.85f - fightRight * 0.65f;
        WarpAgentSafely(scoutEnemy.GetComponent<NavMeshAgent>(), scoutEnemy.transform, scoutPos, Quaternion.LookRotation(-fightFwd, Vector3.up));

        // Secondary PuglinBrute 4.8m front-right so 2 enemy WorldHealthBars are cleanly separated in frame!
        if (bruteEnemy != null && bruteEnemy != scoutEnemy)
        {
            Vector3 brutePos = arenaCenter + fightFwd * 4.85f + fightRight * 2.35f;
            WarpAgentSafely(bruteEnemy.GetComponent<NavMeshAgent>(), bruteEnemy.transform, brutePos, Quaternion.LookRotation(-fightFwd, Vector3.up));
        }

        // Recruited Ally 2.8m to the left-flank so Ally emerald WorldHealthBar doesn't block the Ranger or ImpScout!
        if (ally != null)
        {
            Vector3 allyPos = arenaCenter + fightFwd * 2.20f - fightRight * 2.65f;
            WarpAgentSafely(ally.GetComponent<NavMeshAgent>(), ally.transform, allyPos, Quaternion.LookRotation((scoutPos - allyPos).normalized, Vector3.up));
        }

        tpCam.distance = 6.0f;
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 16f, 15f);
        tpCam.SnapPivotToTarget();
        for (int i = 0; i < 8; i++) yield return null;

        // Snap full HP first, then deal damage to Player, Ally, and Brute so ALL health bars display delayed golden damage trails!
        ui.RefreshAll(snapBars: true);
        yield return null;

        player.TakeDamage(38f, ElementType.None, scoutPos, isPlayerAttack: false);
        if (ally != null)
        {
            ally.TakeDamage(30f, ElementType.None, scoutPos, isPlayerAttack: false);
        }
        if (bruteEnemy != null && bruteEnemy != scoutEnemy)
        {
            bruteEnemy.TakeDamage(36f, ElementType.Hydro, fighterPos, isPlayerAttack: true);
        }

        // Execute Sword Attack 1 on ImpScout (plays swing + hit flesh SFX, applies Pyro aura, updates WorldHealthBar + Top-Center Target Bar)
        int preCombatSfx = audio.LastPlayedCount;
        player.TriggerPrimaryAttack();
        yield return new WaitForSeconds(0.22f);

        AssertCond(scoutEnemy.CurrentHp < scoutEnemy.maxHp, $"Enemy should take sword damage (HP={scoutEnemy.CurrentHp}/{scoutEnemy.maxHp})");
        AssertCond(scoutEnemy.HealthBar != null && scoutEnemy.HealthBar.IsVisible, "Enemy WorldHealthBar must be active and visible");
        AssertCond(audio.LastPlayedCount >= preCombatSfx + 2, "Sword swing + sword hit SFX must fire during attack");

        // Trigger Heavy Dash-Slash (Q) and capture mid-slash pose with glowing Pyro slash arc + shockwave ring!
        yield return new WaitForSeconds(0.36f);
        player.TriggerHeavyAttack();
        yield return new WaitForSeconds(0.09f);
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 18f, 16f);
        tpCam.SnapPivotToTarget();
        yield return null;
        ui.RefreshAll(snapBars: false);

        Debug.Log($"[EAS Verify 3] Combat Verified -> PlayerHP={player.CurrentHp:F0}/{player.maxHp:F0} (Y={player.transform.position.y:F2}), " +
                  $"Enemy='{scoutEnemy.DisplayTitle}' HP={scoutEnemy.CurrentHp:F0}/{scoutEnemy.maxHp:F0}, " +
                  $"AllyRecruited={(ally != null && ally.IsRecruited)}, TotalSFXPlayed={audio.LastPlayedCount} (Last='{audio.LastPlayedName}')");

        string shot3 = Path.Combine(_outputDir, "03_sword_combat_and_healthbars.png");
        Capture1080pWithHud(shot3);
        Debug.Log("[EAS Screenshot 3] Saved: " + shot3);

        // =================================================================
        // SHOT 4: Pause / SFX Volume / Controls Modal & EAS Live Telemetry
        // =================================================================
        yield return new WaitForSeconds(0.18f);
        // Re-verify player is grounded on meadow before opening Pause modal
        Vector3 safePausePos = player.transform.position;
        safePausePos.y = Mathf.Max(safePausePos.y, SampleSafeGroundY(safePausePos));
        TeleportPlayerSafely(player, safePausePos, player.transform.rotation);
        for (int i = 0; i < 3; i++) yield return null;

        if (DDAManager.Instance != null) DDAManager.Instance.showDdaHud = true;
        ui.SetPauseMenuOpen(true);
        ui.RefreshAll(snapBars: false);
        yield return null;

        AssertCond(GameUIManager.IsPaused, "GameUIManager.IsPaused should be true when pause modal is open");
        string shot4 = Path.Combine(_outputDir, "04_pause_and_telemetry_ui.png");
        Capture1080pWithHud(shot4);
        Debug.Log("[EAS Screenshot 4] Saved: " + shot4);

        ui.SetPauseMenuOpen(false);
        Debug.Log("[EAS Showcase] ALL PLAYMODE ASSERTIONS & 4 SCREENSHOTS SUCCEEDED!");
    }

    private static void TeleportPlayerSafely(ThirdPersonPlayerController player, Vector3 xzTarget, Quaternion rot)
    {
        player.ClearWeaponTrails();
        float groundY = SampleSafeGroundY(xzTarget);
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(new Vector3(xzTarget.x, groundY + 0.14f, xzTarget.z), rot);
        if (cc != null) cc.enabled = true;
    }

    private static void WarpAgentSafely(NavMeshAgent agent, Transform tf, Vector3 xzTarget, Quaternion rot)
    {
        Vector3 grounded = new Vector3(xzTarget.x, SampleSafeGroundY(xzTarget), xzTarget.z);
        if (agent != null && agent.enabled && NavMesh.SamplePosition(grounded, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
            agent.ResetPath();
        }
        else
        {
            tf.position = grounded;
        }
        tf.rotation = rot;
    }

    private static float SampleSafeGroundY(Vector3 pos)
    {
        float terrainY = pos.y;
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position;
            Vector3 sz = t.terrainData.size;
            if (pos.x >= tp.x && pos.x <= tp.x + sz.x && pos.z >= tp.z && pos.z <= tp.z + sz.z)
            {
                terrainY = t.SampleHeight(pos) + tp.y;
                break;
            }
        }

        // Also check solid floor slabs (e.g., Home Village cobblestone deck above terrain)
        float slabY = terrainY;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(pos.x, terrainY + 12f, pos.z), Vector3.down, 24f, ~LayerMask.GetMask("Ignore Raycast"), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<ThirdPersonPlayerController>() != null) continue;
            if (c.GetComponentInParent<HorseMountController>() != null) continue;
            if (c.GetComponentInParent<VillageNPCController>() != null) continue;
            if (c.GetComponentInParent<EnemyAIController>() != null) continue;
            string n = c.gameObject.name;
            if (c is TerrainCollider || n.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Plaza", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (hits[i].point.y > slabY && hits[i].point.y < terrainY + 4.5f)
                {
                    slabY = hits[i].point.y;
                }
            }
        }

        return slabY;
    }

    /// <summary>
    /// Searches around Home Village (26m..75m radius) for a flat, dry, 100% TREE-FREE (including Terrain TreeInstances!) 18m green meadow runway.
    /// </summary>
    private static void FindOpenMeadowRunway(Vector3 origin, out Vector3 bestStart, out Vector3 bestDir)
    {
        bestStart = new Vector3(origin.x + 32f, SampleSafeGroundY(origin + new Vector3(32f, 0f, 18f)), origin.z + 18f);
        bestDir = Vector3.forward;
        float bestScore = -99999f;

        // Pre-collect all world-space Terrain TreeInstance positions so camera & horse runway are 100% free of pine trunks!
        var treeWorldPositions = new List<Vector2>(2048);
        Terrain[] terrains = Terrain.activeTerrains;
        for (int t = 0; t < terrains.Length; t++)
        {
            Terrain tr = terrains[t];
            if (tr == null || tr.terrainData == null) continue;
            Vector3 tp = tr.transform.position;
            Vector3 ts = tr.terrainData.size;
            TreeInstance[] instances = tr.terrainData.treeInstances;
            for (int k = 0; k < instances.Length; k++)
            {
                treeWorldPositions.Add(new Vector2(tp.x + instances[k].position.x * ts.x, tp.z + instances[k].position.z * ts.z));
            }
        }

        float[] radii = { 7f, 11f, 15f, 19f, 28f };
        // Search around both Home Village plateau and Enemy Menhir plateaus for a dead-flat, trimmed-grass scenic lawn
        var searchOrigins = new List<Vector3> { origin };
        string[] menhirNames = { "Territory_Capture_Menhir_1", "Territory_Capture_Menhir_2", "Territory_Capture_Menhir_3" };
        for (int m = 0; m < menhirNames.Length; m++)
        {
            GameObject mg = GameObject.Find(menhirNames[m]);
            if (mg != null) searchOrigins.Add(mg.transform.position);
        }

        for (int o = 0; o < searchOrigins.Count; o++)
        {
            Vector3 center = searchOrigins[o];
            for (int r = 0; r < radii.Length; r++)
            {
                for (int a = 0; a < 24; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 24f);
                    Vector3 candStart = new Vector3(center.x + Mathf.Cos(ang) * radii[r], 0f, center.z + Mathf.Sin(ang) * radii[r]);
                    float y0 = SampleSafeGroundY(candStart);
                    if (y0 < 3.8f) continue;

                    candStart.y = y0;
                    if (!NavMesh.SamplePosition(candStart, out _, 3.0f, NavMesh.AllAreas)) continue;

                    for (int d = 0; d < 8; d++)
                    {
                        float dang = d * (Mathf.PI * 2f / 8f);
                        Vector3 dir = new Vector3(Mathf.Cos(dang), 0f, Mathf.Sin(dang));

                        bool valid = true;
                        float maxHeightDiff = 0f;
                        int nearbyObstacles = 0;
                        int nearbyTerrainTrees = 0;
                        bool allInsideTrimmedZone = true;

                        for (int step = -2; step <= 4; step++) // -6m (behind camera) to +12m ahead
                        {
                            Vector3 pt = new Vector3(candStart.x + dir.x * (step * 3.0f), 0f, candStart.z + dir.z * (step * 3.0f));
                            float yPt = SampleSafeGroundY(pt);
                            if (yPt < 3.8f) { valid = false; break; }
                            maxHeightDiff = Mathf.Max(maxHeightDiff, Mathf.Abs(yPt - y0));
                            if (maxHeightDiff > 0.32f) { valid = false; break; }

                            if (Vector2.Distance(new Vector2(pt.x, pt.z), new Vector2(center.x, center.z)) > 21.5f)
                            {
                                allInsideTrimmedZone = false;
                            }

                            Vector2 pt2 = new Vector2(pt.x, pt.z);
                            for (int k = 0; k < treeWorldPositions.Count; k++)
                            {
                                if ((treeWorldPositions[k] - pt2).sqrMagnitude < 7.8f * 7.8f)
                                {
                                    nearbyTerrainTrees++;
                                }
                            }

                            Collider[] cols = Physics.OverlapSphere(new Vector3(pt.x, yPt + 1.4f, pt.z), 4.6f, ~0, QueryTriggerInteraction.Ignore);
                            for (int c = 0; c < cols.Length; c++)
                            {
                                Collider col = cols[c];
                                if (col == null || col is TerrainCollider) continue;
                                if (col.GetComponentInParent<EnemyAIController>() != null) continue;
                                if (col.GetComponentInParent<VillageNPCController>() != null) continue;
                                if (col.GetComponentInParent<HorseMountController>() != null) continue;
                                if (col.GetComponentInParent<ThirdPersonPlayerController>() != null) continue;
                                if (col.GetComponentInParent<PickupItem>() != null) continue;
                                string cn = col.gameObject.name;
                                if (cn.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                nearbyObstacles++;
                            }
                        }

                        if (!valid) continue;
                        // Strongly prefer chords that stay 100% inside the trimmed-grass flat plateau (zero waist-high grass!)
                        float trimmedBonus = allInsideTrimmedZone ? 250f : 0f;
                        float score = 500f + trimmedBonus + y0 * 4f - nearbyTerrainTrees * 80f - nearbyObstacles * 90f - maxHeightDiff * 180f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestStart = new Vector3(candStart.x, y0, candStart.z);
                            bestDir = dir;
                        }
                    }
                }
            }
        }

        Debug.Log($"[EAS Meadow] Selected tree-free sunlit meadow runway at {bestStart} dir={bestDir} (score={bestScore:F1}, totalWorldTrees={treeWorldPositions.Count})");
    }

    private static EnemyAIController PickEnemyByArchetype(EnemyAIController.EnemyArchetype arch)
    {
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e != null && !e.IsDead && e.archetype == arch) return e;
        }
        return null;
    }

    private static string GetDominantClipName(Animator anim)
    {
        if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return "none";
        AnimatorClipInfo[] infos = anim.GetCurrentAnimatorClipInfo(0);
        if (infos == null || infos.Length == 0) return "empty";
        AnimatorClipInfo best = infos[0];
        for (int i = 1; i < infos.Length; i++)
        {
            if (infos[i].weight > best.weight) best = infos[i];
        }
        return best.clip != null ? best.clip.name : "null";
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindChildRecursive(root.GetChild(i), targetName);
            if (f != null) return f;
        }
        return null;
    }

    private static void AssertCond(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Assertion Failed: " + message);
    }

    /// <summary>
    /// Two-pass 1920x1080 capture:
    /// Pass 1: Full URP 3D world + ACES/Bloom/Vignette post-processing + World-Space Health Bars (4x MSAA).
    /// Pass 2: Dedicated Orthographic UI Camera (no post-processing, 1:1 pixel sharpness) for Screen-Space uGUI HUD.
    /// Premultiplied-alpha composited into crisp 1080p PNG.
    /// </summary>
    private static void Capture1080pWithHud(string outputPath)
    {
        const int width = 1920;
        const int height = 1080;
        const int uiLayer = 5; // Built-in "UI" layer

        Camera cam = Camera.main;
        if (cam == null) throw new InvalidOperationException("Camera.main is null during screenshot capture");

        Canvas hudCanvas = GameUIManager.Instance != null ? GameUIManager.Instance.RootCanvas : null;

        RenderTexture rtWorld = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rtWorld.antiAliasing = 4;
        rtWorld.Create();

        RenderTexture rtUi = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rtUi.antiAliasing = 1;
        rtUi.Create();

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture prevCamTarget = cam.targetTexture;

        RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
        Camera prevWorldCam = null;
        float prevPlaneDist = 1f;
        bool prevPixelPerfect = false;
        var prevLayers = new List<(GameObject go, int layer)>();
        GameObject uiCamGo = null;

        try
        {
            // Pass 1: Render 3D URP World + PostProcessing + World-Space Health Bars (hide HUD overlay canvas)
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);

            cam.targetTexture = rtWorld;
            cam.Render();
            cam.targetTexture = prevCamTarget;

            Texture2D texWorld = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            RenderTexture.active = rtWorld;
            texWorld.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texWorld.Apply();

            // Pass 2: Render Screen-Space uGUI HUD via clean Orthographic UI Camera without Bloom/ACES blur
            if (hudCanvas != null)
            {
                hudCanvas.gameObject.SetActive(true);
                RecordAndSetLayerRecursive(hudCanvas.gameObject, uiLayer, prevLayers);

                uiCamGo = new GameObject("__EAS_Temp_Ortho_UICam__");
                uiCamGo.transform.position = new Vector3(0f, 5000f, 0f);
                uiCamGo.transform.rotation = Quaternion.identity;

                Camera uiCam = uiCamGo.AddComponent<Camera>();
                uiCam.orthographic = true;
                uiCam.orthographicSize = 5.4f;
                uiCam.nearClipPlane = 0.1f;
                uiCam.farClipPlane = 20f;
                uiCam.clearFlags = CameraClearFlags.SolidColor;
                uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                uiCam.cullingMask = 1 << uiLayer;
                uiCam.allowMSAA = false;
                uiCam.targetTexture = rtUi;

                UniversalAdditionalCameraData uiCamData = uiCam.GetUniversalAdditionalCameraData();
                if (uiCamData != null)
                {
                    uiCamData.renderPostProcessing = false;
                    uiCamData.antialiasing = AntialiasingMode.None;
                    uiCamData.renderShadows = false;
                }

                prevMode = hudCanvas.renderMode;
                prevWorldCam = hudCanvas.worldCamera;
                prevPlaneDist = hudCanvas.planeDistance;
                prevPixelPerfect = hudCanvas.pixelPerfect;

                hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                hudCanvas.worldCamera = uiCam;
                hudCanvas.planeDistance = 2.0f;
                hudCanvas.pixelPerfect = true;
                Canvas.ForceUpdateCanvases();

                uiCam.Render();

                Texture2D texUi = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
                RenderTexture.active = rtUi;
                texUi.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texUi.Apply();

                // Premultiplied-alpha composite UI over World
                Color32[] worldPx = texWorld.GetPixels32();
                Color32[] uiPx = texUi.GetPixels32();
                for (int i = 0; i < worldPx.Length; i++)
                {
                    Color32 u = uiPx[i];
                    if (u.a == 0) continue;
                    Color32 w = worldPx[i];
                    int invA = 255 - u.a;
                    int r = u.r + (w.r * invA + 127) / 255;
                    int g = u.g + (w.g * invA + 127) / 255;
                    int b = u.b + (w.b * invA + 127) / 255;
                    worldPx[i] = new Color32(
                        (byte)(r > 255 ? 255 : r),
                        (byte)(g > 255 ? 255 : g),
                        (byte)(b > 255 ? 255 : b),
                        255);
                }
                texWorld.SetPixels32(worldPx);
                texWorld.Apply();
                UnityEngine.Object.DestroyImmediate(texUi);
            }

            byte[] png = texWorld.EncodeToPNG();
            File.WriteAllBytes(outputPath, png);
            UnityEngine.Object.DestroyImmediate(texWorld);
        }
        finally
        {
            cam.targetTexture = prevCamTarget;
            RenderTexture.active = prevActive;

            if (hudCanvas != null)
            {
                hudCanvas.gameObject.SetActive(true);
                hudCanvas.renderMode = prevMode;
                hudCanvas.worldCamera = prevWorldCam;
                hudCanvas.planeDistance = prevPlaneDist;
                hudCanvas.pixelPerfect = prevPixelPerfect;
                for (int i = 0; i < prevLayers.Count; i++)
                {
                    if (prevLayers[i].go != null) prevLayers[i].go.layer = prevLayers[i].layer;
                }
                Canvas.ForceUpdateCanvases();
            }

            if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);

            rtWorld.Release();
            rtUi.Release();
            UnityEngine.Object.DestroyImmediate(rtWorld);
            UnityEngine.Object.DestroyImmediate(rtUi);
        }
    }

    private static void RecordAndSetLayerRecursive(GameObject root, int newLayer, List<(GameObject go, int layer)> saved)
    {
        if (root == null) return;
        saved.Add((root, root.layer));
        root.layer = newLayer;
        Transform tf = root.transform;
        for (int i = 0; i < tf.childCount; i++)
        {
            RecordAndSetLayerRecursive(tf.GetChild(i).gameObject, newLayer, saved);
        }
    }
}
