using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// Menjalankan Unity Editor GUI secara live dalam Play Mode (tombol Play biru aktif,
/// Hierarchy, Inspector, Console, dan Game View berjalan langsung) lalu mengambil
/// screenshot asli jendela Unity Editor via macOS screencapture untuk membuktikan
/// seluruh perubahan revisi tim.
/// </summary>
[InitializeOnLoad]
public static class EASLiveEditorProofRunner
{
    private const string FlagFilePath = "Temp/eas_live_editor_proof.flag";
    private const string DoneFilePath = "Temp/eas_live_editor_proof.done";
    private const string MainScenePath = "Assets/Scenes/PolytopeGameEnvironment.unity";
    private const string DefaultOutputDir = "/Users/rasyaaudreabramantyawijaya/.gemini/antigravity/brain/962fab5f-2257-4f9c-aff0-5626606e54a0/screenshots";

    private static bool _driverSpawned;

    static EASLiveEditorProofRunner()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    [MenuItem("Tools/Project EAS/7. Capture Live Unity Editor Play Mode Proof Screenshots")]
    public static void StartLiveProof()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Directory.CreateDirectory("Temp");
        Directory.CreateDirectory(DefaultOutputDir);
        if (File.Exists(DoneFilePath)) File.Delete(DoneFilePath);
        File.WriteAllText(FlagFilePath, DefaultOutputDir);

        Scene active = SceneManager.GetActiveScene();
        if (active.path != MainScenePath)
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        // Pastikan Game View tidak di-maximize sehingga Hierarchy + Inspector + Play button + Game View terlihat semua
        EnsureGameViewVisibleAndUnmaximized();

        Debug.Log("[EAS Live Proof] Entering LIVE Unity Editor Play Mode...");
        EditorApplication.isPlaying = true;
    }

    private static void EnsureGameViewVisibleAndUnmaximized()
    {
        try
        {
            Type gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            if (gvType != null)
            {
                EditorWindow gv = EditorWindow.GetWindow(gvType);
                if (gv != null)
                {
                    gv.maximized = false;
                    gv.Focus();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EAS Live Proof] Could not configure GameView: " + ex.Message);
        }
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

        GameObject go = new GameObject("__EAS_Live_Editor_Proof_Driver__");
        UnityEngine.Object.DontDestroyOnLoad(go);
        EASLiveEditorProofDriver driver = go.AddComponent<EASLiveEditorProofDriver>();
        driver.Begin(outDir, FlagFilePath, DoneFilePath);
    }
}

public class EASLiveEditorProofDriver : MonoBehaviour
{
    private string _outputDir;
    private string _flagPath;
    private string _donePath;

    public void Begin(string outputDir, string flagPath, string donePath)
    {
        _outputDir = outputDir;
        _flagPath = flagPath;
        _donePath = donePath;
        StartCoroutine(RunRoutine());
    }

    private IEnumerator RunRoutine()
    {
        string status = "FAILED";
        IEnumerator inner = RunLiveProofSteps();
        while (true)
        {
            bool hasMore;
            try
            {
                hasMore = inner.MoveNext();
            }
            catch (Exception ex)
            {
                Debug.LogError("[EAS Live Proof] FAILED: " + ex);
                status = "ERROR: " + ex.Message;
                break;
            }
            if (!hasMore)
            {
                status = "OK";
                break;
            }
            yield return inner.Current;
        }

        // Biarkan Unity Editor TETAP TERBUKA & siap dimainkan langsung oleh pengguna di Home Village!
        Time.timeScale = 1f;
        if (ThirdPersonPlayerController.Instance != null)
        {
            ThirdPersonPlayerController.Instance.ClearSimulatedMoveInput();
        }
        if (GameUIManager.Instance != null)
        {
            GameUIManager.Instance.SetPauseMenuOpen(false);
        }
        if (DayNightCycleManager.Instance != null)
        {
            DayNightCycleManager.Instance.autoCycle = true;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (File.Exists(_flagPath)) File.Delete(_flagPath);
        if (!string.IsNullOrEmpty(_donePath)) File.WriteAllText(_donePath, status);
        Debug.Log("[EAS Live Proof] Selesai! Unity Editor tetap terbuka dalam Play Mode siap dicoba.");
        Destroy(gameObject);
    }

    private IEnumerator RunLiveProofSteps()
    {
        Directory.CreateDirectory(_outputDir);
        Time.timeScale = 1f;
        Application.runInBackground = true;
        ShaderUtil.allowAsyncCompilation = false;

        // Tunggu inisialisasi scene & shader selesai
        for (int i = 0; i < 40; i++) yield return null;
        while (ShaderUtil.anythingCompiling) yield return null;

        if (DayNightCycleManager.Instance != null)
        {
            DayNightCycleManager.Instance.autoCycle = false;
            DayNightCycleManager.Instance.SetPhase(DayNightCycleManager.TimePhase.Day);
        }

        ThirdPersonPlayerController player = ThirdPersonPlayerController.Instance;
        ThirdPersonCamera tpCam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        CharacterAudioController audio = CharacterAudioController.Instance;
        GameUIManager ui = GameUIManager.Instance;

        if (player == null || tpCam == null || audio == null || ui == null)
        {
            throw new InvalidOperationException("Core gameplay singletons missing in Play Mode!");
        }

        // Bebaskan cursor agar jendela Unity Editor tetap bersih dan tidak mengunci kursor macOS
        tpCam.SetCursorLock(false);
        SetGameView16x9AndUnmaximized();
        ActivateUnityMacWindow();

        // =====================================================================
        // BUKTI 1: Unity Editor Play Mode — On-Foot Speed + Palomino Horse + Inspector Player (Speed & 22 Audio SFX)
        // =====================================================================
        VillageBuildRecord rec = FindFirstObjectByType<VillageBuildRecord>();
        Vector3 plazaCenter = rec != null ? rec.villageCenter : player.transform.position;
        float plazaY = SampleSafeGroundY(plazaCenter);

        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            VillageNPCController npc = VillageNPCController.AllNpcs[i];
            if (npc == null) continue;
            float d = Vector2.Distance(new Vector2(npc.transform.position.x, npc.transform.position.z), new Vector2(plazaCenter.x + 3.2f, plazaCenter.z + 2.5f));
            if (d < 5.5f)
            {
                WarpAgentSafely(npc.GetComponent<NavMeshAgent>(), npc.transform, new Vector3(plazaCenter.x - 5.5f - (i * 0.9f), plazaY, plazaCenter.z + 3.5f), Quaternion.Euler(0f, 135f, 0f));
            }
        }

        HorseMountController nearHorse = HorseMountController.FindNearestAvailableHorse(plazaCenter, 40f);
        Vector3 horsePlazaPos = new Vector3(plazaCenter.x + 4.4f, plazaY, plazaCenter.z + 3.6f);
        horsePlazaPos.y = SampleSafeGroundY(horsePlazaPos);
        if (nearHorse != null)
        {
            nearHorse.transform.SetPositionAndRotation(horsePlazaPos, Quaternion.Euler(0f, -125f, 0f));
        }

        Vector3 playerPlazaPos = new Vector3(plazaCenter.x + 2.0f, plazaY, plazaCenter.z + 1.5f);
        TeleportPlayerSafely(player, playerPlazaPos, Quaternion.LookRotation((horsePlazaPos - playerPlazaPos).normalized, Vector3.up));
        if (player.activeAnimator != null)
        {
            player.activeAnimator.Play("Locomotion", 0, 0f);
            player.activeAnimator.SetFloat("Speed", 0f);
            player.activeAnimator.Update(0f);
        }

        // Pilih Player di Hierarchy & ekspansi ThirdPersonPlayerController di Inspector (collapse legacy PT_PlayerMovement)
        SelectForInspector(
            player.gameObject,
            collapseComponents: new Type[] { typeof(Transform), typeof(CharacterController) },
            expandComponents: new Type[] { typeof(ThirdPersonPlayerController), typeof(CharacterAudioController) },
            collapseByTypeName: new[] { "PT_PlayerMovement" });

        tpCam.distance = 4.6f;
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y - 12f, 14f);
        tpCam.SetCursorLock(false);

        yield return WaitEditorFramesAndRepaint(25);
        ui.RefreshAll(snapBars: true);
        yield return WaitEditorFramesAndRepaint(10);

        Debug.Log($"[EAS Live Proof 1] PLAY MODE ACTIVE | Walk={player.walkSpeed}m/s Sprint={player.sprintSpeed}m/s HorseGallop={player.horseGallopSpeed}m/s | SFX Loaded={audio.LoadedClipCount}/22");
        CaptureUnityWindowMac(Path.Combine(_outputDir, "unity_live_01_editor_play_onfoot_player_inspector.png"));

        // =====================================================================
        // BUKTI 2: Unity Editor Play Mode — Mounted Horse Gallop (14.5 m/s) + Inspector HorseMountController
        // =====================================================================
        player.ToggleMountOrSummonHorse();
        yield return null;

        FindOpenMeadowRunway(plazaCenter, out Vector3 meadowStart, out Vector3 meadowDir);
        TeleportPlayerSafely(player, meadowStart, Quaternion.LookRotation(meadowDir, Vector3.up));
        if (player.ActiveHorse != null)
        {
            player.ActiveHorse.UpdateMountedPose(player.transform.position, player.transform.eulerAngles.y, 0f, 0f, false);
            SelectForInspector(player.ActiveHorse.gameObject, collapseComponents: new Type[] { typeof(Transform), typeof(CapsuleCollider) }, expandComponents: new Type[] { typeof(HorseMountController), typeof(Animator) });
        }

        float meadowYaw = Quaternion.LookRotation(meadowDir, Vector3.up).eulerAngles.y;
        tpCam.SetOrbitAngles(meadowYaw, 13f);
        tpCam.SetCursorLock(false);
        yield return WaitEditorFramesAndRepaint(6);

        player.SetSimulatedMoveInput(new Vector2(0f, 1f), sprint: true);
        yield return new WaitForSeconds(0.55f);

        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e != null && Vector3.Distance(e.transform.position, player.transform.position) < 20f)
            {
                WarpAgentSafely(e.GetComponent<NavMeshAgent>(), e.transform, player.transform.position - meadowDir * 28f, Quaternion.identity);
            }
        }

        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 56f, 13f);
        tpCam.SetCursorLock(false);
        yield return WaitEditorFramesAndRepaint(12);
        ui.RefreshAll(snapBars: false);
        yield return WaitEditorFramesAndRepaint(6);

        Debug.Log($"[EAS Live Proof 2] MOUNTED GALLOP | Speed={player.CurrentPlanarSpeed:F2}m/s | Horse='{player.ActiveHorse?.horseName}' | SFX Played={audio.LastPlayedCount}");
        CaptureUnityWindowMac(Path.Combine(_outputDir, "unity_live_02_editor_play_horse_gallop.png"));

        player.ClearSimulatedMoveInput();
        player.DismountHorse();
        yield return WaitEditorFramesAndRepaint(6);

        // =====================================================================
        // BUKTI 3: Unity Editor Play Mode — Sword Combat + Health Bars (Enemy/Ally/Player) + Inspector WorldHealthBar
        // =====================================================================
        if (nearHorse != null) nearHorse.transform.position = horsePlazaPos;

        VillageNPCController ally = null;
        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            if (VillageNPCController.AllNpcs[i] != null)
            {
                ally = VillageNPCController.AllNpcs[i];
                break;
            }
        }
        if (ally != null && !ally.IsRecruited) ally.Recruit();

        Vector3 arenaCenter = meadowStart + meadowDir * 6.0f;
        arenaCenter.y = SampleSafeGroundY(arenaCenter);
        Vector3 fightFwd = meadowDir;
        Vector3 fightRight = Vector3.Cross(Vector3.up, fightFwd).normalized;

        EnemyAIController scoutEnemy = PickEnemyByArchetype(EnemyAIController.EnemyArchetype.ImpScout);
        EnemyAIController bruteEnemy = PickEnemyByArchetype(EnemyAIController.EnemyArchetype.PuglinBrute);
        if (scoutEnemy == null) scoutEnemy = bruteEnemy;

        TeleportPlayerSafely(player, arenaCenter, Quaternion.LookRotation(fightFwd, Vector3.up));
        Vector3 scoutPos = arenaCenter + fightFwd * 2.85f - fightRight * 0.65f;
        if (scoutEnemy != null)
        {
            WarpAgentSafely(scoutEnemy.GetComponent<NavMeshAgent>(), scoutEnemy.transform, scoutPos, Quaternion.LookRotation(-fightFwd, Vector3.up));
            SelectForInspector(scoutEnemy.gameObject, collapseComponents: new Type[] { typeof(Transform), typeof(NavMeshAgent) }, expandComponents: new Type[] { typeof(EnemyAIController), typeof(WorldHealthBar) });
        }
        if (bruteEnemy != null && bruteEnemy != scoutEnemy)
        {
            WarpAgentSafely(bruteEnemy.GetComponent<NavMeshAgent>(), bruteEnemy.transform, arenaCenter + fightFwd * 4.85f + fightRight * 2.35f, Quaternion.LookRotation(-fightFwd, Vector3.up));
        }
        if (ally != null)
        {
            Vector3 allyPos = arenaCenter + fightFwd * 2.20f - fightRight * 2.65f;
            WarpAgentSafely(ally.GetComponent<NavMeshAgent>(), ally.transform, allyPos, Quaternion.LookRotation((scoutPos - allyPos).normalized, Vector3.up));
        }

        tpCam.distance = 6.0f;
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 16f, 15f);
        tpCam.SetCursorLock(false);
        yield return WaitEditorFramesAndRepaint(10);

        ui.RefreshAll(snapBars: true);
        yield return null;

        player.TakeDamage(38f, ElementType.None, scoutPos, isPlayerAttack: false);
        if (ally != null) ally.TakeDamage(30f, ElementType.None, scoutPos, isPlayerAttack: false);
        if (bruteEnemy != null && bruteEnemy != scoutEnemy) bruteEnemy.TakeDamage(36f, ElementType.Hydro, arenaCenter, isPlayerAttack: true);

        player.TriggerPrimaryAttack();
        yield return new WaitForSeconds(0.22f);
        yield return new WaitForSeconds(0.36f);
        player.TriggerHeavyAttack();
        yield return new WaitForSeconds(0.09f);

        // Tampilkan tab Console agar log verifikasi audio & combat terlihat langsung, dan tampilkan CharacterAudioController (22 SFX) di Inspector!
        FocusConsoleWindow();
        SelectForInspector(
            player.gameObject,
            collapseComponents: new Type[] { typeof(Transform), typeof(CharacterController), typeof(ThirdPersonPlayerController) },
            expandComponents: new Type[] { typeof(CharacterAudioController) },
            collapseByTypeName: new[] { "PT_PlayerMovement" });

        tpCam.SetOrbitAngles(player.transform.eulerAngles.y + 18f, 16f);
        tpCam.SetCursorLock(false);
        ui.RefreshAll(snapBars: false);
        yield return WaitEditorFramesAndRepaint(10);

        Debug.Log($"[EAS Live Proof 3] SWORD COMBAT & HEALTH BARS | PlayerHP={player.CurrentHp:F0}/{player.maxHp:F0} | EnemyHP={scoutEnemy?.CurrentHp:F0}/{scoutEnemy?.maxHp:F0} | SFX Loaded={audio.LoadedClipCount}/22 | SFX Played={audio.LastPlayedCount} (Last={audio.LastPlayedName})");
        yield return WaitEditorFramesAndRepaint(4);
        CaptureUnityWindowMac(Path.Combine(_outputDir, "unity_live_03_editor_play_combat_healthbars.png"));

        // =====================================================================
        // BUKTI 4: Unity Editor Play Mode — GameUIManager Pause/Audio Modal + EAS Telemetry
        // =====================================================================
        yield return new WaitForSeconds(0.15f);
        if (DDAManager.Instance != null) DDAManager.Instance.showDdaHud = true;
        SelectForInspector(ui.gameObject, collapseComponents: new Type[] { typeof(Transform) }, expandComponents: new Type[] { typeof(GameUIManager), typeof(DDAManager), typeof(GameLoopManager) });

        ui.SetPauseMenuOpen(true);
        ui.RefreshAll(snapBars: false);
        yield return WaitEditorFramesAndRepaint(16);

        Debug.Log($"[EAS Live Proof 4] PAUSE UI & AUDIO SETTINGS | IsPaused={GameUIManager.IsPaused} | SFX Clips={audio.LoadedClipCount}/22 | Total Played={audio.LastPlayedCount}");
        CaptureUnityWindowMac(Path.Combine(_outputDir, "unity_live_04_editor_play_ui_pause_menu.png"));

        ui.SetPauseMenuOpen(false);

        // Kembalikan pemain ke Home Village plaza dekat kuda Palomino agar pengguna bisa langsung tes main!
        TeleportPlayerSafely(player, playerPlazaPos, Quaternion.LookRotation((horsePlazaPos - playerPlazaPos).normalized, Vector3.up));
        if (nearHorse != null) nearHorse.transform.SetPositionAndRotation(horsePlazaPos, Quaternion.Euler(0f, -125f, 0f));
        tpCam.distance = 4.6f;
        tpCam.SetOrbitAngles(player.transform.eulerAngles.y - 10f, 14f);
        SelectForInspector(player.gameObject, new Type[] { typeof(Transform), typeof(CharacterController) }, new Type[] { typeof(ThirdPersonPlayerController), typeof(CharacterAudioController) }, new[] { "PT_PlayerMovement" });

        Debug.Log("[EAS Live Proof] ALL 4 LIVE UNITY EDITOR PLAY MODE SCREENSHOTS CAPTURED SUCCESSFULLY!");
    }

    private static IEnumerator WaitEditorFramesAndRepaint(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            InternalEditorUtility.RepaintAllViews();
            yield return null;
        }
    }

    private static void SelectForInspector(GameObject go, Type[] collapseComponents, Type[] expandComponents, string[] collapseByTypeName = null)
    {
        if (go == null) return;
        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);

        if (collapseComponents != null)
        {
            for (int i = 0; i < collapseComponents.Length; i++)
            {
                Component c = go.GetComponent(collapseComponents[i]);
                if (c != null) InternalEditorUtility.SetIsInspectorExpanded(c, false);
            }
        }
        if (collapseByTypeName != null)
        {
            Component[] all = go.GetComponents<Component>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                string tn = all[i].GetType().Name;
                for (int j = 0; j < collapseByTypeName.Length; j++)
                {
                    if (string.Equals(tn, collapseByTypeName[j], StringComparison.Ordinal))
                    {
                        InternalEditorUtility.SetIsInspectorExpanded(all[i], false);
                    }
                }
            }
        }
        if (expandComponents != null)
        {
            for (int i = 0; i < expandComponents.Length; i++)
            {
                Component c = go.GetComponent(expandComponents[i]);
                if (c != null) InternalEditorUtility.SetIsInspectorExpanded(c, true);
            }
        }
        InternalEditorUtility.RepaintAllViews();
    }

    private static void FocusConsoleWindow()
    {
        try
        {
            Type cwType = typeof(Editor).Assembly.GetType("UnityEditor.ConsoleWindow");
            if (cwType != null)
            {
                EditorWindow cw = EditorWindow.GetWindow(cwType, false, "Console", false);
                if (cw != null) cw.ShowTab();
            }
        }
        catch { }
    }

    private static void SetGameView16x9AndUnmaximized()
    {
        try
        {
            Type gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            if (gvType == null) return;
            EditorWindow gv = EditorWindow.GetWindow(gvType);
            if (gv == null) return;
            gv.maximized = false;

            // 1. Gunakan Free Aspect (index 0) agar seluruh Game View + 4 sudut RPG HUD tampil penuh 100% tanpa crop!
            PropertyInfo sizeProp = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (sizeProp != null && sizeProp.CanWrite)
            {
                sizeProp.SetValue(gv, 0);
            }

            // 2. Pastikan Play Mode berjalan meski jendela tidak fokus (Play Unfocused = 1)
            Type pmvType = typeof(Editor).Assembly.GetType("UnityEditor.PlayModeView");
            if (pmvType != null)
            {
                PropertyInfo enterProp = pmvType.GetProperty("enterPlayModeBehavior", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (enterProp != null && enterProp.CanWrite)
                {
                    enterProp.SetValue(gv, Enum.ToObject(enterProp.PropertyType, 1)); // PlayUnfocused
                }
            }

            // 3. Reset zoom scale dari 3.2x kembali ke 1.0x (fit to pane)
            MethodInfo snapZoom = gvType.GetMethod("SnapZoom", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (snapZoom != null)
            {
                ParameterInfo[] ps = snapZoom.GetParameters();
                if (ps.Length == 1) snapZoom.Invoke(gv, new object[] { 1.0f });
                else if (ps.Length == 0) snapZoom.Invoke(gv, null);
            }
            FieldInfo zoomField = gvType.GetField("m_ZoomArea", BindingFlags.Instance | BindingFlags.NonPublic);
            if (zoomField != null)
            {
                object za = zoomField.GetValue(gv);
                if (za != null)
                {
                    MethodInfo resetM = za.GetType().GetMethod("SetShownHRangeInsideMargins", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    FieldInfo scaleField = za.GetType().GetField("m_Scale", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (scaleField != null) scaleField.SetValue(za, Vector2.one);
                }
            }

            gv.Focus();
            gv.Repaint();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EAS Live Proof] GameView setup note: " + ex.Message);
        }
    }

    private static void ActivateUnityMacWindow()
    {
        try
        {
            int pid = Process.GetCurrentProcess().Id;
            string script = $"tell application \"System Events\" to set frontmost of first process whose unix id is {pid} to true";
            var psi = new ProcessStartInfo("/usr/bin/osascript", $"-e '{script}'")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process p = Process.Start(psi))
            {
                p?.WaitForExit(3000);
            }
        }
        catch { }
    }

    private static void CaptureUnityWindowMac(string outputPath)
    {
        ActivateUnityMacWindow();
        InternalEditorUtility.RepaintAllViews();

        int pid = Process.GetCurrentProcess().Id;
        string swiftCode =
            "import CoreGraphics; " +
            "let pid = Int(CommandLine.arguments[1])!; " +
            "let list = CGWindowListCopyWindowInfo(.optionOnScreenOnly, kCGNullWindowID) as? [[String: Any]] ?? []; " +
            "var bestId = 0; var bestArea = 0.0; " +
            "for w in list { " +
            "  if (w[\"kCGWindowOwnerPID\"] as? Int) == pid, (w[\"kCGWindowLayer\"] as? Int ?? 1) == 0, let b = w[\"kCGWindowBounds\"] as? [String: Double] { " +
            "    let area = (b[\"Width\"] ?? 0) * (b[\"Height\"] ?? 0); " +
            "    if area > bestArea { bestArea = area; bestId = (w[\"kCGWindowNumber\"] as? Int) ?? 0 } " +
            "  } " +
            "}; print(bestId)";

        string wid = "0";
        var findPsi = new ProcessStartInfo("/usr/bin/swift", $"-e \"{swiftCode.Replace("\"", "\\\"")}\" {pid}")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using (Process fp = Process.Start(findPsi))
        {
            if (fp != null)
            {
                wid = fp.StandardOutput.ReadToEnd().Trim();
                fp.WaitForExit(8000);
            }
        }

        string capArgs = (!string.IsNullOrEmpty(wid) && wid != "0")
            ? $"-x -o -l {wid} \"{outputPath}\""
            : $"-x \"{outputPath}\"";

        var capPsi = new ProcessStartInfo("/usr/sbin/screencapture", capArgs)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using (Process cp = Process.Start(capPsi))
        {
            cp?.WaitForExit(8000);
        }

        Debug.Log($"[EAS Live Proof] Captured Unity Editor window (pid={pid}, wid={wid}) -> {outputPath}");
    }

    private static void TeleportPlayerSafely(ThirdPersonPlayerController player, Vector3 xzTarget, Quaternion rot)
    {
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

    private static void FindOpenMeadowRunway(Vector3 origin, out Vector3 bestStart, out Vector3 bestDir)
    {
        bestStart = new Vector3(138.70f, SampleSafeGroundY(new Vector3(138.70f, 0f, 50.86f)), 50.86f);
        bestDir = new Vector3(-1f, 0f, 0f);
        float bestScore = -99999f;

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

                        for (int step = -2; step <= 4; step++)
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
                                if ((treeWorldPositions[k] - pt2).sqrMagnitude < 7.8f * 7.8f) nearbyTerrainTrees++;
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
                                if (col.gameObject.name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                nearbyObstacles++;
                            }
                        }

                        if (!valid) continue;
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
}
