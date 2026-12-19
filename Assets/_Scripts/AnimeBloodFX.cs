using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Stylized anime crimson spray bursts on enemy kills/impacts and Cleave-shaken tree leaf bursts.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class AnimeBloodFX : MonoBehaviour
{
    private static AnimeBloodFX instance;
    private static Material sharedBloodDropMat;
    private static Material sharedLeafMat;

    private static AnimeBloodFX EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject host = new GameObject("[AnimeBloodFX]");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<AnimeBloodFX>();
        return instance;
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
                if (sharedBloodDropMat.HasProperty("_CoreBoost")) sharedBloodDropMat.SetFloat("_CoreBoost", 1.15f);
                if (sharedBloodDropMat.HasProperty("_SrcBlend")) sharedBloodDropMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (sharedBloodDropMat.HasProperty("_DstBlend")) sharedBloodDropMat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (sharedBloodDropMat.HasProperty("_TintColor")) sharedBloodDropMat.SetColor("_TintColor", new Color(0.55f, 0.92f, 1.0f, 0.96f));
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
    /// Erupts a crisp anime arcane crystal & gem shard burst on impacts/shatters (family-friendly cozy mining polish).
    /// </summary>
    public static void SpawnBloodBurst(Vector3 origin, Vector3 slashDir, float intensity = 1f, bool castDecals = false)
    {
        SpawnCrystalShardBurst(origin, slashDir, new Color(0.45f, 0.92f, 1f), new Color(1f, 0.82f, 0.35f), intensity);
    }

    public static void SpawnCrystalShardBurst(Vector3 origin, Vector3 burstDir, Color primaryColor, Color accentColor, float intensity = 1f)
    {
        var fx = EnsureInstance();
        Vector3 dir = burstDir;
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;
        else dir.Normalize();

        fx.EmitCrystalParticles(origin, dir, primaryColor, accentColor, intensity);
    }

    /// <summary>
    /// Shakes loose a lush cascade of sunlit green/lime leaves from canopies near a Cleave!
    /// </summary>
    public static void SpawnTreeLeafBurst(Vector3 origin, Vector3 slashDir, float span = 8f, float intensity = 1f)
    {
        var fx = EnsureInstance();
        fx.EmitWindblownLeaves(origin, slashDir, span, intensity);
    }

    private void EmitCrystalParticles(Vector3 origin, Vector3 slashDir, Color primaryColor, Color accentColor, float intensity)
    {
        // 1. High-velocity shimmering crystal shards streaking outward
        GameObject sprayObj = new GameObject("CrystalShardSpray");
        sprayObj.transform.position = origin + Vector3.back * 0.25f;
        sprayObj.transform.rotation = Quaternion.LookRotation(slashDir, Vector3.up);

        ParticleSystem ps = sprayObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f * intensity, 15.5f * intensity);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
        main.gravityModifier = 1.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(primaryColor, accentColor);

        var em = ps.emission;
        em.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 40f;
        shape.radius = 0.18f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(primaryColor, 0.45f),
                new GradientColorKey(accentColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = grad;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.05f, 1f, 0.18f));

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.065f;
        ren.lengthScale = 2.1f;
        ren.sharedMaterial = BloodDropMat;
        ren.sortingOrder = 24;

        ps.Emit(Mathf.RoundToInt(18 * intensity));
        Destroy(sprayObj, 0.9f);

        // 2. Sparkling gem motes popping radially
        GameObject dropObj = new GameObject("CrystalSparkMotes");
        dropObj.transform.position = origin + Vector3.back * 0.2f;

        ParticleSystem drops = dropObj.AddComponent<ParticleSystem>();
        drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var dMain = drops.main;
        dMain.playOnAwake = false;
        dMain.loop = false;
        dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
        dMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 8.5f * intensity);
        dMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        dMain.gravityModifier = 1.4f;
        dMain.simulationSpace = ParticleSystemSimulationSpace.World;
        dMain.startColor = new ParticleSystem.MinMaxGradient(accentColor, Color.white);

        var dEm = drops.emission;
        dEm.enabled = false;

        var dShape = drops.shape;
        dShape.shapeType = ParticleSystemShapeType.Sphere;
        dShape.radius = 0.26f;

        var dCol = drops.colorOverLifetime;
        dCol.enabled = true;
        dCol.color = grad;

        var dRen = drops.GetComponent<ParticleSystemRenderer>();
        dRen.sharedMaterial = BloodDropMat;
        dRen.sortingOrder = 23;

        drops.Emit(Mathf.RoundToInt(14 * intensity));
        Destroy(dropObj, 1.0f);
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
