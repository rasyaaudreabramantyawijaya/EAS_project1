using UnityEngine;

/// <summary>
/// Pusat SFX karakter: langkah kaki, tapak kuda, lompat/mendarat, dash, ayunan pedang,
/// hit, hurt, ganti karakter, naik/turun kuda, serta SFX musuh/pickup/UI.
/// Clip di-assign oleh Tools -> Project EAS -> 5. Setup Horse Mount, Audio SFX, Health Bars and RPG UI.
/// </summary>
[DisallowMultipleComponent]
public class CharacterAudioController : MonoBehaviour
{
    public static CharacterAudioController Instance { get; private set; }

    [Range(0f, 1f)] public float masterVolume = 0.85f;

    [Header("Sword & Combat")]
    public AudioClip[] swordSwings;
    public AudioClip heavySlash;
    public AudioClip swordHit;
    public AudioClip elementalReaction;

    [Header("Character")]
    public AudioClip[] footsteps;
    public AudioClip jump;
    public AudioClip land;
    public AudioClip dash;
    public AudioClip playerHurt;
    public AudioClip playerSwap;

    [Header("Horse")]
    public AudioClip[] horseHooves;
    public AudioClip horseMount;
    public AudioClip horseNeigh;

    [Header("World / Enemy / UI")]
    public AudioClip enemyAttack;
    public AudioClip enemyDeath;
    public AudioClip pickup;
    public AudioClip uiClick;

    private AudioSource _loco;
    private AudioSource _action;
    private int _lastStep = -1;
    private int _lastHoof = -1;

    /// <summary>Jumlah clip yang ter-assign (dipakai verifikasi).</summary>
    public int LoadedClipCount
    {
        get
        {
            int c = 0;
            c += Count(swordSwings) + Count(footsteps) + Count(horseHooves);
            AudioClip[] singles = { heavySlash, swordHit, elementalReaction, jump, land, dash, playerHurt, playerSwap,
                                    horseMount, horseNeigh, enemyAttack, enemyDeath, pickup, uiClick };
            for (int i = 0; i < singles.Length; i++) if (singles[i] != null) c++;
            return c;
        }
    }

    public int LastPlayedCount { get; private set; }
    public string LastPlayedName { get; private set; } = string.Empty;

    private static int Count(AudioClip[] a)
    {
        if (a == null) return 0;
        int c = 0;
        for (int i = 0; i < a.Length; i++) if (a[i] != null) c++;
        return c;
    }

    private void Awake()
    {
        Instance = this;
        _loco = CreateSource("SFX_Locomotion");
        _action = CreateSource("SFX_Action");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateSource(string n)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.loop = false;
        return s;
    }

    public void SetVolume(float v) => masterVolume = Mathf.Clamp01(v);

    private void Play(AudioSource src, AudioClip clip, float volume, float pitchMin = 0.95f, float pitchMax = 1.05f)
    {
        if (clip == null || src == null) return;
        src.pitch = Random.Range(pitchMin, pitchMax);
        src.PlayOneShot(clip, Mathf.Clamp01(volume) * masterVolume);
        LastPlayedCount++;
        LastPlayedName = clip.name;
    }

    private static AudioClip Pick(AudioClip[] arr, ref int last)
    {
        if (arr == null || arr.Length == 0) return null;
        if (arr.Length == 1) return arr[0];
        int i;
        do { i = Random.Range(0, arr.Length); } while (i == last);
        last = i;
        return arr[i];
    }

    // ------------------------------------------------------------ Locomotion
    public void PlayFootstep(bool sprinting) =>
        Play(_loco, Pick(footsteps, ref _lastStep), sprinting ? 0.55f : 0.38f, 0.92f, 1.08f);

    public void PlayHorseHoof(bool galloping) =>
        Play(_loco, Pick(horseHooves, ref _lastHoof), galloping ? 0.8f : 0.6f, galloping ? 1.0f : 0.9f, galloping ? 1.12f : 1.02f);

    public void PlayJump() => Play(_action, jump, 0.6f);
    public void PlayLand() => Play(_action, land, 0.8f);
    public void PlayDash() => Play(_action, dash, 0.8f);
    public void PlayPlayerHurt() => Play(_action, playerHurt, 0.9f);
    public void PlayCharacterSwap() => Play(_action, playerSwap, 0.7f, 1f, 1f);

    // ------------------------------------------------------------ Sword
    public void PlaySwordSwing(int comboStep)
    {
        if (swordSwings == null || swordSwings.Length == 0) return;
        AudioClip c = swordSwings[Mathf.Abs(comboStep) % swordSwings.Length];
        Play(_action, c, 0.75f, 0.94f, 1.1f);
    }

    public void PlayHeavySlash() => Play(_action, heavySlash, 0.95f, 0.96f, 1.04f);

    public void PlaySwordHit(bool hasReaction)
    {
        Play(_action, swordHit, 0.9f, 0.92f, 1.08f);
        if (hasReaction) Play(_action, elementalReaction, 0.8f, 1f, 1f);
    }

    // ------------------------------------------------------------ Horse
    public void PlayHorseMount(bool mounting) => Play(_action, horseMount, 0.85f, mounting ? 1f : 0.9f, mounting ? 1f : 0.95f);
    public void PlayHorseNeigh() => Play(_action, horseNeigh, 0.85f, 0.96f, 1.06f);

    // ------------------------------------------------------------ World
    public void PlayEnemyAttack(Vector3 pos) => PlayAt(enemyAttack, pos, 0.8f);
    public void PlayEnemyDeath(Vector3 pos) => PlayAt(enemyDeath, pos, 0.9f);
    public void PlayPickup(Vector3 pos) => PlayAt(pickup, pos, 0.9f);
    public void PlayUiClick() => Play(_action, uiClick, 0.7f, 1f, 1f);

    private void PlayAt(AudioClip clip, Vector3 pos, float volume)
    {
        if (clip == null) return;
        AudioSource.PlayClipAtPoint(clip, pos, Mathf.Clamp01(volume) * masterVolume);
        LastPlayedCount++;
        LastPlayedName = clip.name;
    }
}
