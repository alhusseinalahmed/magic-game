using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PostFXJuiceController : MonoBehaviour
{
    [Header("References (Auto-Detected if Empty)")]
    public Volume targetVolume;
    public Rigidbody playerRigidbody;

    [Header("Base Look (ACES, Bloom & Contrast)")]
    public float baseBloomThreshold = 0.92f;
    public float baseBloomIntensity = 0.68f;
    public float baseBloomScatter = 0.72f;
    public float baseContrast = 14f;
    public float baseVignetteIntensity = 0.24f;

    [Header("Cleave Time-Stop Look")]
    public float cleaveAimSaturation = -42f;
    public float cleaveAimVignette = 0.44f;
    public float cleaveAimChromatic = 0.24f;
    public Color cleaveAimTint = new Color(0.80f, 0.89f, 1f, 1f);
    public float stateTransitionSpeed = 12f;

    [Header("Karlson Idle Slow-Mo Vignette & Look")]
    public float idleSlowMoVignette = 0.50f;
    public float idleSlowMoSaturation = -30f;
    public float idleSlowMoChromatic = 0.14f;
    public Color idleSlowMoTint = new Color(0.83f, 0.90f, 1.0f, 1f);
    public Color idleSlowMoVignetteColor = new Color(0.05f, 0.09f, 0.22f, 1f);

    [Header("Spell Impact Flash, Tint & Anime Snap")]
    public float sliceExposureSpike = 0.48f;
    public float sliceChromaticSpike = 0.68f;
    public float sliceLensWarp = -0.20f;
    public float impactDecaySpeed = 7.5f;
    public Color cleaveImpactTint = new Color(1f, 0.86f, 0.72f, 1f);
    public Color aardImpactTint = new Color(0.75f, 0.94f, 1f, 1f);
    public Color hurtImpactTint = new Color(1f, 0.38f, 0.38f, 1f);
    public float animeImpactContrastSnap = 28f;
    public float animeImpactSnapDuration = 0.045f;

    [Header("Speed Chromatic Aberration")]
    public float maxSpeedChromatic = 0.16f;
    public float speedThreshold = 13f;

    private Bloom bloom;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private LensDistortion lensDistortion;
    private ColorAdjustments colorAdjustments;

    private bool isCleaveAiming;
    private float currentAimWeight;
    private bool isIdleSlowMo;
    private float currentIdleSlowMoWeight;
    private float impactPulse;
    private Color activeImpactTint = Color.white;
    private float impactLensSign = 1f;
    private float animeSnapTimer;
    private float killFrameTimer;
    private float killFrameDuration = 0.055f;

    private void Awake()
    {
        if (targetVolume == null)
            targetVolume = FindAnyObjectByType<Volume>();

        if (targetVolume == null)
        {
            GameObject volObj = new GameObject("AutoGlobalVolume");
            targetVolume = volObj.AddComponent<Volume>();
            targetVolume.isGlobal = true;
            targetVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        }

        if (playerRigidbody == null)
        {
            Karlson2DController player = FindAnyObjectByType<Karlson2DController>();
            if (player != null)
                playerRigidbody = player.GetComponent<Rigidbody>();
        }

        SetupVolumeOverrides();
    }

    private void SetupVolumeOverrides()
    {
        VolumeProfile profile = targetVolume.profile;

        // 1. ACES Tonemapping prevents bright orange/white slashes from washing out
        if (!profile.TryGet(out Tonemapping tonemapping))
            tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.Override(TonemappingMode.ACES);

        // 2. Bloom
        if (!profile.TryGet(out bloom))
            bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(baseBloomThreshold);
        bloom.intensity.Override(baseBloomIntensity);
        bloom.scatter.Override(baseBloomScatter);
        bloom.highQualityFiltering.Override(true);

        // 3. Vignette
        if (!profile.TryGet(out vignette))
            vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(baseVignetteIntensity);
        vignette.smoothness.Override(0.35f);

        // 4. Chromatic Aberration
        if (!profile.TryGet(out chromaticAberration))
            chromaticAberration = profile.Add<ChromaticAberration>(true);
        chromaticAberration.intensity.Override(0f);

        // 5. Lens Distortion
        if (!profile.TryGet(out lensDistortion))
            lensDistortion = profile.Add<LensDistortion>(true);
        lensDistortion.intensity.Override(0f);
        lensDistortion.scale.Override(1f);

        // 6. Color Adjustments
        if (!profile.TryGet(out colorAdjustments))
            colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.contrast.Override(baseContrast);
        colorAdjustments.saturation.Override(0f);
        colorAdjustments.postExposure.Override(0f);
        colorAdjustments.colorFilter.Override(Color.white);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Smoothly blend time-stop & idle slow-mo desaturation & vignette
        float targetAimWeight = isCleaveAiming ? 1f : 0f;
        currentAimWeight = Mathf.Lerp(currentAimWeight, targetAimWeight, dt * stateTransitionSpeed);

        float targetIdleWeight = (isIdleSlowMo && !isCleaveAiming) ? 1f : 0f;
        currentIdleSlowMoWeight = Mathf.Lerp(currentIdleSlowMoWeight, targetIdleWeight, dt * 9f);

        // Decay slice impact pulse, anime contrast snap & kill impact frame
        impactPulse = Mathf.MoveTowards(impactPulse, 0f, dt * impactDecaySpeed);
        if (animeSnapTimer > 0f)
            animeSnapTimer = Mathf.Max(0f, animeSnapTimer - dt);
        if (killFrameTimer > 0f)
            killFrameTimer = Mathf.Max(0f, killFrameTimer - dt);

        // Speed-based chromatic aberration
        float speedRatio = 0f;
        if (playerRigidbody != null)
            speedRatio = Mathf.Clamp01(Mathf.Abs(playerRigidbody.linearVelocity.x) / speedThreshold);

        float snapWeight = animeImpactSnapDuration > 0.001f ? (animeSnapTimer / animeImpactSnapDuration) : 0f;
        float killFrameWeight = killFrameDuration > 0.001f ? (killFrameTimer / killFrameDuration) : 0f;

        if (colorAdjustments != null)
        {
            colorAdjustments.contrast.Override(baseContrast + animeImpactContrastSnap * snapWeight + 58f * killFrameWeight);
            float slowSat = Mathf.Lerp(0f, idleSlowMoSaturation, currentIdleSlowMoWeight);
            float aimSat = Mathf.Lerp(slowSat, cleaveAimSaturation, currentAimWeight);
            float baseSat = aimSat + (14f * impactPulse);
            colorAdjustments.saturation.Override(Mathf.Lerp(baseSat, -68f, killFrameWeight * 0.85f));
            Color idleColor = Color.Lerp(Color.white, idleSlowMoTint, currentIdleSlowMoWeight);
            Color aimColor = Color.Lerp(idleColor, cleaveAimTint, currentAimWeight);
            Color tint = Color.Lerp(aimColor, activeImpactTint, impactPulse * 0.75f);
            tint = Color.Lerp(tint, new Color(1f, 0.92f, 0.82f, 1f), killFrameWeight * 0.7f);
            colorAdjustments.colorFilter.Override(tint);
            colorAdjustments.postExposure.Override(sliceExposureSpike * impactPulse + 0.55f * killFrameWeight);
        }

        if (vignette != null)
        {
            float idleVig = Mathf.Lerp(baseVignetteIntensity, idleSlowMoVignette, currentIdleSlowMoWeight);
            float targetVig = Mathf.Lerp(idleVig, cleaveAimVignette, currentAimWeight);
            vignette.intensity.Override(targetVig + 0.08f * impactPulse);
            vignette.color.Override(Color.Lerp(Color.black, idleSlowMoVignetteColor, currentIdleSlowMoWeight * 0.85f));
        }

        if (chromaticAberration != null)
        {
            float baseSpeedCA = maxSpeedChromatic * speedRatio;
            float idleCA = idleSlowMoChromatic * currentIdleSlowMoWeight;
            float aimCA = cleaveAimChromatic * currentAimWeight;
            float impactCA = sliceChromaticSpike * impactPulse;
            chromaticAberration.intensity.Override(Mathf.Clamp01(Mathf.Max(Mathf.Max(baseSpeedCA, idleCA), aimCA) + impactCA));
        }

        if (lensDistortion != null)
        {
            lensDistortion.intensity.Override(sliceLensWarp * impactLensSign * impactPulse);
        }

        if (bloom != null)
        {
            bloom.intensity.Override(baseBloomIntensity + (0.55f * impactPulse));
            bloom.tint.Override(Color.Lerp(Color.white, activeImpactTint, impactPulse * 0.65f));
        }
    }

    public void SetCleaveAiming(bool aiming)
    {
        isCleaveAiming = aiming;
    }

    public void SetIdleSlowMo(bool active)
    {
        isIdleSlowMo = active;
    }

    public void TriggerSuperJumpImpact(float charge01 = 1f)
    {
        float power = Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01(charge01));
        impactPulse = Mathf.Clamp01(impactPulse + power * 0.9f);
        activeImpactTint = new Color(0.85f, 0.96f, 1f, 1f);
        impactLensSign = -1.1f; // Outward skyward launch shockwave warp!
        animeSnapTimer = animeImpactSnapDuration * 0.95f * power;
    }

    public void TriggerSliceImpact(float intensity = 1f)
    {
        impactPulse = Mathf.Clamp01(impactPulse + intensity);
        activeImpactTint = cleaveImpactTint;
        impactLensSign = 1f;
        animeSnapTimer = animeImpactSnapDuration * Mathf.Clamp01(intensity);
    }

    public void TriggerAardImpact(float intensity = 0.85f)
    {
        impactPulse = Mathf.Clamp01(impactPulse + intensity);
        activeImpactTint = aardImpactTint;
        impactLensSign = -0.85f; // Outward telekinetic punch distortion
    }

    public void TriggerHurtFlash(float intensity = 0.9f)
    {
        impactPulse = Mathf.Clamp01(impactPulse + intensity);
        activeImpactTint = hurtImpactTint;
        impactLensSign = 1.15f;
        animeSnapTimer = animeImpactSnapDuration * 0.85f;
    }

    public void TriggerKillImpactFrame(float intensity = 1f)
    {
        impactPulse = Mathf.Clamp01(Mathf.Max(impactPulse, 0.95f * intensity));
        activeImpactTint = new Color(1f, 0.72f, 0.58f, 1f);
        impactLensSign = 1.25f;
        animeSnapTimer = animeImpactSnapDuration * 1.45f;
        killFrameDuration = Mathf.Lerp(0.048f, 0.075f, Mathf.Clamp01(intensity - 0.5f));
        killFrameTimer = killFrameDuration;
    }
}