using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class AardSpell : SpellBase
{
    [Header("Aard Blast Physics")]
    public float blastRange = 14f;

    [Range(15f, 120f)]
    public float coneAngle = 60f;
    public float blastImpulse = 28f;
    public float upwardLiftImpulse = 7.5f;
    public float spinTorque = 18f;
    public LayerMask affectedLayers = ~0;

    [Header("Debris Cleanup")]
    [Tooltip(
        "Blasts sliced debris flying first, then dissolves it into sparks after a short delay."
    )]
    public bool dissolveSlicedDebris = true;
    public float debrisDissolveDelay = 0.55f;

    [Header("Visuals & Juice (HDR)")]
    public Material shockwaveMaterial;
    public float visualPlaneZ = -2.0f;

    [ColorUsage(true, true)]
    public Color aardCoreHDR = new Color(3.5f, 5.5f, 7.0f, 1f);

    [ColorUsage(true, true)]
    public Color aardAuraHDR = new Color(0.25f, 2.6f, 6.5f, 1f);
    public float shockwaveTravelTime = 0.26f;
    public float cameraShakeIntensity = 0.35f;

    private Camera mainCam;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;
    private Material runtimeMat;
    private Material conePreviewMat;

    private LineRenderer conePreviewLine;
    private ParticleSystem chargeSwirlParticles;
    private bool isAiming;

    private Karlson2DController controller;
    private AnimeCharacterJuice animeJuice;

    private void Awake()
    {
        spellName = "Aard";
        hudAccentColor = new Color(0.3f, 0.85f, 1f, 1f);
        cooldown = 0.35f;

        controller = GetComponent<Karlson2DController>();
        animeJuice = GetComponentInChildren<AnimeCharacterJuice>();

        mainCam = Camera.main;
        if (mainCam != null)
            smoothCam = mainCam.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();

        runtimeMat = GetOrCreateMaterial();
        conePreviewMat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            aardCoreHDR,
            aardAuraHDR,
            new Vector2(6f, 2f),
            new Vector2(-4.5f, 0.3f),
            0.25f,
            0.65f,
            0.05f
        );
        CreateConePreview();
        CreateChargeSwirlParticles();
    }

    private void OnDestroy()
    {
        if (conePreviewMat != null)
            Destroy(conePreviewMat);
    }

    private Material GetOrCreateMaterial()
    {
        if (shockwaveMaterial != null)
            return shockwaveMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader);
        if (mat.HasProperty("_Surface"))
            mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend"))
            mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", Color.white);
        return mat;
    }

    private void CreateConePreview()
    {
        GameObject obj = new GameObject("AardConePreview");
        obj.transform.SetParent(transform);

        conePreviewLine = obj.AddComponent<LineRenderer>();
        conePreviewLine.sharedMaterial = conePreviewMat != null ? conePreviewMat : runtimeMat;
        conePreviewLine.widthMultiplier = 0.24f;
        conePreviewLine.startColor = Color.white;
        conePreviewLine.endColor = new Color(1f, 1f, 1f, 0.45f);
        conePreviewLine.positionCount = 12;
        conePreviewLine.loop = true;
        conePreviewLine.textureMode = LineTextureMode.Stretch;
        conePreviewLine.alignment = LineAlignment.View;
        conePreviewLine.shadowCastingMode = ShadowCastingMode.Off;
        conePreviewLine.useWorldSpace = true;
        conePreviewLine.sortingOrder = 19;
        conePreviewLine.enabled = false;
    }

    private void CreateChargeSwirlParticles()
    {
        GameObject obj = new GameObject("AardChargeSwirl");
        obj.transform.SetParent(transform, false);

        chargeSwirlParticles = obj.AddComponent<ParticleSystem>();
        chargeSwirlParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = chargeSwirlParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.85f, 0.98f, 1f, 1f),
            new Color(0.2f, 0.78f, 1f, 0.9f)
        );
        main.maxParticles = 48;

        var emission = chargeSwirlParticles.emission;
        emission.rateOverTime = 42f;

        var shape = chargeSwirlParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.65f;
        shape.radiusThickness = 0.25f;

        var vel = chargeSwirlParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.radial = -4.2f;
        vel.orbitalZ = 6.5f;

        var colLife = chargeSwirlParticles.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.2f, 0.8f, 1f), 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var renderer = chargeSwirlParticles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.05f;
        renderer.lengthScale = 1.8f;
        renderer.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        renderer.sortingOrder = 22;
    }

    public override void OnSpellPressed()
    {
        if (IsOnCooldown)
            return;
        isAiming = true;
        conePreviewLine.enabled = true;
        if (chargeSwirlParticles != null)
            chargeSwirlParticles.Play();
        AnimeAudioManager.PlayAardCharge();
        UpdateConePreview();
    }

    public override void OnSpellHeld()
    {
        if (isAiming)
            UpdateConePreview();
    }

    public override void OnSpellReleased()
    {
        if (!isAiming)
            return;
        isAiming = false;
        conePreviewLine.enabled = false;
        if (chargeSwirlParticles != null)
            chargeSwirlParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        FireAardBlast();
    }

    public override void OnSpellCancelled()
    {
        if (animeJuice != null)
            animeJuice.SetAardAiming(false, transform.position);
        isAiming = false;
        if (conePreviewLine != null)
            conePreviewLine.enabled = false;
        if (chargeSwirlParticles != null)
            chargeSwirlParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public override void OnUnequip()
    {
        OnSpellCancelled();
    }

    private Vector3 GetCastOrigin()
    {
        return transform.position + Vector3.up * 1.0f;
    }

    private Vector2 GetAimDirection2D()
    {
        if (mainCam == null)
            mainCam = Camera.main;

        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        Ray ray = mainCam.ScreenPointToRay(mouseScreen);
        Plane gameplayPlane = new Plane(Vector3.forward, Vector3.zero);

        Vector3 origin = GetCastOrigin();
        if (gameplayPlane.Raycast(ray, out float enter))
        {
            Vector3 hit = ray.GetPoint(enter);
            Vector2 dir = new Vector2(hit.x - origin.x, hit.y - origin.y);
            if (dir.sqrMagnitude > 0.01f)
                return dir.normalized;
        }

        return Vector2.right;
    }

    private void UpdateConePreview()
    {
        Vector3 origin = GetCastOrigin();
        Vector2 dir = GetAimDirection2D();
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float halfAngle = coneAngle * 0.5f;

        conePreviewLine.SetPosition(0, ProjectToVisualPlane(origin));

        if (chargeSwirlParticles != null)
            chargeSwirlParticles.transform.position = origin + (Vector3)dir * 0.55f + Vector3.back * 0.35f;

        if (controller != null && Mathf.Abs(dir.x) > 0.1f)
            controller.SetFacingDirection(dir.x);

        if (animeJuice != null)
            animeJuice.SetAardAiming(true, origin + (Vector3)dir * 3f);
        int arcSegments = 10;
        for (int i = 0; i <= arcSegments; i++)
        {
            float t = (float)i / arcSegments;
            float angleRad = (baseAngle - halfAngle + coneAngle * t) * Mathf.Deg2Rad;
            Vector3 edgeWorld =
                origin + new Vector3(Mathf.Cos(angleRad), Mathf.Sin(angleRad), 0f) * blastRange;
            conePreviewLine.SetPosition(i + 1, ProjectToVisualPlane(edgeWorld));
        }
    }

    private void FireAardBlast()
    {
        cooldownTimer = cooldown;

        Vector3 origin = GetCastOrigin();
        Vector2 aimDir2D = GetAimDirection2D();
        Vector3 aimDir3D = new Vector3(aimDir2D.x, aimDir2D.y, 0f);
        float halfAngle = coneAngle * 0.5f;

        // 1. Find all Rigidbodies & arcane projectiles inside blast radius and filter by cone angle
        Collider[] hits = Physics.OverlapSphere(
            origin,
            blastRange,
            affectedLayers,
            QueryTriggerInteraction.Collide
        );
        HashSet<Rigidbody> blastedBodies = new HashSet<Rigidbody>();
        HashSet<ArcaneProjectile> deflectedProjectiles = new HashSet<ArcaneProjectile>();

        if (controller != null && Mathf.Abs(aimDir2D.x) > 0.1f)
            controller.SetFacingDirection(aimDir2D.x);

        if (animeJuice != null)
            animeJuice.TriggerAardCast(origin + aimDir3D * 3f);

        int solidWallMask = LayerMask.GetMask("Ground");
        if (solidWallMask == 0) solidWallMask = 1 << 7;

        foreach (Collider col in hits)
        {
            if (col.transform.root == transform.root)
                continue;

            Vector3 targetCenter = col.bounds.center;
            Vector3 toTarget = targetCenter - origin;
            Vector2 toTarget2D = new Vector2(toTarget.x, toTarget.y);
            float dist = toTarget2D.magnitude;

            // Allow very close objects (within 2.0m) even at steep angles so feet debris & point-blank bolts deflect reliably
            float angle = dist > 0.05f ? Vector2.Angle(aimDir2D, toTarget2D) : 0f;
            bool inCone = angle <= halfAngle || dist <= 2.0f;
            if (!inCone)
                continue;

            // Aard NEVER penetrates through solid rock blocks or walls!
            Vector3 lineStart = new Vector3(origin.x, origin.y, 0f);
            Vector3 lineEnd = new Vector3(targetCenter.x, targetCenter.y, 0f);
            if (dist > 1.0f && Physics.Linecast(lineStart, lineEnd, out RaycastHit blockHit, solidWallMask, QueryTriggerInteraction.Ignore))
            {
                if (blockHit.collider != col && blockHit.transform.root != col.transform.root)
                    continue;
            }

            ArcaneProjectile proj = col.GetComponentInParent<ArcaneProjectile>();
            if (proj != null)
            {
                if (!deflectedProjectiles.Contains(proj))
                {
                    deflectedProjectiles.Add(proj);
                    proj.Deflect(aimDir3D, transform);
                }
                continue;
            }

            if (col.isTrigger)
                continue;

            Rigidbody rb = col.attachedRigidbody;
            if (rb == null || rb.isKinematic || blastedBodies.Contains(rb))
                continue;

            blastedBodies.Add(rb);
            ApplyTelekineticImpulse(rb, aimDir3D, dist);
        }

        // 1b. Shock-Vacuum Pulse: pull loose OrePickups with clear line-of-sight (blocked by solid rock walls!)
        var activeOres = MagicGame.Mining.OrePickup.ActivePickups;
        Vector3 vacStart = new Vector3(origin.x, origin.y, 0f);
        for (int i = 0; i < activeOres.Count; i++)
        {
            var ore = activeOres[i];
            if (ore == null) continue;
            Vector3 orePos = new Vector3(ore.transform.position.x, ore.transform.position.y, 0f);
            if (Vector3.Distance(vacStart, orePos) <= blastRange
                && !Physics.Linecast(vacStart, orePos, solidWallMask, QueryTriggerInteraction.Ignore))
            {
                ore.TriggerVacuumPull(36f);
            }
        }

        // 2. Spawn expanding air-warp crescent shockwaves, origin flare, flash light, wind streaks & grass tsunami!
        AnimeAudioManager.PlayAardBlast();
        AnimeVFXLibrary.TriggerGrassWave(
            origin,
            startRadius: 0.6f,
            endRadius: blastRange * 1.15f,
            duration: shockwaveTravelTime * 1.8f,
            peakStrength: 1.45f,
            ringWidth: 3.8f,
            dirBiasX: Mathf.Abs(aimDir2D.x) > 0.15f ? Mathf.Sign(aimDir2D.x) : 0f
        );
        StartCoroutine(SpawnShockwaveArcs(origin, aimDir2D));
        SpawnAardParticles(origin, aimDir3D);
        AnimeVFXLibrary.SpawnImpactFlare(
            ProjectToVisualPlane(origin + aimDir3D * 0.85f) + Vector3.back * 0.06f,
            aardCoreHDR * 1.2f,
            aardAuraHDR,
            2.4f,
            0.22f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(
            origin + aimDir3D * 1.2f + Vector3.back * 1.0f,
            new Color(0.25f, 0.85f, 1f),
            11f,
            12f,
            0.26f
        );

        // 3. Camera kick & post-FX flash
        if (smoothCam != null)
            smoothCam.TriggerSlashImpact(aimDir3D, cameraShakeIntensity);

        if (postFX != null)
            postFX.TriggerAardImpact(0.85f);
    }

    private void ApplyTelekineticImpulse(Rigidbody rb, Vector3 aimDir3D, float distance)
    {
        // Cancel any active Cleave mid-air hang so Aard launches the piece immediately
        if (rb.TryGetComponent<CleaveHangEffect>(out var hang))
        {
            Destroy(hang);
            rb.useGravity = true;
        }

        float falloff = Mathf.Lerp(1.15f, 0.55f, Mathf.Clamp01(distance / blastRange));
        Vector3 launchVelocity =
            (aimDir3D * blastImpulse + Vector3.up * upwardLiftImpulse) * falloff;

        EnemyBaseAI enemy = rb.GetComponentInParent<EnemyBaseAI>();
        if (enemy != null)
        {
            enemy.OnTelekineticLaunch(launchVelocity, breakShield: true);
            return;
        }

        rb.linearVelocity = Vector3.zero;
        rb.AddForce(launchVelocity, ForceMode.Impulse);
        rb.AddTorque(new Vector3(0f, 0f, Random.Range(-spinTorque, spinTorque)), ForceMode.Impulse);

        // Dissolve sliced debris chunks after they fly dramatically across the screen
        if (
            dissolveSlicedDebris
            && (rb.gameObject.name.EndsWith("_Upper") || rb.gameObject.name.EndsWith("_Lower"))
        )
        {
            if (!rb.TryGetComponent<AardDebrisDissolver>(out _))
            {
                var dissolver = rb.gameObject.AddComponent<AardDebrisDissolver>();
                dissolver.Initialize(debrisDissolveDelay, aardCoreHDR, runtimeMat);
            }
        }
    }

    private IEnumerator SpawnShockwaveArcs(Vector3 worldOrigin, Vector2 aimDir2D)
    {
        int waveCount = 2;
        GameObject[] waveObjs = new GameObject[waveCount];
        Mesh[] waveMeshes = new Mesh[waveCount];
        Material[] waveMats = new Material[waveCount];

        // Also spawn a sharp leading anime energy rim line on the primary wave
        Material energyRimMat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            aardCoreHDR,
            aardAuraHDR,
            new Vector2(5.5f, 2.2f),
            new Vector2(-6f, 0.4f),
            0.28f,
            0.75f,
            0.14f
        );
        int arcSegments = 20;
        LineRenderer leadRim = CreateWaveLine("AardEnergyRim", 0.55f, Color.white, 26, arcSegments + 1);
        leadRim.sharedMaterial = energyRimMat;

        for (int w = 0; w < waveCount; w++)
        {
            GameObject obj = new GameObject($"AardDistortCrescent_{w}");
            Mesh mesh = new Mesh { name = $"AardCrescentMesh_{w}" };
            MeshFilter mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            Material mat = AnimeVFXLibrary.CreateShockwaveMaterial(
                aardCoreHDR,
                aardAuraHDR,
                isRingMode: false,
                distortionStrength: w == 0 ? 0.055f : 0.032f
            );
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 24 - w;

            waveObjs[w] = obj;
            waveMeshes[w] = mesh;
            waveMats[w] = mat;
        }

        float baseAngleRad = Mathf.Atan2(aimDir2D.y, aimDir2D.x);
        float halfAngleRad = (coneAngle * 0.58f) * Mathf.Deg2Rad;
        int distortId = Shader.PropertyToID("_DistortionStrength");
        int dissolveId = Shader.PropertyToID("_Dissolve");

        float elapsed = 0f;
        while (elapsed < shockwaveTravelTime)
        {
            float t = elapsed / Mathf.Max(0.01f, shockwaveTravelTime);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float fade = 1f - (t * t);

            for (int w = 0; w < waveCount; w++)
            {
                float waveOffset = w * 0.16f;
                float waveProgress = Mathf.Clamp01(eased - waveOffset);
                float outerR = Mathf.Lerp(0.9f, blastRange, waveProgress);
                float thickness = Mathf.Lerp(1.1f, 3.2f, waveProgress) * (w == 0 ? 1f : 0.72f);
                float innerR = Mathf.Max(0.25f, outerR - thickness);

                float waveAlpha = fade * (w == 0 ? 1f : 0.75f);
                if (waveMats[w].HasProperty(distortId))
                    waveMats[w].SetFloat(distortId, (w == 0 ? 0.055f : 0.032f) * waveAlpha);

                AnimeVFXLibrary.UpdateCrescentRibbonMesh(
                    waveMeshes[w],
                    worldOrigin,
                    baseAngleRad,
                    halfAngleRad,
                    innerR,
                    outerR,
                    arcSegments,
                    new Color(1f, 1f, 1f, waveAlpha),
                    ProjectToVisualPlane
                );

                // Update razor energy rim along the primary wave's leading edge
                if (w == 0 && leadRim != null)
                {
                    if (energyRimMat.HasProperty(dissolveId))
                        energyRimMat.SetFloat(dissolveId, Mathf.Pow(t, 1.4f));

                    leadRim.widthMultiplier = Mathf.Lerp(0.68f, 0.12f, t);
                    Color rimCol = new Color(1f, 1f, 1f, fade);
                    leadRim.startColor = rimCol;
                    leadRim.endColor = rimCol;

                    for (int i = 0; i <= arcSegments; i++)
                    {
                        float frac = (float)i / arcSegments;
                        float ang = baseAngleRad - halfAngleRad + (halfAngleRad * 2f * frac);
                        Vector3 ptWorld = worldOrigin + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * outerR;
                        leadRim.SetPosition(i, ProjectToVisualPlane(ptWorld) + Vector3.back * 0.04f);
                    }
                }
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        for (int w = 0; w < waveCount; w++)
        {
            if (waveMats[w] != null) Destroy(waveMats[w]);
            if (waveMeshes[w] != null) Destroy(waveMeshes[w]);
            if (waveObjs[w] != null) Destroy(waveObjs[w]);
        }
        if (energyRimMat != null) Destroy(energyRimMat);
        if (leadRim != null) Destroy(leadRim.gameObject);
    }

    private LineRenderer CreateWaveLine(
        string objName,
        float width,
        Color color,
        int order,
        int points
    )
    {
        GameObject obj = new GameObject(objName);
        LineRenderer lr = obj.AddComponent<LineRenderer>();
        lr.sharedMaterial = runtimeMat;
        lr.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.1f),
            new Keyframe(0.5f, 1f),
            new Keyframe(1f, 0.1f)
        );
        lr.widthMultiplier = width;
        lr.startColor = color;
        lr.endColor = color;
        lr.positionCount = points;
        lr.numCapVertices = 4;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.useWorldSpace = true;
        lr.sortingOrder = order;
        return lr;
    }

    private void SpawnAardParticles(Vector3 origin, Vector3 dir)
    {
        // 1. High-speed stretched cyan wind-streaks tearing across the cone
        GameObject fxObj = new GameObject("AardWindStreaks");
        fxObj.transform.position = origin + Vector3.back * 0.5f;
        fxObj.transform.rotation = Quaternion.LookRotation(dir);

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 0.45f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 36f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            Color.white,
            new Color(0.25f, 0.85f, 1f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle * 0.48f;
        shape.radius = 0.35f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(0.3f, 0.88f, 1f), 0.35f),
                new GradientColorKey(new Color(0.08f, 0.35f, 0.9f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = grad;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.085f;
        renderer.lengthScale = 3.2f;
        renderer.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        renderer.sortingOrder = 25;

        ps.Emit(44);
        Destroy(fxObj, 0.9f);

        // 2. Lingering turbulent arcane mist orbs in the wake of the blast
        GameObject wakeObj = new GameObject("AardWakeMotes");
        wakeObj.transform.position = origin + Vector3.back * 0.4f;
        wakeObj.transform.rotation = Quaternion.LookRotation(dir);

        ParticleSystem wake = wakeObj.AddComponent<ParticleSystem>();
        wake.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var wMain = wake.main;
        wMain.playOnAwake = false;
        wMain.loop = false;
        wMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        wMain.startSpeed = new ParticleSystem.MinMaxCurve(4f, 14f);
        wMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
        wMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.6f, 0.95f, 1f, 0.9f),
            new Color(0.15f, 0.65f, 1f, 0.7f)
        );
        wMain.simulationSpace = ParticleSystemSimulationSpace.World;

        var wEmit = wake.emission;
        wEmit.enabled = false;

        var wShape = wake.shape;
        wShape.shapeType = ParticleSystemShapeType.Cone;
        wShape.angle = coneAngle * 0.52f;
        wShape.radius = 0.4f;

        var wLimit = wake.limitVelocityOverLifetime;
        wLimit.enabled = true;
        wLimit.dampen = 0.25f;
        wLimit.limit = 2.5f;

        var wNoise = wake.noise;
        wNoise.enabled = true;
        wNoise.strength = 2.2f;
        wNoise.frequency = 1.6f;

        var wCol = wake.colorOverLifetime;
        wCol.enabled = true;
        wCol.color = grad;

        var wRen = wake.GetComponent<ParticleSystemRenderer>();
        wRen.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        wRen.sortingOrder = 23;

        wake.Emit(24);
        Destroy(wakeObj, 1.3f);
    }

    private Vector3 ProjectToVisualPlane(Vector3 worldPos)
    {
        if (mainCam == null)
            return worldPos + Vector3.back * Mathf.Abs(visualPlaneZ);

        Vector3 camPos = mainCam.transform.position;
        Vector3 dir = (worldPos - camPos).normalized;
        float t = (visualPlaneZ - camPos.z) / dir.z;
        return camPos + dir * t;
    }
}

public class AardDebrisDissolver : MonoBehaviour
{
    private float delay;
    private Color sparkColor;
    private Material sparkMat;
    private Vector3 startScale;
    private float elapsed;

    public void Initialize(float dissolveDelay, Color color, Material mat)
    {
        delay = dissolveDelay;
        sparkColor = color;
        sparkMat = mat;
        startScale = transform.localScale;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed < delay)
            return;

        float shrinkT = (elapsed - delay) / 0.2f;
        transform.localScale = Vector3.Lerp(startScale, Vector3.zero, shrinkT);

        if (shrinkT >= 1f)
        {
            SpawnVanishPop();
            Destroy(gameObject);
        }
    }

    private void SpawnVanishPop()
    {
        AnimeVFXLibrary.SpawnImpactFlare(
            transform.position + Vector3.back * 0.35f,
            new Color(4f, 5.5f, 7f, 1f),
            sparkColor,
            1.35f,
            0.18f,
            withDistortionRing: false
        );

        GameObject pop = new GameObject("DebrisVanishPop");
        pop.transform.position = transform.position + Vector3.back * 0.3f;

        ParticleSystem ps = pop.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 11f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, sparkColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.06f;
        renderer.lengthScale = 2.2f;
        renderer.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        renderer.sortingOrder = 25;

        ps.Emit(16);
        AnimeAudioManager.PlayDebrisPop();
        Destroy(pop, 0.6f);
    }
}
