using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class CleaveSpell : SpellBase
{
    [Header("Targeting")]
    public LayerMask sliceableLayers;
    public float maxSlashLength = 25f;
    public float slashThickness = 0.45f;

    [Header("Line Material (Assign CleaveSlashMat)")]
    public Material slashLineMaterial;

    [Header("Aiming Line Visuals (HDR)")]
    [Tooltip("Z depth in front of Z=0 stage so the cut line never clips inside 3D props.")]
    public float visualPlaneZ = -2.5f;
    public float aimCoreWidth = 0.14f;
    public float aimGlowWidth = 0.55f;
    public float anchorDiamondRadius = 0.32f;
    [ColorUsage(true, true)] public Color aimCoreHDRColor = new Color(4.5f, 4.5f, 4.5f, 1f);
    [ColorUsage(true, true)] public Color aimGlowHDRColor = new Color(6.0f, 1.3f, 0.15f, 1f);

    [Header("Execute Slash Streak & Sparks (HDR)")]
    public float executeCoreWidth = 0.24f;
    public float executeGlowWidth = 0.95f;
    [ColorUsage(true, true)] public Color executeCoreHDRColor = new Color(6.0f, 6.0f, 6.0f, 1f);
    [ColorUsage(true, true)] public Color executeGlowHDRColor = new Color(7.0f, 2.2f, 0.2f, 1f);
    public float slashFadeDuration = 0.35f;
    public int sparksPerCut = 32;

    [Header("Impact Feel (Hit-Stop & Shake)")]
    public float hitStopDuration = 0.045f;
    public float sliceCameraShake = 0.4f;

    private Karlson2DController controller;
    private AnimeCharacterJuice animeJuice;
    private Camera mainCam;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;
    private LayerMask effectiveSliceMask;

    private Material runtimeLineMat;
    private Material aimSlashMat;
    private LineRenderer aimGlowLine;
    private LineRenderer aimCoreLine;
    private LineRenderer startAnchor;
    private LineRenderer endAnchor;
    private ParticleSystem timeStopEmbers;
    private AnimationCurve bladeTaperCurve;

    private static readonly int DissolvePropId = Shader.PropertyToID("_Dissolve");

    private bool isAimingCleave;
    private Vector3 startWorldPos;
    private Vector3 endWorldPos;
    private float savedFixedDelta;

    private void Awake()
    {
        spellName = "Cleave";
        hudAccentColor = new Color(1f, 0.45f, 0.1f, 1f);

        controller = GetComponent<Karlson2DController>();
        animeJuice = GetComponentInChildren<AnimeCharacterJuice>();
        mainCam = Camera.main;
        if (mainCam != null)
            smoothCam = mainCam.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();

        savedFixedDelta = Time.fixedDeltaTime;
        effectiveSliceMask = sliceableLayers.value == 0 ? ~0 : sliceableLayers;
        runtimeLineMat = GetOrCreateLineMaterial();
        aimSlashMat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            aimCoreHDRColor,
            aimGlowHDRColor,
            new Vector2(6.5f, 2.2f),
            new Vector2(-5.0f, 0.35f),
            0.28f,
            0.7f,
            0.08f
        );

        bladeTaperCurve = new AnimationCurve(
            new Keyframe(0f, 0.12f),
            new Keyframe(0.12f, 1f),
            new Keyframe(0.88f, 1f),
            new Keyframe(1f, 0.12f)
        );

        aimGlowLine = CreateBladeLine("AimGlowLine", aimGlowWidth * 1.15f, Color.white, sortingOrder: 20, customMat: aimSlashMat);
        aimCoreLine = CreateBladeLine("AimCoreLine", aimCoreWidth * 0.9f, aimCoreHDRColor, sortingOrder: 21, customMat: runtimeLineMat);
        startAnchor = CreateAnchorDiamond("StartAnchor", aimCoreWidth * 0.85f, aimGlowHDRColor, sortingOrder: 22);
        endAnchor = CreateAnchorDiamond("EndAnchor", aimCoreWidth * 0.85f, aimCoreHDRColor, sortingOrder: 23);
        CreateTimeStopEmbers();

        SetAimVisualsActive(false);
    }

    private void OnDestroy()
    {
        if (aimSlashMat != null)
            Destroy(aimSlashMat);
    }

    private void CreateTimeStopEmbers()
    {
        GameObject obj = new GameObject("CleaveTimeStopEmbers");
        obj.transform.SetParent(transform, false);

        timeStopEmbers = obj.AddComponent<ParticleSystem>();
        timeStopEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = timeStopEmbers.main;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.65f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.95f, 0.7f, 0.95f),
            new Color(1f, 0.45f, 0.1f, 0.9f)
        );
        main.maxParticles = 60;

        var emission = timeStopEmbers.emission;
        emission.rateOverTime = 26f;

        var shape = timeStopEmbers.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 5.5f;

        var colLife = timeStopEmbers.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.9f, 0.55f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.08f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.25f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var renderer = timeStopEmbers.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        renderer.sortingOrder = 18;
    }

    private Material GetOrCreateLineMaterial()
    {
        if (slashLineMaterial != null)
            return slashLineMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        return mat;
    }

    private LineRenderer CreateBladeLine(string objName, float width, Color hdrColor, int sortingOrder, Material customMat = null)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(transform);

        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.sharedMaterial = customMat != null ? customMat : runtimeLineMat;
        lr.widthCurve = bladeTaperCurve;
        lr.widthMultiplier = width;
        lr.startColor = hdrColor;
        lr.endColor = hdrColor;
        lr.positionCount = 2;
        lr.numCapVertices = 6;
        lr.textureMode = LineTextureMode.Stretch;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.useWorldSpace = true;
        lr.sortingOrder = sortingOrder;
        return lr;
    }

    private LineRenderer CreateAnchorDiamond(string objName, float lineWidth, Color hdrColor, int sortingOrder)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(transform);

        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.sharedMaterial = runtimeLineMat;
        lr.widthMultiplier = lineWidth;
        lr.startColor = hdrColor;
        lr.endColor = hdrColor;
        lr.positionCount = 4;
        lr.loop = true;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.useWorldSpace = true;
        lr.sortingOrder = sortingOrder;
        return lr;
    }

    public override void OnSpellPressed()
    {
        if (IsOnCooldown) return;
        BeginCleaveAim();
    }

    public override void OnSpellHeld()
    {
        if (isAimingCleave)
            UpdateCleaveAim();
    }

    public override void OnSpellReleased()
    {
        if (isAimingCleave)
            ExecuteCleave();
    }

    public override void OnSpellCancelled()
    {
        if (isAimingCleave)
            CancelCleave();
    }

    public override void OnUnequip()
    {
        if (isAimingCleave)
            CancelCleave();
    }

    private void BeginCleaveAim()
    {
        isAimingCleave = true;
        if (controller != null) controller.isCleaveTimeStopped = true;
        if (smoothCam != null) smoothCam.SetCleaveAiming(true);
        if (postFX != null) postFX.SetCleaveAiming(true);

        Time.timeScale = 0.01f;
        Time.fixedDeltaTime = savedFixedDelta * Time.timeScale;
        AnimeAudioManager.PlayCleaveTimeStop();
        AnimeAudioManager.SetCleaveAimHum(true);

        startWorldPos = GetMouseOnGameplayPlane();
        endWorldPos = startWorldPos;

        FaceCutTarget(startWorldPos, endWorldPos);
        if (animeJuice != null) animeJuice.SetCleaveAiming(true, startWorldPos, endWorldPos);

        SetAimVisualsActive(true);
        UpdateAimLinePositions();
    }

    private void UpdateCleaveAim()
    {
        Vector3 currentMouse = GetMouseOnGameplayPlane();
        Vector3 delta = currentMouse - startWorldPos;

        if (delta.magnitude > maxSlashLength)
            delta = delta.normalized * maxSlashLength;

        endWorldPos = startWorldPos + delta;

        FaceCutTarget(startWorldPos, endWorldPos);
        if (animeJuice != null) animeJuice.SetCleaveAiming(true, startWorldPos, endWorldPos);

        UpdateAimLinePositions();
    }

    private void UpdateAimLinePositions()
    {
        Vector3 p0 = ProjectToVisualPlane(startWorldPos);
        Vector3 p1 = ProjectToVisualPlane(endWorldPos);

        aimGlowLine.SetPosition(0, p0);
        aimGlowLine.SetPosition(1, p1);

        aimCoreLine.SetPosition(0, p0 + Vector3.back * 0.02f);
        aimCoreLine.SetPosition(1, p1 + Vector3.back * 0.02f);

        float pulse = 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 14f);
        float rotRad = Time.unscaledTime * 3.2f;
        UpdateAnchorDiamond(startAnchor, p0 + Vector3.back * 0.04f, anchorDiamondRadius * pulse, rotRad);
        UpdateAnchorDiamond(endAnchor, p1 + Vector3.back * 0.05f, anchorDiamondRadius * 0.78f * pulse, -rotRad * 1.35f);

        if (timeStopEmbers != null)
            timeStopEmbers.transform.position = ProjectToVisualPlane((startWorldPos + endWorldPos) * 0.5f);
    }

    private void UpdateAnchorDiamond(LineRenderer diamond, Vector3 center, float radius, float angleRad)
    {
        if (diamond == null) return;
        for (int i = 0; i < 4; i++)
        {
            float a = angleRad + i * (Mathf.PI * 0.5f);
            diamond.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }

    private void ExecuteCleave()
    {
        EndTimeStop();
        SetAimVisualsActive(false);

        Vector3 slashVector = endWorldPos - startWorldPos;
        float length = slashVector.magnitude;

        if (length < 0.25f)
        {
            if (animeJuice != null)
                animeJuice.SetCleaveAiming(false, transform.position);
            return;
        }

        Vector3 midPoint = (startWorldPos + endWorldPos) * 0.5f;
        FaceCutTarget(startWorldPos, endWorldPos);
        if (animeJuice != null)
            animeJuice.TriggerCleaveSlash(startWorldPos, endWorldPos);

        cooldownTimer = cooldown;

        Vector3 slashDir = slashVector.normalized;
        Vector3 planeNormal = Vector3.Cross(slashDir, Vector3.forward).normalized;

        Vector3 visStart = ProjectToVisualPlane(startWorldPos);
        Vector3 visEnd = ProjectToVisualPlane(endWorldPos);
        StartCoroutine(SpawnPersistentSlashStreak(visStart, visEnd));
        AnimeVFXLibrary.SpawnFlashLight(midPoint + Vector3.back * 1.2f, new Color(1f, 0.55f, 0.15f), 8.5f, 10f, 0.22f);
        AnimeVFXLibrary.TriggerGrassWave(midPoint, 0.4f, Mathf.Clamp(length * 0.85f, 3.5f, 8.5f), 0.35f, 0.85f, 2.4f, 0f);

        Quaternion boxOrientation = Quaternion.LookRotation(Vector3.forward, planeNormal);
        Vector3 halfExtents = new Vector3(length * 0.5f, slashThickness * 0.5f, 5f);

        Collider[] hits = Physics.OverlapBox(midPoint, halfExtents, boxOrientation, effectiveSliceMask, QueryTriggerInteraction.Collide);

        HashSet<GameObject> targetsToSlice = new HashSet<GameObject>();
        HashSet<EnemyBaseAI> shieldedEnemiesHit = new HashSet<EnemyBaseAI>();
        HashSet<ArcaneProjectile> projectilesToSlice = new HashSet<ArcaneProjectile>();

        foreach (Collider hit in hits)
        {
            ArcaneProjectile proj = hit.GetComponentInParent<ArcaneProjectile>();
            if (proj != null && !proj.isDeflected)
            {
                projectilesToSlice.Add(proj);
                continue;
            }

            Sliceable sliceable = hit.GetComponentInParent<Sliceable>();
            if (sliceable != null)
            {
                if (sliceable.canBeSliced)
                {
                    targetsToSlice.Add(sliceable.gameObject);
                }
                else
                {
                    EnemyBaseAI shieldedEnemy = sliceable.GetComponent<EnemyBaseAI>();
                    if (shieldedEnemy != null && shieldedEnemy.hasShield)
                        shieldedEnemiesHit.Add(shieldedEnemy);
                }
            }
        }

        // Also catch any projectile triggers even if sliceableLayers excludes their layer
        Collider[] projHits = Physics.OverlapBox(midPoint, halfExtents, boxOrientation, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider hit in projHits)
        {
            ArcaneProjectile proj = hit.GetComponentInParent<ArcaneProjectile>();
            if (proj != null && !proj.isDeflected)
                projectilesToSlice.Add(proj);
        }

        int slicedCount = 0;
        foreach (ArcaneProjectile proj in projectilesToSlice)
        {
            if (proj != null && proj.SliceProjectile(slashDir))
                slicedCount++;
        }

        foreach (EnemyBaseAI shielded in shieldedEnemiesHit)
        {
            if (shielded != null)
                shielded.OnCleaveBlockedByShield(shielded.GetAimTargetPosition());
        }

        foreach (GameObject target in targetsToSlice)
        {
            Vector3 targetCenter = target.TryGetComponent<Collider>(out var c) ? c.bounds.center : target.transform.position;
            if (MeshSlicer.Slice(target, midPoint, planeNormal))
            {
                slicedCount++;
                SpawnCutSparks(targetCenter, slashDir, planeNormal, Mathf.Min(length, 4f));
                AnimeVFXLibrary.SpawnImpactFlare(
                    ProjectToVisualPlane(targetCenter) + Vector3.back * 0.08f,
                    new Color(6f, 5.5f, 4.5f, 1f),
                    new Color(6f, 1.8f, 0.15f, 1f),
                    2.6f,
                    0.26f,
                    withDistortionRing: true
                );
                AnimeVFXLibrary.SpawnFlashLight(targetCenter + Vector3.back * 0.8f, new Color(1f, 0.65f, 0.2f), 11f, 8.5f, 0.2f);
            }
        }

        AnimeAudioManager.PlayCleaveSlash(slicedCount > 0);

        if (slicedCount > 0)
        {
            if (smoothCam != null)
                smoothCam.TriggerSlashImpact(slashDir, sliceCameraShake);

            if (postFX != null)
                postFX.TriggerSliceImpact(1f);

            if (hitStopDuration > 0f)
                StartCoroutine(HitStopRoutine(hitStopDuration));
        }
    }

    private void CancelCleave()
    {
        if (animeJuice != null)
            animeJuice.SetCleaveAiming(false, transform.position);
        EndTimeStop();
        SetAimVisualsActive(false);
    }

    private void EndTimeStop()
    {
        isAimingCleave = false;
        if (controller != null) controller.isCleaveTimeStopped = false;
        if (smoothCam != null) smoothCam.SetCleaveAiming(false);
        if (postFX != null) postFX.SetCleaveAiming(false);
        AnimeAudioManager.SetCleaveAimHum(false);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = savedFixedDelta;
    }

    private void FaceCutTarget(Vector3 startPos, Vector3 endPos)
    {
        if (controller == null) return;

        Vector3 mid = (startPos + endPos) * 0.5f;
        float offsetFromPlayer = mid.x - transform.position.x;

        if (Mathf.Abs(offsetFromPlayer) > 0.35f)
            controller.SetFacingDirection(offsetFromPlayer);
        else if (Mathf.Abs(endPos.x - startPos.x) > 0.05f)
            controller.SetFacingDirection(endPos.x - startPos.x);
    }

    private void SetAimVisualsActive(bool active)
    {
        if (aimGlowLine != null) aimGlowLine.enabled = active;
        if (aimCoreLine != null) aimCoreLine.enabled = active;
        if (startAnchor != null) startAnchor.enabled = active;
        if (endAnchor != null) endAnchor.enabled = active;
        if (timeStopEmbers != null)
        {
            if (active) timeStopEmbers.Play();
            else timeStopEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private Vector3 GetMouseOnGameplayPlane()
    {
        if (mainCam == null) mainCam = Camera.main;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Ray ray = mainCam.ScreenPointToRay(mouseScreenPos);
        Plane gameplayPlane = new Plane(Vector3.forward, Vector3.zero);

        if (gameplayPlane.Raycast(ray, out float enter))
            return ray.GetPoint(enter);

        return transform.position;
    }

    private Vector3 ProjectToVisualPlane(Vector3 worldPosOnGameplayPlane)
    {
        if (mainCam == null) return worldPosOnGameplayPlane + Vector3.back * Mathf.Abs(visualPlaneZ);

        Vector3 camPos = mainCam.transform.position;
        Vector3 dir = (worldPosOnGameplayPlane - camPos).normalized;
        float t = (visualPlaneZ - camPos.z) / dir.z;
        return camPos + dir * t;
    }

    private IEnumerator SpawnPersistentSlashStreak(Vector3 startPos, Vector3 endPos)
    {
        GameObject streakRoot = new GameObject("CleaveSlashStreak");

        Material slashShaderMat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            executeCoreHDRColor,
            executeGlowHDRColor,
            new Vector2(5.2f, 2.4f),
            new Vector2(-8.5f, 0.5f),
            0.3f,
            0.85f,
            0.1f
        );

        Vector3 dir = (endPos - startPos).normalized;
        Vector3 perp = Vector3.Cross(dir, Vector3.forward).normalized;

        // Primary crackling plasma slash
        LineRenderer glow = CreateBladeLine("StreakGlow", executeGlowWidth * 1.45f, Color.white, 24, slashShaderMat);
        glow.transform.SetParent(streakRoot.transform);
        glow.SetPosition(0, startPos);
        glow.SetPosition(1, endPos);

        // Razor white-hot inner katana core
        LineRenderer core = CreateBladeLine("StreakCore", executeCoreWidth * 1.15f, executeCoreHDRColor, 25, runtimeLineMat);
        core.transform.SetParent(streakRoot.transform);
        core.SetPosition(0, startPos + Vector3.back * 0.02f);
        core.SetPosition(1, endPos + Vector3.back * 0.02f);

        // Secondary offset anime speed-accent arc
        LineRenderer accent = CreateBladeLine("StreakAccent", executeCoreWidth * 0.55f, executeGlowHDRColor, 23, slashShaderMat);
        accent.transform.SetParent(streakRoot.transform);
        accent.SetPosition(0, startPos + perp * 0.22f);
        accent.SetPosition(1, endPos - perp * 0.16f);

        float elapsed = 0f;
        while (elapsed < slashFadeDuration)
        {
            float t = elapsed / Mathf.Max(0.01f, slashFadeDuration);
            float fade = 1f - (t * t);

            // Jagged anime flame erosion as the slash burns away
            if (slashShaderMat.HasProperty(DissolvePropId))
                slashShaderMat.SetFloat(DissolvePropId, Mathf.Pow(t, 1.35f));

            core.widthMultiplier = Mathf.Lerp(executeCoreWidth * 1.25f, 0f, Mathf.Pow(t, 0.7f));
            glow.widthMultiplier = Mathf.Lerp(executeGlowWidth * 1.35f, executeGlowWidth * 2.1f, t);
            accent.widthMultiplier = Mathf.Lerp(executeCoreWidth * 0.6f, 0f, t);

            Color cGlow = new Color(1f, 1f, 1f, fade);
            Color cCore = executeCoreHDRColor * fade;
            cCore.a = fade;

            glow.startColor = cGlow;
            glow.endColor = cGlow;
            accent.startColor = cGlow * 0.8f;
            accent.endColor = cGlow * 0.8f;
            core.startColor = cCore;
            core.endColor = cCore;

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(slashShaderMat);
        Destroy(streakRoot);
    }

    private void SpawnCutSparks(Vector3 origin, Vector3 slashDir, Vector3 cutNormal, float span)
    {
        // 1. Velocity-stretched razor anime spark needles
        GameObject fxObj = new GameObject("CleaveCutSparks");
        fxObj.transform.position = origin + Vector3.back * 0.6f;
        fxObj.transform.rotation = Quaternion.LookRotation(Vector3.forward, cutNormal);

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 19f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.98f, 0.85f, 1f),
            new Color(1f, 0.45f, 0.08f, 1f)
        );
        main.gravityModifier = 0.9f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(span, 0.06f, 0.2f);

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(1f, 0.48f, 0.08f), 0.35f),
                new GradientColorKey(new Color(0.8f, 0.12f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = grad;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.08f;
        renderer.lengthScale = 2.6f;
        renderer.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        renderer.sortingOrder = 26;

        ps.Emit(sparksPerCut);
        Destroy(fxObj, 1.2f);

        // 2. Turbulent rising glowing embers lingering after the slash
        GameObject emberObj = new GameObject("CleaveRisingEmbers");
        emberObj.transform.position = origin + Vector3.back * 0.5f;
        emberObj.transform.rotation = Quaternion.LookRotation(Vector3.forward, cutNormal);

        ParticleSystem embers = emberObj.AddComponent<ParticleSystem>();
        embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var eMain = embers.main;
        eMain.playOnAwake = false;
        eMain.loop = false;
        eMain.duration = 1.1f;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.2f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.8f);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        eMain.gravityModifier = -0.35f; // Float upward like heated embers
        eMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.8f, 0.25f, 1f),
            new Color(1f, 0.3f, 0.04f, 1f)
        );
        eMain.simulationSpace = ParticleSystemSimulationSpace.World;

        var eEmit = embers.emission;
        eEmit.enabled = false;

        var eShape = embers.shape;
        eShape.shapeType = ParticleSystemShapeType.Box;
        eShape.scale = new Vector3(span * 0.85f, 0.12f, 0.25f);

        var eNoise = embers.noise;
        eNoise.enabled = true;
        eNoise.strength = 1.6f;
        eNoise.frequency = 1.8f;
        eNoise.scrollSpeed = 1.2f;

        var eCol = embers.colorOverLifetime;
        eCol.enabled = true;
        eCol.color = grad;

        var eRen = embers.GetComponent<ParticleSystemRenderer>();
        eRen.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        eRen.sortingOrder = 25;

        embers.Emit(Mathf.Max(14, sparksPerCut / 2));
        Destroy(emberObj, 1.8f);
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0.02f;
        yield return new WaitForSecondsRealtime(duration);
        if (!isAimingCleave)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = savedFixedDelta;
        }
    }
}