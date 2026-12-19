using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public enum EnemyArchetype
{
    Striker,
    Caster,
    ShieldedHeavy
}

/// <summary>
/// 2.5D anime action enemy AI supporting three stylized low-poly archetypes:
///   - Striker (Shadow Striker): fast dash-lunge melee swordsman with crisp crimson attack telegraph.
///   - Caster (Crystal Sentinel): hovering arcane obelisk-mage firing deflectable/sliceable bolts.
///   - ShieldedHeavy (Runic Shielded Golem): shielded guardian immune to Cleave until shattered by Aard, Ground-Slam, or deflected bolt.
/// Designed so the root holds a single watertight MeshFilter for clean MeshSlicer cuts.
/// </summary>
public class EnemyBaseAI : MonoBehaviour
{
    [Header("Archetype")]
    public EnemyArchetype archetype = EnemyArchetype.Striker;

    [Header("Movement & Patrol")]
    public float patrolSpeed = 2.6f;
    public float chaseSpeed = 6.0f;
    public float patrolRange = 5.5f;
    public float detectionRange = 17f;
    public float verticalDetectionLimit = 8.5f;
    public LayerMask groundMask = 1 << 7; // Ground layer

    [Header("Combat Tuning")]
    public int maxHealth = 3;
    public float attackRange = 3.8f;
    public float attackCooldown = 1.35f;
    public float windupDuration = 0.38f;
    public float lungeSpeed = 16.5f;
    public float projectileSpeed = 13.5f;
    public float hoverBaseHeight = 2.6f;

    [Header("Shielded Heavy Settings")]
    public bool hasShield = false;
    public GameObject shieldDomeObject;
    public float shieldBreakStunDuration = 3.6f;

    public int CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsStunned => stunTimer > 0f;

    private enum AIState
    {
        Patrol,
        Chase,
        Windup,
        Attacking,
        Recover,
        Stunned
    }

    private AIState state = AIState.Patrol;
    private Rigidbody rb;
    private Sliceable sliceable;
    private Collider mainCol;
    private PlayerCombatHealth playerHealth;
    private Transform playerTransform;

    private Vector3 homePosition;
    private float facingDir = -1f;
    private float stateTimer;
    private float attackCooldownTimer;
    private float stunTimer;
    private float launchedTimer;
    private float hoverSeed;
    private float wallSplatCooldown;
    private bool hitPlayerThisAttack;
    private Vector3 baseLocalScale;

    private Material shieldRuntimeMat;
    private float shieldHitFlash;
    private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

    private GameObject telegraphObj;
    private MeshRenderer telegraphRenderer;
    private Material telegraphMat;
    private ParticleSystem stunSparks;
    private Animator enemyAnimator;
    private bool hasWokenUp;
    private float idleSwitchTimer;
    private int lastAttackAnimIdx = -1;
    private int lastHitAnimIdx = -1;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sliceable = GetComponent<Sliceable>();
        mainCol = GetComponent<Collider>();
        baseLocalScale = transform.localScale;
        hoverSeed = Random.Range(0f, 10f);

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (archetype == EnemyArchetype.Caster)
                rb.useGravity = false;
        }

        if (archetype == EnemyArchetype.ShieldedHeavy)
            hasShield = true;

        // Archetype default HP for fun 2-3 hit sword combos (Cleave remains 1-slice instant kill!)
        if (archetype == EnemyArchetype.Caster) maxHealth = 2;
        else if (archetype == EnemyArchetype.ShieldedHeavy) maxHealth = 4;
        else maxHealth = 3;
        CurrentHealth = maxHealth;

        if (sliceable != null)
        {
            sliceable.isEnemy = true;
            sliceable.canBeSliced = !hasShield;
        }

        SetupShieldMaterial();
        CreateTelegraphGlint();
        enemyAnimator = GetComponentInChildren<Animator>();
        if (enemyAnimator != null)
        {
            enemyAnimator.applyRootMotion = false;
            enemyAnimator.SetInteger("IdleIndex", Random.Range(0, 5));
        }
        idleSwitchTimer = Random.Range(3.5f, 7.0f);
    }

    private void Start()
    {
        homePosition = transform.position;
        homePosition.z = 0f;
        transform.position = homePosition;

        FindPlayer();

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.RegisterEnemy(this);
    }

    private void OnDestroy()
    {
        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.UnregisterEnemy(this);

        if (shieldRuntimeMat != null)
            Destroy(shieldRuntimeMat);
        if (telegraphMat != null)
            Destroy(telegraphMat);
    }

    private void FindPlayer()
    {
        playerHealth = FindAnyObjectByType<PlayerCombatHealth>();
        if (playerHealth != null)
        {
            playerTransform = playerHealth.transform;
            return;
        }

        var ctrl = FindAnyObjectByType<Karlson2DController>();
        if (ctrl != null)
            playerTransform = ctrl.transform;
    }

    private void SetupShieldMaterial()
    {
        if (!hasShield)
        {
            if (shieldDomeObject != null)
                shieldDomeObject.SetActive(false);
            return;
        }

        if (shieldDomeObject == null)
        {
            Transform child = transform.Find("ShieldDome");
            if (child != null) shieldDomeObject = child.gameObject;
        }

        if (shieldDomeObject != null && shieldDomeObject.TryGetComponent<Renderer>(out var rend))
        {
            if (rend.sharedMaterial != null)
            {
                shieldRuntimeMat = new Material(rend.sharedMaterial);
                rend.sharedMaterial = shieldRuntimeMat;
            }
            shieldDomeObject.SetActive(true);
        }
    }

    private void CreateTelegraphGlint()
    {
        telegraphObj = new GameObject("TelegraphGlint");
        telegraphObj.transform.SetParent(transform, false);
        telegraphObj.transform.localPosition = new Vector3(0f, 1.35f, -0.55f);

        MeshFilter mf = telegraphObj.AddComponent<MeshFilter>();
        mf.sharedMesh = AnimeVFXLibrary.SharedQuadMesh;

        telegraphRenderer = telegraphObj.AddComponent<MeshRenderer>();
        telegraphMat = new Material(AnimeVFXLibrary.StarFlareMat);
        Color glintColor = archetype == EnemyArchetype.Caster
            ? new Color(5.5f, 1.4f, 5.2f, 1f)
            : archetype == EnemyArchetype.ShieldedHeavy
                ? new Color(6f, 4.2f, 0.9f, 1f)
                : new Color(6.5f, 0.9f, 0.4f, 1f);
        telegraphMat.SetColor("_TintColor", glintColor);
        telegraphRenderer.sharedMaterial = telegraphMat;
        telegraphRenderer.shadowCastingMode = ShadowCastingMode.Off;
        telegraphRenderer.receiveShadows = false;
        telegraphRenderer.sortingOrder = 29;
        telegraphObj.SetActive(false);
    }

    public Vector3 GetAimTargetPosition()
    {
        if (mainCol != null)
            return new Vector3(mainCol.bounds.center.x, mainCol.bounds.center.y, 0f);
        return transform.position + Vector3.up * 1.1f;
    }

    private void Update()
    {
        if (IsDead) return;

        if (playerTransform == null)
            FindPlayer();

        float dt = Time.deltaTime;
        if (attackCooldownTimer > 0f) attackCooldownTimer -= dt;
        if (launchedTimer > 0f) launchedTimer -= dt;
        if (wallSplatCooldown > 0f) wallSplatCooldown -= dt;

        // Keep shield dome pulsing & fade hit flash
        if (shieldHitFlash > 0f)
        {
            shieldHitFlash = Mathf.MoveTowards(shieldHitFlash, 0f, dt * 4.5f);
            if (shieldRuntimeMat != null && shieldRuntimeMat.HasProperty(HitFlashId))
                shieldRuntimeMat.SetFloat(HitFlashId, shieldHitFlash);
        }

        // Smooth Y-axis facing rotation (meshes face +Z, so +90 faces right, -90 faces left)
        Quaternion targetRot = Quaternion.Euler(0f, facingDir > 0f ? 90f : -90f, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);

        // Animate Mixamo Zombie Animator (randomized idles, walk/run blend, wake transition!)
        UpdateZombieAnimator(dt);

        // Animate telegraph glint & procedural body squash/lean
        UpdateProceduralBodyJuice(dt);
    }

    private void UpdateZombieAnimator(float dt)
    {
        if (enemyAnimator == null) return;

        float speed = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
        enemyAnimator.SetFloat("MoveSpeed", speed, 0.08f, dt);

        if (speed < 0.25f && state == AIState.Patrol)
        {
            idleSwitchTimer -= dt;
            if (idleSwitchTimer <= 0f)
            {
                idleSwitchTimer = Random.Range(4.0f, 8.5f);
                enemyAnimator.SetInteger("IdleIndex", Random.Range(0, 5));
            }
        }

        if (!hasWokenUp && (state == AIState.Chase || state == AIState.Windup || state == AIState.Attacking))
        {
            hasWokenUp = true;
            enemyAnimator.SetTrigger("WakeTrigger");
            if (CombatArenaManager.Instance != null)
                CombatArenaManager.Instance.ShowBanner("VAULT GUARDIAN AWAKENED!", new Color(0.95f, 0.42f, 0.32f), 1.45f);
        }
    }

    private void TriggerRandomZombieAttackAnim()
    {
        if (enemyAnimator == null) return;
        int idx = Random.Range(0, 4);
        if (idx == lastAttackAnimIdx) idx = (idx + 1) % 4;
        lastAttackAnimIdx = idx;
        enemyAnimator.SetInteger("AttackIndex", idx);
        enemyAnimator.SetTrigger("AttackTrigger");
    }

    private void TriggerRandomZombieHitAnim()
    {
        if (enemyAnimator == null) return;
        int idx = Random.Range(0, 2);
        if (idx == lastHitAnimIdx) idx = (idx + 1) % 2;
        lastHitAnimIdx = idx;
        enemyAnimator.SetInteger("HitIndex", idx);
        enemyAnimator.SetTrigger("HitTrigger");
    }

    private void FixedUpdate()
    {
        if (IsDead || rb == null) return;

        // Enforce Z=0 plane strictly
        if (Mathf.Abs(transform.position.z) > 0.01f)
            rb.MovePosition(new Vector3(transform.position.x, transform.position.y, 0f));

        float dt = Time.fixedDeltaTime;

        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (stunTimer <= 0f)
            {
                ExitStun();
            }
            return;
        }

        switch (state)
        {
            case AIState.Patrol:
                TickPatrol();
                break;
            case AIState.Chase:
                TickChase();
                break;
            case AIState.Windup:
                TickWindup(dt);
                break;
            case AIState.Attacking:
                TickAttacking(dt);
                break;
            case AIState.Recover:
                TickRecover(dt);
                break;
        }
    }

    private void UpdateProceduralBodyJuice(float dt)
    {
        Vector3 targetScale = baseLocalScale;

        if (state == AIState.Windup)
        {
            // Dramatic anime anticipation crouch/swell
            float pulse = Mathf.Sin(Time.time * 28f) * 0.04f;
            targetScale = new Vector3(
                baseLocalScale.x * (1.1f + pulse),
                baseLocalScale.y * (0.86f - pulse),
                baseLocalScale.z * (1.1f + pulse)
            );
            if (telegraphObj != null)
            {
                telegraphObj.SetActive(true);
                float glintScale = Mathf.Lerp(1.5f, 0.45f, Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, windupDuration)));
                telegraphObj.transform.localScale = Vector3.one * glintScale;
                telegraphObj.transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 260f);
            }
        }
        else if (state == AIState.Attacking && archetype == EnemyArchetype.Striker)
        {
            // Horizontal speed-stretch during dash-lunge
            targetScale = new Vector3(baseLocalScale.x * 0.88f, baseLocalScale.y * 0.92f, baseLocalScale.z * 1.18f);
            if (telegraphObj != null) telegraphObj.SetActive(false);
        }
        else if (state == AIState.Stunned)
        {
            float wobble = Mathf.Sin(Time.time * 32f) * 0.08f;
            targetScale = new Vector3(baseLocalScale.x * (1f + wobble), baseLocalScale.y * 0.88f, baseLocalScale.z * (1f - wobble));
            if (telegraphObj != null) telegraphObj.SetActive(false);
        }
        else
        {
            float bob = Mathf.Sin(Time.time * 4.5f + hoverSeed) * 0.03f;
            targetScale = new Vector3(baseLocalScale.x * (1f - bob * 0.5f), baseLocalScale.y * (1f + bob), baseLocalScale.z * (1f - bob * 0.5f));
            if (telegraphObj != null) telegraphObj.SetActive(false);
        }

        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, dt * 16f);
    }

    private bool CanSeePlayer(out float horizDist, out float signedX)
    {
        horizDist = 999f;
        signedX = 0f;
        if (playerTransform == null || (playerHealth != null && playerHealth.IsDead))
            return false;

        Vector3 delta = playerTransform.position - transform.position;
        if (Mathf.Abs(delta.y) > verticalDetectionLimit)
            return false;

        signedX = delta.x;
        horizDist = Mathf.Abs(delta.x);
        return horizDist <= detectionRange;
    }

    private void TickPatrol()
    {
        if (CanSeePlayer(out _, out float signedX))
        {
            facingDir = signedX >= 0f ? 1f : -1f;
            state = AIState.Chase;
            return;
        }

        if (archetype == EnemyArchetype.Caster)
        {
            float targetX = homePosition.x + Mathf.Sin(Time.time * 0.7f + hoverSeed) * (patrolRange * 0.65f);
            float targetY = homePosition.y + Mathf.Sin(Time.time * 2.1f + hoverSeed) * 0.45f;
            facingDir = targetX >= transform.position.x ? 1f : -1f;
            Vector3 desiredVel = new Vector3((targetX - transform.position.x) * 1.8f, (targetY - transform.position.y) * 3.0f, 0f);
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, desiredVel, Time.fixedDeltaTime * 5f);
            return;
        }

        // Grounded patrol with ledge & wall safety
        if (Mathf.Abs(transform.position.x - homePosition.x) > patrolRange)
            facingDir = transform.position.x > homePosition.x ? -1f : 1f;
        else if (IsWallAhead(facingDir) || !HasGroundAhead(facingDir))
            facingDir = -facingDir;

        rb.linearVelocity = new Vector3(facingDir * patrolSpeed, rb.linearVelocity.y, 0f);
    }

    private void TickChase()
    {
        if (!CanSeePlayer(out float horizDist, out float signedX))
        {
            state = AIState.Patrol;
            return;
        }

        facingDir = signedX >= 0f ? 1f : -1f;

        if (archetype == EnemyArchetype.Caster)
        {
            float idealMin = 7.5f;
            float idealMax = 13.5f;
            float vx = 0f;
            if (horizDist < idealMin) vx = -facingDir * (chaseSpeed * 0.75f);
            else if (horizDist > idealMax) vx = facingDir * (chaseSpeed * 0.85f);

            float desiredY = playerTransform.position.y + hoverBaseHeight + Mathf.Sin(Time.time * 2.6f + hoverSeed) * 0.45f;
            desiredY = Mathf.Clamp(desiredY, homePosition.y - 1.5f, homePosition.y + 4.5f);
            float vy = (desiredY - transform.position.y) * 2.8f;

            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, new Vector3(vx, vy, 0f), Time.fixedDeltaTime * 5f);

            if (attackCooldownTimer <= 0f && horizDist <= 15.5f)
                EnterWindup();
            return;
        }

        // Grounded Striker / ShieldedHeavy chase
        if (horizDist <= attackRange && attackCooldownTimer <= 0f)
        {
            EnterWindup();
            return;
        }

        bool blocked = IsWallAhead(facingDir) || !HasGroundAhead(facingDir);
        float moveVx = blocked ? 0f : facingDir * chaseSpeed;
        rb.linearVelocity = new Vector3(moveVx, rb.linearVelocity.y, 0f);
    }

    private void EnterWindup()
    {
        state = AIState.Windup;
        stateTimer = windupDuration;
        hitPlayerThisAttack = false;

        if (archetype != EnemyArchetype.Caster)
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.15f, rb.linearVelocity.y, 0f);
        else
            rb.linearVelocity *= 0.25f;

        AnimeAudioManager.PlayEnemyTelegraph();
    }

    private void TickWindup(float dt)
    {
        stateTimer -= dt;
        if (archetype == EnemyArchetype.Caster)
            rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, Vector3.zero, dt * 8f);
        else
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.85f, rb.linearVelocity.y, 0f);

        if (stateTimer <= 0f)
        {
            BeginAttackExecution();
        }
    }

    private void BeginAttackExecution()
    {
        state = AIState.Attacking;
        TriggerRandomZombieAttackAnim();

        if (archetype == EnemyArchetype.Striker)
        {
            stateTimer = 0.26f;
            rb.linearVelocity = new Vector3(facingDir * lungeSpeed, Mathf.Max(rb.linearVelocity.y, 1.4f), 0f);
            AnimeVFXLibrary.SpawnFlashLight(GetAimTargetPosition() + Vector3.back * 0.5f, new Color(1f, 0.2f, 0.15f), 6.5f, 6f, 0.18f);
        }
        else if (archetype == EnemyArchetype.Caster)
        {
            FireArcaneBolt();
            state = AIState.Recover;
            stateTimer = 0.45f;
            attackCooldownTimer = attackCooldown;
        }
        else if (archetype == EnemyArchetype.ShieldedHeavy)
        {
            PerformHeavyGroundSmash();
            state = AIState.Recover;
            stateTimer = 0.65f;
            attackCooldownTimer = attackCooldown;
        }
    }

    private void TickAttacking(float dt)
    {
        stateTimer -= dt;

        if (archetype == EnemyArchetype.Striker)
        {
            // Check strike hitbox against player during dash-lunge
            if (!hitPlayerThisAttack && playerTransform != null && playerHealth != null)
            {
                Vector3 delta = playerTransform.position - transform.position;
                if (Mathf.Abs(delta.x) < 1.55f && Mathf.Abs(delta.y) < 1.75f)
                {
                    hitPlayerThisAttack = true;
                    playerHealth.TakeDamage(1, new Vector3(facingDir, 0.25f, 0f));
                }
            }

            // Stop at ledges during lunge so Strikers don't suicide off platforms
            if (!HasGroundAhead(facingDir) && rb.linearVelocity.y <= 0.5f)
                rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.35f, rb.linearVelocity.y, 0f);
        }

        if (stateTimer <= 0f)
        {
            state = AIState.Recover;
            stateTimer = 0.58f;
            attackCooldownTimer = attackCooldown;
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.25f, rb.linearVelocity.y, 0f);
        }
    }

    private void TickRecover(float dt)
    {
        stateTimer -= dt;
        if (archetype != EnemyArchetype.Caster)
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.85f, rb.linearVelocity.y, 0f);

        if (stateTimer <= 0f)
            state = AIState.Chase;
    }

    private void FireArcaneBolt()
    {
        Vector3 spawnPos = GetAimTargetPosition() + new Vector3(facingDir * 0.85f, 0.1f, 0f);
        Vector3 targetPos = playerTransform != null
            ? playerTransform.position + Vector3.up * 1.0f
            : spawnPos + Vector3.right * facingDir * 5f;

        Vector3 dir = targetPos - spawnPos;
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right * facingDir;

        ArcaneProjectile.Spawn(spawnPos, dir.normalized, projectileSpeed, transform);
        AnimeAudioManager.PlayProjectileFire();
        AnimeVFXLibrary.SpawnFlashLight(spawnPos + Vector3.back * 0.5f, new Color(1f, 0.3f, 0.85f), 7f, 6.5f, 0.18f);
    }

    private void PerformHeavyGroundSmash()
    {
        Vector3 impactPos = transform.position + new Vector3(facingDir * 1.15f, 0.12f, 0f);
        AnimeVFXLibrary.SpawnImpactFlare(
            impactPos + Vector3.back * 0.5f,
            new Color(6f, 4.8f, 2f, 1f),
            new Color(5.5f, 2.2f, 0.3f, 1f),
            3.2f,
            0.28f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.TriggerGrassWave(impactPos, 0.4f, 5.5f, 0.45f, 1.3f, 2.5f, 0f);
        AnimeAudioManager.PlaySlamImpact(0.85f);

        if (Camera.main != null && Camera.main.TryGetComponent<SmoothCamera25D>(out var cam))
            cam.TriggerSlashImpact(Vector3.down, 0.32f);

        if (playerTransform != null && playerHealth != null)
        {
            Vector3 toPlayer = playerTransform.position - impactPos;
            toPlayer.z = 0f;
            // Player can jump cleanly over the ground shockwave!
            if (toPlayer.magnitude < 3.4f && (playerTransform.position.y - transform.position.y) < 1.35f)
            {
                float knockDir = toPlayer.x >= 0f ? 1f : -1f;
                playerHealth.TakeDamage(1, new Vector3(knockDir, 0.4f, 0f));
            }
        }
    }

    // ==================== COMBAT REACTIONS & SYNERGIES ====================

    public void OnCleaveBlockedByShield(Vector3 hitPos)
    {
        if (IsDead || !hasShield) return;

        shieldHitFlash = 1f;
        if (shieldRuntimeMat != null && shieldRuntimeMat.HasProperty(HitFlashId))
            shieldRuntimeMat.SetFloat(HitFlashId, 1f);

        AnimeAudioManager.PlayShieldClang();
        AnimeVFXLibrary.SpawnImpactFlare(
            hitPos + Vector3.back * 0.55f,
            new Color(5f, 6.2f, 7f, 1f),
            new Color(0.3f, 2.8f, 6.8f, 1f),
            2.1f,
            0.2f,
            withDistortionRing: false
        );
        AnimeVFXLibrary.SpawnFlashLight(hitPos + Vector3.back * 0.6f, new Color(0.3f, 0.85f, 1f), 9f, 7f, 0.16f);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ShowBanner("SHIELDED! BREAK WITH AARD [2] OR SLAM [S]", new Color(0.42f, 0.92f, 1f), 1.25f);
    }

    public void BreakShield(Vector3 impulse)
    {
        if (IsDead || !hasShield) return;

        hasShield = false;
        if (sliceable != null)
            sliceable.canBeSliced = true;

        if (shieldDomeObject != null)
            shieldDomeObject.SetActive(false);

        Vector3 center = GetAimTargetPosition();
        AnimeAudioManager.PlayShieldShatter();
        AnimeVFXLibrary.SpawnImpactFlare(
            center + Vector3.back * 0.6f,
            new Color(6f, 6.8f, 7.5f, 1f),
            new Color(0.25f, 3.2f, 7f, 1f),
            3.6f,
            0.32f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(center + Vector3.back * 0.8f, new Color(0.35f, 0.95f, 1f), 12f, 11f, 0.28f);
        SpawnCombatSparks(center, new Color(0.35f, 0.95f, 1f), 34);

        EnterStun(shieldBreakStunDuration);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ShowBanner("SHIELD SHATTER! CLEAVE NOW!", new Color(0.35f, 1f, 0.95f), 1.35f);
    }

    public void OnTelekineticLaunch(Vector3 impulse, bool breakShield)
    {
        if (IsDead) return;

        if (breakShield && hasShield)
            BreakShield(impulse);

        launchedTimer = 1.65f;
        EnterStun(Mathf.Max(stunTimer, 1.95f));

        if (rb != null)
        {
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.Impulse);
        }
    }

    public void OnDeflectedProjectileHit(Vector3 hitDir)
    {
        if (IsDead) return;

        if (hasShield)
            BreakShield(hitDir * 12f);

        // Deflected bolt obliterates unshielded enemies (and even shatters + kills Heavies with anime flair!)
        KillWithoutSlice("DEFLECT KILL!", new Color(0.3f, 0.96f, 1f));
    }

    /// <summary>
    /// Handles LMB Katana & Greatsword strikes: stagger, juggle launch, shield-clang or heavy shield-break, and combo finishers!
    /// </summary>
    public bool TakeMeleeHit(int damage, Vector3 hitDir, float knockback, float launchUp, bool canBreakShield, bool isHeavyFinisher, bool isGreatsword)
    {
        if (IsDead) return false;

        Vector3 center = GetAimTargetPosition();

        if (hasShield)
        {
            if (canBreakShield)
            {
                BreakShield(hitDir * knockback + Vector3.up * launchUp);
            }
            else
            {
                OnCleaveBlockedByShield(center);
                if (rb != null)
                    rb.AddForce(new Vector3(hitDir.x * 4.5f, 1.5f, 0f), ForceMode.Impulse);
                return false;
            }
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(1, damage));

        // Interrupt enemy wind-up/attack and pop them cleanly for aerial juggles!
        EnterStun(isHeavyFinisher ? 1.45f : 0.72f);
        TriggerRandomZombieHitAnim();
        launchedTimer = isHeavyFinisher ? 1.25f : 0.45f;

        if (rb != null)
        {
            rb.useGravity = true;
            float upVel = Mathf.Max(launchUp, !IsGroundedNow() ? 6.2f : 0f);
            rb.linearVelocity = new Vector3(hitDir.x * knockback, upVel, 0f);
        }

        // Squash-recoil punch + crimson anime spray + fiery sword sparks
        transform.localScale = new Vector3(baseLocalScale.x * 1.22f, baseLocalScale.y * 0.82f, baseLocalScale.z * 1.22f);
        AnimeBloodFX.SpawnBloodBurst(center, hitDir, isHeavyFinisher ? 1.15f : 0.72f);
        SpawnCombatSparks(center, isGreatsword ? new Color(1f, 0.3f, 0.85f) : new Color(1f, 0.52f, 0.18f), isHeavyFinisher ? 26 : 16);
        AnimeVFXLibrary.SpawnImpactFlare(
            center + Vector3.back * 0.45f,
            new Color(6f, 5.5f, 4.5f, 1f),
            isGreatsword ? new Color(6f, 0.7f, 2.8f, 1f) : new Color(6f, 1.1f, 0.25f, 1f),
            isHeavyFinisher ? 3.0f : 1.95f,
            0.2f,
            withDistortionRing: isHeavyFinisher
        );

        if (CurrentHealth <= 0)
        {
            bool aerial = !IsGroundedNow();
            string label = isGreatsword ? "SEISMIC PICKAXE KO!!"
                : (aerial ? "AERIAL GUARDIAN KO!" : "VAULT GUARDIAN DEFEATED!");
            Color col = isGreatsword ? new Color(1f, 0.82f, 0.22f) : new Color(1f, 0.45f, 0.2f);
            KillWithoutSlice(label, col);
        }

        return true;
    }

    private void EnterStun(float duration)
    {
        state = AIState.Stunned;
        stunTimer = Mathf.Max(stunTimer, duration);
        if (telegraphObj != null) telegraphObj.SetActive(false);

        if (stunSparks == null)
        {
            GameObject obj = new GameObject("StunSparks");
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            stunSparks = obj.AddComponent<ParticleSystem>();
            var main = stunSparks.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(0.45f, 0.95f, 1f, 1f);
            var em = stunSparks.emission;
            em.rateOverTime = 18f;
            var sh = stunSparks.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.55f;
            var ren = stunSparks.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        }

        if (!stunSparks.isPlaying)
            stunSparks.Play();
    }

    private void ExitStun()
    {
        state = AIState.Chase;
        if (stunSparks != null)
            stunSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (archetype == EnemyArchetype.Caster && rb != null)
            rb.useGravity = false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsDead || launchedTimer <= 0f || wallSplatCooldown > 0f) return;
        if (collision.transform.root == transform.root) return;
        if (collision.gameObject.GetComponentInParent<PlayerCombatHealth>() != null) return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < 10.5f) return;

        wallSplatCooldown = 0.35f;
        Vector3 hitPt = collision.contactCount > 0 ? collision.GetContact(0).point : GetAimTargetPosition();

        AnimeAudioManager.PlayWallSplat();
        AnimeBloodFX.SpawnBloodBurst(hitPt, -collision.relativeVelocity.normalized, 1.05f);
        AnimeVFXLibrary.SpawnImpactFlare(
            hitPt + Vector3.back * 0.45f,
            new Color(5.5f, 5.2f, 4f, 1f),
            new Color(5f, 2.2f, 0.4f, 1f),
            2.4f,
            0.22f,
            withDistortionRing: true
        );
        SpawnCombatSparks(hitPt, new Color(1f, 0.72f, 0.25f), 22);

        if (Camera.main != null && Camera.main.TryGetComponent<SmoothCamera25D>(out var cam))
            cam.TriggerSlashImpact(collision.relativeVelocity.normalized, 0.35f);

        if (hasShield)
            BreakShield(Vector3.up * 5f);

        // High-velocity Aard wall-splat kills Strikers & Casters outright!
        if (archetype != EnemyArchetype.ShieldedHeavy && impactSpeed >= 13.5f)
        {
            KillWithoutSlice("WALL SPLAT!", new Color(1f, 0.78f, 0.25f));
        }
        else
        {
            stunTimer = Mathf.Max(stunTimer, 2.4f);
        }
    }

    /// <summary>
    /// Invoked automatically by Sliceable.OnSliced via SendMessage right before MeshSlicer destroys the enemy root.
    /// </summary>
    public void OnEnemyCleaved()
    {
        if (IsDead) return;
        IsDead = true;

        bool wasAirborne = !IsGroundedNow();
        Vector3 center = GetAimTargetPosition();
        SpawnCombatSparks(center, new Color(1f, 0.55f, 0.15f), 26);
        SpawnGuardianLootBurst(center);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.NotifyEnemyKilled(this, wasAirborne, "CLEAVE");
    }

    private void SpawnGuardianLootBurst(Vector3 center)
    {
        float depth = Mathf.Max(0f, -center.y);
        MagicGame.Mining.OreType drop = depth < 24f ? MagicGame.Mining.OreType.Amethyst
            : (depth < 54f ? MagicGame.Mining.OreType.Gold
            : (depth < 86f ? MagicGame.Mining.OreType.Ruby : MagicGame.Mining.OreType.Mythril));
        int count = archetype == EnemyArchetype.ShieldedHeavy ? 5 : 3;
        for (int i = 0; i < count; i++)
        {
            Vector3 pop = new Vector3(Random.Range(-4.5f, 4.5f), Random.Range(5.0f, 9.2f), 0f);
            MagicGame.Mining.OrePickup.Spawn(drop, center, pop, 1.25f);
        }
    }

    private void KillWithoutSlice(string styleLabel, Color bannerColor)
    {
        if (IsDead) return;
        IsDead = true;

        Vector3 center = GetAimTargetPosition();
        AnimeBloodFX.SpawnBloodBurst(center, Vector3.right * facingDir, 1.35f, castDecals: true);
        AnimeVFXLibrary.TriggerGrassWave(center, 0.4f, 18f, 0.48f, 1.65f, 4.2f, 0f);
        AnimeVFXLibrary.SpawnImpactFlare(
            center + Vector3.back * 0.5f,
            new Color(6f, 6f, 6f, 1f),
            new Color(bannerColor.r * 5f, bannerColor.g * 5f, bannerColor.b * 5f, 1f),
            3.4f,
            0.3f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(center + Vector3.back * 0.7f, bannerColor, 11f, 10f, 0.25f);
        SpawnCombatSparks(center, bannerColor, 34);
        SpawnGuardianLootBurst(center);

        if (Camera.main != null && Camera.main.TryGetComponent<SmoothCamera25D>(out var cam))
            cam.TriggerKillZoomPunch(Vector3.right * facingDir, 1.0f);
        var postFX = FindAnyObjectByType<PostFXJuiceController>();
        if (postFX != null)
            postFX.TriggerKillImpactFrame(0.95f);

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.NotifyEnemyKilled(this, !IsGroundedNow(), styleLabel, bannerColor);

        Destroy(gameObject);
    }

    private bool IsGroundedNow()
    {
        if (archetype == EnemyArchetype.Caster && rb != null && !rb.useGravity)
            return false;

        Vector3 origin = transform.position + Vector3.up * 0.25f;
        return Physics.Raycast(origin, Vector3.down, 0.65f, groundMask, QueryTriggerInteraction.Ignore);
    }

    private bool HasGroundAhead(float dirX)
    {
        Vector3 probe = transform.position + new Vector3(dirX * 0.95f, 0.55f, 0f);
        return Physics.Raycast(probe, Vector3.down, 2.2f, groundMask, QueryTriggerInteraction.Ignore);
    }

    private bool IsWallAhead(float dirX)
    {
        Vector3 probe = transform.position + Vector3.up * 0.85f;
        return Physics.Raycast(probe, Vector3.right * dirX, 1.05f, groundMask, QueryTriggerInteraction.Ignore);
    }

    private void SpawnCombatSparks(Vector3 origin, Color tint, int count)
    {
        GameObject fx = new GameObject("EnemyCombatSparks");
        fx.transform.position = origin + Vector3.back * 0.45f;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.48f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 17f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, tint);
        main.gravityModifier = 0.7f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.3f;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.07f;
        ren.lengthScale = 2.5f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 26;

        ps.Emit(count);
        Destroy(fx, 0.9f);
    }
}
