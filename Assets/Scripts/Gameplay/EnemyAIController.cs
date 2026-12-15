using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Game AI NPC Musuh dengan FSM + Perception (Sight/Hearing/Memory) + NavMesh.
/// Perilaku (Sight Range, Attack Cooldown, Flanking, TakeCover, Flee Threshold)
/// langsung dipengaruhi oleh DDAManager.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAIController : MonoBehaviour, IDamageable
{
    public static readonly List<EnemyAIController> ActiveEnemies = new List<EnemyAIController>();

    public enum EnemyArchetype
    {
        ImpScout,
        ImpCaster,
        PuglinBrute,
        DreadWarlord,
        AbyssalArchmage
    }

    public enum AIState
    {
        Patrol,
        Investigate,
        Chase,
        Flank,
        Attack,
        TakeCover,
        Flee,
        Dead
    }

    [Header("Enemy Config")]
    public EnemyArchetype archetype = EnemyArchetype.ImpScout;
    public float maxHp = 65f;
    public float attackDamage = 12f;
    public float attackRange = 2.2f;
    public float patrolRadius = 11f;
    public float moveSpeed = 3.6f;

    [Header("Optional Territory Link")]
    public TerritoryCaptureZone ownerTerritory;
    public RuntimeAnimatorController fallbackController;

    private NavMeshAgent _agent;
    private Animator _animator;
    private WorldHealthBar _healthBar;
    private AIState _state = AIState.Patrol;
    private ElementType _elementAura = ElementType.None;

    private float _currentHp;
    private Vector3 _homeAnchor;
    private Vector3 _patrolTarget;
    private Vector3 _lastKnownPlayerPos;
    private float _memoryTimer;
    private float _attackCooldownTimer;
    private float _stateTimer;
    private float _engagementStartTime;
    private bool _engagedOnce;
    private float _flankSign = 1f;
    private float _cycleOffset;
    private int _attackSwingCount;
    private float _pendingAttackTimer = -1f;
    private Transform _pendingAttackTargetTf;
    private IDamageable _pendingAttackTargetDmg;
    private float _pendingAttackReach;
    private Transform _recentAttacker;
    private float _recentAttackerTimer;
    private Transform _lockedTarget;
    private bool _enraged;
    private float _specialAbilityCooldown;

    public bool IsBossArchetype => archetype == EnemyArchetype.DreadWarlord || archetype == EnemyArchetype.AbyssalArchmage;

    public AIState CurrentState => _state;
    public float CurrentHp => _currentHp;
    public ElementType ElementAura => _elementAura;
    public WorldHealthBar HealthBar => _healthBar;
    public string DisplayTitle => GetDisplayTitle();
    public bool IsDead => _state == AIState.Dead;
    public bool IsEngagedOrDamaged =>
        _currentHp < maxHp - 0.5f ||
        _state == AIState.Chase ||
        _state == AIState.Attack ||
        _state == AIState.Flank ||
        _state == AIState.TakeCover ||
        _state == AIState.Investigate;
    public Transform Transform => transform;

    public static bool IsAnyEnemyAttackingNear(Vector3 pos, float radius)
    {
        for (int i = 0; i < ActiveEnemies.Count; i++)
        {
            EnemyAIController e = ActiveEnemies[i];
            if (e != null && !e.IsDead && (e._state == AIState.Attack || e._state == AIState.Chase))
            {
                if (Vector3.Distance(e.transform.position, pos) <= radius) return true;
            }
        }
        return false;
    }

    private void OnEnable()
    {
        if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
    }

    private void OnDisable()
    {
        ActiveEnemies.Remove(this);
    }

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _animator = GetComponentInChildren<Animator>();
        EnsureAnimatorController(fallbackController != null
            ? fallbackController
            : (PCGWorldEcosystemManager.Instance != null ? PCGWorldEcosystemManager.Instance.monsterAnimatorController : null));
        _currentHp = maxHp;
        _homeAnchor = transform.position;
        _flankSign = Random.value > 0.5f ? 1f : -1f;
        _cycleOffset = Random.value;
        SetAnimFloatSafe(_animator, "CycleOffset", _cycleOffset);
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr != null) smr.updateWhenOffscreen = true;
        }
        CreateWorldHealthBar();
    }

    public void EnsureAnimatorController(RuntimeAnimatorController controllerFallback)
    {
        if (_animator == null) _animator = GetComponentInChildren<Animator>();
        if (_animator == null) return;

        if (_animator.runtimeAnimatorController == null && controllerFallback != null)
        {
            _animator.runtimeAnimatorController = controllerFallback;
        }
        _animator.applyRootMotion = false;
        _animator.Rebind();
        SetAnimFloatSafe(_animator, "CycleOffset", _cycleOffset);
        SetAnimBoolSafe(_animator, "IsDead", _state == AIState.Dead);
        _animator.Update(0f);

        var clipInfos = _animator.GetCurrentAnimatorClipInfo(0);
        if (_animator.runtimeAnimatorController == null ||
            _animator.avatar == null ||
            !_animator.avatar.isValid ||
            !_animator.avatar.isHuman ||
            clipInfos.Length == 0)
        {
            Debug.LogError($"[Monster Animator] '{gameObject.name}' bermasalah: ctrl={_animator.runtimeAnimatorController != null}, " +
                           $"avatarValid={_animator.avatar != null && _animator.avatar.isValid}, human={_animator.avatar != null && _animator.avatar.isHuman}, clips={clipInfos.Length}");
        }
    }

    private void Start()
    {
        _homeAnchor = transform.position;
        if (_agent != null)
        {
            _agent.speed = moveSpeed;
            _agent.stoppingDistance = Mathf.Max(1.2f, attackRange * 0.72f);
        }
        PickNewPatrolPoint();
    }

    private void Update()
    {
        if (_state == AIState.Dead) return;

        _attackCooldownTimer -= Time.deltaTime;
        _memoryTimer -= Time.deltaTime;
        _stateTimer -= Time.deltaTime;
        _recentAttackerTimer -= Time.deltaTime;

        if (_pendingAttackTimer >= 0f)
        {
            _pendingAttackTimer -= Time.deltaTime;
            if (_pendingAttackTimer <= 0f)
            {
                _pendingAttackTimer = -1f;
                ExecutePendingAttackHit();
            }
        }

        ThirdPersonPlayerController player = ThirdPersonPlayerController.Instance;
        DDAManager dda = DDAManager.Instance;
        float sightRange = dda != null ? dda.AISightRange : 14f;
        float sightAngle = dda != null ? dda.AISightAngle : 105f;
        float fleeThreshold = dda != null ? dda.AIFleeHpThreshold : 0.25f;
        bool useTactics = dda != null ? dda.AIUseTacticalBehavior : true;

        Transform targetTf = SelectHostileTarget(player, sightRange, sightAngle,
            out IDamageable targetDmg, out float distToTarget, out bool canSee, out float effectiveAttackRange);
        _lockedTarget = targetTf;

        if (targetTf == null)
        {
            if (_state != AIState.Patrol) SwitchState(AIState.Patrol);
            RunPatrol();
            UpdateVisuals();
            return;
        }

        bool canHear = distToTarget <= sightRange * 0.55f;

        if (canSee || canHear)
        {
            _lastKnownPlayerPos = targetTf.position;
            _memoryTimer = dda != null ? dda.AIMemoryDuration : 4.5f;
            if (!_engagedOnce)
            {
                _engagedOnce = true;
                _engagementStartTime = Time.time;
            }
        }

        if (_specialAbilityCooldown > 0f) _specialAbilityCooldown -= Time.deltaTime;
        // --- Decision Making (FSM + Tactical Rules dipengaruhi DDA) ---
        float hpRatio = _currentHp / maxHp;
        if (archetype != EnemyArchetype.DreadWarlord && hpRatio <= fleeThreshold && _state != AIState.Flee)
        {
            SwitchState(AIState.Flee);
        }
        else if (_state == AIState.Flee)
        {
            if (hpRatio > fleeThreshold + 0.15f || distToTarget > sightRange * 1.4f)
            {
                SwitchState(AIState.Patrol);
            }
        }
        else if (canSee)
        {
            float stayAttackDist = _state == AIState.Attack ? effectiveAttackRange + 0.55f : effectiveAttackRange;
            if ((archetype == EnemyArchetype.ImpCaster || archetype == EnemyArchetype.AbyssalArchmage) && useTactics && distToTarget < 4.5f)
            {
                if (archetype == EnemyArchetype.AbyssalArchmage && _specialAbilityCooldown <= 0f)
                {
                    TryArcaneBlinkAway(targetTf.position);
                }
                SwitchState(AIState.TakeCover);
            }
            else if (distToTarget <= stayAttackDist)
            {
                SwitchState(AIState.Attack);
            }
            else if (useTactics && archetype == EnemyArchetype.ImpScout && distToTarget > effectiveAttackRange * 1.5f && distToTarget < sightRange * 0.85f)
            {
                SwitchState(AIState.Flank);
            }
            else
            {
                SwitchState(AIState.Chase);
            }
        }
        else if (_memoryTimer > 0f)
        {
            SwitchState(AIState.Investigate);
        }
        else
        {
            SwitchState(AIState.Patrol);
        }

        ExecuteCurrentState(targetTf, targetDmg, dda, effectiveAttackRange, distToTarget);
        UpdateVisuals();
    }

    private Transform SelectHostileTarget(
        ThirdPersonPlayerController player,
        float sightRange,
        float sightAngle,
        out IDamageable targetDmg,
        out float bestDist,
        out bool bestCanSee,
        out float bestAttackReach)
    {
        Transform bestTf = null;
        targetDmg = null;
        bestDist = float.MaxValue;
        bestCanSee = false;
        bestAttackReach = attackRange;

        float bestScore = float.MaxValue;

        if (player != null && !player.IsDead)
        {
            EvaluateTargetCandidate(player.transform, player, sightRange, sightAngle,
                ref bestTf, ref targetDmg, ref bestDist, ref bestCanSee, ref bestAttackReach, ref bestScore);
        }

        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            VillageNPCController ally = VillageNPCController.AllNpcs[i];
            if (ally == null || !ally.IsRecruited || ally.IsDowned) continue;

            EvaluateTargetCandidate(ally.transform, ally, sightRange * 1.15f, sightAngle,
                ref bestTf, ref targetDmg, ref bestDist, ref bestCanSee, ref bestAttackReach, ref bestScore);
        }

        return bestTf;
    }

    private void EvaluateTargetCandidate(
        Transform candTf,
        IDamageable candDmg,
        float sightRange,
        float sightAngle,
        ref Transform bestTf,
        ref IDamageable bestDmg,
        ref float bestDist,
        ref bool bestCanSee,
        ref float bestReach,
        ref float bestScore)
    {
        float horizDist = HorizontalDistance(transform.position, candTf.position);
        float dy = Mathf.Abs(candTf.position.y - transform.position.y);
        float reach = ComputeEffectiveAttackReach(candTf);
        bool see = dy <= 3.6f && CanSeeTarget(candTf, sightRange, sightAngle, horizDist, reach);

        float score = horizDist + (see ? 0f : 9f);
        if (_recentAttacker == candTf && _recentAttackerTimer > 0f) score -= 1.8f;
        else if (_lockedTarget == candTf) score -= 0.75f;

        if (score < bestScore)
        {
            bestScore = score;
            bestTf = candTf;
            bestDmg = candDmg;
            bestDist = horizDist;
            bestCanSee = see;
            bestReach = reach;
        }
    }

    private float ComputeEffectiveAttackReach(Transform targetTf)
    {
        if (archetype == EnemyArchetype.ImpCaster) return attackRange;
        float selfRadius = _agent != null ? _agent.radius : 0.5f;
        float targetRadius = 0.4f;
        CharacterController cc = targetTf.GetComponent<CharacterController>();
        if (cc != null) targetRadius = cc.radius;
        else
        {
            NavMeshAgent targetAgent = targetTf.GetComponent<NavMeshAgent>();
            if (targetAgent != null) targetRadius = targetAgent.radius;
        }
        return Mathf.Max(attackRange, selfRadius + targetRadius + 1.45f);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private bool CanSeeTarget(Transform targetTf, float range, float fovAngle, float horizDist, float effectiveReach)
    {
        if (horizDist > range) return false;

        // Dalam jarak tempur dekat (termasuk saat dikerubungi banyak NPC), jangan terblokir FOV
        bool closeCombat = horizDist <= Mathf.Max(effectiveReach + 1.5f, 4.8f);
        if (!closeCombat)
        {
            Vector3 flatTo = targetTf.position - transform.position;
            flatTo.y = 0f;
            float angle = Vector3.Angle(transform.forward, flatTo);
            if (angle > fovAngle * 0.5f) return false;
        }

        Vector3 eyePos = transform.position + Vector3.up * 1.45f;
        Vector3 targetPos = targetTf.position + Vector3.up * 1.35f;
        Vector3 toTarget = targetPos - eyePos;
        float rayDist = toTarget.magnitude;
        if (rayDist < 0.2f) return true;

        int mask = ~LayerMask.GetMask("Ignore Raycast");
        RaycastHit[] hits = Physics.RaycastAll(eyePos, toTarget.normalized, rayDist, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            // Karakter lain (player/NPC/monster/kuda) tidak membutakan garis pandang AI
            if (col.GetComponentInParent<EnemyAIController>() != null) continue;
            if (col.GetComponentInParent<VillageNPCController>() != null) continue;
            if (col.GetComponentInParent<ThirdPersonPlayerController>() != null) continue;
            if (col.GetComponentInParent<HorseMountController>() != null) continue;
            if (col.isTrigger) continue;
            return false;
        }
        return true;
    }

    private void ExecuteCurrentState(Transform targetTf, IDamageable targetDmg, DDAManager dda, float effectiveReach, float distToTarget)
    {
        switch (_state)
        {
            case AIState.Patrol:
                RunPatrol();
                break;

            case AIState.Investigate:
                SetAgentSpeed(moveSpeed * 0.9f);
                SafeSetDestination(_lastKnownPlayerPos);
                break;

            case AIState.Chase:
                if (_agent != null) _agent.stoppingDistance = Mathf.Max(0.85f, effectiveReach * 0.65f);
                float chaseMult = 1.15f;
                if (archetype == EnemyArchetype.DreadWarlord)
                {
                    chaseMult = _enraged ? 1.52f : (distToTarget > 5.5f && distToTarget < 14f ? 1.42f : 1.22f);
                }
                else if (archetype == EnemyArchetype.AbyssalArchmage)
                {
                    chaseMult = 1.18f;
                }
                SetAgentSpeed(moveSpeed * chaseMult);
                SafeSetDestination(targetTf.position);
                break;

            case AIState.Flank:
                if (_agent != null) _agent.stoppingDistance = Mathf.Max(0.85f, effectiveReach * 0.65f);
                SetAgentSpeed(moveSpeed * 1.25f);
                Vector3 toEnemy = (transform.position - targetTf.position).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toEnemy) * _flankSign;
                Vector3 flankPos = targetTf.position + (toEnemy * 2.0f + side * 2.8f);
                SafeSetDestination(flankPos);
                break;

            case AIState.TakeCover:
                SetAgentSpeed(moveSpeed * 1.1f);
                Vector3 awayDir = (transform.position - targetTf.position).normalized;
                Vector3 coverPos = transform.position + awayDir * 6.5f;
                SafeSetDestination(coverPos);
                FaceTarget(targetTf.position);
                if (_attackCooldownTimer <= 0f) PerformAttack(targetTf, targetDmg, dda, effectiveReach);
                break;

            case AIState.Attack:
                if (archetype == EnemyArchetype.AbyssalArchmage && distToTarget < 3.8f && _specialAbilityCooldown <= 0f)
                {
                    TryArcaneBlinkAway(targetTf.position);
                }
                if (distToTarget > effectiveReach * 0.88f && _agent != null && _agent.isOnNavMesh)
                {
                    SetAgentSpeed(moveSpeed * (_enraged ? 1.18f : 0.95f));
                    SafeSetDestination(targetTf.position);
                }
                else if (_agent != null && _agent.isOnNavMesh)
                {
                    _agent.ResetPath();
                }
                FaceTarget(targetTf.position);
                if (_attackCooldownTimer <= 0f) PerformAttack(targetTf, targetDmg, dda, effectiveReach);
                break;

            case AIState.Flee:
                if (archetype == EnemyArchetype.DreadWarlord)
                {
                    // Dread Warlord pantang mundur — justru masuk fase agresif!
                    SwitchState(AIState.Chase);
                    break;
                }
                SetAgentSpeed(moveSpeed * 1.25f);
                Vector3 fleeDir = (transform.position - targetTf.position).normalized;
                Vector3 retreatTarget = Vector3.Lerp(transform.position + fleeDir * 9f, _homeAnchor, 0.35f);
                SafeSetDestination(retreatTarget);
                break;
        }
    }

    private void RunPatrol()
    {
        SetAgentSpeed(moveSpeed * 0.65f);
        if (_agent == null || !_agent.isOnNavMesh) return;

        if (!_agent.pathPending && (_agent.remainingDistance <= 1.2f || _stateTimer <= 0f))
        {
            PickNewPatrolPoint();
            _stateTimer = Random.Range(4f, 8f);
        }
        SafeSetDestination(_patrolTarget);
    }

    private void PickNewPatrolPoint()
    {
        Vector2 rnd = Random.insideUnitCircle * patrolRadius;
        Vector3 candidate = _homeAnchor + new Vector3(rnd.x, 0f, rnd.y);
        if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            _patrolTarget = hit.position;
        }
        else
        {
            _patrolTarget = _homeAnchor;
        }
    }

    private void PerformAttack(Transform targetTf, IDamageable targetDmg, DDAManager dda, float effectiveReach)
    {
        float baseCd = dda != null ? dda.AIAttackCooldown : 1.7f;
        if (archetype == EnemyArchetype.DreadWarlord) baseCd *= _enraged ? 0.68f : 0.92f;
        else if (archetype == EnemyArchetype.AbyssalArchmage) baseCd *= 1.05f;
        _attackCooldownTimer = Mathf.Max(0.75f, baseCd);

        if (_animator != null)
        {
            int atkType = (archetype == EnemyArchetype.ImpCaster || archetype == EnemyArchetype.AbyssalArchmage)
                ? 2
                : ((archetype == EnemyArchetype.PuglinBrute || archetype == EnemyArchetype.DreadWarlord) ? 1 : (_attackSwingCount % 2));
            _attackSwingCount++;
            SetAnimIntSafe(_animator, "AttackType", atkType);
            _animator.SetTrigger("Attack");
        }

        _pendingAttackTargetTf = targetTf;
        _pendingAttackTargetDmg = targetDmg;
        _pendingAttackReach = effectiveReach;
        _pendingAttackTimer = (archetype == EnemyArchetype.ImpCaster || archetype == EnemyArchetype.AbyssalArchmage) ? 0.18f : 0.24f;
        CharacterAudioController.Instance?.PlayEnemyAttack(transform.position);
    }

    private void ExecutePendingAttackHit()
    {
        if (_state == AIState.Dead || _pendingAttackTargetTf == null) return;

        Transform targetTf = _pendingAttackTargetTf;
        IDamageable targetDmg = _pendingAttackTargetDmg;
        float effectiveReach = _pendingAttackReach;

        if (archetype == EnemyArchetype.ImpCaster)
        {
            SpawnEnemyBolt(targetTf.position, 0f, 13f, attackDamage, ElementType.Electro, new Color(0.75f, 0.25f, 1f));
        }
        else if (archetype == EnemyArchetype.AbyssalArchmage)
        {
            // 3-bolt arcane spread volley — memaksa pemain menghindar / bermanuver dengan kuda
            Color voidTint = new Color(0.68f, 0.22f, 0.98f);
            SpawnEnemyBolt(targetTf.position, -15f, 15.5f, attackDamage * 0.85f, ElementType.Electro, voidTint);
            SpawnEnemyBolt(targetTf.position, 0f, 16.5f, attackDamage, ElementType.Pyro, new Color(0.98f, 0.36f, 0.18f));
            SpawnEnemyBolt(targetTf.position, 15f, 15.5f, attackDamage * 0.85f, ElementType.Electro, voidTint);
            CombatFXHelper.SpawnDustPuff(transform.position + transform.forward * 0.6f, 6, 1.1f);
        }
        else if (archetype == EnemyArchetype.DreadWarlord)
        {
            bool slamAttack = (_attackSwingCount % 2 == 0) || _enraged;
            if (slamAttack)
            {
                Color slamCol = _enraged ? new Color(1f, 0.28f, 0.12f) : new Color(0.92f, 0.48f, 0.16f);
                CombatFXHelper.SpawnBurstRing(transform.position, 4.2f, slamCol, 0.44f);
                CombatFXHelper.SpawnDustPuff(transform.position, 14, 1.35f);
                ThirdPersonCamera.Instance?.AddShake(0.32f);

                // AoE shockwave hits player and nearby allies within 4.2m
                if (ThirdPersonPlayerController.Instance != null && !ThirdPersonPlayerController.Instance.IsDead)
                {
                    if (HorizontalDistance(transform.position, ThirdPersonPlayerController.Instance.transform.position) <= 4.3f)
                    {
                        ThirdPersonPlayerController.Instance.TakeDamage(attackDamage * (_enraged ? 1.18f : 1.0f), ElementType.Pyro, transform.position, false);
                    }
                }
                for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
                {
                    VillageNPCController npc = VillageNPCController.AllNpcs[i];
                    if (npc != null && !npc.IsDead && npc.IsRecruited && HorizontalDistance(transform.position, npc.transform.position) <= 4.3f)
                    {
                        npc.TakeDamage(attackDamage * 0.85f, ElementType.Pyro, transform.position, false);
                    }
                }
            }
            else if (targetDmg != null && !targetDmg.IsDead)
            {
                float dist = HorizontalDistance(transform.position, targetTf.position);
                float dy = Mathf.Abs(targetTf.position.y - transform.position.y);
                if (dist <= effectiveReach + 1.15f && dy <= 3.8f)
                {
                    CombatFXHelper.SpawnSlashArc(transform.position, transform.forward, 3.4f, -18f, new Color(0.98f, 0.36f, 0.14f));
                    targetDmg.TakeDamage(attackDamage, ElementType.Pyro, transform.position, false);
                }
            }
        }
        else if (targetDmg != null && !targetDmg.IsDead)
        {
            float dist = HorizontalDistance(transform.position, targetTf.position);
            float dy = Mathf.Abs(targetTf.position.y - transform.position.y);
            if (dist <= effectiveReach + 0.95f && dy <= 3.6f)
            {
                targetDmg.TakeDamage(attackDamage, ElementType.None, transform.position, false);
            }
        }
    }

    private void SpawnEnemyBolt(Vector3 targetPos, float yawOffsetDeg, float speed, float dmg, ElementType elem, Color tint)
    {
        Vector3 spawnPos = transform.position + Vector3.up * 1.25f + transform.forward * 0.75f;
        Vector3 dir = (targetPos + Vector3.up * 1.0f - spawnPos).normalized;
        if (Mathf.Abs(yawOffsetDeg) > 0.01f)
        {
            dir = Quaternion.Euler(0f, yawOffsetDeg, 0f) * dir;
        }
        GameObject boltGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        boltGo.name = "EnemyMagicBolt";
        boltGo.transform.position = spawnPos;
        boltGo.transform.localScale = Vector3.one * 0.34f;
        Destroy(boltGo.GetComponent<Collider>());

        ProjectileBolt bolt = boltGo.AddComponent<ProjectileBolt>();
        bolt.speed = speed;
        bolt.Launch(dir, dmg, elem, isFromPlayer: false, tint: tint);
    }

    private void TryArcaneBlinkAway(Vector3 threatPos)
    {
        _specialAbilityCooldown = 6.2f;
        Vector3 away = (transform.position - threatPos);
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();
        Vector3 side = Quaternion.Euler(0f, Random.value > 0.5f ? 32f : -32f, 0f) * away;
        Vector3 dest = transform.position + side * 7.8f;

        if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 4.5f, NavMesh.AllAreas))
        {
            CombatFXHelper.SpawnBurstRing(transform.position, 2.4f, new Color(0.68f, 0.25f, 1f), 0.32f);
            CombatFXHelper.SpawnFloatingText(transform.position, "BLINK!", new Color(0.82f, 0.52f, 1f), 1.05f);
            if (_agent != null && _agent.enabled) _agent.Warp(hit.position);
            else transform.position = hit.position;
            CombatFXHelper.SpawnBurstRing(hit.position, 2.2f, new Color(0.68f, 0.25f, 1f), 0.32f);
        }
    }

    public void TakeDamage(float amount, ElementType element, Vector3 hitSourcePos, bool isPlayerAttack = false)
    {
        if (_state == AIState.Dead) return;

        float mult = CombatFXHelper.EvaluateElementalReaction(_elementAura, element, out string reaction, out _elementAura);
        float finalDmg = amount * mult;
        _currentHp -= finalDmg;

        if (_animator != null && _currentHp > 0f) _animator.SetTrigger("Hit");
        Color txtColor = mult > 1f ? new Color(1f, 0.85f, 0.2f) : Color.white;
        string msg = string.IsNullOrEmpty(reaction) ? $"{finalDmg:F0}" : $"{reaction} {finalDmg:F0}";
        CombatFXHelper.SpawnFloatingText(transform.position, msg, txtColor, mult > 1f ? 1.2f : 0.95f);

        // Alert dan prioritaskan penyerang terbaru (player maupun sekutu NPC)
        _lastKnownPlayerPos = hitSourcePos;
        _memoryTimer = 6f;
        UpdateRecentAttacker(hitSourcePos, isPlayerAttack);
        if (!_engagedOnce)
        {
            _engagedOnce = true;
            _engagementStartTime = Time.time;
        }

        if (_currentHp <= 0f)
        {
            Die();
        }
        else if (archetype == EnemyArchetype.DreadWarlord && !_enraged && (_currentHp / Mathf.Max(1f, maxHp)) <= 0.45f)
        {
            _enraged = true;
            CombatFXHelper.SpawnBurstRing(transform.position, 4.5f, new Color(1f, 0.24f, 0.10f), 0.48f);
            CombatFXHelper.SpawnFloatingText(transform.position + Vector3.up * 0.5f, "ENRAGED!", new Color(1f, 0.35f, 0.15f), 1.35f);
            ThirdPersonCamera.Instance?.AddShake(0.28f);
        }
    }

    private void UpdateRecentAttacker(Vector3 hitSourcePos, bool isPlayerAttack)
    {
        if (isPlayerAttack && ThirdPersonPlayerController.Instance != null && !ThirdPersonPlayerController.Instance.IsDead)
        {
            _recentAttacker = ThirdPersonPlayerController.Instance.transform;
            _recentAttackerTimer = 4.5f;
            return;
        }

        VillageNPCController closest = null;
        float best = 4.5f;
        for (int i = 0; i < VillageNPCController.AllNpcs.Count; i++)
        {
            VillageNPCController npc = VillageNPCController.AllNpcs[i];
            if (npc == null || !npc.IsRecruited || npc.IsDowned) continue;
            float d = Vector3.Distance(hitSourcePos, npc.transform.position);
            if (d < best)
            {
                best = d;
                closest = npc;
            }
        }
        if (closest != null)
        {
            _recentAttacker = closest.transform;
            _recentAttackerTimer = 4.5f;
        }
    }

    private void Die()
    {
        _state = AIState.Dead;
        _pendingAttackTimer = -1f;
        if (_agent != null && _agent.isOnNavMesh)
        {
            _agent.ResetPath();
            _agent.enabled = false;
        }
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        _healthBar?.Hide();
        CharacterAudioController.Instance?.PlayEnemyDeath(transform.position);

        if (DDAManager.Instance != null)
        {
            float ttk = _engagedOnce ? (Time.time - _engagementStartTime) : 5f;
            DDAManager.Instance.RecordEnemyKilled(ttk);
        }

        if (ownerTerritory != null) ownerTerritory.NotifyDefenderKilled(this);

        // Putar animasi Death01 asli dari UAL1; fallback miring hanya jika Animator belum ter-upgrade
        if (HasAnimParam(_animator, "IsDead"))
        {
            _animator.SetFloat("Speed", 0f);
            _animator.SetBool("IsDead", true);
            Destroy(gameObject, 2.8f);
        }
        else
        {
            transform.Rotate(Vector3.right, 85f);
            Destroy(gameObject, 2.2f);
        }
    }

    private void SwitchState(AIState next)
    {
        if (_state == next) return;
        _state = next;
    }

    private void SafeSetDestination(Vector3 target)
    {
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
            else
            {
                _agent.SetDestination(target);
            }
        }
    }

    private void SetAgentSpeed(float s)
    {
        if (_agent != null) _agent.speed = s;
    }

    private void FaceTarget(Vector3 pos)
    {
        Vector3 dir = pos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
        }
    }

    private void UpdateVisuals()
    {
        if (_animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null && _agent != null)
        {
            _animator.SetFloat("Speed", _agent.velocity.magnitude, 0.10f, Time.deltaTime);
        }

        if (_healthBar != null)
        {
            _healthBar.SetVisible(!IsDead);
            _healthBar.SetTitle(GetDisplayTitle());
            _healthBar.SetValue(_currentHp, maxHp);

            bool showState = DDAManager.Instance == null || DDAManager.Instance.showAiDebugLabels;
            if (showState)
            {
                int hpCur = Mathf.CeilToInt(Mathf.Max(0f, _currentHp));
                int hpMax = Mathf.RoundToInt(maxHp);
                _healthBar.SetSubtitle($"{_state.ToString().ToUpper()} • {hpCur}/{hpMax}", GetStateColor(_state));
            }
            else
            {
                _healthBar.SetSubtitle(string.Empty, Color.white);
            }
        }
    }

    public string GetDisplayTitle()
    {
        string baseName;
        switch (archetype)
        {
            case EnemyArchetype.ImpCaster:
                baseName = "Imp Caster";
                break;
            case EnemyArchetype.PuglinBrute:
                baseName = maxHp >= 150f ? "Puglin Elite" : "Puglin Brute";
                break;
            case EnemyArchetype.DreadWarlord:
                baseName = _enraged ? "Dread Warlord [ENRAGED]" : "Dread Warlord";
                break;
            case EnemyArchetype.AbyssalArchmage:
                baseName = "Abyssal Archmage";
                break;
            default:
                baseName = "Imp Scout";
                break;
        }
        return _elementAura == ElementType.None ? baseName : $"{baseName} [{_elementAura}]";
    }

    private Color GetStateColor(AIState st)
    {
        switch (st)
        {
            case AIState.Patrol: return new Color(0.6f, 0.95f, 0.6f);
            case AIState.Investigate: return Color.yellow;
            case AIState.Chase:
            case AIState.Flank: return new Color(1f, 0.55f, 0.15f);
            case AIState.Attack: return Color.red;
            case AIState.TakeCover: return new Color(0.8f, 0.45f, 1f);
            case AIState.Flee: return Color.cyan;
            default: return Color.white;
        }
    }

    private void CreateWorldHealthBar()
    {
        Color fillColor = maxHp >= 150f ? new Color(0.95f, 0.62f, 0.12f, 1f) : RuntimeUI.HpRed;
        _healthBar = WorldHealthBar.Attach(gameObject, GetDisplayTitle(), fillColor, 0.45f);
        _healthBar.SetValue(_currentHp, maxHp);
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
}
