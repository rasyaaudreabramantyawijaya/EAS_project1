using System;
using UnityEngine;

/// <summary>
/// Proyektil sihir untuk serangan jarak jauh pemain maupun Imp Caster AI.
/// Menggunakan RaycastAll terurut agar collider penembak/sekutu tidak menghentikan proyektil di udara.
/// </summary>
public class ProjectileBolt : MonoBehaviour
{
    public float speed = 18f;
    public float damage = 14f;
    public float lifeTime = 3.5f;
    public ElementType element = ElementType.Pyro;
    public bool fromPlayer;

    private Vector3 _dir;
    private float _elapsed;
    private Color _tint = new Color(1f, 0.5f, 0.15f, 1f);

    public void Launch(Vector3 direction, float dmg, ElementType elem, bool isFromPlayer, Color tint)
    {
        _dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        damage = dmg;
        element = elem;
        fromPlayer = isFromPlayer;
        _tint = tint;

        Renderer r = GetComponent<Renderer>();
        if (r != null)
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(urp != null ? urp : Shader.Find("Standard"));
            Color core = Color.Lerp(tint, Color.white, 0.45f);
            m.color = core;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", core);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", tint * 3.0f);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Smooth glowing ribbon trail behind elemental bolt
        TrailRenderer tr = gameObject.AddComponent<TrailRenderer>();
        tr.time = 0.20f;
        tr.minVertexDistance = 0.05f;
        tr.startWidth = 0.22f;
        tr.endWidth = 0.02f;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.material = CombatFXHelper.GetSoftParticleMaterial(Color.white, additive: true);
        CombatFXHelper.SetTrailColor(tr, tint);

        Light ptLight = gameObject.AddComponent<Light>();
        ptLight.type = LightType.Point;
        ptLight.color = tint;
        ptLight.range = 4.2f;
        ptLight.intensity = 2.0f;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        if (_elapsed >= lifeTime)
        {
            Destroy(gameObject);
            return;
        }

        float step = speed * Time.deltaTime;
        RaycastHit[] hits = Physics.RaycastAll(transform.position, _dir, step + 0.35f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || ShouldIgnoreCollider(col)) continue;
                HandleBlockingHit(col, hits[i].point);
                return;
            }
        }

        transform.position += _dir * step;
    }

    private bool ShouldIgnoreCollider(Collider col)
    {
        if (col.transform == transform || col.transform.IsChildOf(transform)) return true;
        if (col.GetComponentInParent<HorseMountController>() != null) return true;

        if (fromPlayer)
        {
            if (col.GetComponentInParent<ThirdPersonPlayerController>() != null) return true;
            if (col.GetComponentInParent<VillageNPCController>() != null) return true;
        }
        else
        {
            if (col.GetComponentInParent<EnemyAIController>() != null) return true;
            VillageNPCController npc = col.GetComponentInParent<VillageNPCController>();
            if (npc != null && (!npc.IsRecruited || npc.IsDowned)) return true;
        }
        return false;
    }

    private void HandleBlockingHit(Collider col, Vector3 point)
    {
        if (fromPlayer)
        {
            EnemyAIController enemy = col.GetComponentInParent<EnemyAIController>();
            if (enemy != null && !enemy.IsDead)
            {
                bool hasReaction = enemy.ElementAura != ElementType.None && enemy.ElementAura != element;
                enemy.TakeDamage(damage, element, transform.position, true);
                if (DDAManager.Instance != null) DDAManager.Instance.RecordPlayerShot(hit: true);
                CombatFXHelper.SpawnHitImpact(point, _tint, isReaction: hasReaction);
                CombatFXHelper.SpawnBurstRing(point, 1.6f, _tint, 0.28f);
                CharacterAudioController.Instance?.PlaySwordHit(hasReaction);
                Destroy(gameObject);
                return;
            }
            if (DDAManager.Instance != null) DDAManager.Instance.RecordPlayerShot(hit: false);
        }
        else
        {
            ThirdPersonPlayerController player = col.GetComponentInParent<ThirdPersonPlayerController>();
            if (player != null && !player.IsDead)
            {
                player.TakeDamage(damage, element, transform.position, false);
                CombatFXHelper.SpawnHitImpact(point, _tint, isReaction: false);
                Destroy(gameObject);
                return;
            }
            VillageNPCController ally = col.GetComponentInParent<VillageNPCController>();
            if (ally != null && ally.IsRecruited && !ally.IsDowned)
            {
                ally.TakeDamage(damage, element, transform.position, false);
                CombatFXHelper.SpawnHitImpact(point, _tint, isReaction: false);
                Destroy(gameObject);
                return;
            }
        }

        CombatFXHelper.SpawnHitImpact(point, _tint, isReaction: false);
        Destroy(gameObject);
    }
}
