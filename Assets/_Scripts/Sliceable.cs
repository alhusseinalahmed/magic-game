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

    [Header("Post-Cleave Burn-Away Cleanup")]
    public bool burnAwayAfterSlice = true;
    public float enemyBurnDelay = 1.35f;
    public float propBurnDelay = 2.25f;
    public float burnDuration = 1.05f;

    public void OnSliced(GameObject upperHalf, GameObject lowerHalf, Vector3 cutNormal)
    {
        if (isEnemy)
        {
            SendMessage("OnEnemyCleaved", SendMessageOptions.DontRequireReceiver);
        }

        float delay = isEnemy ? enemyBurnDelay : propBurnDelay;

        if (upperHalf != null)
        {
            var hang = upperHalf.AddComponent<CleaveHangEffect>();
            hang.Initialize(topHalfLiftSpeed, hangDuration, cutNormal * separationImpulse, isEnemy);
            ApplyCoolingSeam(upperHalf);
            if (burnAwayAfterSlice)
                upperHalf.AddComponent<CleaveBurnDissolver>().Initialize(delay, burnDuration);
        }

        if (lowerHalf != null)
        {
            if (lowerHalf.TryGetComponent<Rigidbody>(out var lowerRb))
                lowerRb.AddForce(-cutNormal * (separationImpulse * 0.4f), ForceMode.Impulse);

            ApplyCoolingSeam(lowerHalf);
            if (burnAwayAfterSlice)
                lowerHalf.AddComponent<CleaveBurnDissolver>().Initialize(delay + 0.15f, burnDuration);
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
            AnimeBloodFX.SpawnBloodBurst(transform.position, postHangImpulse.normalized, 0.72f);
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

/// <summary>
/// Prevents sliced halves from tripping the player, then ignites and burns them away
/// into glowing anime embers and ash so the arena stays crisp and unobstructed.
/// </summary>
public class CleaveBurnDissolver : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BurnProgressId = Shader.PropertyToID("_BurnProgress");

    private float delayBeforeBurn = 1.6f;
    private float burnDuration = 1.05f;
    private Material[] burnMaterials;
    private ParticleSystem emberStream;

    public void Initialize(float delay, float duration)
    {
        delayBeforeBurn = Mathf.Max(0.35f, delay);
        burnDuration = Mathf.Max(0.35f, duration);

        IgnorePlayerCollisions();
        StartCoroutine(BurnRoutine());
    }

    private void IgnorePlayerCollisions()
    {
        if (!TryGetComponent<Collider>(out var myCol)) return;

        Karlson2DController player = FindAnyObjectByType<Karlson2DController>();
        if (player == null) return;

        Collider[] playerCols = player.GetComponentsInChildren<Collider>();
        for (int i = 0; i < playerCols.Length; i++)
        {
            if (playerCols[i] != null)
                Physics.IgnoreCollision(myCol, playerCols[i], true);
        }
    }

    private IEnumerator BurnRoutine()
    {
        yield return new WaitForSeconds(delayBeforeBurn);

        // If Aard is already dissolving this piece, let Aard finish it
        if (TryGetComponent<AardDebrisDissolver>(out _))
            yield break;

        // Disable collider once incineration begins so nothing snags on burning ash
        if (TryGetComponent<Collider>(out var col))
            col.enabled = false;

        if (TryGetComponent<Rigidbody>(out var rb))
        {
            rb.useGravity = false;
            rb.linearVelocity *= 0.25f;
            rb.linearDamping = 3.5f;
        }

        // Disable further re-slicing while burning away
        if (TryGetComponent<Sliceable>(out var sliceable))
            sliceable.canBeSliced = false;

        MeshRenderer mr = GetComponent<MeshRenderer>();
        Shader burnShader = Shader.Find("MagicGame/AnimeBurnDissolve");

        if (mr != null && burnShader != null)
        {
            Material[] origMats = mr.sharedMaterials;
            burnMaterials = new Material[origMats.Length];
            for (int i = 0; i < origMats.Length; i++)
            {
                Material bMat = new Material(burnShader);
                Color srcCol = new Color(0.38f, 0.34f, 0.36f, 1f);
                if (origMats[i] != null)
                {
                    if (origMats[i].HasProperty(BaseColorId))
                        srcCol = origMats[i].GetColor(BaseColorId);
                    else if (origMats[i].HasProperty(ColorId))
                        srcCol = origMats[i].GetColor(ColorId);
                }
                bMat.SetColor(BaseColorId, srcCol);
                bMat.SetFloat(BurnProgressId, 0f);
                burnMaterials[i] = bMat;
            }
            mr.materials = burnMaterials;
        }

        SpawnEmberStream();

        float elapsed = 0f;
        Vector3 startScale = transform.localScale;
        while (elapsed < burnDuration)
        {
            float t = Mathf.Clamp01(elapsed / burnDuration);
            float eased = t * t * (3f - 2f * t);

            if (burnMaterials != null)
            {
                for (int i = 0; i < burnMaterials.Length; i++)
                {
                    if (burnMaterials[i] != null)
                        burnMaterials[i].SetFloat(BurnProgressId, eased * 1.04f);
                }
            }
            else
            {
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, eased);
            }

            // Gently drift upward like weightless burning ash as the piece disappears
            transform.position += Vector3.up * (0.45f * t * Time.deltaTime);

            elapsed += Time.deltaTime;
            yield return null;
        }

        DetachAndFinishEmbers();
        Destroy(gameObject);
    }

    private void SpawnEmberStream()
    {
        GameObject fx = new GameObject("CleaveBurnEmbers");
        fx.transform.SetParent(transform, false);
        fx.transform.localPosition = Vector3.zero;

        emberStream = fx.AddComponent<ParticleSystem>();
        emberStream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = emberStream.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
        main.gravityModifier = -0.45f; // Rise upward like hot cinders!
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.88f, 0.35f, 1f),
            new Color(1f, 0.28f, 0.04f, 0.95f)
        );
        main.maxParticles = 48;

        var em = emberStream.emission;
        em.rateOverTime = 28f;

        var sh = emberStream.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.48f;

        var noise = emberStream.noise;
        noise.enabled = true;
        noise.strength = 1.8f;
        noise.frequency = 1.6f;
        noise.scrollSpeed = 1.4f;

        var colLife = emberStream.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.06f), 0.45f),
                new GradientColorKey(new Color(0.18f, 0.14f, 0.14f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var ren = emberStream.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 25;

        emberStream.Play();
    }

    private void DetachAndFinishEmbers()
    {
        if (emberStream == null) return;
        emberStream.transform.SetParent(null, true);
        emberStream.Emit(12);
        emberStream.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(emberStream.gameObject, 1.35f);
        emberStream = null;
    }

    private void OnDestroy()
    {
        DetachAndFinishEmbers();
        if (burnMaterials != null)
        {
            for (int i = 0; i < burnMaterials.Length; i++)
            {
                if (burnMaterials[i] != null)
                    Destroy(burnMaterials[i]);
            }
        }
    }
}