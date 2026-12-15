using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kuda tunggangan: mengatur Animator (Idle/Walk/Run), orientasi forward (+Z = kepala),
/// kemiringan lereng/belokan ala RDR2, efek debu tapak kuda, dan posisi kursi penunggang.
/// </summary>
[DisallowMultipleComponent]
public class HorseMountController : MonoBehaviour
{
    public static readonly List<HorseMountController> AllHorses = new List<HorseMountController>();

    public string horseName = "Steed";
    public Animator horseAnimator;
    public Transform modelPivot;
    public Transform riderSeat;
    public Vector3 riderSeatLocalOffset = new Vector3(0f, 0.80f, -0.06f);
    public float mountPromptRadius = 4.5f;

    [Header("RDR2 Riding Feel")]
    public float terrainTiltSpeed = 8f;
    public float maxSlopePitchDeg = 22f;
    public float maxTurnBankDeg = 9f;

    public bool IsMounted { get; private set; }
    public Transform RiderSeat => riderSeat;
    public float CurrentAnimParam => _animParam;
    public float CurrentAnimatorSpeed => horseAnimator != null ? horseAnimator.speed : 0f;

    private float _bobPhase;
    private float _animParam;
    private float _smoothPitch;
    private float _smoothBank;
    private float _lastYaw;
    private bool _hasLastYaw;
    private ParticleSystem _hoofDust;
    private float _dustTimer;

    private void OnEnable()
    {
        if (!AllHorses.Contains(this)) AllHorses.Add(this);
    }

    private void OnDisable()
    {
        AllHorses.Remove(this);
    }

    private void Awake()
    {
        if (modelPivot == null) modelPivot = transform.Find("ModelPivot");
        EnsureModelForwardOrientation();

        if (horseAnimator == null) horseAnimator = GetComponentInChildren<Animator>();
        if (horseAnimator != null) horseAnimator.applyRootMotion = false;
        if (riderSeat == null)
        {
            Transform existing = transform.Find("RiderSeat");
            if (existing != null) riderSeat = existing;
            else
            {
                GameObject seat = new GameObject("RiderSeat");
                seat.transform.SetParent(transform, false);
                riderSeat = seat.transform;
            }
        }
        riderSeat.localPosition = riderSeatLocalOffset;
        riderSeat.localRotation = Quaternion.identity;

        EnsureHoofDustSystem();
    }

    private void EnsureModelForwardOrientation()
    {
        if (modelPivot != null) return;

        Transform headBone = FindChildRecursive(transform, "head");
        Transform tailBone = FindChildRecursive(transform, "tail.001") ?? FindChildRecursive(transform, "tail.005_end");
        if (headBone != null && tailBone != null)
        {
            Vector3 localHead = transform.InverseTransformPoint(headBone.position);
            Vector3 localTail = transform.InverseTransformPoint(tailBone.position);
            if (localHead.z < localTail.z)
            {
                GameObject pivotGo = new GameObject("ModelPivot");
                pivotGo.transform.SetParent(transform, false);
                pivotGo.transform.localPosition = Vector3.zero;
                pivotGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                pivotGo.transform.localScale = Vector3.one;

                var toMove = new List<Transform>();
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform ch = transform.GetChild(i);
                    if (ch != pivotGo.transform && ch.name != "RiderSeat" && ch.name != "HoofDustFX")
                    {
                        toMove.Add(ch);
                    }
                }
                for (int i = 0; i < toMove.Count; i++)
                {
                    toMove[i].SetParent(pivotGo.transform, true);
                }
                modelPivot = pivotGo.transform;
            }
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        if (string.Equals(root.name, targetName, System.StringComparison.OrdinalIgnoreCase)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform f = FindChildRecursive(root.GetChild(i), targetName);
            if (f != null) return f;
        }
        return null;
    }

    private void EnsureHoofDustSystem()
    {
        if (_hoofDust != null) return;
        Transform existing = transform.Find("HoofDustFX");
        if (existing != null)
        {
            _hoofDust = existing.GetComponent<ParticleSystem>();
            if (_hoofDust != null) return;
        }

        GameObject go = new GameObject("HoofDustFX");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.08f, -0.62f);

        _hoofDust = go.AddComponent<ParticleSystem>();
        _hoofDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _hoofDust.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startColor = new Color(0.76f, 0.70f, 0.56f, 0.42f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.08f;

        var emission = _hoofDust.emission;
        emission.enabled = false;

        var shape = _hoofDust.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.24f;
        shape.rotation = new Vector3(-65f, 180f, 0f);

        var colLife = _hoofDust.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.82f, 0.76f, 0.62f), 0f), new GradientColorKey(new Color(0.72f, 0.66f, 0.55f), 1f) },
            new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var sizeLife = _hoofDust.sizeOverLifetime;
        sizeLife.enabled = true;
        AnimationCurve sc = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.85f));
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sc);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.material = CombatFXHelper.GetSoftParticleMaterial(new Color(0.85f, 0.78f, 0.65f, 0.65f), additive: false);
        }
    }

    private void Start()
    {
        SnapToGround();
    }

    private void Update()
    {
        if (IsMounted || horseAnimator == null) return;
        _animParam = Mathf.MoveTowards(_animParam, 0f, 3f * Time.deltaTime);
        horseAnimator.SetFloat("Speed", _animParam);
        horseAnimator.speed = 1f;
        _smoothPitch = Mathf.Lerp(_smoothPitch, 0f, 6f * Time.deltaTime);
        _smoothBank = Mathf.Lerp(_smoothBank, 0f, 6f * Time.deltaTime);
        riderSeat.localPosition = Vector3.Lerp(riderSeat.localPosition, riderSeatLocalOffset, 8f * Time.deltaTime);
        riderSeat.localRotation = Quaternion.Slerp(riderSeat.localRotation, Quaternion.identity, 8f * Time.deltaTime);
    }

    public static HorseMountController FindNearestAvailableHorse(Vector3 pos, float maxDist)
    {
        HorseMountController best = null;
        float bestD = maxDist;
        for (int i = 0; i < AllHorses.Count; i++)
        {
            HorseMountController h = AllHorses[i];
            if (h == null || h.IsMounted) continue;
            float dx = h.transform.position.x - pos.x;
            float dz = h.transform.position.z - pos.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < bestD)
            {
                bestD = d;
                best = h;
            }
        }
        return best;
    }

    public void Mount(ThirdPersonPlayerController rider)
    {
        IsMounted = true;
        _bobPhase = 0f;
        _hasLastYaw = false;
        _dustTimer = 0f;
        SetCollidersEnabled(false);
    }

    public void Dismount(Vector3 parkPos, Quaternion parkRot)
    {
        IsMounted = false;
        _smoothPitch = 0f;
        _smoothBank = 0f;
        _hasLastYaw = false;
        transform.SetPositionAndRotation(parkPos, Quaternion.Euler(0f, parkRot.eulerAngles.y, 0f));
        SnapToGround();
        riderSeat.localPosition = riderSeatLocalOffset;
        riderSeat.localRotation = Quaternion.identity;
        if (horseAnimator != null) horseAnimator.speed = 1f;
        SetCollidersEnabled(true);
    }

    private void SetCollidersEnabled(bool enabledState)
    {
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null) cols[i].enabled = enabledState;
        }
    }

    public void SummonTo(Vector3 pos, float yaw)
    {
        transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        SnapToGround();
    }

    public void BurstHoofDust(int count = 6)
    {
        if (_hoofDust != null) _hoofDust.Emit(count);
    }

    /// <summary>Dipanggil tiap frame oleh player saat menunggang.</summary>
    public void UpdateMountedPose(Vector3 feetPos, float yaw, float animParam, float speed, bool galloping, bool isGrounded = true)
    {
        float dt = Mathf.Max(0.0001f, Time.deltaTime);

        float targetPitch = 0f;
        if (isGrounded && TrySampleGroundNormal(feetPos, out Vector3 groundNormal))
        {
            Vector3 flatFwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 slopeFwd = Vector3.ProjectOnPlane(flatFwd, groundNormal);
            if (slopeFwd.sqrMagnitude > 0.001f)
            {
                slopeFwd.Normalize();
                targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(slopeFwd.y, -0.95f, 0.95f)) * Mathf.Rad2Deg, -maxSlopePitchDeg, maxSlopePitchDeg);
            }
        }

        float yawRate = 0f;
        if (_hasLastYaw)
        {
            yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
        }
        _lastYaw = yaw;
        _hasLastYaw = true;

        float speedFactor = Mathf.Clamp01(speed / 12f);
        float targetBank = Mathf.Clamp(-yawRate * 0.055f * speedFactor, -maxTurnBankDeg, maxTurnBankDeg);

        _smoothPitch = Mathf.Lerp(_smoothPitch, targetPitch, terrainTiltSpeed * dt);
        _smoothBank = Mathf.Lerp(_smoothBank, targetBank, 9f * dt);

        transform.SetPositionAndRotation(feetPos, Quaternion.Euler(_smoothPitch, yaw, _smoothBank));
        _animParam = animParam;
        if (horseAnimator != null)
        {
            horseAnimator.SetFloat("Speed", animParam, 0.06f, dt);
            horseAnimator.speed = galloping ? 1.32f : 1f;
        }

        float seatLeanPitch = speed > 1f ? (galloping ? 7.5f : 3.2f) : 0f;
        Quaternion desiredSeatRot = Quaternion.Euler(seatLeanPitch - _smoothPitch * 0.35f, 0f, -_smoothBank * 0.35f);
        riderSeat.localRotation = Quaternion.Slerp(riderSeat.localRotation, desiredSeatRot, 10f * dt);

        if (speed > 1f)
        {
            _bobPhase += dt * (galloping ? 13f : 9f);
            float amp = galloping ? 0.042f : 0.022f;
            riderSeat.localPosition = riderSeatLocalOffset + Vector3.up * (Mathf.Sin(_bobPhase) * amp);

            if (isGrounded && speed > 6.5f && _hoofDust != null)
            {
                _dustTimer -= dt;
                if (_dustTimer <= 0f)
                {
                    _hoofDust.Emit(galloping ? 4 : 2);
                    _dustTimer = galloping ? 0.11f : 0.22f;
                }
            }
        }
        else
        {
            riderSeat.localPosition = Vector3.Lerp(riderSeat.localPosition, riderSeatLocalOffset, 8f * dt);
        }
    }

    private bool TrySampleGroundNormal(Vector3 pos, out Vector3 normal)
    {
        normal = Vector3.up;
        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 1.5f, Vector3.down, 4.5f, ~LayerMask.GetMask("Ignore Raycast"), QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<ThirdPersonPlayerController>() != null) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                normal = hits[i].normal;
                found = true;
            }
        }
        return found;
    }

    public void SnapToGround()
    {
        float curY = transform.position.y;
        Vector3 origin = transform.position + Vector3.up * 25f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 80f, ~LayerMask.GetMask("Ignore Raycast"), QueryTriggerInteraction.Ignore);
        float bestDelta = float.MaxValue;
        float bestY = curY;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<ThirdPersonPlayerController>() != null) continue;
            if (c.transform.IsChildOf(transform)) continue;
            // Pilih permukaan yang paling dekat dengan ketinggian saat ini (hindari atap/pohon).
            float delta = Mathf.Abs(hits[i].point.y - curY);
            if (delta > 4f) continue;
            if (delta < bestDelta)
            {
                bestDelta = delta;
                bestY = hits[i].point.y;
                found = true;
            }
        }
        if (found)
        {
            Vector3 p = transform.position;
            p.y = bestY;
            transform.position = p;
        }
    }
}
