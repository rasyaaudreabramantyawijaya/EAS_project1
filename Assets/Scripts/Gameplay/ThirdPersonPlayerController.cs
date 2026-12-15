using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Kontroler Third-Person Action RPG:
/// Gerak relatif kamera (kecepatan jalan/lari kaki diperlambat agar proporsional),
/// Sistem Naik Kuda (F: Mount/Dismount/Summon Steed untuk lari jauh lebih cepat),
/// Dodge/Dash (i-frame), 4-Hit Sword Combo, Heavy Dash-Slash (Q), Party Swap (1/2),
/// dan integrasi penuh CharacterAudioController.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonPlayerController : MonoBehaviour, IDamageable
{
    public static ThirdPersonPlayerController Instance { get; private set; }

    [Header("Character Party Visuals")]
    public GameObject pyroVisual;   // Karakter 1: Male Ranger (Pyro)
    public GameObject hydroVisual;  // Karakter 2: Female Ranger (Hydro)
    public Animator activeAnimator;

    [Header("On-Foot Movement (Slowed & Grounded)")]
    public float walkSpeed = 3.8f;
    public float sprintSpeed = 6.2f;
    public float jumpHeight = 2.0f;
    public float gravity = -16f;
    public float turnSmoothSpeed = 13f;

    [Header("Horse Mount Movement (Fast Travel)")]
    public float horseTrotSpeed = 9.5f;
    public float horseGallopSpeed = 14.5f;
    public float horseTurnSmoothSpeed = 7.5f;
    public float horseJumpHeight = 2.4f;
    public float horseMountRadius = 4.2f;

    [Header("Stats")]
    public float maxHp = 150f;
    public float maxStamina = 100f;
    public float maxEnergy = 100f;

    [Header("Combat & Cooldowns")]
    public float meleeDamage = 24f;
    public float meleeRange = 2.9f;
    public float attackCooldown = 0.48f;
    public float skillCooldown = 4.0f;
    public float skillDamage = 34f;
    public float burstDamage = 75f;
    public float burstCooldown = 3.2f;
    public float dashCooldown = 1.1f;
    public float dashSpeed = 15.5f;
    public float dashDuration = 0.24f;

    private CharacterController _controller;
    private ThirdPersonCamera _cam;
    private Vector3 _velocity;
    private bool _isGrounded;
    private float _airTime;
    private float _baseControllerRadius = 0.38f;

    private float _currentHp;
    private float _currentStamina;
    private float _currentEnergy;
    private int _activeCharIndex; // 0 = Pyro (Male Ranger), 1 = Hydro (Female Ranger)

    private float _attackTimer;
    public float comboWindow = 2.6f;
    private int _comboStep;
    private float _lastAttackTime = -10f;
    private float _skillTimer;
    private float _burstTimer;
    private float _dashTimer;
    private float _dashActiveRemaining;
    private Vector3 _dashDir;
    private float _lungeRemaining;
    private float _lungeSpeed;
    private Vector3 _lungeDir;
    private float _pendingHitTimer = -1f;
    private float _pendingHitDamage;
    private float _pendingHitRange;
    private float _iFrameTimer;
    private float _respawnTimer;
    private Vector3 _homeSpawnPos;

    // Horse mount state
    private HorseMountController _activeHorse;
    private float _mountToggleCooldown;
    private float _currentPlanarSpeed;
    private bool _isSprinting;
    private float _stepAudioTimer;

    // Blade trails & mounted lunge support
    private TrailRenderer _pyroTrail;
    private TrailRenderer _hydroTrail;
    private float _trailActiveTimer;
    private float _pendingHitAngleTilt;
    private bool _pendingHitWasHeavy;
    private Vector3 _pendingHitDir = Vector3.forward;

    // External test override (for automated PlayMode verification)
    private bool _hasSimulatedInput;
    private Vector2 _simulatedMove;
    private bool _simulatedSprint;

    public float CurrentHp => _currentHp;
    public float CurrentStamina => _currentStamina;
    public float CurrentEnergy => _currentEnergy;
    public float SkillCooldownRemaining => Mathf.Max(0f, _skillTimer);
    public float BurstCooldownRemaining => Mathf.Max(0f, _burstTimer);
    public float DashCooldownRemaining => Mathf.Max(0f, _dashTimer);
    public int ActiveCharacterIndex => _activeCharIndex;
    public int ComboStep => _comboStep;
    public ElementType ActiveElement => _activeCharIndex == 0 ? ElementType.Pyro : ElementType.Hydro;
    public string ActiveCharacterName => _activeCharIndex == 0 ? "Pyro Ranger" : "Hydro Ranger";
    public bool IsDead => _currentHp <= 0f;
    public bool IsMounted => _activeHorse != null && _activeHorse.IsMounted;
    public HorseMountController ActiveHorse => _activeHorse;
    public float CurrentPlanarSpeed => _currentPlanarSpeed;
    public bool IsSprinting => _isSprinting;
    public EnemyAIController LastHitEnemy { get; private set; }
    public float LastHitEnemyTime { get; private set; } = -99f;
    public Transform Transform => transform;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        _controller = GetComponent<CharacterController>();
        ClearWeaponTrails();
        if (_controller != null)
        {
            _controller.enabled = true;
            _baseControllerRadius = _controller.radius > 0.1f ? _controller.radius : 0.38f;
            if (_controller.stepOffset < 0.45f) _controller.stepOffset = 0.45f;
        }

        _velocity = Vector3.zero;
        _dashActiveRemaining = 0f;
        _lungeRemaining = 0f;
        _pendingHitTimer = -1f;
        _burstTimer = 0f;
        _respawnTimer = 0f;
        _currentHp = maxHp;
        _currentStamina = maxStamina;
        _currentEnergy = 50f;
        _homeSpawnPos = transform.position;
    }

    private void Start()
    {
        _cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        RefreshSceneTerrainColliders();
        ClampAboveTerrainSurface();
        AutoBindCharacterVisuals();
        EnsureWeaponTrails();
        SwitchCharacter(0, silent: true);
    }

    private void EnsureWeaponTrails()
    {
        if (pyroVisual != null) _pyroTrail = CombatFXHelper.EnsureBladeTrail(pyroVisual, CombatFXHelper.GetElementColor(ElementType.Pyro));
        if (hydroVisual != null) _hydroTrail = CombatFXHelper.EnsureBladeTrail(hydroVisual, CombatFXHelper.GetElementColor(ElementType.Hydro));
    }

    private static void RefreshSceneTerrainColliders()
    {
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            TerrainCollider tc = t.GetComponent<TerrainCollider>();
            if (tc != null && tc.terrainData != t.terrainData)
            {
                tc.terrainData = t.terrainData;
            }
        }
    }

    private bool ClampAboveTerrainSurface()
    {
        Vector3 pos = transform.position;
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position;
            Vector3 sz = t.terrainData.size;
            if (pos.x >= tp.x && pos.x <= tp.x + sz.x && pos.z >= tp.z && pos.z <= tp.z + sz.z)
            {
                float minGroundY = t.SampleHeight(pos) + tp.y;
                if (pos.y < minGroundY)
                {
                    bool wasEnabled = _controller != null && _controller.enabled;
                    if (wasEnabled) _controller.enabled = false;
                    pos.y = minGroundY;
                    transform.position = pos;
                    if (wasEnabled) _controller.enabled = true;
                    if (_velocity.y < 0f) _velocity.y = -2f;
                    _isGrounded = true;
                    return true;
                }
                break;
            }
        }
        return false;
    }

    private void AutoBindCharacterVisuals()
    {
        if (pyroVisual == null)
        {
            Transform t = transform.Find("Visual_Pyro_Ranger");
            if (t != null) pyroVisual = t.gameObject;
        }
        if (hydroVisual == null)
        {
            Transform t = transform.Find("Visual_Hydro_Ranger");
            if (t != null) hydroVisual = t.gameObject;
        }
        UpdateActiveAnimator();
    }

    public void SetHomeSpawn(Vector3 pos)
    {
        _homeSpawnPos = pos;
    }

    public void SetSimulatedMoveInput(Vector2 move, bool sprint)
    {
        _hasSimulatedInput = true;
        _simulatedMove = move;
        _simulatedSprint = sprint;
    }

    public void ClearSimulatedMoveInput()
    {
        _hasSimulatedInput = false;
        _simulatedMove = Vector2.zero;
        _simulatedSprint = false;
    }

    private void Update()
    {
        if (GameUIManager.IsPaused) return;

        if (IsDead)
        {
            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f) RespawnAtHome();
            return;
        }

        _attackTimer -= Time.deltaTime;
        _skillTimer -= Time.deltaTime;
        _burstTimer -= Time.deltaTime;
        _dashTimer -= Time.deltaTime;
        _iFrameTimer -= Time.deltaTime;
        _mountToggleCooldown -= Time.deltaTime;
        UpdateBladeTrailState();

        if (_pendingHitTimer >= 0f)
        {
            _pendingHitTimer -= Time.deltaTime;
            if (_pendingHitTimer <= 0f)
            {
                _pendingHitTimer = -1f;
                PerformMeleeAttack(_pendingHitDamage, _pendingHitRange, _pendingHitWasHeavy);
            }
        }

        CheckGrounded();
        ReadInputs(out float x, out float z, out bool sprint, out bool jumpDown,
            out bool attackDown, out bool dashDown, out bool mountDown, out bool burstDown,
            out bool skillShotDown, out int swapChoice);

        if (_hasSimulatedInput)
        {
            x = _simulatedMove.x;
            z = _simulatedMove.y;
            sprint = _simulatedSprint;
        }

        if (swapChoice >= 0 && swapChoice != _activeCharIndex)
        {
            SwitchCharacter(swapChoice, silent: false);
        }

        if (mountDown && _mountToggleCooldown <= 0f)
        {
            ToggleMountOrSummonHorse();
        }

        // Dash hanya saat jalan kaki (saat naik kuda: Shift = Gallop, RMB = Elemental Shot)
        if (!IsMounted && dashDown && _dashTimer <= 0f && _currentStamina >= 20f)
        {
            StartDash(x, z);
        }

        if (_dashActiveRemaining > 0f)
        {
            _dashActiveRemaining -= Time.deltaTime;
            _currentPlanarSpeed = dashSpeed;
            if (_controller != null && _controller.enabled)
                _controller.Move(_dashDir * (dashSpeed * Time.deltaTime));
        }
        else
        {
            if (_lungeRemaining > 0f)
            {
                _lungeRemaining -= Time.deltaTime;
                if (_controller != null && _controller.enabled)
                    _controller.Move(_lungeDir * (_lungeSpeed * Time.deltaTime));
            }
            HandleMovement(x, z, sprint, jumpDown);
        }

        SyncMountedVisualPose();
        UpdateLocomotionAudio();
        HandleCombat(attackDown, burstDown, skillShotDown);
    }

    private void UpdateBladeTrailState()
    {
        if (_trailActiveTimer > 0f) _trailActiveTimer -= Time.deltaTime;
        bool active = _trailActiveTimer > 0f;
        if (_pyroTrail != null)
        {
            bool shouldEmit = active && _activeCharIndex == 0;
            if (shouldEmit && !_pyroTrail.emitting) _pyroTrail.Clear();
            _pyroTrail.emitting = shouldEmit;
        }
        if (_hydroTrail != null)
        {
            bool shouldEmit = active && _activeCharIndex == 1;
            if (shouldEmit && !_hydroTrail.emitting) _hydroTrail.Clear();
            _hydroTrail.emitting = shouldEmit;
        }
    }

    public void ClearWeaponTrails()
    {
        _trailActiveTimer = 0f;
        if (_pyroTrail != null) { _pyroTrail.emitting = false; _pyroTrail.Clear(); }
        if (_hydroTrail != null) { _hydroTrail.emitting = false; _hydroTrail.Clear(); }
    }

    private void LateUpdate()
    {
        if (IsMounted) SyncMountedVisualPose();
    }

    private void CheckGrounded()
    {
        bool wasGrounded = _isGrounded;
        Vector3 feetPos = transform.position + _controller.center - Vector3.up * (_controller.height * 0.5f - _controller.radius * 0.45f);
        int mask = ~LayerMask.GetMask("Ignore Raycast");
        bool hitGround = false;
        Collider[] hits = Physics.OverlapSphere(feetPos, _controller.radius + 0.14f, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform ht = hits[i].transform;
            if (ht == transform || ht.IsChildOf(transform)) continue;
            if (_activeHorse != null && (ht == _activeHorse.transform || ht.IsChildOf(_activeHorse.transform))) continue;
            hitGround = true;
            break;
        }

        _isGrounded = _controller.isGrounded || hitGround;
        if (!_isGrounded)
        {
            _airTime += Time.deltaTime;
        }
        else
        {
            if (!wasGrounded && _airTime > 0.16f)
            {
                CharacterAudioController.Instance?.PlayLand();
                if (IsMounted && _activeHorse != null) _activeHorse.BurstHoofDust(8);
                else CombatFXHelper.SpawnDustPuff(transform.position, 6, 0.9f);
            }
            _airTime = 0f;
            if (_velocity.y < 0f) _velocity.y = -2f;
        }

        if (activeAnimator != null) SetAnimBoolSafe(activeAnimator, "IsGrounded", _isGrounded);
    }

    private void HandleMovement(float x, float z, bool sprint, bool jumpDown)
    {
        Vector3 inputDir = Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
        bool mounted = IsMounted;
        bool wantsSprint = sprint && inputDir.sqrMagnitude > 0.05f && _currentStamina > 5f;
        _isSprinting = wantsSprint;

        float drainRate = mounted ? 10f : 22f;
        float regenRate = mounted ? 22f : 18f;
        if (wantsSprint)
            _currentStamina = Mathf.Max(0f, _currentStamina - drainRate * Time.deltaTime);
        else
            _currentStamina = Mathf.Min(maxStamina, _currentStamina + regenRate * Time.deltaTime);

        float targetSpeed = mounted
            ? (wantsSprint ? horseGallopSpeed : horseTrotSpeed)
            : (wantsSprint ? sprintSpeed : walkSpeed);

        Vector3 moveWorld = Vector3.zero;
        if (inputDir.sqrMagnitude > 0.01f)
        {
            GetCameraPlanarAxes(out Vector3 fwd, out Vector3 right);
            moveWorld = (fwd * inputDir.z + right * inputDir.x).normalized;

            float turnRate = mounted ? horseTurnSmoothSpeed : turnSmoothSpeed;
            Quaternion lookRot = Quaternion.LookRotation(moveWorld, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, turnRate * Time.deltaTime);
        }

        float moveMag = inputDir.magnitude;
        _currentPlanarSpeed = moveMag > 0.05f ? targetSpeed * moveMag : 0f;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (_controller != null && _controller.enabled)
            _controller.Move(moveWorld * (_currentPlanarSpeed * dt));

        if (jumpDown && _isGrounded)
        {
            float jh = mounted ? horseJumpHeight : jumpHeight;
            _velocity.y = Mathf.Sqrt(jh * -2f * gravity);
            if (!mounted && activeAnimator != null) activeAnimator.SetTrigger("Jump");
            if (CharacterAudioController.Instance != null)
            {
                if (mounted) CharacterAudioController.Instance.PlayHorseNeigh();
                else CharacterAudioController.Instance.PlayJump();
            }
        }

        _velocity.y = Mathf.Max(_velocity.y + gravity * dt, -28f);
        if (_controller != null && _controller.enabled)
            _controller.Move(_velocity * dt);

        ClampAboveTerrainSurface();

        if (activeAnimator != null)
        {
            float animSpeed = mounted ? 0f : (moveMag * (wantsSprint ? 1.5f : 1.0f));
            activeAnimator.SetFloat("Speed", animSpeed, 0.08f, Time.deltaTime);
            SetAnimFloatSafe(activeAnimator, "VerticalVel", _velocity.y);
            SetAnimBoolSafe(activeAnimator, "IsMounted", mounted);
        }

        if (mounted && _activeHorse != null)
        {
            float horseAnim = moveMag < 0.05f ? 0f : (wantsSprint ? 1.5f : (moveMag < 0.6f ? 0.5f : 1.0f));
            _activeHorse.UpdateMountedPose(transform.position, transform.eulerAngles.y, horseAnim, _currentPlanarSpeed, wantsSprint, _isGrounded);
        }
    }

    private void SyncMountedVisualPose()
    {
        GameObject activeObj = _activeCharIndex == 0 ? pyroVisual : hydroVisual;
        if (activeObj == null) return;

        if (IsMounted && _activeHorse != null && _activeHorse.RiderSeat != null)
        {
            activeObj.transform.position = _activeHorse.RiderSeat.position;
            activeObj.transform.rotation = _activeHorse.RiderSeat.rotation;
        }
        else
        {
            activeObj.transform.localPosition = Vector3.zero;
            activeObj.transform.localRotation = Quaternion.identity;
        }
    }

    private void UpdateLocomotionAudio()
    {
        if (!_isGrounded || _dashActiveRemaining > 0f || _currentPlanarSpeed < 0.6f)
        {
            _stepAudioTimer = Mathf.Min(_stepAudioTimer, 0.08f);
            return;
        }

        _stepAudioTimer -= Time.deltaTime;
        if (_stepAudioTimer <= 0f)
        {
            if (IsMounted)
            {
                CharacterAudioController.Instance?.PlayHorseHoof(_isSprinting);
                _stepAudioTimer = _isSprinting ? 0.22f : 0.35f;
            }
            else
            {
                CharacterAudioController.Instance?.PlayFootstep(_isSprinting);
                _stepAudioTimer = _isSprinting ? 0.31f : 0.48f;
            }
        }
    }

    public void ToggleMountOrSummonHorse()
    {
        _mountToggleCooldown = 0.35f;
        if (IsMounted)
        {
            DismountHorse();
            return;
        }

        HorseMountController near = HorseMountController.FindNearestAvailableHorse(transform.position, horseMountRadius);
        if (near != null)
        {
            MountHorse(near, summoned: false);
            return;
        }

        // Whistle summon kuda terdekat di world jika pemain jauh dari desa
        HorseMountController anyHorse = HorseMountController.FindNearestAvailableHorse(transform.position, 9999f);
        if (anyHorse != null)
        {
            anyHorse.SummonTo(transform.position + transform.right * 1.1f, transform.eulerAngles.y);
            MountHorse(anyHorse, summoned: true);
        }
    }

    public void MountHorse(HorseMountController horse, bool summoned = false)
    {
        if (horse == null || IsDead) return;
        if (IsMounted) DismountHorse();

        _dashActiveRemaining = 0f;
        _lungeRemaining = 0f;
        _activeHorse = horse;
        horse.Mount(this);

        ClearWeaponTrails();
        if (_controller != null)
        {
            _controller.enabled = false;
            transform.position = horse.transform.position + Vector3.up * 0.04f;
            transform.rotation = Quaternion.Euler(0f, horse.transform.eulerAngles.y, 0f);
            _controller.radius = Mathf.Max(_baseControllerRadius, 0.50f);
            _controller.enabled = true;
        }

        SetAnimBoolSafe(activeAnimator, "IsMounted", true);
        if (activeAnimator != null && activeAnimator.runtimeAnimatorController != null)
        {
            activeAnimator.ResetTrigger("Jump");
            activeAnimator.CrossFadeInFixedTime("Mounted_Ride", 0.08f, 0);
            activeAnimator.Update(0f);
        }
        SyncMountedVisualPose();

        if (CharacterAudioController.Instance != null)
        {
            CharacterAudioController.Instance.PlayHorseMount(true);
            if (summoned) CharacterAudioController.Instance.PlayHorseNeigh();
        }

        string label = summoned ? $"SUMMONED {horse.horseName.ToUpper()}!" : $"MOUNTED {horse.horseName.ToUpper()}!";
        CombatFXHelper.SpawnFloatingText(transform.position + Vector3.up * 0.9f, label, new Color(1f, 0.85f, 0.35f), 1.05f);
    }

    public void DismountHorse()
    {
        if (!IsMounted) return;

        HorseMountController horse = _activeHorse;
        _activeHorse = null;

        Vector3 parkPos = transform.position;
        Quaternion parkRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        horse.Dismount(parkPos, parkRot);

        if (pyroVisual != null)
        {
            pyroVisual.transform.localPosition = Vector3.zero;
            pyroVisual.transform.localRotation = Quaternion.identity;
        }
        if (hydroVisual != null)
        {
            hydroVisual.transform.localPosition = Vector3.zero;
            hydroVisual.transform.localRotation = Quaternion.identity;
        }

        ClearWeaponTrails();
        SetAnimBoolSafe(activeAnimator, "IsMounted", false);
        if (activeAnimator != null && activeAnimator.runtimeAnimatorController != null)
        {
            activeAnimator.CrossFadeInFixedTime("Locomotion", 0.10f, 0);
            activeAnimator.Update(0f);
        }

        if (_controller != null)
        {
            _controller.radius = _baseControllerRadius;
            if (_controller.enabled)
                _controller.Move(-horse.transform.right * 1.15f + Vector3.up * 0.08f);
        }

        CombatFXHelper.SpawnDustPuff(transform.position, 5, 0.85f);
        CharacterAudioController.Instance?.PlayHorseMount(false);
    }

    private void GetCameraPlanarAxes(out Vector3 fwd, out Vector3 right)
    {
        Transform camTf = _cam != null ? _cam.transform : (Camera.main != null ? Camera.main.transform : null);
        if (camTf != null)
        {
            fwd = camTf.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.0001f)
            {
                fwd.Normalize();
                right = Vector3.Cross(Vector3.up, fwd).normalized;
                return;
            }
        }

        float camYaw = _cam != null ? _cam.Yaw : transform.eulerAngles.y;
        fwd = Quaternion.Euler(0f, camYaw, 0f) * Vector3.forward;
        right = Quaternion.Euler(0f, camYaw, 0f) * Vector3.right;
    }

    private void StartDash(float x, float z)
    {
        _currentStamina -= 20f;
        _dashTimer = dashCooldown;
        _dashActiveRemaining = dashDuration;
        _lungeRemaining = 0f;
        _iFrameTimer = dashDuration + 0.12f;

        Vector3 inputDir = new Vector3(x, 0f, z);
        if (inputDir.sqrMagnitude > 0.05f)
        {
            GetCameraPlanarAxes(out Vector3 fwd, out Vector3 right);
            _dashDir = (fwd * inputDir.z + right * inputDir.x).normalized;
            transform.rotation = Quaternion.LookRotation(_dashDir, Vector3.up);
        }
        else
        {
            _dashDir = transform.forward;
        }

        if (activeAnimator != null) activeAnimator.SetTrigger("Dash");
        CombatFXHelper.SpawnDustPuff(transform.position, 9, 1.25f);
        CharacterAudioController.Instance?.PlayDash();

        if (DDAManager.Instance != null && EnemyAIController.IsAnyEnemyAttackingNear(transform.position, 4.5f))
        {
            DDAManager.Instance.RecordSuccessfulDodge();
            CombatFXHelper.SpawnFloatingText(transform.position, "DODGE!", Color.cyan, 0.9f);
        }
    }

    public void TriggerPrimaryAttack()
    {
        HandleCombat(attackDown: true, burstDown: false, skillShotDown: false);
    }

    public void TriggerHeavyAttack()
    {
        HandleCombat(attackDown: false, burstDown: true, skillShotDown: false);
    }

    public void TriggerMountedRangedAttack()
    {
        HandleCombat(attackDown: false, burstDown: false, skillShotDown: true);
    }

    private void HandleCombat(bool attackDown, bool burstDown, bool skillShotDown)
    {
        Color elemColor = CombatFXHelper.GetElementColor(ActiveElement);

        // 1. Heavy Slash / Mounted Elemental Charge-Cleave (Q)
        if (burstDown && _burstTimer <= 0f && _attackTimer <= 0f && _currentStamina >= 24f)
        {
            _currentStamina -= 24f;
            _burstTimer = burstCooldown;
            _attackTimer = 0.52f;
            _trailActiveTimer = 0.34f;

            if (IsMounted)
            {
                // Mounted Charge-Cleave: kuda menerjang ke depan sambil tebasan AoE tanpa menurunkan pemain!
                _lungeDir = transform.forward;
                _lungeSpeed = 16.5f;
                _lungeRemaining = 0.24f;
                _activeHorse?.BurstHoofDust(10);

                if (activeAnimator != null) activeAnimator.SetTrigger("MountedHeavy");
                _pendingHitDir = transform.forward;
                CombatFXHelper.SpawnSlashArc(transform.position + Vector3.up * 0.55f, transform.forward, meleeRange + 1.5f, 8f, elemColor);
                CombatFXHelper.SpawnBurstRing(transform.position, meleeRange + 1.35f, elemColor, 0.38f);
                ScheduleMeleeHit(meleeDamage * 1.85f, meleeRange + 1.55f, 0.14f, isHeavy: true);
            }
            else
            {
                FaceNearestEnemyInRange(meleeRange + 2.4f);
                _lungeDir = transform.forward;
                _lungeSpeed = 9.5f;
                _lungeRemaining = 0.22f;

                if (activeAnimator != null) activeAnimator.SetTrigger("Burst");
                _pendingHitDir = transform.forward;
                CombatFXHelper.SpawnSlashArc(transform.position, transform.forward, meleeRange + 1.0f, -6f, elemColor);
                CombatFXHelper.SpawnBurstRing(transform.position, meleeRange + 0.8f, elemColor, 0.36f);
                ScheduleMeleeHit(meleeDamage * 1.75f, meleeRange + 0.95f, 0.15f, isHeavy: true);
            }

            _cam?.AddShake(0.28f);
            CharacterAudioController.Instance?.PlayHeavySlash();
            return;
        }

        // 2. Ranged Elemental Shot (RMB saat berkuda ala RDR2, atau tombol C)
        if (skillShotDown && _skillTimer <= 0f && _attackTimer <= 0f)
        {
            _skillTimer = IsMounted ? 0.65f : 1.4f;
            _attackTimer = 0.26f;

            Vector3 aimDir = GetAimBoltDirection(out Vector3 muzzlePos);
            if (!IsMounted)
            {
                Vector3 flatAim = aimDir;
                flatAim.y = 0f;
                if (flatAim.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flatAim.normalized, Vector3.up);
            }

            if (activeAnimator != null)
            {
                activeAnimator.SetTrigger(IsMounted ? "MountedShoot" : "Skill");
            }

            SpawnElementalBolt(muzzlePos, aimDir, elemColor);
            CombatFXHelper.SpawnHitImpact(muzzlePos - Vector3.up * 0.7f, elemColor, isReaction: false);
            CharacterAudioController.Instance?.PlaySwordSwing(2);
            _cam?.AddShake(0.10f);
            return;
        }

        // 3. Normal Attack (On-Foot 4-Hit Combo / Mounted Cavalry Slash)
        if (attackDown && _attackTimer <= 0f)
        {
            if (Time.time - _lastAttackTime > comboWindow) _comboStep = 0;
            _lastAttackTime = Time.time;
            _trailActiveTimer = 0.25f;

            float[] slashTilts = { 22f, -24f, 8f, -10f };
            float tilt = slashTilts[_comboStep % slashTilts.Length];
            bool reverse = (_comboStep % 2) == 1;

            if (IsMounted)
            {
                Vector3 cavalryAim = GetCavalrySlashDirection(meleeRange + 2.2f);
                _pendingHitDir = cavalryAim;

                if (activeAnimator != null)
                {
                    activeAnimator.SetInteger("ComboStep", _comboStep);
                    activeAnimator.SetTrigger("MountedAttack");
                }

                float dmgMult = _comboStep == 3 ? 1.50f : (_comboStep == 2 ? 1.25f : 1.08f);
                _attackTimer = 0.44f;
                CombatFXHelper.SpawnSlashArc(transform.position + Vector3.up * 0.55f, cavalryAim, meleeRange + 1.25f, tilt, elemColor, reverse);
                ScheduleMeleeHit(meleeDamage * dmgMult, meleeRange + 1.45f, 0.14f, isHeavy: _comboStep == 3);
            }
            else
            {
                FaceNearestEnemyInRange(meleeRange + 1.6f);
                _lungeDir = transform.forward;
                _lungeSpeed = _comboStep >= 2 ? 4.8f : 2.8f;
                _lungeRemaining = 0.12f;
                _pendingHitDir = transform.forward;

                if (activeAnimator != null)
                {
                    activeAnimator.SetInteger("ComboStep", _comboStep);
                    activeAnimator.SetTrigger("Attack");
                }

                float dmgMult = _comboStep == 3 ? 1.55f : (_comboStep == 2 ? 1.30f : (_comboStep == 1 ? 1.10f : 1.0f));
                float hitDelay = _comboStep >= 2 ? 0.17f : 0.13f;
                _attackTimer = _comboStep >= 2 ? 0.52f : 0.42f;
                float reachBonus = _comboStep >= 2 ? 0.35f : 0f;
                CombatFXHelper.SpawnSlashArc(transform.position, transform.forward, meleeRange + reachBonus, tilt, elemColor, reverse);
                ScheduleMeleeHit(meleeDamage * dmgMult, meleeRange + reachBonus, hitDelay, isHeavy: _comboStep == 3);
            }

            if (_comboStep == 3) CharacterAudioController.Instance?.PlayHeavySlash();
            else CharacterAudioController.Instance?.PlaySwordSwing(_comboStep);

            _comboStep = (_comboStep + 1) % 4;
        }
    }

    private Vector3 GetCavalrySlashDirection(float searchRadius)
    {
        EnemyAIController best = null;
        float bestDist = searchRadius;
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e == null || e.IsDead) continue;
            float d = Vector3.Distance(transform.position, e.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = e;
            }
        }
        if (best != null)
        {
            Vector3 d = best.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) return d.normalized;
        }
        GetCameraPlanarAxes(out Vector3 camFwd, out _);
        return camFwd.sqrMagnitude > 0.01f ? camFwd : transform.forward;
    }

    private Vector3 GetAimBoltDirection(out Vector3 muzzlePos)
    {
        float heightOffset = IsMounted ? 1.75f : 1.32f;
        muzzlePos = transform.position + Vector3.up * heightOffset + transform.forward * 0.55f;

        Transform camTf = _cam != null ? _cam.transform : (Camera.main != null ? Camera.main.transform : null);
        Vector3 aimDir = camTf != null ? camTf.forward : transform.forward;

        // Soft aim-assist toward enemy closest to camera crosshair within 28m (great RDR2 horseback feel!)
        EnemyAIController bestEnemy = null;
        float bestScore = 0.86f; // ~30 deg cone
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e == null || e.IsDead) continue;
            Vector3 targetPt = e.transform.position + Vector3.up * 0.95f;
            Vector3 toE = targetPt - muzzlePos;
            float dist = toE.magnitude;
            if (dist < 0.8f || dist > 28f) continue;
            float align = Vector3.Dot(aimDir.normalized, toE / dist);
            if (align > bestScore)
            {
                bestScore = align;
                bestEnemy = e;
            }
        }

        if (bestEnemy != null)
        {
            return ((bestEnemy.transform.position + Vector3.up * 0.95f) - muzzlePos).normalized;
        }

        if (camTf != null)
        {
            // Aim toward world point under center crosshair
            Ray ray = new Ray(camTf.position, camTf.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 45f, ~LayerMask.GetMask("Ignore Raycast"), QueryTriggerInteraction.Ignore))
            {
                Transform ht = hit.transform;
                if (ht != transform && !ht.IsChildOf(transform) &&
                    (_activeHorse == null || (ht != _activeHorse.transform && !ht.IsChildOf(_activeHorse.transform))))
                {
                    return (hit.point - muzzlePos).normalized;
                }
            }
            return camTf.forward.normalized;
        }

        return transform.forward;
    }

    private void SpawnElementalBolt(Vector3 spawnPos, Vector3 dir, Color elemColor)
    {
        GameObject boltGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        boltGo.name = "PlayerElementalBolt";
        boltGo.transform.position = spawnPos;
        boltGo.transform.localScale = Vector3.one * 0.28f;
        Destroy(boltGo.GetComponent<Collider>());

        ProjectileBolt bolt = boltGo.AddComponent<ProjectileBolt>();
        bolt.speed = 26f;
        bolt.lifeTime = 2.6f;
        bolt.Launch(dir, skillDamage, ActiveElement, isFromPlayer: true, tint: elemColor);
    }

    private void ScheduleMeleeHit(float damage, float range, float delay, bool isHeavy = false)
    {
        if (_pendingHitTimer >= 0f)
        {
            PerformMeleeAttack(_pendingHitDamage, _pendingHitRange, _pendingHitWasHeavy);
        }
        _pendingHitDamage = damage;
        _pendingHitRange = range;
        _pendingHitWasHeavy = isHeavy;
        _pendingHitTimer = delay;
    }

    private void FaceNearestEnemyInRange(float searchRadius)
    {
        EnemyAIController best = null;
        float bestDist = searchRadius;
        for (int i = 0; i < EnemyAIController.ActiveEnemies.Count; i++)
        {
            EnemyAIController e = EnemyAIController.ActiveEnemies[i];
            if (e == null || e.IsDead) continue;
            Vector3 toE = e.transform.position - transform.position;
            toE.y = 0f;
            float d = toE.magnitude;
            if (d < bestDist && d > 0.05f)
            {
                bestDist = d;
                best = e;
            }
        }
        if (best != null)
        {
            Vector3 dir = best.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
    }

    private void PerformMeleeAttack(float damageAmount, float rangeAmount, bool isHeavy = false)
    {
        EnemyAIController[] enemies = EnemyAIController.ActiveEnemies.ToArray();
        bool hitAny = false;
        bool triggeredReaction = false;
        Color elemColor = CombatFXHelper.GetElementColor(ActiveElement);
        Vector3 strikeFwd = _pendingHitDir.sqrMagnitude > 0.01f ? _pendingHitDir.normalized : transform.forward;
        float minDot = (IsMounted || isHeavy) ? -0.55f : -0.25f;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyAIController e = enemies[i];
            if (e == null || e.IsDead) continue;
            Vector3 toEnemy = e.transform.position - transform.position;
            toEnemy.y = 0f;
            float dist = toEnemy.magnitude;
            if (dist <= rangeAmount && (dist < 0.001f || Vector3.Dot(strikeFwd, toEnemy / dist) > minDot))
            {
                ElementType prevAura = e.ElementAura;
                bool react = prevAura != ElementType.None && prevAura != ActiveElement;
                if (react) triggeredReaction = true;

                e.TakeDamage(damageAmount, ActiveElement, transform.position, true);
                CombatFXHelper.SpawnHitImpact(e.transform.position, react ? new Color(1f, 0.85f, 0.25f) : elemColor, react);
                LastHitEnemy = e;
                LastHitEnemyTime = Time.time;
                hitAny = true;
            }
        }

        if (hitAny)
        {
            GainEnergy(8f);
            CharacterAudioController.Instance?.PlaySwordHit(triggeredReaction);
            _cam?.AddShake(triggeredReaction ? 0.32f : (isHeavy ? 0.24f : 0.14f));
        }
        if (DDAManager.Instance != null) DDAManager.Instance.RecordPlayerShot(hitAny);
    }

    public void SwitchCharacter(int index, bool silent)
    {
        _activeCharIndex = index == 1 ? 1 : 0;
        if (pyroVisual != null) pyroVisual.SetActive(_activeCharIndex == 0);
        if (hydroVisual != null) hydroVisual.SetActive(_activeCharIndex == 1);
        UpdateActiveAnimator();
        SyncMountedVisualPose();

        if (!silent)
        {
            CharacterAudioController.Instance?.PlayCharacterSwap();
            Color c = ActiveElement == ElementType.Pyro ? new Color(1f, 0.45f, 0.15f) : new Color(0.25f, 0.8f, 1f);
            CombatFXHelper.SpawnFloatingText(transform.position, ActiveCharacterName, c, 1.0f);
        }
    }

    private void UpdateActiveAnimator()
    {
        GameObject activeObj = _activeCharIndex == 0 ? pyroVisual : hydroVisual;
        if (activeObj != null)
        {
            if (!IsMounted)
            {
                activeObj.transform.localPosition = Vector3.zero;
                activeObj.transform.localRotation = Quaternion.identity;
            }
            activeAnimator = activeObj.GetComponentInChildren<Animator>();
            if (activeAnimator != null)
            {
                activeAnimator.applyRootMotion = false;
                activeAnimator.Rebind();
                SetAnimBoolSafe(activeAnimator, "IsGrounded", _isGrounded);
                SetAnimBoolSafe(activeAnimator, "IsDead", IsDead);
                SetAnimBoolSafe(activeAnimator, "IsMounted", IsMounted);
                activeAnimator.Update(0f);
            }
        }
    }

    public void TakeDamage(float amount, ElementType element, Vector3 hitSourcePos, bool isPlayerAttack = false)
    {
        if (IsDead || _iFrameTimer > 0f) return;

        _currentHp = Mathf.Max(0f, _currentHp - amount);
        CharacterAudioController.Instance?.PlayPlayerHurt();

        if (activeAnimator != null && _currentHp > 0f && !IsMounted)
        {
            SetAnimIntSafe(activeAnimator, "HitType", Random.Range(0, 2));
            activeAnimator.SetTrigger("Hit");
        }
        _cam?.AddShake(0.22f);
        CombatFXHelper.SpawnFloatingText(transform.position, $"-{amount:F0}", Color.red, 1.0f);

        if (DDAManager.Instance != null)
        {
            DDAManager.Instance.RecordPlayerDamageTaken(amount);
        }

        if (_currentHp <= 0f)
        {
            if (IsMounted) DismountHorse();
            _pendingHitTimer = -1f;
            _lungeRemaining = 0f;
            _dashActiveRemaining = 0f;
            _respawnTimer = 2.5f;
            SetAnimBoolSafe(activeAnimator, "IsDead", true);
            CombatFXHelper.SpawnFloatingText(transform.position + Vector3.up * 0.6f, "KNOCKED OUT!", Color.red, 1.3f);
            if (DDAManager.Instance != null) DDAManager.Instance.RecordPlayerDeath();
        }
    }

    public void Heal(float amount)
    {
        _currentHp = Mathf.Min(maxHp, _currentHp + amount);
    }

    public void GainEnergy(float amount)
    {
        _currentEnergy = Mathf.Min(maxEnergy, _currentEnergy + amount);
    }

    private void RespawnAtHome()
    {
        if (IsMounted) DismountHorse();
        _controller.enabled = false;
        transform.position = _homeSpawnPos + Vector3.up * 0.5f;
        _controller.enabled = true;
        _velocity = Vector3.zero;
        _currentHp = maxHp;
        _currentStamina = maxStamina;
        SetAnimBoolSafe(activeAnimator, "IsDead", false);
        CombatFXHelper.SpawnFloatingText(transform.position, "RESPAWNED", Color.green, 1.1f);
    }

    private static bool HasAnimParam(Animator anim, string paramName)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return false;
        var ps = anim.parameters;
        for (int i = 0; i < ps.Length; i++)
        {
            if (ps[i].name == paramName) return true;
        }
        return false;
    }

    private static void SetAnimFloatSafe(Animator anim, string paramName, float value)
    {
        if (HasAnimParam(anim, paramName)) anim.SetFloat(paramName, value);
    }

    private static void SetAnimIntSafe(Animator anim, string paramName, int value)
    {
        if (HasAnimParam(anim, paramName)) anim.SetInteger(paramName, value);
    }

    private static void SetAnimBoolSafe(Animator anim, string paramName, bool value)
    {
        if (HasAnimParam(anim, paramName)) anim.SetBool(paramName, value);
    }

    private void ReadInputs(
        out float x, out float z, out bool sprint, out bool jumpDown,
        out bool attackDown, out bool dashDown, out bool mountDown, out bool burstDown,
        out bool skillShotDown, out int swapChoice)
    {
        x = 0f; z = 0f;
        sprint = false; jumpDown = false;
        attackDown = false; dashDown = false; mountDown = false; burstDown = false;
        skillShotDown = false;
        swapChoice = -1;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
        if (kb != null)
        {
            if (!kb.enabled) InputSystem.EnableDevice(kb);
            if (kb.wKey.isPressed) z += 1f;
            if (kb.sKey.isPressed) z -= 1f;
            if (kb.aKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed) x += 1f;

            sprint |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            jumpDown |= kb.spaceKey.wasPressedThisFrame;
            mountDown |= kb.fKey.wasPressedThisFrame;
            burstDown |= kb.qKey.wasPressedThisFrame;
            skillShotDown |= kb.cKey.wasPressedThisFrame;
            if (kb.leftCtrlKey.wasPressedThisFrame) dashDown = true;
            if (kb.digit1Key.wasPressedThisFrame) swapChoice = 0;
            if (kb.digit2Key.wasPressedThisFrame) swapChoice = 1;
        }
        var mouse = Mouse.current ?? InputSystem.GetDevice<Mouse>();
        if (mouse != null && (_cam == null || !_cam.IsFreeCursorMode))
        {
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            attackDown |= mouse.leftButton.wasPressedThisFrame;
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (IsMounted) skillShotDown = true;
                else dashDown = true;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        float legX = 0f;
        float legZ = 0f;
        if (Input.GetKey(KeyCode.W)) legZ += 1f;
        if (Input.GetKey(KeyCode.S)) legZ -= 1f;
        if (Input.GetKey(KeyCode.A)) legX -= 1f;
        if (Input.GetKey(KeyCode.D)) legX += 1f;
        if (Mathf.Abs(x) < 0.01f && Mathf.Abs(legX) > 0.01f) x = legX;
        if (Mathf.Abs(z) < 0.01f && Mathf.Abs(legZ) > 0.01f) z = legZ;

        sprint |= Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        jumpDown |= Input.GetKeyDown(KeyCode.Space);
        mountDown |= Input.GetKeyDown(KeyCode.F);
        burstDown |= Input.GetKeyDown(KeyCode.Q);
        skillShotDown |= Input.GetKeyDown(KeyCode.C);
        if (Input.GetKeyDown(KeyCode.LeftControl)) dashDown = true;
        if (_cam == null || !_cam.IsFreeCursorMode)
        {
            attackDown |= Input.GetMouseButtonDown(0);
            if (Input.GetMouseButtonDown(1))
            {
                if (IsMounted) skillShotDown = true;
                else dashDown = true;
            }
        }
        if (swapChoice < 0 && Input.GetKeyDown(KeyCode.Alpha1)) swapChoice = 0;
        if (swapChoice < 0 && Input.GetKeyDown(KeyCode.Alpha2)) swapChoice = 1;
#endif
    }
}
