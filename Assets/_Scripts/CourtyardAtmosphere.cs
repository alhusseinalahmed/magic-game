using UnityEngine;

/// <summary>
/// Brings the Golden-Hour Wizard Courtyard to life with gentle lantern warmth flicker,
/// subtle floating mana crystal / visual ornament bobbing, and drifting golden fireflies.
/// </summary>
public class CourtyardAtmosphere : MonoBehaviour
{
    [Header("Cozy Golden Fireflies")]
    public bool spawnFireflies = true;
    public int maxFireflies = 70;
    public Vector3 fireflyAreaSize = new Vector3(46f, 12f, 12f);

    private Light[] lanternLights;
    private float[] baseIntensities;
    private float[] flickerPhases;

    private void Start()
    {
        lanternLights = GetComponentsInChildren<Light>(true);
        baseIntensities = new float[lanternLights.Length];
        flickerPhases = new float[lanternLights.Length];

        for (int i = 0; i < lanternLights.Length; i++)
        {
            baseIntensities[i] = lanternLights[i].intensity;
            flickerPhases[i] = Random.Range(0f, 100f);
        }

        if (spawnFireflies)
            CreateFireflySystem();
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; i < lanternLights.Length; i++)
        {
            if (lanternLights[i] == null || lanternLights[i].type != LightType.Point) continue;
            float p = flickerPhases[i];
            float wave = 0.88f + 0.08f * Mathf.Sin(t * 5.2f + p) + 0.04f * Mathf.Sin(t * 13.7f + p * 1.7f);
            lanternLights[i].intensity = baseIntensities[i] * wave;
        }
    }

    private void CreateFireflySystem()
    {
        GameObject fxObj = new GameObject("CourtyardManaFireflies");
        fxObj.transform.SetParent(transform, false);
        fxObj.transform.localPosition = new Vector3(0f, 4.5f, 1.5f);

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.maxParticles = maxFireflies;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.88f, 0.42f, 0.9f),
            new Color(0.55f, 0.95f, 1.0f, 0.8f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 11f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = fireflyAreaSize;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f),
                new GradientColorKey(new Color(1f, 0.72f, 0.32f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.25f),
                new GradientAlphaKey(0.85f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 15;

        ps.Play();
    }
}
