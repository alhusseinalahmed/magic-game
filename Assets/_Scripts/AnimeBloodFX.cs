using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Stylized anime blood spray bursts, persistent wall/ground splatter decals (pooled),
/// bloody tumbling debris staining, and Cleave-shaken tree leaf bursts.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class AnimeBloodFX : MonoBehaviour
{
    private static AnimeBloodFX instance;
    private static Material sharedSplatterMat;
    private static Material sharedBloodDropMat;
    private static Material sharedLeafMat;

    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int DripStretchId = Shader.PropertyToID("_DripStretch");

    private const int MaxActiveDecals = 85;
    private readonly Queue<GameObject> activeDecals = new Queue<GameObject>();
    private MaterialPropertyBlock mpb;
    private int groundLayerMask;

    private static AnimeBloodFX EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject host = new GameObject("[AnimeBloodFX]");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<AnimeBloodFX>();
        return instance;
    }

    private void Awake()
    {
        mpb = new MaterialPropertyBlock();
        int groundLayer = LayerMask.NameToLayer("Ground");
        groundLayerMask = groundLayer >= 0 ? (1 << groundLayer) : ~0;
    }

    private static Material SplatterMat
    {
        get
        {
            if (sharedSplatterMat == null)
            {
                Shader s = Shader.Find("MagicGame/AnimeBloodSplatter");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
                sharedSplatterMat = new Material(s);
            }
            return sharedSplatterMat;
        }
    }

    private static Material BloodDropMat
    {
        get
        {
            if (sharedBloodDropMat == null)
            {
                Shader s = Shader.Find("MagicGame/AnimeSoftParticle");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                sharedBloodDropMat = new Material(s);
                if (sharedBloodDropMat.HasProperty("_ShapeMode")) sharedBloodDropMat.SetFloat("_ShapeMode", 1f);
                if (sharedBloodDropMat.HasProperty("_CoreBoost")) sharedBloodDropMat.SetFloat("_CoreBoost", 0.35f);
                if (sharedBloodDropMat.HasProperty("_SrcBlend")) sharedBloodDropMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (sharedBloodDropMat.HasProperty("_DstBlend")) sharedBloodDropMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (sharedBloodDropMat.HasProperty("_TintColor")) sharedBloodDropMat.SetColor("_TintColor", new Color(0.88f, 0.05f, 0.08f, 0.96f));
            }
            return sharedBloodDropMat;
        }
    }

    private static Material LeafParticleMat
    {
        get
        {
            if (sharedLeafMat == null)
            {
                Shader s = Shader.Find("MagicGame/AnimeSoftParticle");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                sharedLeafMat = new Material(s);
                if (sharedLeafMat.HasProperty("_ShapeMode")) sharedLeafMat.SetFloat("_ShapeMode", 0f);
                if (sharedLeafMat.HasProperty("_CoreBoost")) sharedLeafMat.SetFloat("_CoreBoost", 0.1f);
                if (sharedLeafMat.HasProperty("_SrcBlend")) sharedLeafMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (sharedLeafMat.HasProperty("_DstBlend")) sharedLeafMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (sharedLeafMat.HasProperty("_TintColor")) sharedLeafMat.SetColor("_TintColor", new Color(0.56f, 0.86f, 0.24f, 0.95f));
            }
            return sharedLeafMat;
        }
    }

    /// <summary>
    /// Erupts an anime directional crimson blood spray AND projects glossy splatters onto surrounding ground & walls.
    /// </summary>
    public static void SpawnBloodBurst(Vector3 origin, Vector3 slashDir, float intensity = 1f, bool castDecals = true)
    {
        var fx = EnsureInstance();
        Vector3 dir = slashDir;
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
        else dir.Normalize();

        fx.EmitBloodParticles(origin, dir, intensity);

        if (castDecals)
            fx.ProjectBloodSplatters(origin, dir, intensity);
    }

    /// <summary>
    /// Places a single organic anime blood splatter decal flush against a hit surface (wall, pillar, or floor).
    /// </summary>
    public static void SpawnSurfaceSplatter(Vector3 worldPoint, Vector3 surfaceNormal, float size = 1.15f)
    {
        var fx = EnsureInstance();
        fx.CreateSplatterDecal(worldPoint, surfaceNormal, size);
    }

    /// <summary>
    /// Shakes loose a lush cascade of sunlit green/lime leaves & grass blades from canopies near a Cleave!
    /// </summary>
    public static void SpawnTreeLeafBurst(Vector3 origin, Vector3 slashDir, float span = 8f, float intensity = 1f)
    {
        var fx = EnsureInstance();
        fx.EmitWindblownLeaves(origin, slashDir, span, intensity);
    }

    private void EmitBloodParticles(Vector3 origin, Vector3 slashDir, float intensity)
    {
        // 1. High-velocity stretched arterial ribbons shooting along the slash plane
        GameObject sprayObj = new GameObject("AnimeBloodSpray");
        sprayObj.transform.position = origin + Vector3.back * 0.25f;
        sprayObj.transform.rotation = Quaternion.LookRotation(slashDir, Vector3.up);

        ParticleSystem ps = sprayObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f * intensity, 18.5f * intensity);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.gravityModifier = 1.65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.86f, 0.04f, 0.06f, 1f),
            new Color(0.36f, 0.008f, 0.018f, 0.96f)
        );

        var em = ps.emission;
        em.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.24f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.95f, 0.08f, 0.1f), 0f),
                new GradientColorKey(new Color(0.45f, 0.01f, 0.02f), 0.55f),
                new GradientColorKey(new Color(0.22f, 0.005f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.95f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = grad;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.1f, 1f, 0.3f));

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.07f;
        ren.lengthScale = 2.4f;
        ren.sharedMaterial = BloodDropMat;
        ren.sortingOrder = 24;

        ps.Emit(Mathf.RoundToInt(26 * intensity));
        Destroy(sprayObj, 1.2f);

        // 2. Radial crimson droplets & heavy splatter burst in 360° around the wound
        GameObject dropObj = new GameObject("AnimeBloodDroplets");
        dropObj.transform.position = origin + Vector3.back * 0.2f;

        ParticleSystem drops = dropObj.AddComponent<ParticleSystem>();
        drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var dMain = drops.main;
        dMain.playOnAwake = false;
        dMain.loop = false;
        dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
        dMain.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 10.5f * intensity);
        dMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.36f);
        dMain.gravityModifier = 2.1f;
        dMain.simulationSpace = ParticleSystemSimulationSpace.World;
        dMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.76f, 0.025f, 0.045f, 0.96f),
            new Color(0.32f, 0.006f, 0.015f, 0.95f)
        );

        var dEm = drops.emission;
        dEm.enabled = false;

        var dShape = drops.shape;
        dShape.shapeType = ParticleSystemShapeType.Sphere;
        dShape.radius = 0.32f;

        var dCol = drops.colorOverLifetime;
        dCol.enabled = true;
        dCol.color = grad;

        var dRen = drops.GetComponent<ParticleSystemRenderer>();
        dRen.sharedMaterial = BloodDropMat;
        dRen.sortingOrder = 23;

        drops.Emit(Mathf.RoundToInt(22 * intensity));
        Destroy(dropObj, 1.3f);
    }

    private void ProjectBloodSplatters(Vector3 origin, Vector3 slashDir, float intensity)
    {
        int rayCount = Mathf.Clamp(Mathf.RoundToInt(10 * intensity), 8, 16);
        int placed = 0;

        // 1. Guaranteed downward ground splatters directly beneath & along the slash spray
        for (int i = 0; i < 4; i++)
        {
            Vector3 probeDir = (Vector3.down * 1.15f + slashDir * Random.Range(-0.45f, 1.35f) + new Vector3(0f, 0f, Random.Range(-0.55f, 0.55f))).normalized;
            if (Physics.Raycast(origin + Vector3.up * 0.2f, probeDir, out RaycastHit hit, 7.5f, groundLayerMask, QueryTriggerInteraction.Ignore))
            {
                float sz = Random.Range(0.95f, 1.85f) * Mathf.Clamp(intensity, 0.85f, 1.4f);
                CreateSplatterDecal(hit.point, hit.normal, sz);
                placed++;
            }
        }

        // 2. Directional wall, pillar, and Ruined Church backdrop splatters!
        for (int i = 0; i < rayCount; i++)
        {
            float t = (float)i / Mathf.Max(1, rayCount - 1);
            // Bias some rays along slashDir, some backward (+Z toward Ruined Church walls/cottages!), some radial
            Vector3 rayDir;
            if (i % 3 == 0)
            {
                rayDir = (slashDir * Random.Range(0.55f, 1.2f) + new Vector3(0f, Random.Range(-0.35f, 0.45f), Random.Range(0.35f, 1.1f))).normalized;
            }
            else if (i % 3 == 1)
            {
                rayDir = (slashDir * Random.Range(-0.4f, 1.1f) + Vector3.down * Random.Range(0.15f, 0.85f) + new Vector3(0f, 0f, Random.Range(-0.4f, 0.9f))).normalized;
            }
            else
            {
                float ang = t * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                rayDir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.65f, Random.Range(0.15f, 0.95f)).normalized;
            }

            if (Physics.Raycast(origin, rayDir, out RaycastHit hit, 8.5f, groundLayerMask, QueryTriggerInteraction.Ignore))
            {
                float distScale = Mathf.Lerp(1.25f, 0.68f, hit.distance / 8.5f);
                float sz = Random.Range(0.75f, 1.7f) * distScale * Mathf.Clamp(intensity, 0.85f, 1.4f);
                CreateSplatterDecal(hit.point, hit.normal, sz);
                placed++;
                if (placed >= 10) break;
            }
        }
    }

    private void CreateSplatterDecal(Vector3 hitPoint, Vector3 hitNormal, float size)
    {
        if (hitNormal.sqrMagnitude < 0.01f) hitNormal = Vector3.up;
        hitNormal.Normalize();

        GameObject decal = new GameObject("BloodSplatterDecal");
        // Tiny normal offset prevents z-fighting while staying flush to stone/grass surfaces
        decal.transform.position = hitPoint + hitNormal * Random.Range(0.022f, 0.036f);

        bool isVerticalWall = Mathf.Abs(hitNormal.y) < 0.45f;
        Quaternion baseRot;
        if (isVerticalWall)
        {
            // Keep Y upright on walls so blood drips run downward naturally!
            baseRot = Quaternion.LookRotation(-hitNormal, Vector3.up);
            baseRot *= Quaternion.Euler(0f, 0f, Random.Range(-18f, 18f));
        }
        else
        {
            baseRot = Quaternion.LookRotation(-hitNormal, Vector3.forward);
            baseRot *= Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        decal.transform.rotation = baseRot;
        decal.transform.localScale = new Vector3(
            size * Random.Range(0.85f, 1.25f),
            size * (isVerticalWall ? Random.Range(1.05f, 1.45f) : Random.Range(0.85f, 1.25f)),
            1f
        );

        MeshFilter mf = decal.AddComponent<MeshFilter>();
        mf.sharedMesh = AnimeVFXLibrary.SharedQuadMesh;

        MeshRenderer mr = decal.AddComponent<MeshRenderer>();
        mr.sharedMaterial = SplatterMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        mpb.Clear();
        mpb.SetFloat(SeedId, Random.Range(0.1f, 99.9f));
        mpb.SetFloat(AlphaId, Random.Range(0.84f, 0.96f));
        mpb.SetFloat(DripStretchId, isVerticalWall ? Random.Range(0.45f, 0.95f) : 0f);
        mr.SetPropertyBlock(mpb);

        activeDecals.Enqueue(decal);
        while (activeDecals.Count > MaxActiveDecals)
        {
            GameObject oldest = activeDecals.Dequeue();
            if (oldest != null)
                Destroy(oldest);
        }
    }

    private void EmitWindblownLeaves(Vector3 origin, Vector3 slashDir, float span, float intensity)
    {
        GameObject leafObj = new GameObject("CleaveShakenLeaves");
        leafObj.transform.position = new Vector3(origin.x, Mathf.Max(origin.y + 1.8f, 2.8f), 1.8f);

        ParticleSystem ps = leafObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 7.8f * intensity);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.18f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.88f, 0.24f, 0.96f),
            new Color(0.24f, 0.62f, 0.22f, 0.96f)
        );

        var em = ps.emission;
        em.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Mathf.Clamp(span * 1.45f, 7f, 18f), 4.2f, 6.5f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        float pushX = Mathf.Abs(slashDir.x) > 0.1f ? Mathf.Sign(slashDir.x) * 4.5f * intensity : 2.5f;
        vel.x = new ParticleSystem.MinMaxCurve(pushX * 0.4f, pushX * 1.25f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.8f, 1.4f);
        vel.z = new ParticleSystem.MinMaxCurve(-2.5f, 0.8f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 2.4f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = 1.5f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.75f, 0.92f, 0.28f), 0f),
                new GradientColorKey(new Color(0.32f, 0.68f, 0.22f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.12f),
                new GradientAlphaKey(0.85f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = LeafParticleMat;
        ren.sortingOrder = 19;

        ps.Emit(Mathf.RoundToInt(36 * intensity));
        Destroy(leafObj, 2.8f);
    }
}

/// <summary>
/// Attached to severed enemy halves (_Upper / _Lower) so tumbling pieces splatter blood onto floors & walls on impact!
/// </summary>
public class SlicedBloodyDebris : MonoBehaviour
{
    private int remainingSplatters = 3;
    private float nextSplatterTime;

    private void OnCollisionEnter(Collision collision)
    {
        if (remainingSplatters <= 0 || Time.time < nextSplatterTime) return;
        if (collision.relativeVelocity.magnitude < 2.2f) return;

        nextSplatterTime = Time.time + 0.14f;
        remainingSplatters--;

        if (collision.contactCount > 0)
        {
            ContactPoint cp = collision.GetContact(0);
            AnimeBloodFX.SpawnSurfaceSplatter(cp.point, cp.normal, Random.Range(0.72f, 1.32f));
        }
    }
}
