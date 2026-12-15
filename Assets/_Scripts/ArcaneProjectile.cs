using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Arcane bolt fired by Crystal Sentinels along the Z=0 gameplay plane.
/// Supports two signature anime counters:
///   1) Aard Deflect: reverses the bolt in electric cyan at 2x speed, homing toward enemies to shatter shields & kill!
///   2) Cleave Slice: cuts the bolt cleanly mid-air, refreshing Cleave cooldown!
/// </summary>
public class ArcaneProjectile : MonoBehaviour
{
    public float speed = 13.5f;
    public float deflectedSpeed = 28f;
    public float maxLifetime = 5.5f;
    public int damageToPlayer = 1;
    public bool isDeflected { get; private set; }

    private Vector3 direction;
    private Transform ownerRoot;
    private float age;
    private bool consumed;

    private Renderer coreRenderer;
    private Material coreMat;
    private TrailRenderer trail;
    private Light glowLight;

    private static readonly Color EnemyCoreHDR = new Color(5.5f, 1.4f, 4.8f, 1f);
    private static readonly Color EnemyTrailColor = new Color(1f, 0.25f, 0.85f, 1f);
    private static readonly Color DeflectedCoreHDR = new Color(2.5f, 6.2f, 7.5f, 1f);
    private static readonly Color DeflectedTrailColor = new Color(0.25f, 0.92f, 1f, 1f);

    public static ArcaneProjectile Spawn(Vector3 origin, Vector3 dir, float moveSpeed, Transform owner)
    {
        GameObject obj = new GameObject("ArcaneProjectile");
        origin.z = 0f;
        obj.transform.position = origin;
        obj.layer = LayerMask.NameToLayer("Sliceable") >= 0 ? LayerMask.NameToLayer("Sliceable") : 0;

        SphereCollider col = obj.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.42f;

        Rigidbody rb = obj.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        ArcaneProjectile proj = obj.AddComponent<ArcaneProjectile>();
        proj.Initialize(dir, moveSpeed, owner);
        return proj;
    }

    private void Initialize(Vector3 dir, float moveSpeed, Transform owner)
    {
        dir.z = 0f;
        direction = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.left;
        speed = moveSpeed;
        ownerRoot = owner != null ? owner.root : null;

        BuildVisuals();
    }

    private void BuildVisuals()
    {
        // Glowing HDR core sphere
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "CoreOrb";
        orb.transform.SetParent(transform, false);
        orb.transform.localScale = Vector3.one * 0.42f;
        Destroy(orb.GetComponent<Collider>());

        coreRenderer = orb.GetComponent<MeshRenderer>();
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        coreMat = new Material(s);
        if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", EnemyCoreHDR);
        if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", EnemyCoreHDR);
        coreRenderer.sharedMaterial = coreMat;
        coreRenderer.shadowCastingMode = ShadowCastingMode.Off;
        coreRenderer.receiveShadows = false;

        // Spinning outer diamond ring for crisp silhouette readability
        GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shell.name = "OuterCrystal";
        shell.transform.SetParent(transform, false);
        shell.transform.localScale = Vector3.one * 0.34f;
        shell.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        Destroy(shell.GetComponent<Collider>());
        var shellRenderer = shell.GetComponent<MeshRenderer>();
        shellRenderer.sharedMaterial = coreMat;
        shellRenderer.shadowCastingMode = ShadowCastingMode.Off;
        shellRenderer.receiveShadows = false;

        // Energy ribbon trail
        trail = gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = AnimeVFXLibrary.HandTrailMat;
        trail.time = 0.24f;
        trail.startWidth = 0.42f;
        trail.endWidth = 0.04f;
        trail.minVertexDistance = 0.08f;
        trail.alignment = LineAlignment.View;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.startColor = EnemyTrailColor;
        trail.endColor = new Color(EnemyTrailColor.r, EnemyTrailColor.g, EnemyTrailColor.b, 0f);
        trail.sortingOrder = 24;

        // Point light glow
        glowLight = gameObject.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(1f, 0.3f, 0.85f);
        glowLight.intensity = 4.5f;
        glowLight.range = 4.5f;
        glowLight.shadows = LightShadows.None;
    }

    private void Update()
    {
        if (consumed) return;

        float currentSpeed = isDeflected ? deflectedSpeed : speed;
        Vector3 step = direction * (currentSpeed * Time.deltaTime);
        transform.position += step;
        transform.position = new Vector3(transform.position.x, transform.position.y, 0f);

        // Spin crystal accent
        if (transform.childCount > 1)
            transform.GetChild(1).Rotate(240f * Time.deltaTime, 360f * Time.deltaTime, 180f * Time.deltaTime);

        age += Time.deltaTime;
        if (age >= maxLifetime)
            Destroy(gameObject);
    }

    public bool Deflect(Vector3 blastDir, Transform newOwner)
    {
        if (consumed || isDeflected) return false;

        isDeflected = true;
        ownerRoot = newOwner != null ? newOwner.root : null;
        age = 0f;

        blastDir.z = 0f;
        Vector3 aimedDir = blastDir.sqrMagnitude > 0.01f ? blastDir.normalized : -direction;

        // Generous magnetic auto-aim toward the nearest enemy roughly in the blast direction
        EnemyBaseAI bestTarget = FindBestDeflectTarget(aimedDir);
        if (bestTarget != null)
        {
            Vector3 toEnemy = bestTarget.GetAimTargetPosition() - transform.position;
            toEnemy.z = 0f;
            if (toEnemy.sqrMagnitude > 0.04f)
                direction = toEnemy.normalized;
            else
                direction = aimedDir;
        }
        else
        {
            direction = aimedDir;
        }

        // Shift visuals to supercharged electric cyan
        if (coreMat != null)
        {
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", DeflectedCoreHDR);
            if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", DeflectedCoreHDR);
        }

        if (trail != null)
        {
            trail.Clear();
            trail.startWidth = 0.62f;
            trail.time = 0.34f;
            trail.startColor = DeflectedTrailColor;
            trail.endColor = new Color(0.2f, 0.85f, 1f, 0f);
        }

        if (glowLight != null)
        {
            glowLight.color = new Color(0.2f, 0.9f, 1f);
            glowLight.intensity = 8.5f;
            glowLight.range = 7f;
        }

        AnimeAudioManager.PlayProjectileDeflect();
        AnimeVFXLibrary.SpawnImpactFlare(
            transform.position + Vector3.back * 0.4f,
            new Color(5f, 6.5f, 7.5f, 1f),
            new Color(0.25f, 3.2f, 7f, 1f),
            2.5f,
            0.24f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(transform.position + Vector3.back * 0.6f, new Color(0.3f, 0.95f, 1f), 9f, 8f, 0.18f);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ShowBanner("AARD DEFLECT!", new Color(0.35f, 0.95f, 1f), 0.95f);

        return true;
    }

    public bool SliceProjectile(Vector3 slashDir)
    {
        if (consumed) return false;
        consumed = true;

        AnimeVFXLibrary.SpawnImpactFlare(
            transform.position + Vector3.back * 0.4f,
            new Color(6f, 5.5f, 4f, 1f),
            new Color(6f, 2f, 0.25f, 1f),
            2.3f,
            0.24f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(transform.position + Vector3.back * 0.6f, new Color(1f, 0.65f, 0.2f), 8f, 7f, 0.16f);
        SpawnBurstSparks(transform.position, new Color(1f, 0.65f, 0.2f), 20);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.NotifyProjectileSliced();

        Destroy(gameObject);
        return true;
    }

    private EnemyBaseAI FindBestDeflectTarget(Vector3 blastDir)
    {
        EnemyBaseAI[] enemies = FindObjectsByType<EnemyBaseAI>();
        EnemyBaseAI best = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyBaseAI enemy = enemies[i];
            if (enemy == null || enemy.IsDead) continue;

            Vector3 toEnemy = enemy.GetAimTargetPosition() - transform.position;
            toEnemy.z = 0f;
            float dist = toEnemy.magnitude;
            if (dist < 0.3f || dist > 32f) continue;

            float angle = Vector3.Angle(blastDir, toEnemy);
            if (angle > 65f) continue;

            float score = dist + angle * 0.22f;
            if (score < bestScore)
            {
                bestScore = score;
                best = enemy;
            }
        }

        return best;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed || other == null) return;
        if (ownerRoot != null && other.transform.root == ownerRoot) return;
        if (other.GetComponent<ArcaneProjectile>() != null) return;

        if (!isDeflected)
        {
            PlayerCombatHealth player = other.GetComponentInParent<PlayerCombatHealth>();
            if (player != null)
            {
                consumed = true;
                player.TakeDamage(damageToPlayer, direction);
                SpawnBurstSparks(transform.position, EnemyTrailColor, 18);
                Destroy(gameObject);
                return;
            }

            // Ignore enemies while undeflected
            if (other.GetComponentInParent<EnemyBaseAI>() != null)
                return;
        }
        else
        {
            EnemyBaseAI enemy = other.GetComponentInParent<EnemyBaseAI>();
            if (enemy != null && !enemy.IsDead)
            {
                consumed = true;
                enemy.OnDeflectedProjectileHit(direction);
                SpawnBurstSparks(transform.position, DeflectedTrailColor, 28);
                Destroy(gameObject);
                return;
            }
        }

        // Hit solid geometry (Ground / walls / props)
        if (!other.isTrigger)
        {
            consumed = true;
            SpawnBurstSparks(transform.position, isDeflected ? DeflectedTrailColor : EnemyTrailColor, 14);
            AnimeVFXLibrary.SpawnFlashLight(
                transform.position + Vector3.back * 0.5f,
                isDeflected ? new Color(0.25f, 0.9f, 1f) : new Color(1f, 0.3f, 0.85f),
                5.5f,
                5f,
                0.14f
            );
            Destroy(gameObject);
        }
    }

    private void SpawnBurstSparks(Vector3 pos, Color tint, int count)
    {
        GameObject fx = new GameObject("ProjectileBurstSparks");
        fx.transform.position = pos + Vector3.back * 0.35f;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 14f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, tint);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.18f;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.06f;
        renderer.lengthScale = 2.4f;
        renderer.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        renderer.sortingOrder = 26;

        ps.Emit(count);
        Destroy(fx, 0.7f);
    }

    private void OnDestroy()
    {
        if (coreMat != null)
            Destroy(coreMat);
    }
}
