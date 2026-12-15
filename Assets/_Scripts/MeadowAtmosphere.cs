using UnityEngine;

/// <summary>
/// Brings the sunny Small Magic meadow alive:
/// - Gently spins the hillside windmill sails
/// - Spawns floating 4-point white & pale-gold magical daylight sparkle stars
/// - Activates subtle peaceful meadow breeze audio ambience
/// </summary>
public class MeadowAtmosphere : MonoBehaviour
{
    public Transform windmillRotor;
    public float windmillSpinSpeed = 24f;
    public bool spawnDaylightSparkles = true;
    public bool enableMeadowBreezeAudio = true;

    private void Start()
    {
        if (windmillRotor == null)
        {
            GameObject found = GameObject.Find("Windmill_SailRotor");
            if (found != null) windmillRotor = found.transform;
        }

        if (spawnDaylightSparkles)
            CreateDaylightSparkles();

        if (enableMeadowBreezeAudio)
            AnimeAudioManager.SetMeadowBreeze(true);
    }

    private void OnDestroy()
    {
        AnimeAudioManager.SetMeadowBreeze(false);
    }

    private void Update()
    {
        if (windmillRotor != null)
            windmillRotor.Rotate(0f, 0f, -windmillSpinSpeed * Time.deltaTime, Space.Self);
    }

    private void CreateDaylightSparkles()
    {
        GameObject obj = new GameObject("MeadowMagicSparkles");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 3.8f, 1.0f);

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.maxParticles = 65;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 5.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 1.0f, 0.96f, 0.9f),
            new Color(0.82f, 0.96f, 1.0f, 0.85f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 12f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(44f, 8.5f, 10f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.45f;
        noise.frequency = 0.35f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(0.88f, 1f, 0.92f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.25f),
                new GradientAlphaKey(0.85f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f),
            new Keyframe(0.5f, 1.0f),
            new Keyframe(1f, 0.1f)
        ));

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.StarFlareMat;
        ren.sortingOrder = 18;

        ps.Play();
    }
}
