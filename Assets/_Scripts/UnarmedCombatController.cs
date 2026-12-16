using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// One Punch Man inspired unarmed melee combat controller on Left-Click (LMB):
///   - Flowing 4-hit boxing combo: Jab -> Hook -> Sky-Launching Uppercut -> SERIOUS PUNCH Air-Cannon!
///   - Click-Speed Adaptive Flurry ("Consecutive Normal Punches"): spamming LMB dynamically ramps
///     punch speed up to ~14.5 hits/sec (3.15x Animator speed) with multi-fist phantom shock-streaks!
///   - Hold LMB (>= 0.28s) to charge a full-power SERIOUS PUNCH on demand that splits sky clouds,
///     shatters crates/props into flying fragments, shudders trees/grass, and breaks Runic Shields!
/// </summary>
public class UnarmedCombatController : MonoBehaviour
{
    [Header("Combo & Click-Speed Barrage Scaling")]
    public float basePunchCooldown = 0.20f;
    public float maxBarrageCooldown = 0.048f; // ~20.8 punches/sec Overdrive Barrage cap!
    public float maxBarrageAnimSpeed = 5.2f;  // Blazing 5.2x Saitama punch animation blur!
    public float barrageHeatPerClick = 0.22f;
    public float barrageDecayRate = 1.35f;
    public float barrageSpamWindow = 0.38f;
    public float comboResetWindow = 0.78f;
    public float fightStanceIdleDuration = 2.6f;

    [Header("Hold LMB — Charged Serious Punch")]
    public float holdChargeThreshold = 0.28f;
    public float maxSeriousChargeTime = 0.65f;

    [Header("Hitbox & Shockwave Reach")]
    public float normalPunchReach = 2.75f;
    public float normalPunchRadius = 1.75f;
    public float seriousCannonRange = 16.5f;
    public float seriousCannonWidth = 3.8f;

    public float BarrageHeat => barrageHeat;
    public float PunchSpeedMultiplier => Mathf.Lerp(1.0f, maxBarrageAnimSpeed, barrageHeat);
    public bool IsChargingSeriousPunch => isChargingSerious;
    public float SeriousCharge01 => seriousCharge01;
    public bool IsInBarrage => barrageHeat >= 0.32f;

    private Karlson2DController controller;
    private Rigidbody rb;
    private Animator anim;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;

    private int comboStep; // 0=Jab, 1=Hook, 2=Uppercut, 3=SeriousPunch
    private int barrageCounter;
    private float comboResetTimer;
    private float punchCooldownTimer;
    private float bufferedClickTimer;
    private float lastClickTime = -10f;
    private float barrageHeat;
    private float fightStanceTimer;

    private bool lmbHeld;
    private float lmbHoldElapsed;
    private bool isChargingSerious;
    private float seriousCharge01;
    private bool seriousFullFlashed;
    private float chargeRingTimer;
    private bool hasMixamoPunchStates;

    private void Awake()
    {
        controller = GetComponent<Karlson2DController>();
        rb = GetComponent<Rigidbody>();
        anim = GetComponentInChildren<Animator>();

        if (Camera.main != null)
            smoothCam = Camera.main.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();
    }

    private void Start()
    {
        DetectMixamoPunchLayer();
    }

    private void DetectMixamoPunchLayer()
    {
        hasMixamoPunchStates = false;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        hasMixamoPunchStates = anim.layerCount > 1 && anim.HasState(1, Animator.StringToHash("Punch 1"));
    }

    private void Update()
    {
        if (GamePauseMenu.IsPaused) return;
        if (controller != null && controller.isCleaveTimeStopped)
        {
            SetFightStanceAnim(false);
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (punchCooldownTimer > 0f) punchCooldownTimer -= dt;
        if (bufferedClickTimer > 0f) bufferedClickTimer -= dt;
        if (fightStanceTimer > 0f) fightStanceTimer -= dt;

        if (comboResetTimer > 0f)
        {
            comboResetTimer -= dt;
            if (comboResetTimer <= 0f)
                comboStep = 0;
        }

        // Decay barrage heat smoothly once rapid clicking stops
        if (Time.unscaledTime - lastClickTime > barrageSpamWindow)
        {
            barrageHeat = Mathf.MoveTowards(barrageHeat, 0f, barrageDecayRate * dt);
            if (barrageHeat <= 0.01f) barrageCounter = 0;
        }

        HandleMouseInput(dt);
        UpdateFightStanceVisual();
    }

    private void HandleMouseInput(float dt)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            float sinceLast = Time.unscaledTime - lastClickTime;
            lastClickTime = Time.unscaledTime;

            if (sinceLast <= barrageSpamWindow)
            {
                // Faster clicks pump barrage heat faster up to 1.0!
                float clickBoost = Mathf.Lerp(barrageHeatPerClick * 1.45f, barrageHeatPerClick * 0.75f, Mathf.Clamp01(sinceLast / barrageSpamWindow));
                barrageHeat = Mathf.Clamp01(barrageHeat + clickBoost);
            }

            bufferedClickTimer = 0.20f;
            lmbHeld = true;
            lmbHoldElapsed = 0f;
            seriousFullFlashed = false;
        }

        if (lmbHeld && mouse.leftButton.isPressed)
        {
            lmbHoldElapsed += dt;
            if (lmbHoldElapsed >= holdChargeThreshold && punchCooldownTimer <= 0.02f)
            {
                isChargingSerious = true;
                fightStanceTimer = fightStanceIdleDuration;
                seriousCharge01 = Mathf.Clamp01((lmbHoldElapsed - holdChargeThreshold) / Mathf.Max(0.15f, maxSeriousChargeTime));
                UpdateSeriousChargeVFX(dt);
            }
        }

        if (lmbHeld && mouse.leftButton.wasReleasedThisFrame)
        {
            lmbHeld = false;
            if (isChargingSerious)
            {
                float power = Mathf.Clamp(0.75f + seriousCharge01 * 0.65f, 0.75f, 1.4f);
                isChargingSerious = false;
                seriousCharge01 = 0f;
                bufferedClickTimer = 0f;
                ExecutePunch(isForcedSerious: true, seriousPowerMult: power);
                return;
            }
        }

        if (!isChargingSerious && bufferedClickTimer > 0f && punchCooldownTimer <= 0f)
        {
            bufferedClickTimer = 0f;
            ExecutePunch(isForcedSerious: false, seriousPowerMult: 1f);
        }
    }

    private void UpdateSeriousChargeVFX(float dt)
    {
        float facingSign = GetAttackFacingSign();
        if (controller != null) controller.SetFacingDirection(facingSign);

        chargeRingTimer -= dt;
        if (chargeRingTimer <= 0f)
        {
            chargeRingTimer = Mathf.Lerp(0.14f, 0.06f, seriousCharge01);
            Vector3 fistPos = transform.position + new Vector3(facingSign * 0.55f, 1.25f, 0f);
            AnimeVFXLibrary.SpawnKineticRing(
                fistPos,
                Quaternion.LookRotation(Vector3.right * facingSign),
                Color.Lerp(new Color(4.5f, 3.2f, 0.8f, 1f), new Color(7f, 1.4f, 0.3f, 1f), seriousCharge01),
                0.85f,
                0.15f, // Compressing INWARD into the fist!
                0.16f
            );
        }

        if (seriousCharge01 >= 0.99f && !seriousFullFlashed)
        {
            seriousFullFlashed = true;
            Vector3 fistPos = transform.position + new Vector3(facingSign * 0.55f, 1.25f, -0.35f);
            AnimeVFXLibrary.SpawnImpactFlare(fistPos, new Color(7f, 6.5f, 4.5f, 1f), new Color(7f, 1.8f, 0.25f, 1f), 2.4f, 0.22f, false);
            AnimeVFXLibrary.SpawnFlashLight(fistPos, new Color(1f, 0.65f, 0.18f), 9f, 7f, 0.2f);
            if (smoothCam != null) smoothCam.TriggerShake(0.16f);
        }
    }

    private void UpdateFightStanceVisual()
    {
        bool suppress = (controller != null && (controller.IsFlying || controller.IsWallSliding || controller.IsGroundSlamming || controller.IsSliding))
            || (isChargingSerious == false && fightStanceTimer <= 0f);
        SetFightStanceAnim(!suppress);
    }

    private void ExecutePunch(bool isForcedSerious, float seriousPowerMult)
    {
        fightStanceTimer = fightStanceIdleDuration;
        float facingSign = GetAttackFacingSign();
        if (controller != null) controller.SetFacingDirection(facingSign);

        bool inBarrage = !isForcedSerious && barrageHeat >= 0.32f;
        int punchKind; // 0=Jab, 1=Hook, 2=Uppercut, 3=SeriousPunch, 4=MirroredBarrageJab

        if (isForcedSerious)
        {
            punchKind = 3;
            comboStep = 0;
            barrageHeat = 0f;
            barrageCounter = 0;
        }
        else if (inBarrage)
        {
            barrageCounter++;
            // Blazing alternating left/right Consecutive Normal Punches with periodic heavy hooks!
            if (barrageCounter % 8 == 0 && barrageHeat >= 0.72f)
                punchKind = 3; // Automatic mini Serious Shockwave every 8th max-speed barrage punch!
            else if (barrageCounter % 4 == 0)
                punchKind = 1;
            else
                punchKind = (barrageCounter % 2 == 0) ? 0 : 4;
        }
        else
        {
            punchKind = comboStep; // Flowing 4-hit combo: 0=Jab -> 1=Hook -> 2=Uppercut -> 3=SERIOUS PUNCH!
            comboStep = (comboStep + 1) % 4;
        }

        bool isSerious = punchKind == 3;
        bool isUppercut = punchKind == 2;
        comboResetTimer = comboResetWindow;

        // Dynamic cooldown scaling smoothly with click-spam speed (up to ~14.7 punches/sec cap!)
        if (isSerious)
        {
            punchCooldownTimer = inBarrage ? 0.18f : 0.34f;
        }
        else
        {
            punchCooldownTimer = Mathf.Lerp(basePunchCooldown, maxBarrageCooldown, barrageHeat);
        }

        // Drive Mixamo Upper-Body Boxing Layer with dynamic click-speed multiplier (up to 5.2x Saitama blur!)
        if (anim != null)
        {
            float speedMult = isSerious
                ? (inBarrage ? 2.4f : 1.25f)
                : Mathf.Lerp(1.1f, maxBarrageAnimSpeed, barrageHeat);
            SetAnimFloatSafe("PunchSpeedMult", speedMult);
            SetAnimIntSafe("PunchIndex", punchKind);

            if (hasMixamoPunchStates && anim.layerCount > 1)
            {
                string stateName = $"Punch {punchKind + 1}";
                anim.CrossFadeInFixedTime(stateName, inBarrage ? 0.012f : 0.025f, 1, 0f);
            }
            else
            {
                SetAnimTriggerSafe("PunchTrigger");
            }
        }

        // Crisp forward boxing step-in on ground OR aerial juggle stall in mid-air!
        if (rb != null && controller != null)
        {
            if (controller.IsGrounded && !controller.IsSliding)
            {
                float step = isSerious ? 9.5f : (inBarrage ? 2.4f : 5.4f);
                rb.linearVelocity = new Vector3(facingSign * step, rb.linearVelocity.y, 0f);
            }
            else if (!controller.IsGrounded && !controller.IsFlying && !controller.IsGroundSlamming)
            {
                rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.78f + facingSign * 2.0f, Mathf.Max(rb.linearVelocity.y, 3.2f), 0f);
            }
        }

        // Sync punch shockwave & hit check to exact fist snap (~0.025s during max barrage, ~0.065s on Serious Punch)
        float syncDelay = isSerious ? (inBarrage ? 0.04f : 0.075f) : Mathf.Lerp(0.052f, 0.018f, barrageHeat);
        StartCoroutine(PunchImpactSyncRoutine(syncDelay, facingSign, punchKind, inBarrage, seriousPowerMult));
    }

    private IEnumerator PunchImpactSyncRoutine(float delay, float facingSign, int punchKind, bool inBarrage, float seriousPowerMult)
    {
        if (delay > 0.005f)
            yield return new WaitForSeconds(delay);

        bool isSerious = punchKind == 3;
        bool isUppercut = punchKind == 2;
        Vector3 punchDir = isUppercut
            ? new Vector3(facingSign * 0.48f, 0.88f, 0f).normalized
            : new Vector3(facingSign, 0.06f, 0f).normalized;

        Vector3 fistWorld = transform.position + new Vector3(facingSign * 1.15f, isUppercut ? 1.55f : 1.22f, 0f);

        // 1. Audio + Shockwave VFX + Environmental Destruction (Grass, Trees, Leaves & SKY CLOUDS!)
        if (isSerious)
        {
            AnimeAudioManager.PlaySeriousPunchBoom();
            StartCoroutine(SpawnSeriousAirCannonRoutine(fistWorld, facingSign, seriousPowerMult));

            // ONE PUNCH MAN SKY CLOUD SPLIT + VIOLENT MEADOW & TREE TREMOR!
            AnimeVFXLibrary.TriggerSkyCloudShock(facingSign, 1.05f * seriousPowerMult, 3.8f);
            AnimeVFXLibrary.TriggerGrassWave(fistWorld, 0.4f, 26f * seriousPowerMult, 0.56f, 2.55f * seriousPowerMult, 5.8f, facingSign);
            AnimeBloodFX.SpawnTreeLeafBurst(fistWorld + Vector3.right * facingSign * 5f, Vector3.right * facingSign, 14f, 1.65f * seriousPowerMult);

            if (smoothCam != null) smoothCam.TriggerKillZoomPunch(punchDir, 1.15f * seriousPowerMult);
            if (postFX != null) postFX.TriggerKillImpactFrame(1.05f * seriousPowerMult);
            if (CombatArenaManager.Instance != null && seriousPowerMult > 1.05f)
                CombatArenaManager.Instance.ShowBanner("SERIOUS SERIES: SERIOUS PUNCH!!", new Color(1f, 0.84f, 0.25f), 1.35f);
        }
        else
        {
            AnimeAudioManager.PlayPunchWhoosh(punchKind, barrageHeat);
            SpawnNormalPunchShockwave(fistWorld, punchDir, facingSign, isUppercut, inBarrage);

            // Every punch pushes grass & shakes nearby trees! Rapid barrage ripples clouds too!
            float waveDist = isUppercut ? 11f : Mathf.Lerp(7.5f, 12.5f, barrageHeat);
            AnimeVFXLibrary.TriggerGrassWave(fistWorld, 0.3f, waveDist, 0.34f, Mathf.Lerp(0.95f, 1.55f, barrageHeat), 2.8f, facingSign);
            if (barrageHeat >= 0.65f && barrageCounter % 3 == 0)
            {
                AnimeVFXLibrary.TriggerSkyCloudShock(facingSign, 0.38f, 1.6f);
                AnimeBloodFX.SpawnTreeLeafBurst(fistWorld + Vector3.right * facingSign * 2.5f, Vector3.right * facingSign, 6f, 0.65f);
            }
        }

        // 2. Hit Enemies, Parry Bolts, AND Shatter Sliceable Crates/Props into flying pieces!
        PerformPunchHitAndShatter(fistWorld, punchDir, facingSign, punchKind, inBarrage, seriousPowerMult);
    }

    private void PerformPunchHitAndShatter(Vector3 fistOrigin, Vector3 punchDir, float facingSign, int punchKind, bool inBarrage, float seriousPowerMult)
    {
        bool isSerious = punchKind == 3;
        bool isUppercut = punchKind == 2;

        Collider[] hits;
        if (isSerious)
        {
            // Wide long-range air-cannon shockwave box!
            float range = seriousCannonRange * Mathf.Clamp(seriousPowerMult, 0.9f, 1.35f);
            Vector3 boxCenter = fistOrigin + new Vector3(facingSign * (range * 0.48f), 0.15f, 0f);
            Vector3 halfExtents = new Vector3(range * 0.5f, seriousCannonWidth * 0.5f, 3.2f);
            hits = Physics.OverlapBox(boxCenter, halfExtents, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
        }
        else
        {
            Vector3 hitCenter = transform.position + new Vector3(facingSign * (normalPunchReach * 0.55f), isUppercut ? 1.35f : 1.15f, 0f);
            hits = Physics.OverlapSphere(hitCenter, normalPunchRadius, ~0, QueryTriggerInteraction.Collide);
        }

        var hitEnemies = new HashSet<EnemyBaseAI>();
        var parriedBolts = new HashSet<ArcaneProjectile>();
        var propsToShatter = new HashSet<Sliceable>();

        foreach (Collider col in hits)
        {
            if (col == null || col.transform.root == transform.root) continue;

            // 1. Fist-slap incoming arcane bolts straight back at enemies!
            ArcaneProjectile proj = col.GetComponentInParent<ArcaneProjectile>();
            if (proj != null && !proj.isDeflected && !parriedBolts.Contains(proj))
            {
                parriedBolts.Add(proj);
                if (proj.Deflect(punchDir, transform))
                {
                    AnimeAudioManager.PlayFistDeflect();
                    if (smoothCam != null) smoothCam.TriggerSlashImpact(punchDir, 0.32f);
                    if (CombatArenaManager.Instance != null)
                        CombatArenaManager.Instance.ShowBanner("FIST DEFLECT!!", new Color(1f, 0.88f, 0.3f), 1.0f);
                }
                continue;
            }

            if (col.isTrigger) continue;

            // 2. Collect enemies
            EnemyBaseAI enemy = col.GetComponentInParent<EnemyBaseAI>();
            if (enemy != null && !enemy.IsDead)
            {
                hitEnemies.Add(enemy);
                continue;
            }

            // 3. Collect destructible Sliceable crates / pillars / props to SHATTER into pieces!
            Sliceable prop = col.GetComponentInParent<Sliceable>();
            if (prop != null && !prop.isEnemy && prop.canBeSliced)
            {
                // Avoid endlessly re-shattering tiny already-broken fragments on light taps
                bool isAlreadyChunk = prop.gameObject.name.EndsWith("_Upper") || prop.gameObject.name.EndsWith("_Lower");
                if (!isAlreadyChunk || isSerious)
                    propsToShatter.Add(prop);
            }
            else if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic)
            {
                // Blast loose physics debris flying with punch shockwaves!
                float blastForce = isSerious ? 28f * seriousPowerMult : 12f;
                col.attachedRigidbody.AddForce((punchDir * blastForce + Vector3.up * (isUppercut ? 12f : 4.5f)), ForceMode.Impulse);
            }
        }

        // Apply enemy punch damage, air-juggle launch, shield-shatter & wall-splat launch!
        int landedEnemies = 0;
        int dmg = isSerious ? Mathf.RoundToInt(3 * seriousPowerMult) : (isUppercut ? 2 : 1);
        float knockX = isSerious ? 26f * seriousPowerMult : (isUppercut ? 4.8f : (inBarrage ? 2.4f : 6.2f));
        float launchY = isSerious ? 8.5f : (isUppercut ? 13.8f : (inBarrage ? 3.2f : 2.6f));

        foreach (EnemyBaseAI enemy in hitEnemies)
        {
            if (enemy.TakeMeleeHit(dmg, punchDir, knockX, launchY, canBreakShield: isSerious, isHeavyFinisher: isSerious || isUppercut, isGreatsword: isSerious))
                landedEnemies++;
        }

        // Shatter Sliceable props into tumbling flying pieces!
        int shatteredCount = 0;
        foreach (Sliceable prop in propsToShatter)
        {
            if (prop == null) continue;
            if (ShatterPropWithShockwave(prop, punchDir, isSerious ? 26f * seriousPowerMult : 13.5f, isSerious))
                shatteredCount++;
        }

        if (shatteredCount > 0)
            AnimeAudioManager.PlayPropShatter();

        if (landedEnemies > 0)
        {
            AnimeAudioManager.PlayPunchImpact(isSerious ? 1.45f : (isUppercut ? 1.15f : Mathf.Lerp(0.85f, 1.1f, barrageHeat)));
            if (!isSerious && smoothCam != null)
                smoothCam.TriggerSlashImpact(punchDir, isUppercut ? 0.30f : Mathf.Lerp(0.14f, 0.22f, barrageHeat));

            float hitStop = isSerious ? 0.062f : (isUppercut ? 0.036f : (inBarrage ? 0.012f : 0.022f));
            StartCoroutine(PunchHitStopRoutine(hitStop));
        }
        else if (!isSerious && smoothCam != null && inBarrage)
        {
            smoothCam.TriggerShake(0.06f * barrageHeat);
        }
    }

    private bool ShatterPropWithShockwave(Sliceable prop, Vector3 punchDir, float blastSpeed, bool multiSplit)
    {
        GameObject target = prop.gameObject;
        Vector3 center = target.TryGetComponent<Collider>(out var c) ? c.bounds.center : target.transform.position;

        // Cut cleanly through the prop at a jagged fracture angle using our MeshSlicer!
        float angle = Random.Range(-55f, 55f) * Mathf.Deg2Rad;
        Vector3 cutNormal = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f).normalized;

        if (!MeshSlicer.Slice(target, center, cutNormal))
            return false;

        // Blast the freshly created _Upper / _Lower fractured chunks violently flying!
        Collider[] nearby = Physics.OverlapSphere(center, 2.4f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var col in nearby)
        {
            if (col == null || col.attachedRigidbody == null || col.attachedRigidbody.isKinematic) continue;
            string n = col.gameObject.name;
            if (n.EndsWith("_Upper") || n.EndsWith("_Lower"))
            {
                if (col.TryGetComponent<CleaveHangEffect>(out var hang))
                {
                    Destroy(hang);
                    col.attachedRigidbody.useGravity = true;
                }
                Vector3 scatter = (punchDir + new Vector3(Random.Range(-0.25f, 0.35f), Random.Range(0.2f, 0.75f), 0f)).normalized;
                col.attachedRigidbody.AddForce(scatter * blastSpeed, ForceMode.Impulse);
                col.attachedRigidbody.AddTorque(new Vector3(0f, 0f, Random.Range(-22f, 22f)), ForceMode.Impulse);
            }
        }

        AnimeVFXLibrary.SpawnImpactFlare(
            center + Vector3.back * 0.4f,
            new Color(6f, 5.5f, 4.2f, 1f),
            new Color(5.5f, 2.5f, 0.5f, 1f),
            multiSplit ? 2.8f : 1.9f,
            0.22f,
            withDistortionRing: multiSplit
        );
        return true;
    }

    // ==================== ONE PUNCH MAN SHOCKWAVE & BARRAGE FIST VFX ====================

    private void SpawnNormalPunchShockwave(Vector3 origin, Vector3 punchDir, float facingSign, bool isUppercut, bool inBarrage)
    {
        Quaternion dirRot = Quaternion.LookRotation(punchDir);
        Color ringCol = isUppercut
            ? new Color(6.5f, 4.2f, 1.0f, 1f)
            : Color.Lerp(new Color(5.2f, 5.4f, 6.2f, 1f), new Color(7f, 3.0f, 0.55f, 1f), barrageHeat);

        // Pressurized air-pop shock ring + bright knuckle star-flare + flash light!
        AnimeVFXLibrary.SpawnKineticRing(
            origin,
            dirRot,
            ringCol,
            0.20f,
            isUppercut ? 3.4f : Mathf.Lerp(1.85f, 2.95f, barrageHeat),
            0.18f
        );
        AnimeVFXLibrary.SpawnImpactFlare(
            origin + Vector3.back * 0.3f,
            new Color(6.5f, 6.2f, 5.2f, 1f),
            ringCol,
            isUppercut ? 2.6f : Mathf.Lerp(1.55f, 2.35f, barrageHeat),
            0.14f,
            withDistortionRing: isUppercut || barrageHeat > 0.55f
        );
        AnimeVFXLibrary.SpawnFlashLight(
            origin + Vector3.back * 0.45f,
            isUppercut ? new Color(1f, 0.72f, 0.25f) : Color.Lerp(new Color(0.9f, 0.94f, 1f), new Color(1f, 0.55f, 0.16f), barrageHeat),
            Mathf.Lerp(5.5f, 9.5f, barrageHeat),
            6.5f,
            0.12f
        );

        // During rapid LMB spam, erupt One Punch Man "Consecutive Normal Punches" overlapping multi-fist streaks & rings!
        if (inBarrage)
        {
            int ghostFists = barrageHeat > 0.75f ? 4 : 3;
            for (int i = 0; i < ghostFists; i++)
            {
                Vector3 offset = new Vector3(
                    facingSign * Random.Range(0.20f, 1.95f),
                    Random.Range(-0.62f, 0.72f),
                    Random.Range(-0.38f, -0.08f)
                );
                AnimeVFXLibrary.SpawnKineticRing(
                    origin + offset,
                    dirRot,
                    new Color(7f, 4.8f, 1.5f, 0.95f),
                    0.14f,
                    Random.Range(0.85f, 1.65f),
                    0.12f
                );
                StartCoroutine(SpawnPhantomFistStreakRoutine(origin + offset - punchDir * 0.85f, origin + offset + punchDir * (1.25f + barrageHeat * 0.95f)));
            }
            SpawnBarrageWindNeedles(origin, punchDir, 14 + Mathf.RoundToInt(barrageHeat * 18f), 16f + barrageHeat * 18f);
        }
        else
        {
            StartCoroutine(SpawnPhantomFistStreakRoutine(origin - punchDir * 0.65f, origin + punchDir * (isUppercut ? 2.1f : 1.55f)));
            SpawnBarrageWindNeedles(origin, punchDir, isUppercut ? 26 : 16, isUppercut ? 22f : 16f);
        }
    }

    /// <summary>
    /// Spawns a razor-fast glowing HDR anime fist-thrust streak (creates the iconic OPM multi-fist blur!).
    /// </summary>
    private IEnumerator SpawnPhantomFistStreakRoutine(Vector3 startPos, Vector3 endPos)
    {
        GameObject obj = new GameObject("OPMPhantomFistStreak");
        LineRenderer lr = obj.AddComponent<LineRenderer>();
        Material mat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            new Color(6.5f, 6.0f, 4.8f, 1f),
            new Color(7.0f, 2.4f, 0.35f, 1f),
            new Vector2(4.0f, 1.8f),
            new Vector2(-12f, 0.3f),
            0.34f,
            0.65f,
            0.14f
        );
        lr.sharedMaterial = mat;
        lr.positionCount = 2;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0.35f));
        lr.widthMultiplier = Mathf.Lerp(0.32f, 0.56f, barrageHeat);
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.useWorldSpace = true;
        lr.sortingOrder = 27;

        Vector3 sVis = startPos + Vector3.back * 0.45f;
        Vector3 eVis = endPos + Vector3.back * 0.45f;
        lr.SetPosition(0, sVis);
        lr.SetPosition(1, eVis);

        float dur = 0.095f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            float t = elapsed / dur;
            float fade = 1f - (t * t);
            lr.startColor = new Color(1f, 1f, 1f, fade);
            lr.endColor = new Color(1f, 1f, 1f, fade);
            lr.SetPosition(0, Vector3.Lerp(sVis, eVis, t * 0.65f));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(obj);
    }

    private IEnumerator SpawnSeriousAirCannonRoutine(Vector3 origin, float facingSign, float power)
    {
        Vector3 dir = Vector3.right * facingSign;
        Quaternion dirRot = Quaternion.LookRotation(dir);

        // 1. Massive origin star flare + flash light + triple staggered sonic rings shooting downrange!
        AnimeVFXLibrary.SpawnImpactFlare(
            origin + Vector3.back * 0.45f,
            new Color(7f, 6.8f, 5.5f, 1f),
            new Color(7f, 2.4f, 0.35f, 1f),
            4.8f * power,
            0.34f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(origin + Vector3.back * 0.9f, new Color(1f, 0.72f, 0.28f), 16f * power, 16f, 0.32f);
        SpawnBarrageWindNeedles(origin, dir, 48, 34f * power);

        // 2. Sweeping Screen-Space Air-Cannon Tunnel (AnimeShockwaveDistort) blasting 15m across the screen!
        GameObject obj = new GameObject("SeriousPunchAirCannon");
        Mesh mesh = new Mesh { name = "SeriousAirCannonMesh" };
        MeshFilter mf = obj.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        Material mat = AnimeVFXLibrary.CreateShockwaveMaterial(
            new Color(6.5f, 5.8f, 4.2f, 1f),
            new Color(6.2f, 1.8f, 0.35f, 1f),
            isRingMode: false,
            distortionStrength: 0.085f * power
        );
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = 25;

        int distortId = Shader.PropertyToID("_DistortionStrength");
        float range = seriousCannonRange * Mathf.Clamp(power, 0.9f, 1.35f);
        float dur = 0.34f;
        float elapsed = 0f;
        int ringsSpawned = 0;

        while (elapsed < dur)
        {
            float t = elapsed / dur;
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float fade = 1f - (t * t);

            // Spawn 5 staggered expanding Mach-cone rings racing ahead of the fist!
            if (ringsSpawned < 5 && eased >= ringsSpawned * 0.18f)
            {
                Vector3 ringPos = origin + dir * (range * (0.08f + ringsSpawned * 0.21f));
                AnimeVFXLibrary.SpawnKineticRing(
                    ringPos,
                    dirRot,
                    ringsSpawned % 2 == 0 ? new Color(7f, 5.6f, 2.2f, 1f) : new Color(6.5f, 2.2f, 0.45f, 1f),
                    0.45f,
                    (3.4f + ringsSpawned * 1.35f) * power,
                    0.30f
                );
                ringsSpawned++;
            }

            if (mat.HasProperty(distortId))
                mat.SetFloat(distortId, 0.085f * power * fade);

            float curLen = Mathf.Lerp(1.5f, range, eased);
            float nearHalfH = Mathf.Lerp(0.65f, 1.2f, t);
            float farHalfH = Mathf.Lerp(1.6f, 4.4f * power, eased);

            Vector3 zOff = Vector3.back * 0.55f;
            Vector3 p0 = origin + zOff + Vector3.down * nearHalfH;
            Vector3 p1 = origin + zOff + Vector3.up * nearHalfH;
            Vector3 p2 = origin + dir * curLen + zOff + Vector3.up * farHalfH;
            Vector3 p3 = origin + dir * curLen + zOff + Vector3.down * farHalfH;

            mesh.vertices = new[] { p0, p1, p2, p3 };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.colors = new[] { new Color(1f, 1f, 1f, fade), new Color(1f, 1f, 1f, fade), new Color(1f, 1f, 1f, fade * 0.7f), new Color(1f, 1f, 1f, fade * 0.7f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(mesh);
        Destroy(obj);
    }

    private void SpawnBarrageWindNeedles(Vector3 origin, Vector3 dir, int count, float speed)
    {
        GameObject fx = new GameObject("OPMPunchShockNeedles");
        fx.transform.position = origin + Vector3.back * 0.35f;
        fx.transform.rotation = Quaternion.LookRotation(dir);

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.65f, speed * 1.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.24f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            Color.white,
            new Color(1f, 0.78f, 0.32f, 0.95f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 26f;
        sh.radius = 0.32f;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.085f;
        ren.lengthScale = 3.2f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 26;

        ps.Emit(count);
        Destroy(fx, 0.75f);
    }

    private float GetAttackFacingSign()
    {
        if (Mouse.current != null && Camera.main != null)
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(Vector3.forward, Vector3.zero);
            if (plane.Raycast(ray, out float enter))
            {
                float dx = ray.GetPoint(enter).x - transform.position.x;
                if (Mathf.Abs(dx) > 0.35f)
                    return dx >= 0f ? 1f : -1f;
            }
        }
        return (controller != null && Mathf.Abs(controller.MoveInput) > 0.05f)
            ? Mathf.Sign(controller.MoveInput)
            : 1f;
    }

    private IEnumerator PunchHitStopRoutine(float duration)
    {
        if (Time.timeScale <= 0.08f) yield break;
        float prev = Time.timeScale;
        Time.timeScale = 0.04f;
        yield return new WaitForSecondsRealtime(duration);
        if (!GamePauseMenu.IsPaused && (controller == null || !controller.isCleaveTimeStopped) && Time.timeScale < 0.1f)
            Time.timeScale = Mathf.Clamp(prev, 0.5f, 1f);
    }

    private void SetFightStanceAnim(bool active)
    {
        if (anim == null) return;
        foreach (var p in anim.parameters)
            if (p.name == "IsInFightStance") { anim.SetBool("IsInFightStance", active); return; }
    }

    private void SetAnimFloatSafe(string param, float val)
    {
        foreach (var p in anim.parameters)
            if (p.name == param) { anim.SetFloat(param, val); return; }
    }

    private void SetAnimIntSafe(string param, int val)
    {
        foreach (var p in anim.parameters)
            if (p.name == param) { anim.SetInteger(param, val); return; }
    }

    private void SetAnimTriggerSafe(string param)
    {
        foreach (var p in anim.parameters)
            if (p.name == param) { anim.SetTrigger(param); return; }
    }
}
