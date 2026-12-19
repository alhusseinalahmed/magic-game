using System;
using UnityEngine;

/// <summary>
/// Auto-bootstrapped procedural anime SFX synthesizer & pooled audio manager for Magic Game.
/// Synthesizes crisp, filtered, modern anime spell & movement sounds at 44.1 kHz with zero external
/// assets required — while supporting optional Inspector AudioClip overrides and volume sliders.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class AnimeAudioManager : MonoBehaviour
{
    private const int SampleRate = 44100;
    private const int OneShotPoolSize = 14;

    private static AnimeAudioManager instance;

    [Header("Volume Controls")]
    [Range(0f, 1.5f)] public float masterVolume = 0.85f;
    [Range(0f, 1.5f)] public float spellVolume = 1.0f;
    [Range(0f, 1.5f)] public float movementVolume = 0.85f;

    [Header("Optional Custom AudioClip Overrides")]
    public AudioClip customCleaveTimeStop;
    public AudioClip customCleaveSlash;
    public AudioClip customCleaveSliceHit;
    public AudioClip customSeverSnap;
    public AudioClip customAardCharge;
    public AudioClip customAardBlast;
    public AudioClip customDebrisPop;
    public AudioClip customSlamLaunch;
    public AudioClip customSlamImpact;
    public AudioClip customJump;
    public AudioClip customDoubleJump;
    public AudioClip customWallJump;
    public AudioClip customLand;
    public AudioClip customFootstep;
    public AudioClip customSkid;
    public AudioClip customSpellEquip;

    // Synthesized clips
    private AudioClip clipCleaveTimeStop;
    private AudioClip clipCleaveAimLoop;
    private AudioClip clipCleaveSlash;
    private AudioClip clipCleaveSliceHit;
    private AudioClip clipSeverSnap;
    private AudioClip clipAardCharge;
    private AudioClip clipAardBlast;
    private AudioClip clipDebrisPop;
    private AudioClip clipSlamLaunch;
    private AudioClip clipSlamImpact;
    private AudioClip clipJump;
    private AudioClip clipDoubleJump;
    private AudioClip clipWallJump;
    private AudioClip clipLand;
    private AudioClip clipFootstep;
    private AudioClip clipSkid;
    private AudioClip clipSlideLoop;
    private AudioClip clipWallSlideLoop;
    private AudioClip clipMeadowBreezeLoop;
    private AudioClip clipSpellEquip;
    private AudioClip clipEnemyTelegraph;
    private AudioClip clipShieldClang;
    private AudioClip clipShieldShatter;
    private AudioClip clipProjectileFire;
    private AudioClip clipProjectileDeflect;
    private AudioClip clipPlayerHurt;
    private AudioClip clipWallSplat;
    private AudioClip clipWaveClear;
    private AudioClip clipSlowMoEnter;
    private AudioClip clipSlowMoExit;
    private AudioClip clipSlowMoLoop;
    private AudioClip clipSuperJumpChargeLoop;
    private AudioClip clipSuperJumpLaunch;
    private AudioClip clipHoverEnter;
    private AudioClip clipHoverLoop;
    private AudioClip clipPunchWhoosh;
    private AudioClip clipPunchImpact;
    private AudioClip clipSeriousPunchBoom;
    private AudioClip clipPropShatter;
    private AudioClip clipFistDeflect;
    private AudioClip clipPickaxeSwing;
    private AudioClip clipRockHit;
    private AudioClip clipBlockBreak;
    private AudioClip clipOreBreak;
    private AudioClip clipGemPickup;
    private AudioClip clipCoinCashout;
    private AudioClip clipUpgradePurchase;
    private AudioClip clipGeodeJackpot;

    private AudioSource[] oneShotPool;
    private int poolCursor;

    private AudioSource cleaveHumSource;
    private AudioSource slideLoopSource;
    private AudioSource wallSlideLoopSource;
    private AudioSource meadowBreezeSource;
    private AudioSource slowMoLoopSource;
    private AudioSource superJumpChargeSource;
    private AudioSource hoverLoopSource;

    private float targetCleaveHumVol;
    private float targetSlideVol;
    private float targetWallSlideVol;
    private float targetMeadowBreezeVol;
    private float targetSlowMoVol;
    private float targetSuperChargeVol;
    private float targetSuperChargePitch = 1f;
    private float targetHoverVol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static AnimeAudioManager EnsureInstance()
    {
        if (instance != null) return instance;

        instance = FindAnyObjectByType<AnimeAudioManager>();
        if (instance == null)
        {
            GameObject host = new GameObject("[AnimeAudioManager]");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<AnimeAudioManager>();
        }
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        SetupSources();
        SynthesizeAllClips();
    }

    private void SetupSources()
    {
        oneShotPool = new AudioSource[OneShotPoolSize];
        for (int i = 0; i < OneShotPoolSize; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f; // Crisp 2.5D stereo arcade feel
            src.ignoreListenerPause = true;
            oneShotPool[i] = src;
        }

        cleaveHumSource = CreateLoopSource();
        slideLoopSource = CreateLoopSource();
        wallSlideLoopSource = CreateLoopSource();
        meadowBreezeSource = CreateLoopSource();
        slowMoLoopSource = CreateLoopSource();
        superJumpChargeSource = CreateLoopSource();
        hoverLoopSource = CreateLoopSource();
    }

    private AudioSource CreateLoopSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.volume = 0f;
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        return src;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        FadeLoop(cleaveHumSource, clipCleaveAimLoop, targetCleaveHumVol * masterVolume * spellVolume, dt * 12f);
        FadeLoop(slideLoopSource, clipSlideLoop, targetSlideVol * masterVolume * movementVolume, dt * 14f);
        FadeLoop(wallSlideLoopSource, clipWallSlideLoop, targetWallSlideVol * masterVolume * movementVolume, dt * 14f);
        FadeLoop(meadowBreezeSource, clipMeadowBreezeLoop, targetMeadowBreezeVol * masterVolume, dt * 1.5f);
        FadeLoop(slowMoLoopSource, clipSlowMoLoop, targetSlowMoVol * masterVolume * movementVolume, dt * 8f);
        FadeLoop(superJumpChargeSource, clipSuperJumpChargeLoop, targetSuperChargeVol * masterVolume * movementVolume, dt * 16f);
        if (superJumpChargeSource != null)
            superJumpChargeSource.pitch = Mathf.Lerp(superJumpChargeSource.pitch, targetSuperChargePitch, dt * 14f);
        FadeLoop(hoverLoopSource, clipHoverLoop, targetHoverVol * masterVolume * spellVolume, dt * 10f);
    }

    private void FadeLoop(AudioSource src, AudioClip clip, float targetVol, float step)
    {
        if (src == null || clip == null) return;
        if (targetVol > 0.005f && !src.isPlaying)
        {
            src.clip = clip;
            src.Play();
        }

        src.volume = Mathf.MoveTowards(src.volume, targetVol, step);

        if (src.volume <= 0.002f && targetVol <= 0.002f && src.isPlaying)
            src.Stop();
    }

    private void PlayOneShot(AudioClip custom, AudioClip synth, float volume, float pitchMin = 0.96f, float pitchMax = 1.04f)
    {
        AudioClip clip = custom != null ? custom : synth;
        if (clip == null || oneShotPool == null) return;

        AudioSource src = oneShotPool[poolCursor];
        poolCursor = (poolCursor + 1) % oneShotPool.Length;

        src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
        src.volume = Mathf.Clamp01(volume * masterVolume);
        src.PlayOneShot(clip);
    }

    // -------------------------------------------------------------------------
    // PUBLIC ONE-LINER PLAYBACK API
    // -------------------------------------------------------------------------
    public static void PlayCleaveTimeStop()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customCleaveTimeStop, m.clipCleaveTimeStop, 0.72f * m.spellVolume, 0.98f, 1.02f);
    }

    public static void SetCleaveAimHum(bool active)
    {
        EnsureInstance().targetCleaveHumVol = active ? 0.22f : 0f;
    }

    public static void PlayCleaveSlash(bool slicedAnyTarget)
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customCleaveSlash, m.clipCleaveSlash, 0.82f * m.spellVolume, 0.94f, 1.08f);
        if (slicedAnyTarget)
            m.PlayOneShot(m.customCleaveSliceHit, m.clipCleaveSliceHit, 0.90f * m.spellVolume, 0.92f, 1.08f);
    }

    public static void PlaySeverSnap()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customSeverSnap, m.clipSeverSnap, 0.52f * m.spellVolume, 0.90f, 1.15f);
    }

    public static void PlayAardCharge()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customAardCharge, m.clipAardCharge, 0.48f * m.spellVolume, 0.96f, 1.05f);
    }

    public static void PlayAardBlast()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customAardBlast, m.clipAardBlast, 0.92f * m.spellVolume, 0.94f, 1.05f);
    }

    public static void PlayDebrisPop()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customDebrisPop, m.clipDebrisPop, 0.34f * m.spellVolume, 0.85f, 1.30f);
    }

    public static void PlaySlamLaunch()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customSlamLaunch, m.clipSlamLaunch, 0.68f * m.movementVolume, 0.95f, 1.06f);
    }

    public static void PlaySlamImpact(float intensity = 1f)
    {
        var m = EnsureInstance();
        float vol = Mathf.Clamp(0.85f * intensity, 0.65f, 1.0f) * m.spellVolume;
        m.PlayOneShot(m.customSlamImpact, m.clipSlamImpact, vol, 0.92f, 1.04f);
    }

    public static void PlayJump()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customJump, m.clipJump, 0.42f * m.movementVolume, 0.94f, 1.08f);
    }

    public static void PlayDoubleJump()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customDoubleJump, m.clipDoubleJump, 0.62f * m.movementVolume, 0.97f, 1.06f);
    }

    public static void PlayWallJump()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customWallJump, m.clipWallJump, 0.56f * m.movementVolume, 0.95f, 1.10f);
    }

    public static void PlayLand(float intensity = 0.7f)
    {
        var m = EnsureInstance();
        float vol = Mathf.Clamp(0.28f + intensity * 0.42f, 0.25f, 0.72f) * m.movementVolume;
        m.PlayOneShot(m.customLand, m.clipLand, vol, 0.88f, 1.08f);
    }

    public static void PlayFootstep()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customFootstep, m.clipFootstep, 0.26f * m.movementVolume, 0.85f, 1.18f);
    }

    public static void PlaySkid()
    {
        var m = EnsureInstance();
        m.PlayOneShot(m.customSkid, m.clipSkid, 0.36f * m.movementVolume, 0.92f, 1.12f);
    }

    public static void SetSlideLoop(bool active)
    {
        EnsureInstance().targetSlideVol = active ? 0.32f : 0f;
    }

    public static void SetWallSlideLoop(bool active)
    {
        EnsureInstance().targetWallSlideVol = active ? 0.24f : 0f;
    }

    public static void SetMeadowBreeze(bool active)
    {
        if (instance == null && !active) return;
        EnsureInstance().targetMeadowBreezeVol = active ? 0.08f : 0f;
    }

    public static void PlaySpellEquip(int slotIndex)
    {
        var m = EnsureInstance();
        float pitch = 0.95f + Mathf.Clamp(slotIndex, 0, 8) * 0.06f;
        m.PlayOneShot(m.customSpellEquip, m.clipSpellEquip, 0.42f * m.spellVolume, pitch, pitch + 0.02f);
    }

    public static void PlayEnemyTelegraph()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipEnemyTelegraph, 0.48f * m.spellVolume, 0.96f, 1.08f);
    }

    public static void PlayShieldClang()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipShieldClang, 0.72f * m.spellVolume, 0.94f, 1.06f);
    }

    public static void PlayShieldShatter()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipShieldShatter, 0.88f * m.spellVolume, 0.95f, 1.05f);
    }

    public static void PlayProjectileFire()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipProjectileFire, 0.46f * m.spellVolume, 0.92f, 1.12f);
    }

    public static void PlayProjectileDeflect()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipProjectileDeflect, 0.82f * m.spellVolume, 0.98f, 1.08f);
    }

    public static void PlayPlayerHurt()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipPlayerHurt, 0.82f * m.spellVolume, 0.94f, 1.04f);
    }

    public static void PlayWallSplat()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipWallSplat, 0.68f * m.spellVolume, 0.90f, 1.10f);
    }

    public static void PlayWaveClear()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipWaveClear, 0.65f * m.spellVolume, 1.0f, 1.0f);
    }

    public static void PlaySlowMoEnter()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipSlowMoEnter, 0.42f * m.movementVolume, 0.98f, 1.02f);
    }

    public static void PlaySlowMoExit()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipSlowMoExit, 0.34f * m.movementVolume, 0.98f, 1.03f);
    }

    public static void SetIdleSlowMoLoop(bool active)
    {
        if (instance == null && !active) return;
        EnsureInstance().targetSlowMoVol = active ? 0.28f : 0f;
    }

    public static void SetSuperJumpCharge(bool active, float charge01)
    {
        if (instance == null && !active) return;
        var m = EnsureInstance();
        m.targetSuperChargeVol = active ? Mathf.Lerp(0.22f, 0.54f, Mathf.Clamp01(charge01)) : 0f;
        m.targetSuperChargePitch = Mathf.Lerp(0.82f, 1.78f, Mathf.Clamp01(charge01));
    }

    public static void PlaySuperJumpLaunch(float charge01 = 1f)
    {
        var m = EnsureInstance();
        float vol = Mathf.Lerp(0.62f, 1.0f, Mathf.Clamp01(charge01)) * m.spellVolume;
        float pitch = Mathf.Lerp(0.88f, 1.12f, Mathf.Clamp01(charge01));
        m.PlayOneShot(null, m.clipSuperJumpLaunch, vol, pitch - 0.02f, pitch + 0.02f);
    }

    public static void PlayHoverEnter()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipHoverEnter, 0.44f * m.spellVolume, 0.94f, 1.06f);
    }

    public static void SetHoverLoop(bool active)
    {
        if (instance == null && !active) return;
        EnsureInstance().targetHoverVol = active ? 0.34f : 0f;
    }

    public static void PlayPunchWhoosh(int comboStep, float barrageHeat = 0f)
    {
        var m = EnsureInstance();
        float p = 0.92f + Mathf.Clamp(comboStep, 0, 3) * 0.06f + Mathf.Clamp01(barrageHeat) * 0.34f;
        float vol = Mathf.Lerp(0.56f, 0.44f, barrageHeat) * m.spellVolume;
        m.PlayOneShot(null, m.clipPunchWhoosh, vol, p - 0.04f, p + 0.04f);
    }

    public static void PlayPunchImpact(float intensity = 1f)
    {
        var m = EnsureInstance();
        float vol = Mathf.Clamp(0.68f * intensity, 0.45f, 1.0f) * m.spellVolume;
        float p = Mathf.Lerp(1.12f, 0.84f, Mathf.Clamp01(intensity - 0.5f));
        m.PlayOneShot(null, m.clipPunchImpact, vol, p - 0.04f, p + 0.04f);
    }

    public static void PlaySeriousPunchBoom()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipSeriousPunchBoom, 1.0f * m.spellVolume, 0.95f, 1.03f);
    }

    public static void PlayPropShatter()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipPropShatter, 0.72f * m.spellVolume, 0.86f, 1.16f);
    }

    public static void PlayFistDeflect()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipFistDeflect, 0.86f * m.spellVolume, 0.96f, 1.06f);
    }

    public static void PlayPickaxeSwing(float pitchScale = 1f)
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipPickaxeSwing, 0.42f * m.movementVolume, 0.94f * pitchScale, 1.06f * pitchScale);
    }

    public static void PlayRockHit(float hardness01 = 0.5f)
    {
        var m = EnsureInstance();
        float p = Mathf.Lerp(0.86f, 1.24f, Mathf.Clamp01(hardness01));
        m.PlayOneShot(null, m.clipRockHit, 0.64f * m.spellVolume, p - 0.05f, p + 0.05f);
    }

    public static void PlayBlockBreak(bool isOre)
    {
        var m = EnsureInstance();
        AudioClip c = isOre ? m.clipOreBreak : m.clipBlockBreak;
        m.PlayOneShot(null, c, (isOre ? 0.78f : 0.68f) * m.spellVolume, 0.92f, 1.08f);
    }

    public static void PlayGemPickup(int streak = 0)
    {
        var m = EnsureInstance();
        // Rising pentatonic scale for hyper-addictive gem collection dopamine!
        float[] pentatonic = { 1.0f, 1.122f, 1.26f, 1.498f, 1.682f, 2.0f, 2.245f, 2.52f };
        float pitch = pentatonic[Mathf.Clamp(streak, 0, pentatonic.Length - 1)];
        m.PlayOneShot(null, m.clipGemPickup, 0.54f * m.spellVolume, pitch, pitch * 1.02f);
    }

    public static void PlayCoinCashout(int streak = 0)
    {
        var m = EnsureInstance();
        float pitch = 1.0f + Mathf.Min(streak, 16) * 0.055f;
        m.PlayOneShot(null, m.clipCoinCashout, 0.58f * m.spellVolume, pitch, pitch * 1.02f);
    }

    public static void PlayUpgradePurchase()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipUpgradePurchase, 0.82f * m.spellVolume, 0.98f, 1.02f);
    }

    public static void PlayGeodeJackpot()
    {
        var m = EnsureInstance();
        m.PlayOneShot(null, m.clipGeodeJackpot, 0.94f * m.spellVolume, 0.97f, 1.03f);
    }

    // -------------------------------------------------------------------------
    // PROCEDURAL ANIME AUDIO SYNTHESIZER (44.1 kHz Filtered DSP)
    // -------------------------------------------------------------------------
    private void SynthesizeAllClips()
    {
        clipCleaveTimeStop = BuildCleaveTimeStop();
        clipCleaveAimLoop = BuildCleaveAimLoop();
        clipCleaveSlash = BuildCleaveSlash();
        clipCleaveSliceHit = BuildCleaveSliceHit();
        clipSeverSnap = BuildSeverSnap();
        clipAardCharge = BuildAardCharge();
        clipAardBlast = BuildAardBlast();
        clipDebrisPop = BuildDebrisPop();
        clipSlamLaunch = BuildSlamLaunch();
        clipSlamImpact = BuildSlamImpact();
        clipJump = BuildJump();
        clipDoubleJump = BuildDoubleJump();
        clipWallJump = BuildWallJump();
        clipLand = BuildLand();
        clipFootstep = BuildFootstep();
        clipSkid = BuildSkid();
        clipSlideLoop = BuildScrapeLoop("SFX_SlideLoop", 1.1f, 680f, 1800f, 101);
        clipWallSlideLoop = BuildScrapeLoop("SFX_WallSlideLoop", 1.1f, 920f, 2400f, 202);
        clipMeadowBreezeLoop = BuildScrapeLoop("SFX_MeadowBreeze", 2.4f, 190f, 520f, 303);
        clipSpellEquip = BuildSpellEquip();
        clipEnemyTelegraph = BuildEnemyTelegraph();
        clipShieldClang = BuildShieldClang();
        clipShieldShatter = BuildShieldShatter();
        clipProjectileFire = BuildProjectileFire();
        clipProjectileDeflect = BuildProjectileDeflect();
        clipPlayerHurt = BuildPlayerHurt();
        clipWallSplat = BuildWallSplat();
        clipWaveClear = BuildWaveClear();
        clipSlowMoEnter = BuildSlowMoEnter();
        clipSlowMoExit = BuildSlowMoExit();
        clipSlowMoLoop = BuildSlowMoLoop();
        clipSuperJumpChargeLoop = BuildSuperJumpChargeLoop();
        clipSuperJumpLaunch = BuildSuperJumpLaunch();
        clipHoverEnter = BuildHoverEnter();
        clipHoverLoop = BuildHoverLoop();
        clipPunchWhoosh = BuildPunchWhoosh();
        clipPunchImpact = BuildPunchImpact();
        clipSeriousPunchBoom = BuildSeriousPunchBoom();
        clipPropShatter = BuildPropShatter();
        clipFistDeflect = BuildFistDeflect();
        clipPickaxeSwing = BuildPickaxeSwing();
        clipRockHit = BuildRockHit();
        clipBlockBreak = BuildBlockBreak();
        clipOreBreak = BuildOreBreak();
        clipGemPickup = BuildGemPickup();
        clipCoinCashout = BuildCoinCashout();
        clipUpgradePurchase = BuildUpgradePurchase();
        clipGeodeJackpot = BuildGeodeJackpot();
    }

    // 1. Anime Time-Freeze Bass Drop + Glass Harmonic Chime
    private AudioClip BuildCleaveTimeStop()
    {
        float dur = 0.44f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f, phaseSub = 0f, phaseGlass1 = 0f, phaseGlass2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Deep diving sub-drop (170 Hz -> 34 Hz)
            float subFreq = Mathf.Lerp(175f, 34f, Mathf.Pow(u, 0.45f));
            phaseSub += (2f * Mathf.PI * subFreq) / SampleRate;
            float sub = Mathf.Sin(phaseSub) * Mathf.Exp(-u * 2.8f) * Mathf.Clamp01(t / 0.012f);

            // Descending crystal clock harmonic
            float gFreq1 = Mathf.Lerp(1480f, 920f, u);
            float gFreq2 = Mathf.Lerp(2217f, 1380f, u);
            phaseGlass1 += (2f * Mathf.PI * gFreq1) / SampleRate;
            phaseGlass2 += (2f * Mathf.PI * gFreq2) / SampleRate;
            float glass = (Mathf.Sin(phaseGlass1) * 0.5f + Mathf.Sin(phaseGlass2) * 0.35f) * Mathf.Exp(-u * 4.5f) * 0.35f;

            // Air vacuum suck-in filtered noise
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = Mathf.Lerp(1800f, 160f, u);
            float alpha = Mathf.Clamp01(cutoff / (cutoff + SampleRate / (2f * Mathf.PI)));
            lp += alpha * (white - lp);
            float air = lp * Mathf.Sin(u * Mathf.PI) * 0.45f;

            data[i] = SoftClip((sub * 0.85f + glass + air) * 1.15f);
        }
        return CreateClip("SFX_CleaveTimeStop", data);
    }

    // 2. Hypnotic Low Arcane Hum Loop during Cleave Aim
    private AudioClip BuildCleaveAimLoop()
    {
        float dur = 1.6f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            // Exact integer cycles over 1.6s so loop seam is 100% click-free!
            float f1 = 55f;   // 88 cycles
            float f2 = 110f;  // 176 cycles
            float f3 = 330f;  // 528 cycles
            float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * (2.5f) * t);

            float s = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.25f
                    + Mathf.Sin(2f * Mathf.PI * f3 * t) * 0.12f * lfo;
            data[i] = s * 0.55f;
        }
        return CreateClip("SFX_CleaveAimLoop", data);
    }

    // 3. Razor Anime Katana Air-Slash + High Steel Shimmer
    private AudioClip BuildCleaveSlash()
    {
        float dur = 0.28f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(22);
        float lp1 = 0f, lp2 = 0f;
        float p1 = 0f, p2 = 0f, p3 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Bandpass noise sweep: razor-fast high-to-mid air rip
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float hiCut = Mathf.Lerp(5200f, 620f, Mathf.Pow(u, 0.55f));
            float loCut = Mathf.Lerp(1400f, 180f, u);
            lp1 += CutoffAlpha(hiCut) * (white - lp1);
            lp2 += CutoffAlpha(loCut) * (lp1 - lp2);
            float whoosh = (lp1 - lp2) * Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-u * 4.2f) * 1.45f;

            // Metallic blade shimmer harmonics
            float fBase = Mathf.Lerp(2650f, 1950f, u);
            p1 += (2f * Mathf.PI * fBase) / SampleRate;
            p2 += (2f * Mathf.PI * (fBase * 1.48f)) / SampleRate;
            p3 += (2f * Mathf.PI * (fBase * 2.13f)) / SampleRate;
            float steel = (Mathf.Sin(p1) * 0.5f + Mathf.Sin(p2) * 0.35f + Mathf.Sin(p3) * 0.2f)
                        * Mathf.Exp(-u * 7.5f) * 0.42f;

            data[i] = SoftClip(whoosh + steel);
        }
        return CreateClip("SFX_CleaveSlash", data);
    }

    // 4. Molten Sever Impact Crunch + Sub Punch + Ember Sizzle
    private AudioClip BuildCleaveSliceHit()
    {
        float dur = 0.38f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(33);
        float lp = 0f, hpLp = 0f, phaseSub = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Tight punchy sub impact
            float subFreq = Mathf.Lerp(145f, 40f, Mathf.Pow(u, 0.4f));
            phaseSub += (2f * Mathf.PI * subFreq) / SampleRate;
            float punch = Mathf.Sin(phaseSub) * Mathf.Exp(-u * 5.2f) * 0.85f;

            // Crisp molten crackle & stone/crystal shear
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(3400f) * (white - lp);
            hpLp += CutoffAlpha(950f) * (lp - hpLp);
            float crunch = (lp - hpLp) * Mathf.Exp(-u * 9.5f) * 1.25f;

            // Delicate ember sizzle tail
            float sizzle = (white - lp) * Mathf.Exp(-u * 3.8f) * 0.22f;

            data[i] = SoftClip((punch + crunch + sizzle) * 1.2f);
        }
        return CreateClip("SFX_CleaveSliceHit", data);
    }

    // 5. Crisp Metallic Spark Pop when CleaveHangEffect releases top half
    private AudioClip BuildSeverSnap()
    {
        float dur = 0.16f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(44);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float ring = (Mathf.Sin(2f * Mathf.PI * 1950f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 3120f * t))
                       * Mathf.Exp(-u * 9f) * 0.45f;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(2400f) * (white - lp);
            float snap = lp * Mathf.Exp(-u * 14f) * 0.7f;
            data[i] = SoftClip(ring + snap);
        }
        return CreateClip("SFX_SeverSnap", data);
    }

    // 6. Aard Telekinetic Wind Inhale Charge
    private AudioClip BuildAardCharge()
    {
        float dur = 0.28f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(55);
        float lp1 = 0f, lp2 = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float center = Mathf.Lerp(350f, 1600f, u);
            lp1 += CutoffAlpha(center * 1.4f) * (white - lp1);
            lp2 += CutoffAlpha(center * 0.6f) * (lp1 - lp2);
            float env = Mathf.Sin(u * Mathf.PI);

            float toneF = Mathf.Lerp(260f, 640f, u);
            phase += (2f * Mathf.PI * toneF) / SampleRate;
            float hum = Mathf.Sin(phase) * env * 0.25f;

            data[i] = SoftClip((lp1 - lp2) * env * 0.9f + hum);
        }
        return CreateClip("SFX_AardCharge", data);
    }

    // 7. Massive Witcher-Style Telekinetic THOOM-WHOOSH Blast
    private AudioClip BuildAardBlast()
    {
        float dur = 0.48f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(66);
        float lp1 = 0f, lp2 = 0f, phaseSub = 0f, phaseArc = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Deep telekinetic sub-shockwave (140 Hz -> 28 Hz)
            float subFreq = Mathf.Lerp(140f, 28f, Mathf.Pow(u, 0.35f));
            phaseSub += (2f * Mathf.PI * subFreq) / SampleRate;
            float thoom = Mathf.Sin(phaseSub) * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-u * 3.8f) * 1.15f;

            // Wide roaring air pressure wave
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float hiCut = Mathf.Lerp(3200f, 280f, Mathf.Pow(u, 0.55f));
            float loCut = Mathf.Lerp(180f, 65f, u);
            lp1 += CutoffAlpha(hiCut) * (white - lp1);
            lp2 += CutoffAlpha(loCut) * (lp1 - lp2);
            float gust = (lp1 - lp2) * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-u * 3.4f) * 1.15f;

            // Shimmering cyan arcane tail
            float arcF = Mathf.Lerp(820f, 440f, u);
            phaseArc += (2f * Mathf.PI * arcF) / SampleRate;
            float shimmer = Mathf.Sin(phaseArc) * Mathf.Exp(-u * 5.2f) * 0.22f;

            data[i] = SoftClip((thoom + gust + shimmer) * 1.1f);
        }
        return CreateClip("SFX_AardBlast", data);
    }

    // 8. Delicate Crystalline Arcane Debris Pop
    private AudioClip BuildDebrisPop()
    {
        float dur = 0.14f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f = Mathf.Lerp(1150f, 2400f, Mathf.Pow(u, 0.6f));
            phase += (2f * Mathf.PI * f) / SampleRate;
            float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-u * 8.5f);
            data[i] = Mathf.Sin(phase) * env * 0.65f;
        }
        return CreateClip("SFX_DebrisPop", data);
    }

    // 9. Rocket Ground-Slam Downward Meteor Launch Whoosh
    private AudioClip BuildSlamLaunch()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(77);
        float lp1 = 0f, lp2 = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float f = Mathf.Lerp(780f, 165f, Mathf.Pow(u, 0.5f));
            phase += (2f * Mathf.PI * f) / SampleRate;
            float zip = Mathf.Sin(phase) * Mathf.Exp(-u * 4.5f) * 0.55f;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += CutoffAlpha(Mathf.Lerp(2600f, 450f, u)) * (white - lp1);
            lp2 += CutoffAlpha(240f) * (lp1 - lp2);
            float jet = (lp1 - lp2) * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-u * 3.0f) * 1.15f;

            data[i] = SoftClip(zip + jet);
        }
        return CreateClip("SFX_SlamLaunch", data);
    }

    // 10. Earth-Shattering Ground-Slam Meteor Impact BOOM + Stone Shatter
    private AudioClip BuildSlamImpact()
    {
        float dur = 0.56f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(88);
        float lpSub = 0f, lpCrack = 0f, hpCrack = 0f, phaseSub = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Chest-thumping meteor sub-drop (125 Hz -> 24 Hz)
            float subF = Mathf.Lerp(125f, 24f, Mathf.Pow(u, 0.32f));
            phaseSub += (2f * Mathf.PI * subF) / SampleRate;
            float boom = Mathf.Sin(phaseSub) * Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-u * 3.2f) * 1.35f;

            // Stone crack transient
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lpCrack += CutoffAlpha(2800f) * (white - lpCrack);
            hpCrack += CutoffAlpha(520f) * (lpCrack - hpCrack);
            float crack = (lpCrack - hpCrack) * Mathf.Exp(-u * 10.5f) * 1.2f;

            // Low rolling castle brick rumble
            lpSub += CutoffAlpha(190f) * (white - lpSub);
            float rumble = lpSub * Mathf.Exp(-u * 2.8f) * 1.1f;

            data[i] = SoftClip((boom + crack + rumble) * 1.15f);
        }
        return CreateClip("SFX_SlamImpact", data);
    }

    // 11. Snappy Upward Ground Jump Whoosh
    private AudioClip BuildJump()
    {
        float dur = 0.16f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(91);
        float lp = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float f = Mathf.Lerp(150f, 360f, u);
            phase += (2f * Mathf.PI * f) / SampleRate;
            float pop = Mathf.Sin(phase) * Mathf.Exp(-u * 7f) * 0.45f;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(700f, 2200f, u)) * (white - lp);
            float air = lp * Mathf.Sin(u * Mathf.PI) * 0.55f;

            data[i] = SoftClip(pop + air);
        }
        return CreateClip("SFX_Jump", data);
    }

    // 12. Crisp Arcane Mana-Ring Double Jump Chime + Air Kick
    private AudioClip BuildDoubleJump()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(92);
        float lp = 0f, p1 = 0f, p2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            // Bright arcane fifth interval shimmer (587 Hz -> 740 Hz + 880 Hz -> 1110 Hz)
            float f1 = Mathf.Lerp(587f, 784f, Mathf.Pow(u, 0.5f));
            float f2 = Mathf.Lerp(880f, 1175f, Mathf.Pow(u, 0.5f));
            p1 += (2f * Mathf.PI * f1) / SampleRate;
            p2 += (2f * Mathf.PI * f2) / SampleRate;
            float chime = (Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.3f) * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-u * 5.2f);

            // Air-kick snap
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(1200f, 3400f, u)) * (white - lp);
            float kick = lp * Mathf.Exp(-u * 8.5f) * 0.75f;

            data[i] = SoftClip(chime + kick);
        }
        return CreateClip("SFX_DoubleJump", data);
    }

    // 13. Sharp Boot-on-Brick Wall-Jump Slap + Kick
    private AudioClip BuildWallJump()
    {
        float dur = 0.18f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(93);
        float lp = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float f = Mathf.Lerp(210f, 440f, u);
            phase += (2f * Mathf.PI * f) / SampleRate;
            float slap = Mathf.Sin(phase) * Mathf.Exp(-u * 8.5f) * 0.65f;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(1800f) * (white - lp);
            float grit = lp * Mathf.Exp(-u * 12f) * 0.85f;

            data[i] = SoftClip(slap + grit);
        }
        return CreateClip("SFX_WallJump", data);
    }

    // 14. Grounded Boot-on-Stone Landing Thud
    private AudioClip BuildLand()
    {
        float dur = 0.18f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(94);
        float lp = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float f = Mathf.Lerp(135f, 48f, Mathf.Pow(u, 0.45f));
            phase += (2f * Mathf.PI * f) / SampleRate;
            float thud = Mathf.Sin(phase) * Mathf.Exp(-u * 8f) * 0.85f;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(950f) * (white - lp);
            float stone = lp * Mathf.Exp(-u * 13f) * 0.65f;

            data[i] = SoftClip(thud + stone);
        }
        return CreateClip("SFX_Land", data);
    }

    // 15. Soft Grassy Meadow Footstep (gentle earthy pat + light grass brush)
    private AudioClip BuildFootstep()
    {
        float dur = 0.095f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(95);
        float lp1 = 0f, lp2 = 0f, phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;

            float f = Mathf.Lerp(145f, 62f, u);
            phase += (2f * Mathf.PI * f) / SampleRate;
            float pat = Mathf.Sin(phase) * Mathf.Exp(-u * 13f) * 0.45f;

            // Airy grass blade rustle
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += CutoffAlpha(2800f) * (white - lp1);
            lp2 += CutoffAlpha(900f) * (lp1 - lp2);
            float rustle = (lp1 - lp2) * Mathf.Sin(u * Mathf.PI) * 0.52f;

            data[i] = SoftClip(pat + rustle);
        }
        return CreateClip("SFX_Footstep", data);
    }

    // 16. High-Speed Turnaround Gravel Skid Scrape
    private AudioClip BuildSkid()
    {
        float dur = 0.16f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(96);
        float lp1 = 0f, lp2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += CutoffAlpha(2400f) * (white - lp1);
            lp2 += CutoffAlpha(650f) * (lp1 - lp2);
            data[i] = SoftClip((lp1 - lp2) * Mathf.Sin(u * Mathf.PI) * 0.9f);
        }
        return CreateClip("SFX_Skid", data);
    }

    // 17. Seamless Stone-Scrape Loop (Crouch-Slide & Wall-Slide)
    private AudioClip BuildScrapeLoop(string name, float dur, float lowCut, float highCut, int seed)
    {
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] raw = new float[n];
        var rng = new System.Random(seed);
        float lp1 = 0f, lp2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += CutoffAlpha(highCut) * (white - lp1);
            lp2 += CutoffAlpha(lowCut) * (lp1 - lp2);
            raw[i] = (lp1 - lp2) * 0.85f;
        }

        // Crossfade loop ends smoothly so loop is click-free
        int fadeSamples = Mathf.Min(2200, n / 8);
        for (int i = 0; i < fadeSamples; i++)
        {
            float a = i / (float)fadeSamples;
            raw[i] = Mathf.Lerp(raw[n - fadeSamples + i], raw[i], a);
        }
        return CreateClip(name, raw);
    }

    // 18. Crisp Magical Hotbar Equip Chime
    private AudioClip BuildSpellEquip()
    {
        float dur = 0.14f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float s = (Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.32f)
                    * Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-u * 8.5f);
            data[i] = s * 0.7f;
        }
        return CreateClip("SFX_SpellEquip", data);
    }

    // 19. Crisp Anime Enemy Attack Warning Glint
    private AudioClip BuildEnemyTelegraph()
    {
        float dur = 0.22f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f1 = Mathf.Lerp(1040f, 1560f, Mathf.Pow(u, 0.6f));
            p1 += (2f * Mathf.PI * f1) / SampleRate;
            p2 += (2f * Mathf.PI * (f1 * 1.5f)) / SampleRate;
            float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-u * 5.5f);
            data[i] = SoftClip((Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.35f) * env);
        }
        return CreateClip("SFX_EnemyTelegraph", data);
    }

    // 20. Metallic Arcane Barrier Deflection Clang (Cleave hits active shield!)
    private AudioClip BuildShieldClang()
    {
        float dur = 0.28f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-u * 6.5f);
            float bell = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.5f
                       + Mathf.Sin(2f * Mathf.PI * 1190f * t) * 0.4f
                       + Mathf.Sin(2f * Mathf.PI * 1840f * t) * 0.3f;
            data[i] = SoftClip(bell * env * 1.25f);
        }
        return CreateClip("SFX_ShieldClang", data);
    }

    // 21. Dramatic Crystalline Arcane Shield Shatter + Sub Burst!
    private AudioClip BuildShieldShatter()
    {
        float dur = 0.48f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(404);
        float lp = 0f, hp = 0f, pSub = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float subF = Mathf.Lerp(150f, 38f, Mathf.Pow(u, 0.38f));
            pSub += (2f * Mathf.PI * subF) / SampleRate;
            float boom = Mathf.Sin(pSub) * Mathf.Exp(-u * 4.5f) * 0.9f;

            // Glass-crystal shards shimmering
            float shards = (Mathf.Sin(2f * Mathf.PI * 2420f * t) * 0.4f
                          + Mathf.Sin(2f * Mathf.PI * 3310f * t) * 0.32f
                          + Mathf.Sin(2f * Mathf.PI * 4680f * t) * 0.22f) * Mathf.Exp(-u * 5.2f);

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(5200f) * (white - lp);
            hp += CutoffAlpha(1500f) * (lp - hp);
            float crackle = (lp - hp) * Mathf.Exp(-u * 7.5f) * 1.1f;

            data[i] = SoftClip((boom + shards + crackle) * 1.15f);
        }
        return CreateClip("SFX_ShieldShatter", data);
    }

    // 22. Arcane Bolt Fire Cast
    private AudioClip BuildProjectileFire()
    {
        float dur = 0.22f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(505);
        float lp = 0f, p = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f = Mathf.Lerp(920f, 320f, Mathf.Pow(u, 0.5f));
            p += (2f * Mathf.PI * f) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(2400f) * (white - lp);
            data[i] = SoftClip((Mathf.Sin(p) * 0.55f + lp * 0.55f) * Mathf.Exp(-u * 5.5f));
        }
        return CreateClip("SFX_ProjectileFire", data);
    }

    // 23. Ultra-Satisfying Aard Projectile Deflect Ping-Boom!
    private AudioClip BuildProjectileDeflect()
    {
        float dur = 0.32f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f1 = Mathf.Lerp(740f, 1480f, Mathf.Pow(u, 0.4f));
            p1 += (2f * Mathf.PI * f1) / SampleRate;
            p2 += (2f * Mathf.PI * (f1 * 1.5f)) / SampleRate;
            float chime = (Mathf.Sin(p1) * 0.6f + Mathf.Sin(p2) * 0.4f) * Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-u * 5.5f);
            float sub = Mathf.Sin(2f * Mathf.PI * 120f * t) * Mathf.Exp(-u * 10f) * 0.65f;
            data[i] = SoftClip((chime + sub) * 1.25f);
        }
        return CreateClip("SFX_ProjectileDeflect", data);
    }

    // 24. Player Hurt Thud
    private AudioClip BuildPlayerHurt()
    {
        float dur = 0.28f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(606);
        float lp = 0f, p = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f = Mathf.Lerp(160f, 52f, u);
            p += (2f * Mathf.PI * f) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(950f) * (white - lp);
            data[i] = SoftClip((Mathf.Sin(p) * 0.9f + lp * 0.6f) * Mathf.Exp(-u * 5.8f) * 1.2f);
        }
        return CreateClip("SFX_PlayerHurt", data);
    }

    // 25. Enemy Wall-Splat Crunch
    private AudioClip BuildWallSplat()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(707);
        float lp = 0f, p = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            float f = Mathf.Lerp(130f, 42f, u);
            p += (2f * Mathf.PI * f) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(1600f) * (white - lp);
            data[i] = SoftClip((Mathf.Sin(p) * 0.85f + lp * 0.9f) * Mathf.Exp(-u * 8f) * 1.2f);
        }
        return CreateClip("SFX_WallSplat", data);
    }

    // 26. Triumphant Fairytale Wave-Clear Arpeggio Chime
    private AudioClip BuildWaveClear()
    {
        float dur = 0.65f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5-E5-G5-C6
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float sum = 0f;
            for (int k = 0; k < notes.Length; k++)
            {
                float start = k * 0.085f;
                if (t < start) continue;
                float lt = t - start;
                float env = Mathf.Clamp01(lt / 0.008f) * Mathf.Exp(-lt * 5.2f);
                sum += (Mathf.Sin(2f * Mathf.PI * notes[k] * lt) * 0.45f + Mathf.Sin(2f * Mathf.PI * notes[k] * 2f * lt) * 0.16f) * env;
            }
            data[i] = SoftClip(sum * 0.85f);
        }
        return CreateClip("SFX_WaveClear", data);
    }

    // 27. Karlson Idle Slow-Mo Enter (Smooth downward bass time-warp sweep)
    private AudioClip BuildSlowMoEnter()
    {
        float dur = 0.28f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(401);
        float p = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float f = Mathf.Lerp(210f, 54f, Mathf.Pow(u, 0.55f));
            p += (2f * Mathf.PI * f) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(950f, 180f, u)) * (white - lp);
            float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.4f);
            data[i] = SoftClip((Mathf.Sin(p) * 0.72f + lp * 0.55f) * env * 1.15f);
        }
        return CreateClip("SFX_SlowMoEnter", data);
    }

    // 28. Karlson Idle Slow-Mo Exit (Crisp rising snap back to full speed)
    private AudioClip BuildSlowMoExit()
    {
        float dur = 0.20f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(402);
        float p = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float f = Mathf.Lerp(62f, 250f, u * u);
            p += (2f * Mathf.PI * f) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(220f, 1400f, u)) * (white - lp);
            float env = Mathf.Sin(u * Mathf.PI);
            data[i] = SoftClip((Mathf.Sin(p) * 0.62f + lp * 0.52f) * env);
        }
        return CreateClip("SFX_SlowMoExit", data);
    }

    // 29. Hypnotic Pulsing Time-Dilation Loop
    private AudioClip BuildSlowMoLoop()
    {
        float dur = 1.6f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float pulse = 0.62f + 0.38f * Mathf.Sin(2f * Mathf.PI * (t / dur) * 2f);
            float sub = Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.55f
                      + Mathf.Sin(2f * Mathf.PI * 104f * t) * 0.18f
                      + Mathf.Sin(2f * Mathf.PI * 156f * t) * 0.08f;
            data[i] = SoftClip(sub * pulse);
        }
        return CreateClip("SFX_SlowMoLoop", data);
    }

    // 30. Super Charge Jump Coil Hum Loop
    private AudioClip BuildSuperJumpChargeLoop()
    {
        float dur = 1.0f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(405);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float shimmer = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 14f * t);
            float tone = Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.45f
                       + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.28f
                       + Mathf.Sin(2f * Mathf.PI * 495f * t) * 0.14f;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(680f) * (white - lp);
            data[i] = SoftClip((tone + lp * 0.32f) * shimmer);
        }
        return CreateClip("SFX_SuperJumpChargeLoop", data);
    }

    // 31. Explosive Anime Super-Jump Sonic Boom & Skyward Whoosh
    private AudioClip BuildSuperJumpLaunch()
    {
        float dur = 0.54f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(409);
        float pSub = 0f, pChime = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            // Heavy ground-cracking sonic thump (155 Hz -> 36 Hz)
            float subFreq = Mathf.Lerp(160f, 36f, Mathf.Pow(u, 0.35f));
            pSub += (2f * Mathf.PI * subFreq) / SampleRate;
            float boom = Mathf.Sin(pSub) * Mathf.Exp(-u * 6.2f) * 0.95f;

            // Soaring upward wind rush
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(2800f, 650f, u)) * (white - lp);
            float rush = lp * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-u * 3.8f) * 0.85f;

            // Bright anime ascending wind-bell harmonic
            float chimeFreq = Mathf.Lerp(420f, 1180f, Mathf.Pow(u, 0.65f));
            pChime += (2f * Mathf.PI * chimeFreq) / SampleRate;
            float chime = Mathf.Sin(pChime) * Mathf.Exp(-u * 5.5f) * 0.28f;

            data[i] = SoftClip((boom + rush + chime) * 1.25f);
        }
        return CreateClip("SFX_SuperJumpLaunch", data);
    }

    // 32. Vampire Hover Enter (Velvety cloak whoosh + eerie crimson-arcane fifth shimmer)
    private AudioClip BuildHoverEnter()
    {
        float dur = 0.34f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(415);
        float lp = 0f, p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(340f, 1250f, Mathf.Sin(u * Mathf.PI))) * (white - lp);
            float f1 = Mathf.Lerp(146.8f, 220f, u); // D3 -> A3 eerie minor lift
            float f2 = f1 * 1.498f;
            p1 += (2f * Mathf.PI * f1) / SampleRate;
            p2 += (2f * Mathf.PI * f2) / SampleRate;
            float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.5f);
            data[i] = SoftClip((lp * 0.65f + (Mathf.Sin(p1) * 0.35f + Mathf.Sin(p2) * 0.22f)) * env * 1.1f);
        }
        return CreateClip("SFX_HoverEnter", data);
    }

    // 33. Vampire Hover Levitation Hum Loop (Haunting velvet wind + dark harmonic pulse)
    private AudioClip BuildHoverLoop()
    {
        float dur = 1.8f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(419);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float swell = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * (t / dur) * 2f);
            float chord = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.38f
                        + Mathf.Sin(2f * Mathf.PI * 164.8f * t) * 0.24f
                        + Mathf.Sin(2f * Mathf.PI * 261.6f * t) * 0.12f;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(420f) * (white - lp);
            data[i] = SoftClip((chord + lp * 0.42f) * swell);
        }
        return CreateClip("SFX_HoverLoop", data);
    }

    // 34. Pressurized Anime Fist Air-Whip Whoosh
    private AudioClip BuildPunchWhoosh()
    {
        float dur = 0.16f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(601);
        float lp = 0f, pAir = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = Mathf.Lerp(450f, 3200f, Mathf.Sin(u * Mathf.PI));
            lp += CutoffAlpha(cutoff) * (white - lp);
            pAir += (2f * Mathf.PI * Mathf.Lerp(260f, 95f, u)) / SampleRate;
            float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 2.1f);
            data[i] = SoftClip((lp * 1.15f + Mathf.Sin(pAir) * 0.45f) * env * 1.35f);
        }
        return CreateClip("SFX_PunchWhoosh", data);
    }

    // 35. Rib-Cracking OPM Punch Shockwave Thump
    private AudioClip BuildPunchImpact()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(602);
        float lp = 0f, pSub = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(2600f, 380f, u)) * (white - lp);
            pSub += (2f * Mathf.PI * Mathf.Lerp(210f, 38f, Mathf.Pow(u, 0.35f))) / SampleRate;
            float env = Mathf.Exp(-u * 8.5f);
            float snap = Mathf.Exp(-u * 36f) * white * 0.7f;
            data[i] = SoftClip((Mathf.Sin(pSub) * 1.1f + lp * 0.85f) * env + snap);
        }
        return CreateClip("SFX_PunchImpact", data);
    }

    // 36. One Punch Man SERIOUS PUNCH Supersonic Bass Cannon!
    private AudioClip BuildSeriousPunchBoom()
    {
        float dur = 0.68f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(603);
        float lp = 0f, pSub = 0f, pHarm = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            // Massive sub-bass vacuum implosion -> supersonic thunder roar
            float subFreq = Mathf.Lerp(175f, 28f, Mathf.Pow(u, 0.32f));
            pSub += (2f * Mathf.PI * subFreq) / SampleRate;
            pHarm += (2f * Mathf.PI * Mathf.Lerp(520f, 88f, Mathf.Pow(u, 0.45f))) / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(3600f, 240f, u)) * (white - lp);
            float boom = (Mathf.Sin(pSub) * 1.25f + Mathf.Sin(pHarm) * 0.38f) * Mathf.Exp(-u * 4.2f);
            float windRoar = lp * Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-u * 2.8f) * 1.1f;
            float crack = Mathf.Exp(-u * 42f) * white * 0.9f;
            data[i] = SoftClip((boom + windRoar + crack) * 1.3f);
        }
        return CreateClip("SFX_SeriousPunchBoom", data);
    }

    // 37. Shattering Crate / Stone Pillar Fracture Burst
    private AudioClip BuildPropShatter()
    {
        float dur = 0.36f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(604);
        float lp = 0f, pCrack = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(2800f, 520f, u)) * (white - lp);
            pCrack += (2f * Mathf.PI * Mathf.Lerp(320f, 95f, u)) / SampleRate;
            float crunch = (lp * 1.1f + Mathf.Sin(pCrack) * 0.45f) * Mathf.Exp(-u * 6.5f);
            // Multi-fragment secondary crackles
            float rubble = ((i % 720 < 140) ? 0.55f : 0.15f) * white * Mathf.Exp(-u * 5.2f);
            data[i] = SoftClip((crunch + rubble) * 1.15f);
        }
        return CreateClip("SFX_PropShatter", data);
    }

    // 38. Fist Energy-Bolt Slap Deflect!
    private AudioClip BuildFistDeflect()
    {
        float dur = 0.32f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            p1 += (2f * Mathf.PI * Mathf.Lerp(420f, 1280f, u * u)) / SampleRate;
            p2 += (2f * Mathf.PI * Mathf.Lerp(180f, 55f, u)) / SampleRate;
            float env = Mathf.Exp(-u * 7.5f);
            data[i] = SoftClip((Mathf.Sin(p1) * 0.65f + Mathf.Sin(p2) * 0.95f) * env * 1.35f);
        }
        return CreateClip("SFX_FistDeflect", data);
    }

    // 39. Crisp Weighted Pickaxe Swing Whoosh
    private AudioClip BuildPickaxeSwing()
    {
        float dur = 0.14f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(3901);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = Mathf.Lerp(420f, 2200f, Mathf.Sin(u * Mathf.PI));
            lp += CutoffAlpha(cutoff) * (white - lp);
            float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.4f);
            data[i] = SoftClip(lp * env * 1.6f);
        }
        return CreateClip("SFX_PickaxeSwing", data);
    }

    // 40. Tactile Pickaxe-on-Rock Clack / Metallic Tink
    private AudioClip BuildRockHit()
    {
        float dur = 0.16f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(4001);
        float lp = 0f, pBody = 0f, pTink = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(1600f) * (white - lp);
            pBody += (2f * Mathf.PI * Mathf.Lerp(260f, 88f, u)) / SampleRate;
            pTink += (2f * Mathf.PI * 1950f) / SampleRate;
            float crunch = (lp * 0.85f + Mathf.Sin(pBody) * 0.7f) * Mathf.Exp(-u * 18f);
            float tink = Mathf.Sin(pTink) * 0.42f * Mathf.Exp(-u * 24f);
            data[i] = SoftClip((crunch + tink) * 1.35f);
        }
        return CreateClip("SFX_RockHit", data);
    }

    // 41. Chunky Dirt / Rock Block Shatter Crunch
    private AudioClip BuildBlockBreak()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(4101);
        float lp = 0f, pPop = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(Mathf.Lerp(1800f, 380f, u)) * (white - lp);
            pPop += (2f * Mathf.PI * Mathf.Lerp(185f, 48f, u)) / SampleRate;
            float gravel = ((i % 480 < 110) ? 0.55f : 0.22f) * lp * Mathf.Exp(-u * 8.5f);
            float thud = Mathf.Sin(pPop) * 0.75f * Mathf.Exp(-u * 12f);
            data[i] = SoftClip((gravel + thud) * 1.35f);
        }
        return CreateClip("SFX_BlockBreak", data);
    }

    // 42. Sparkling Ore Block Break (Crunch + Bright Crystal Chime!)
    private AudioClip BuildOreBreak()
    {
        float dur = 0.34f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(4201);
        float lp = 0f, p1 = 0f, p2 = 0f, pSub = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += CutoffAlpha(1400f) * (white - lp);
            pSub += (2f * Mathf.PI * Mathf.Lerp(210f, 65f, u)) / SampleRate;
            p1 += (2f * Mathf.PI * 1046.5f) / SampleRate; // C6 sparkle
            p2 += (2f * Mathf.PI * 1568.0f) / SampleRate; // G6 harmonic
            float rock = (lp * 0.65f + Mathf.Sin(pSub) * 0.65f) * Mathf.Exp(-u * 11f);
            float chime = (Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.32f) * Mathf.Exp(-u * 7.5f);
            data[i] = SoftClip((rock + chime) * 1.25f);
        }
        return CreateClip("SFX_OreBreak", data);
    }

    // 43. Bright Pure Crystal Gem Pickup Ping
    private AudioClip BuildGemPickup()
    {
        float dur = 0.22f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            p1 += (2f * Mathf.PI * 880f) / SampleRate;   // A5
            p2 += (2f * Mathf.PI * 1760f) / SampleRate;  // A6 shimmer
            float env = Mathf.Min(1f, u * 45f) * Mathf.Exp(-u * 10.5f);
            data[i] = SoftClip((Mathf.Sin(p1) * 0.7f + Mathf.Sin(p2) * 0.38f) * env * 1.15f);
        }
        return CreateClip("SFX_GemPickup", data);
    }

    // 44. Metallic Coin Cashout Chime for Auto-Sell Pad!
    private AudioClip BuildCoinCashout()
    {
        float dur = 0.24f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float f1 = u < 0.22f ? 1318.5f : 1975.5f; // E6 -> B6 classic coin jump!
            p1 += (2f * Mathf.PI * f1) / SampleRate;
            p2 += (2f * Mathf.PI * (f1 * 1.5f)) / SampleRate;
            float env = Mathf.Min(1f, u * 60f) * Mathf.Exp(-u * 9.0f);
            data[i] = SoftClip((Mathf.Sin(p1) * 0.65f + Mathf.Sin(p2) * 0.25f) * env * 1.15f);
        }
        return CreateClip("SFX_CoinCashout", data);
    }

    // 45. Triumphant Anvil + Major Chord Upgrade Fanfare
    private AudioClip BuildUpgradePurchase()
    {
        float dur = 0.58f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5-E5-G5-C6 arpeggio
        float[] phases = new float[4];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float sum = 0f;
            for (int k = 0; k < 4; k++)
            {
                float start = k * 0.055f;
                if (t < start) continue;
                float lt = t - start;
                phases[k] += (2f * Mathf.PI * notes[k]) / SampleRate;
                sum += Mathf.Sin(phases[k]) * 0.34f * Mathf.Exp(-lt * 5.2f);
            }
            data[i] = SoftClip(sum * 1.3f);
        }
        return CreateClip("SFX_UpgradePurchase", data);
    }

    // 46. Massive Geode Cleave Jackpot Crystal Shatter!
    private AudioClip BuildGeodeJackpot()
    {
        float dur = 0.72f;
        int n = Mathf.RoundToInt(dur * SampleRate);
        float[] data = new float[n];
        var rng = new System.Random(4601);
        float[] freqs = { 587.33f, 880f, 1174.66f, 1760f, 2349.32f };
        float[] ph = new float[freqs.Length];
        float pSub = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / dur;
            pSub += (2f * Mathf.PI * Mathf.Lerp(160f, 38f, u)) / SampleRate;
            float sub = Mathf.Sin(pSub) * 0.85f * Mathf.Exp(-u * 6.5f);
            float crystal = 0f;
            for (int k = 0; k < freqs.Length; k++)
            {
                float delay = k * 0.032f;
                if (t < delay) continue;
                float lt = t - delay;
                ph[k] += (2f * Mathf.PI * freqs[k]) / SampleRate;
                crystal += Mathf.Sin(ph[k]) * 0.25f * Mathf.Exp(-lt * 4.5f);
            }
            float shimmer = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f * Mathf.Exp(-u * 9.0f);
            data[i] = SoftClip((sub + crystal + shimmer) * 1.2f);
        }
        return CreateClip("SFX_GeodeJackpot", data);
    }

    private static float CutoffAlpha(float hz)
    {
        float rc = 1f / (2f * Mathf.PI * Mathf.Max(20f, hz));
        float dt = 1f / SampleRate;
        return dt / (rc + dt);
    }

    private static float SoftClip(float x)
    {
        return (float)Math.Tanh(x);
    }

    private static AudioClip CreateClip(string name, float[] samples)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
