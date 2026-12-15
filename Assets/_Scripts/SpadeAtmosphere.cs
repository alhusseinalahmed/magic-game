using UnityEngine;

/// <summary>
/// Spade Kingdom gothic rampart atmosphere:
/// - Flickering warm iron fire-brazier point lights + crackling flame particle plumes
/// - Gently drifting frost snow motes & golden sunset embers across the castle courtyard
/// </summary>
public class SpadeAtmosphere : MonoBehaviour
{
    [Header("Spade Kingdom Snow & Embers")]
    public bool spawnSnowfall = true;
    public int maxSnowflakes = 110;
    public Vector3 snowAreaSize = new Vector3(54f, 18f, 16f);

    private Light[] brazierLights;
    private float[] baseIntensities;
    private float[] phases;

    private void Start()
    {
        brazierLights = GetComponentsInChildren<Light>(true);
        baseIntensities = new float[brazierLights.Length];
        phases = new float[brazierLights.Length];

        for (int i = 0; i < brazierLights.Length; i++)
        {
            baseIntensities[i] = brazierLights[i].intensity;
            phases[i] = Random.Range(0f, 100f);

            if (brazierLights[i].type == LightType.Point)
                SpawnBrazierFlame(brazierLights[i].transform);
        }

        if (spawnSnowfall)
            CreateDriftingSnow();
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < brazierLights.Length; i++)
        {
            if (brazierLights[i] == null || brazierLights[i].type != LightType.Point) continue;
            float p = phases[i];
            float flicker = 0.86f + 0.09f * Mathf.Sin(t * 7.5f + p) + 0.05f * Mathf.Sin(t * 17.3f + p * 1.4f);
            brazierLights[i].intensity = baseIntensities[i] * flicker;
        }
    }

    private void SpawnBrazierFlame(Transform lightAnchor)
    {
        GameObject flameObj = new GameObject("BrazierFlameFX");
        flameObj.transform.SetParent(lightAnchor, false);
        flameObj.transform.localPosition = new Vector3(0f, -0.35f, 0.35f);

        ParticleSystem ps = flameObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.maxParticles = 32;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.92f, 0.45f, 0.95f),
            new Color(1f, 0.36f, 0.06f, 0.9f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.22f;
        flameObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.85f, 1f, 0.05f));

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.45f),
                new GradientColorKey(new Color(0.55f, 0.08f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.85f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 19;

        ps.Play();
    }

    private void CreateDriftingSnow()
    {
        GameObject fxObj = new GameObject("SpadeDriftingSnowAndEmbers");
        fxObj.transform.SetParent(transform, false);
        fxObj.transform.localPosition = new Vector3(0f, 8.5f, 1.5f);

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.maxParticles = maxSnowflakes;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.gravityModifier = 0.08f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.85f, 0.93f, 1.0f, 0.78f),
            new Color(1.0f, 0.75f, 0.42f, 0.72f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = snowAreaSize;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.4f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.35f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.65f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.25f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.82f, 0.9f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.2f), new GradientAlphaKey(0.75f, 0.8f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 16;

        ps.Play();
    }
}
