using System.Collections;
using UnityEngine;

public class Sliceable : MonoBehaviour
{
    [Header("Slicing Settings")]
    public bool canBeSliced = true;
    public Material crossSectionMaterial;
    public bool isEnemy = false;

    [Header("Small Magic Cleave Hang Physics")]
    public float topHalfLiftSpeed = 1.6f;
    public float hangDuration = 0.28f;
    public float separationImpulse = 2.5f;

    [Header("Cut Seam Cooling Glow")]
    [ColorUsage(true, true)] public Color freshCutEmission = new Color(3.5f, 2.2f, 0.6f);
    [ColorUsage(true, true)] public Color cooledEmberEmission = new Color(1.4f, 0.25f, 0.02f);
    public float seamCoolDuration = 1.4f;

    public void OnSliced(GameObject upperHalf, GameObject lowerHalf, Vector3 cutNormal)
    {
        if (isEnemy)
        {
            SendMessage("OnEnemyCleaved", SendMessageOptions.DontRequireReceiver);
        }

        if (upperHalf != null)
        {
            var hang = upperHalf.AddComponent<CleaveHangEffect>();
            hang.Initialize(topHalfLiftSpeed, hangDuration, cutNormal * separationImpulse, isEnemy);
            ApplyCoolingSeam(upperHalf);
            if (isEnemy) upperHalf.AddComponent<SlicedBloodyDebris>();
        }

        if (lowerHalf != null)
        {
            if (lowerHalf.TryGetComponent<Rigidbody>(out var lowerRb))
                lowerRb.AddForce(-cutNormal * (separationImpulse * 0.4f), ForceMode.Impulse);

            ApplyCoolingSeam(lowerHalf);
            if (isEnemy) lowerHalf.AddComponent<SlicedBloodyDebris>();
        }
    }

    private void ApplyCoolingSeam(GameObject piece)
    {
        if (!piece.TryGetComponent<MeshRenderer>(out var mr)) return;

        Material[] mats = mr.materials;
        if (mats.Length == 0) return;

        // Upgrade the cross-section cap (last submesh added by MeshSlicer) to our procedural Voronoi molten seam shader
        Material moltenMat = AnimeVFXLibrary.CreateMoltenSeamInstance(freshCutEmission, cooledEmberEmission);
        if (moltenMat != null)
        {
            mats[mats.Length - 1] = moltenMat;
            mr.materials = mats;
            var cooler = piece.AddComponent<SeamEmberCooler>();
            cooler.Initialize(moltenMat, freshCutEmission, cooledEmberEmission, seamCoolDuration);
            return;
        }

        // Fallback for custom lit cap materials
        Material capMatInstance = mats[mats.Length - 1];
        if (capMatInstance != null && capMatInstance.HasProperty("_EmissionColor"))
        {
            capMatInstance.EnableKeyword("_EMISSION");
            var cooler = piece.AddComponent<SeamEmberCooler>();
            cooler.Initialize(capMatInstance, freshCutEmission, cooledEmberEmission, seamCoolDuration);
        }
    }
}

public class SeamEmberCooler : MonoBehaviour
{
    private static readonly int CoolProgressId = Shader.PropertyToID("_CoolProgress");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Material mat;
    private Color hotColor;
    private Color coolColor;
    private float duration;
    private float elapsed;
    private bool hasCoolProgress;

    public void Initialize(Material targetMat, Color hot, Color cool, float coolTime)
    {
        mat = targetMat;
        hotColor = hot;
        coolColor = cool;
        duration = Mathf.Max(0.05f, coolTime);
        hasCoolProgress = mat.HasProperty(CoolProgressId);

        if (hasCoolProgress)
            mat.SetFloat(CoolProgressId, 0f);
        else if (mat.HasProperty(EmissionColorId))
            mat.SetColor(EmissionColorId, hotColor);
    }

    private void Update()
    {
        if (mat == null) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float eased = 1f - Mathf.Pow(1f - t, 2.2f);

        if (hasCoolProgress)
            mat.SetFloat(CoolProgressId, eased);
        else if (mat.HasProperty(EmissionColorId))
            mat.SetColor(EmissionColorId, Color.Lerp(hotColor, coolColor, eased));
    }

    private void OnDestroy()
    {
        if (mat != null)
            Destroy(mat);
    }
}

public class CleaveHangEffect : MonoBehaviour
{
    public void Initialize(float liftSpeed, float hangTime, Vector3 postHangImpulse, bool isEnemyBlood = false)
    {
        StartCoroutine(HangRoutine(liftSpeed, hangTime, postHangImpulse, isEnemyBlood));
    }

    private IEnumerator HangRoutine(float liftSpeed, float hangTime, Vector3 postHangImpulse, bool isEnemyBlood)
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null) yield break;

        rb.useGravity = false;
        rb.linearVelocity = Vector3.up * liftSpeed;

        float elapsed = 0f;
        while (elapsed < hangTime)
        {
            rb.linearVelocity = Vector3.Lerp(Vector3.up * liftSpeed, Vector3.zero, elapsed / hangTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Secondary "sever snap" spark burst, crimson mist pop & chime right as the hung half breaks away
        SpawnSeverSnapSparks(transform.position);
        if (isEnemyBlood)
            AnimeBloodFX.SpawnBloodBurst(transform.position, postHangImpulse.normalized, 0.72f, castDecals: true);
        AnimeAudioManager.PlaySeverSnap();

        rb.useGravity = true;
        rb.AddForce(postHangImpulse, ForceMode.Impulse);
        rb.AddTorque(new Vector3(0f, 0f, Random.Range(-5.5f, 5.5f)), ForceMode.Impulse);
    }

    private void SpawnSeverSnapSparks(Vector3 pos)
    {
        GameObject fx = new GameObject("CleaveSeverSnapSparks");
        fx.transform.position = pos + Vector3.back * 0.4f;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.95f, 0.75f, 1f),
            new Color(1f, 0.42f, 0.06f, 1f)
        );
        main.gravityModifier = 0.6f;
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

        ps.Emit(14);
        Destroy(fx, 0.75f);
    }
}