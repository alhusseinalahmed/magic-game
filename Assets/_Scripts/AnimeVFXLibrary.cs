using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Centralized runtime VFX factory & shader library for Magic Game.
/// Drives _MagicUnscaledTime so all anime shaders stay alive during Cleave time-stop,
/// caches procedural shader materials, and spawns dynamic HDR flashes, star flares,
/// air-warp distortion rings, and kinetic rings.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class AnimeVFXLibrary : MonoBehaviour
{
    private static AnimeVFXLibrary instance;
    private static readonly int UnscaledTimeId = Shader.PropertyToID("_MagicUnscaledTime");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
    private static readonly int ShapeModeId = Shader.PropertyToID("_ShapeMode");
    private static readonly int CoreBoostId = Shader.PropertyToID("_CoreBoost");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    private static readonly int ScrollSpeedId = Shader.PropertyToID("_ScrollSpeed");
    private static readonly int CoreWidthId = Shader.PropertyToID("_CoreWidth");
    private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    private static readonly int TipSoftnessId = Shader.PropertyToID("_TipSoftness");
    private static readonly int IsRingModeId = Shader.PropertyToID("_IsRingMode");
    private static readonly int DistortionStrengthId = Shader.PropertyToID("_DistortionStrength");
    private static readonly int RingThicknessId = Shader.PropertyToID("_RingThickness");
    private static readonly int GrassPlayerPosId = Shader.PropertyToID("_GrassPlayerPos");
    private static readonly int GrassWavesId = Shader.PropertyToID("_GrassWaves");
    private static readonly int GrassWaveParamsId = Shader.PropertyToID("_GrassWaveParams");
    private static readonly int SkyPunchShockId = Shader.PropertyToID("_SkyPunchShock");

    private float skyShockDirX = 1f;
    private float skyShockPeakStrength;
    private float skyShockElapsed;
    private float skyShockDuration = 3.2f;
    private bool skyShockActive;

    private struct GrassWaveSlot
    {
        public Vector3 origin;
        public float startRadius;
        public float endRadius;
        public float duration;
        public float elapsed;
        public float peakStrength;
        public float ringWidth;
        public float dirBiasX;
        public bool active;
    }

    private readonly GrassWaveSlot[] grassWaves = new GrassWaveSlot[4];
    private readonly Vector4[] grassWaveOrigins = new Vector4[4];
    private readonly Vector4[] grassWaveParams = new Vector4[4];
    private int nextGrassWaveIndex;
    private Transform cachedPlayerTransform;

    private static Material sparkNeedleMat;
    private static Material glowOrbMat;
    private static Material starFlareMat;
    private static Material ringPulseMat;
    private static Material dustPuffMat;
    private static Material handTrailMat;
    private static Material moltenSeamTemplateMat;
    private static Material afterimageTemplateMat;
    private static Mesh sharedQuadMesh;

    public static AnimeVFXLibrary Instance
    {
        get
        {
            if (instance == null)
                EnsureInstance();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;

        GameObject host = new GameObject("[AnimeVFXLibrary]");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<AnimeVFXLibrary>();
    }

    private void Update()
    {
        Shader.SetGlobalFloat(UnscaledTimeId, Time.unscaledTime);
        UpdateInteractiveGrassUniforms(Time.unscaledDeltaTime);
        UpdateSkyCloudShock(Time.unscaledDeltaTime);
    }

    /// <summary>
    /// Fires a One Punch Man sky-splitting shockwave that parts & pushes the procedural clouds in SunnyMeadowSkybox!
    /// </summary>
    public static void TriggerSkyCloudShock(float dirX, float strength = 1f, float duration = 3.4f)
    {
        var lib = Instance;
        lib.skyShockDirX = Mathf.Abs(dirX) > 0.05f ? Mathf.Sign(dirX) : 1f;
        lib.skyShockPeakStrength = Mathf.Clamp(Mathf.Max(lib.skyShockPeakStrength * 0.6f, strength), 0.2f, 1.35f);
        lib.skyShockDuration = Mathf.Max(0.8f, duration);
        lib.skyShockElapsed = 0f;
        lib.skyShockActive = true;
    }

    private void UpdateSkyCloudShock(float dt)
    {
        if (!skyShockActive)
        {
            Shader.SetGlobalVector(SkyPunchShockId, Vector4.zero);
            return;
        }

        skyShockElapsed += dt;
        float t = Mathf.Clamp01(skyShockElapsed / skyShockDuration);
        // Explosive snap-out shockwave ring, then slow atmospheric cloud healing over 3+ seconds
        float radius = Mathf.Lerp(0.15f, 3.2f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 2.4f), 3f));
        float ringStrength = skyShockPeakStrength * Mathf.Pow(1f - Mathf.Clamp01(t * 2.2f), 1.6f);
        float cloudPart = skyShockPeakStrength * Mathf.Sin(Mathf.Clamp01(t * 4.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.35f);

        Shader.SetGlobalVector(SkyPunchShockId, new Vector4(skyShockDirX, ringStrength, radius, cloudPart));

        if (t >= 1f)
        {
            skyShockActive = false;
            skyShockPeakStrength = 0f;
            Shader.SetGlobalVector(SkyPunchShockId, Vector4.zero);
        }
    }

    private void UpdateInteractiveGrassUniforms(float dt)
    {
        if (cachedPlayerTransform == null)
        {
            var ctrl = FindAnyObjectByType<Karlson2DController>();
            if (ctrl != null) cachedPlayerTransform = ctrl.transform;
        }

        if (cachedPlayerTransform != null)
        {
            Vector3 p = cachedPlayerTransform.position;
            Shader.SetGlobalVector(GrassPlayerPosId, new Vector4(p.x, p.y, p.z, 1.65f));
        }
        else
        {
            Shader.SetGlobalVector(GrassPlayerPosId, Vector4.zero);
        }

        for (int i = 0; i < 4; i++)
        {
            if (grassWaves[i].active)
            {
                grassWaves[i].elapsed += dt;
                float t = Mathf.Clamp01(grassWaves[i].elapsed / Mathf.Max(0.05f, grassWaves[i].duration));
                float eased = 1f - Mathf.Pow(1f - t, 2.4f);
                float radius = Mathf.Lerp(grassWaves[i].startRadius, grassWaves[i].endRadius, eased);
                // Smooth rise + lingering trail decay
                float strength = grassWaves[i].peakStrength * (1f - t * t);

                grassWaveOrigins[i] = new Vector4(grassWaves[i].origin.x, grassWaves[i].origin.y, grassWaves[i].origin.z, radius);
                grassWaveParams[i] = new Vector4(strength, grassWaves[i].ringWidth, grassWaves[i].dirBiasX, 0f);

                if (t >= 1f)
                    grassWaves[i].active = false;
            }
            else
            {
                grassWaveOrigins[i] = Vector4.zero;
                grassWaveParams[i] = Vector4.zero;
            }
        }

        Shader.SetGlobalVectorArray(GrassWavesId, grassWaveOrigins);
        Shader.SetGlobalVectorArray(GrassWaveParamsId, grassWaveParams);
    }

    /// <summary>
    /// Dispatches a GPU shockwave ripple through WindSwayMeadowGrass (used by Aard, Ground-Slam, Cleave, and hard landings!).
    /// Set dirBiasX = 0 for a 360 radial shockwave, or +/-1 for a directional blast wave like Aard.
    /// </summary>
    public static void TriggerGrassWave(
        Vector3 worldOrigin,
        float startRadius,
        float endRadius,
        float duration,
        float peakStrength = 1.15f,
        float ringWidth = 3.0f,
        float dirBiasX = 0f)
    {
        EnsureInstance();
        int idx = instance.nextGrassWaveIndex;
        instance.nextGrassWaveIndex = (instance.nextGrassWaveIndex + 1) % 4;

        instance.grassWaves[idx] = new GrassWaveSlot
        {
            origin = worldOrigin,
            startRadius = startRadius,
            endRadius = endRadius,
            duration = duration,
            elapsed = 0f,
            peakStrength = peakStrength,
            ringWidth = ringWidth,
            dirBiasX = dirBiasX,
            active = true
        };
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private static Shader FindShaderOrFallback(string shaderName)
    {
        Shader s = Shader.Find(shaderName);
        if (s != null) return s;

        s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s != null) return s;

        return Shader.Find("Sprites/Default");
    }

    public static Material SparkNeedleMat
    {
        get
        {
            if (sparkNeedleMat == null)
            {
                sparkNeedleMat = new Material(FindShaderOrFallback("MagicGame/AnimeSoftParticle"));
                sparkNeedleMat.SetFloat(ShapeModeId, 1f);
                sparkNeedleMat.SetFloat(CoreBoostId, 1.5f);
                sparkNeedleMat.SetFloat(SoftnessId, 1.6f);
                sparkNeedleMat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                sparkNeedleMat.SetFloat(DstBlendId, (float)BlendMode.One);
                sparkNeedleMat.SetColor(TintColorId, Color.white);
            }
            return sparkNeedleMat;
        }
    }

    public static Material GlowOrbMat
    {
        get
        {
            if (glowOrbMat == null)
            {
                glowOrbMat = new Material(FindShaderOrFallback("MagicGame/AnimeSoftParticle"));
                glowOrbMat.SetFloat(ShapeModeId, 0f);
                glowOrbMat.SetFloat(CoreBoostId, 1.35f);
                glowOrbMat.SetFloat(SoftnessId, 1.85f);
                glowOrbMat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                glowOrbMat.SetFloat(DstBlendId, (float)BlendMode.One);
                glowOrbMat.SetColor(TintColorId, Color.white);
            }
            return glowOrbMat;
        }
    }

    public static Material StarFlareMat
    {
        get
        {
            if (starFlareMat == null)
            {
                starFlareMat = new Material(FindShaderOrFallback("MagicGame/AnimeSoftParticle"));
                starFlareMat.SetFloat(ShapeModeId, 2f);
                starFlareMat.SetFloat(CoreBoostId, 1.8f);
                starFlareMat.SetFloat(SoftnessId, 1.6f);
                starFlareMat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                starFlareMat.SetFloat(DstBlendId, (float)BlendMode.One);
                starFlareMat.SetColor(TintColorId, Color.white);
            }
            return starFlareMat;
        }
    }

    public static Material RingPulseMat
    {
        get
        {
            if (ringPulseMat == null)
            {
                ringPulseMat = new Material(FindShaderOrFallback("MagicGame/AnimeSoftParticle"));
                ringPulseMat.SetFloat(ShapeModeId, 3f);
                ringPulseMat.SetFloat(CoreBoostId, 1.4f);
                ringPulseMat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                ringPulseMat.SetFloat(DstBlendId, (float)BlendMode.One);
                ringPulseMat.SetColor(TintColorId, Color.white);
            }
            return ringPulseMat;
        }
    }

    public static Material DustPuffMat
    {
        get
        {
            if (dustPuffMat == null)
            {
                dustPuffMat = new Material(FindShaderOrFallback("MagicGame/AnimeSoftParticle"));
                dustPuffMat.SetFloat(ShapeModeId, 4f);
                dustPuffMat.SetFloat(CoreBoostId, 0f);
                dustPuffMat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
                dustPuffMat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
                dustPuffMat.SetColor(TintColorId, new Color(0.88f, 0.9f, 0.95f, 0.72f));
            }
            return dustPuffMat;
        }
    }

    public static Material HandTrailMat
    {
        get
        {
            if (handTrailMat == null)
            {
                handTrailMat = CreateEnergySlashMaterial(
                    new Color(3.8f, 3.8f, 3.8f, 1f),
                    new Color(1.2f, 1.2f, 1.2f, 1f),
                    new Vector2(3.5f, 1.8f),
                    new Vector2(-5.5f, 0.4f),
                    0.32f,
                    0.55f,
                    0.06f
                );
            }
            return handTrailMat;
        }
    }

    public static Material CreateEnergySlashMaterial(
        Color coreHDR,
        Color edgeHDR,
        Vector2 noiseScale,
        Vector2 scrollSpeed,
        float coreWidth = 0.28f,
        float noiseStrength = 0.65f,
        float tipSoftness = 0.12f)
    {
        Material mat = new Material(FindShaderOrFallback("MagicGame/AnimeEnergySlash"));
        if (mat.HasProperty(CoreColorId)) mat.SetColor(CoreColorId, coreHDR);
        if (mat.HasProperty(EdgeColorId)) mat.SetColor(EdgeColorId, edgeHDR);
        if (mat.HasProperty(CoreWidthId)) mat.SetFloat(CoreWidthId, coreWidth);
        if (mat.HasProperty(NoiseScaleId)) mat.SetVector(NoiseScaleId, new Vector4(noiseScale.x, noiseScale.y, 0f, 0f));
        if (mat.HasProperty(ScrollSpeedId)) mat.SetVector(ScrollSpeedId, new Vector4(scrollSpeed.x, scrollSpeed.y, 0f, 0f));
        if (mat.HasProperty(NoiseStrengthId)) mat.SetFloat(NoiseStrengthId, noiseStrength);
        if (mat.HasProperty(DissolveId)) mat.SetFloat(DissolveId, 0f);
        if (mat.HasProperty(TipSoftnessId)) mat.SetFloat(TipSoftnessId, tipSoftness);
        return mat;
    }

    public static Material CreateShockwaveMaterial(
        Color coreHDR,
        Color edgeHDR,
        bool isRingMode,
        float distortionStrength = 0.042f,
        float ringThickness = 0.22f)
    {
        Material mat = new Material(FindShaderOrFallback("MagicGame/AnimeShockwaveDistort"));
        if (mat.HasProperty(CoreColorId)) mat.SetColor(CoreColorId, coreHDR);
        if (mat.HasProperty(EdgeColorId)) mat.SetColor(EdgeColorId, edgeHDR);
        if (mat.HasProperty(IsRingModeId)) mat.SetFloat(IsRingModeId, isRingMode ? 1f : 0f);
        if (mat.HasProperty(DistortionStrengthId)) mat.SetFloat(DistortionStrengthId, distortionStrength);
        if (mat.HasProperty(RingThicknessId)) mat.SetFloat(RingThicknessId, ringThickness);
        return mat;
    }

    public static Material CreateMoltenSeamInstance(Color freshHDR, Color cooledEmberHDR)
    {
        if (moltenSeamTemplateMat == null)
        {
            Shader s = Shader.Find("MagicGame/AnimeMoltenSeam");
            if (s != null)
                moltenSeamTemplateMat = new Material(s);
        }

        if (moltenSeamTemplateMat == null)
            return null;

        Material inst = new Material(moltenSeamTemplateMat);
        inst.SetColor("_EmissionColor", freshHDR);
        inst.SetColor("_EmberColor", cooledEmberHDR);
        inst.SetFloat("_CoolProgress", 0f);
        return inst;
    }

    public static Material CreateAfterimageInstance(Color rimHDR, Color coreTint, float alpha)
    {
        if (afterimageTemplateMat == null)
            afterimageTemplateMat = new Material(FindShaderOrFallback("MagicGame/AnimeAfterimage"));

        Material inst = new Material(afterimageTemplateMat);
        if (inst.HasProperty("_RimColor")) inst.SetColor("_RimColor", rimHDR);
        if (inst.HasProperty("_CoreColor")) inst.SetColor("_CoreColor", coreTint);
        if (inst.HasProperty("_Alpha")) inst.SetFloat("_Alpha", alpha);
        return inst;
    }

    public static Mesh SharedQuadMesh
    {
        get
        {
            if (sharedQuadMesh == null)
            {
                sharedQuadMesh = new Mesh { name = "AnimeVFXQuad" };
                sharedQuadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f)
                };
                sharedQuadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                };
                sharedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                sharedQuadMesh.RecalculateNormals();
                sharedQuadMesh.RecalculateBounds();
            }
            return sharedQuadMesh;
        }
    }

    public static void SpawnFlashLight(Vector3 worldPos, Color color, float peakIntensity, float range, float duration)
    {
        EnsureInstance();
        instance.StartCoroutine(FlashLightRoutine(worldPos, color, peakIntensity, range, duration));
    }

    private static IEnumerator FlashLightRoutine(Vector3 worldPos, Color color, float peakIntensity, float range, float duration)
    {
        GameObject obj = new GameObject("AnimeFlashLight");
        obj.transform.position = worldPos;

        Light lightComp = obj.AddComponent<Light>();
        lightComp.type = LightType.Point;
        lightComp.color = color;
        lightComp.intensity = peakIntensity;
        lightComp.range = range;
        lightComp.shadows = LightShadows.None;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / Mathf.Max(0.01f, duration);
            float falloff = (1f - t) * (1f - t);
            lightComp.intensity = peakIntensity * falloff;
            lightComp.range = Mathf.Lerp(range, range * 1.25f, t);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(obj);
    }

    public static void SpawnImpactFlare(
        Vector3 worldPos,
        Color coreHDR,
        Color glowHDR,
        float maxScale,
        float duration,
        bool withDistortionRing = true)
    {
        EnsureInstance();
        instance.StartCoroutine(ImpactFlareRoutine(worldPos, coreHDR, glowHDR, maxScale, duration));

        if (withDistortionRing)
        {
            SpawnDistortionRing(worldPos, coreHDR, glowHDR, maxScale * 0.25f, maxScale * 1.65f, duration * 1.15f, 0.045f);
        }
    }

    private static IEnumerator ImpactFlareRoutine(Vector3 worldPos, Color coreHDR, Color glowHDR, float maxScale, float duration)
    {
        GameObject obj = new GameObject("AnimeImpactFlare");
        obj.transform.position = worldPos;
        float startAngle = Random.Range(-25f, 25f);
        obj.transform.rotation = Quaternion.Euler(0f, 0f, startAngle);

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = SharedQuadMesh;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        Material mat = new Material(StarFlareMat);
        mat.SetColor(TintColorId, glowHDR);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = 28;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / Mathf.Max(0.01f, duration);
            float pop = 1f - Mathf.Pow(1f - t, 3f);
            float scale = Mathf.Lerp(maxScale * 0.2f, maxScale, pop);
            float fade = 1f - (t * t);

            obj.transform.localScale = new Vector3(scale, scale, 1f);
            obj.transform.rotation = Quaternion.Euler(0f, 0f, startAngle + t * 38f);

            Color col = Color.Lerp(coreHDR, glowHDR, t) * fade;
            col.a = fade;
            mat.SetColor(TintColorId, col);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(obj);
    }

    public static void SpawnDistortionRing(
        Vector3 worldPos,
        Color coreHDR,
        Color edgeHDR,
        float startScale,
        float endScale,
        float duration,
        float distortionStrength = 0.045f)
    {
        EnsureInstance();
        instance.StartCoroutine(DistortionRingRoutine(worldPos, coreHDR, edgeHDR, startScale, endScale, duration, distortionStrength));
    }

    private static IEnumerator DistortionRingRoutine(
        Vector3 worldPos,
        Color coreHDR,
        Color edgeHDR,
        float startScale,
        float endScale,
        float duration,
        float distortionStrength)
    {
        GameObject obj = new GameObject("AnimeDistortionRing");
        obj.transform.position = worldPos;

        Mesh mesh = Instantiate(SharedQuadMesh);
        Color[] cols = new Color[4];
        for (int i = 0; i < 4; i++) cols[i] = Color.white;
        mesh.colors = cols;

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        Material mat = CreateShockwaveMaterial(coreHDR, edgeHDR, true, distortionStrength, 0.24f);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = 27;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / Mathf.Max(0.01f, duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float fade = (1f - t) * (1f - t);

            float scale = Mathf.Lerp(startScale, endScale, eased);
            obj.transform.localScale = new Vector3(scale, scale, 1f);

            mat.SetFloat(DistortionStrengthId, distortionStrength * fade);
            Color c = new Color(1f, 1f, 1f, fade);
            for (int i = 0; i < 4; i++) cols[i] = c;
            mesh.colors = cols;

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(mesh);
        Destroy(obj);
    }

    public static void SpawnKineticRing(
        Vector3 worldPos,
        Quaternion rotation,
        Color hdrColor,
        float startScale,
        float endScale,
        float duration)
    {
        EnsureInstance();
        instance.StartCoroutine(KineticRingRoutine(worldPos, rotation, hdrColor, startScale, endScale, duration));
    }

    private static IEnumerator KineticRingRoutine(
        Vector3 worldPos,
        Quaternion rotation,
        Color hdrColor,
        float startScale,
        float endScale,
        float duration)
    {
        GameObject obj = new GameObject("AnimeKineticRing");
        obj.transform.position = worldPos;
        obj.transform.rotation = rotation;

        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = SharedQuadMesh;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        Material mat = new Material(RingPulseMat);
        mat.SetColor(TintColorId, hdrColor);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = 21;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / Mathf.Max(0.01f, duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float fade = 1f - (t * t);

            float scale = Mathf.Lerp(startScale, endScale, eased);
            obj.transform.localScale = new Vector3(scale, scale, 1f);

            Color c = hdrColor * fade;
            c.a = fade;
            mat.SetColor(TintColorId, c);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(obj);
    }

    /// <summary>
    /// Updates a curved 2D ribbon crescent mesh in XY (projected onto visualPlaneZ) for Aard's air-warp shockwaves.
    /// uv.x = 0..1 along arc, uv.y = 0 (trailing edge) -> 1 (leading shock front).
    /// </summary>
    public static void UpdateCrescentRibbonMesh(
        Mesh mesh,
        Vector3 worldOrigin,
        float baseAngleRad,
        float halfAngleRad,
        float innerRadius,
        float outerRadius,
        int arcSegments,
        Color vertexColor,
        System.Func<Vector3, Vector3> projectFunc)
    {
        int vertCount = (arcSegments + 1) * 2;
        Vector3[] verts = mesh.vertexCount == vertCount ? mesh.vertices : new Vector3[vertCount];
        Vector2[] uvs = mesh.vertexCount == vertCount ? mesh.uv : new Vector2[vertCount];
        Color[] cols = mesh.vertexCount == vertCount ? mesh.colors : new Color[vertCount];
        bool rebuildTris = mesh.vertexCount != vertCount;

        for (int i = 0; i <= arcSegments; i++)
        {
            float frac = (float)i / arcSegments;
            float ang = baseAngleRad - halfAngleRad + (halfAngleRad * 2f * frac);
            Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);

            // Taper thickness slightly toward arc ends for a sleek crescent shape
            float edgePinch = Mathf.Sin(frac * Mathf.PI);
            float rOuter = outerRadius;
            float rInner = Mathf.Lerp(outerRadius, innerRadius, 0.35f + 0.65f * edgePinch);

            Vector3 pInner = projectFunc != null ? projectFunc(worldOrigin + dir * rInner) : (worldOrigin + dir * rInner);
            Vector3 pOuter = projectFunc != null ? projectFunc(worldOrigin + dir * rOuter) : (worldOrigin + dir * rOuter);

            int idx = i * 2;
            verts[idx] = pInner;
            verts[idx + 1] = pOuter;

            uvs[idx] = new Vector2(frac, 0f);
            uvs[idx + 1] = new Vector2(frac, 1f);

            cols[idx] = vertexColor;
            cols[idx + 1] = vertexColor;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;

        if (rebuildTris)
        {
            int[] tris = new int[arcSegments * 6];
            for (int i = 0; i < arcSegments; i++)
            {
                int v = i * 2;
                int t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 1;
                tris[t + 2] = v + 2;
                tris[t + 3] = v + 2;
                tris[t + 4] = v + 1;
                tris[t + 5] = v + 3;
            }
            mesh.triangles = tris;
        }

        mesh.RecalculateBounds();
    }
}
