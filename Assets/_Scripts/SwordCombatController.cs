using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public enum SwordType
{
    Katana,
    Greatsword
}

/// <summary>
/// Left-Click (LMB) always-ready Anime Sword Combat controller supporting two summoned blades:
///   - Crimson Vampire Katana (fast 3-hit combo, razor wide arcs, aerial launcher)
///   - Dark Demon-Slayer Greatsword (heavy wide combo, big crunch, Hit 3 shatters Runic Shields!)
/// Press [E] anytime to swap blades. Includes input buffering, air-juggle hang, curved HDR
/// slash crescents, bolt-deflecting Sword Parry, and full Mixamo Upper-Body + Procedural IK support.
/// </summary>
public class SwordCombatController : MonoBehaviour
{
    [Header("Equipped Blade ([E] to Swap)")]
    public SwordType activeSword = SwordType.Katana;
    public float dissolveIdleDelay = 2.8f;

    [Header("Katana Tuning (Fast & Stylish)")]
    public float katanaReach = 2.75f;
    public float katanaHitRadius = 1.65f;
    public float katanaSwingCooldown = 0.21f;
    public float katanaFinisherCooldown = 0.34f;

    [Header("Greatsword Tuning (Heavy & Shield-Breaking Finisher)")]
    public float greatswordReach = 3.55f;
    public float greatswordHitRadius = 2.15f;
    public float greatswordSwingCooldown = 0.32f;
    public float greatswordFinisherCooldown = 0.46f;

    [Header("Combo & Feel")]
    public float comboResetWindow = 0.72f;
    public float inputBufferDuration = 0.22f;

    public SwordType ActiveSword => activeSword;
    public string ActiveSwordDisplayName => activeSword == SwordType.Greatsword ? "DEMON GREATSWORD" : "CRIMSON KATANA";
    public bool IsSwinging => swingCooldownTimer > 0f;

    private Karlson2DController controller;
    private Rigidbody rb;
    private Animator anim;
    private AnimeCharacterJuice animeJuice;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;

    private Transform weaponAnchor;
    private GameObject katanaVisual;
    private GameObject greatswordVisual;
    private float weaponVisibleTimer;
    private float weaponSummonScale;
    private bool weaponMaterialized;

    private int comboStep; // 0, 1, 2
    private float comboResetTimer;
    private float swingCooldownTimer;
    private float bufferedAttackTimer;
    private bool hasMixamoSwordStates;

    private Material matDarkMetal;
    private Material matSteel;
    private Material matBronze;
    private Material matKatanaGlow;
    private Material matGreatswordRune;

    private void Awake()
    {
        controller = GetComponent<Karlson2DController>();
        rb = GetComponent<Rigidbody>();
        animeJuice = GetComponentInChildren<AnimeCharacterJuice>();
        anim = GetComponentInChildren<Animator>();

        if (Camera.main != null)
            smoothCam = Camera.main.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();
    }

    private void Start()
    {
        DetectMixamoSwordLayer();
        BuildSummonedSwords();
        SetWeaponVisualActive(false);
    }

    private void OnDestroy()
    {
        if (matDarkMetal != null) Destroy(matDarkMetal);
        if (matSteel != null) Destroy(matSteel);
        if (matBronze != null) Destroy(matBronze);
        if (matKatanaGlow != null) Destroy(matKatanaGlow);
        if (matGreatswordRune != null) Destroy(matGreatswordRune);
    }

    private void DetectMixamoSwordLayer()
    {
        hasMixamoSwordStates = false;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        foreach (var p in anim.parameters)
        {
            if (p.name == "SwordSlashTrigger")
            {
                hasMixamoSwordStates = anim.layerCount > 1 && anim.HasState(1, Animator.StringToHash("Sword Slash 1"));
                break;
            }
        }
    }

    private void Update()
    {
        if (GamePauseMenu.IsPaused) return;
        if (controller != null && controller.isCleaveTimeStopped)
        {
            if (anim != null) SetAnimBoolSafe("IsWeaponDrawn", false);
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (swingCooldownTimer > 0f)
            swingCooldownTimer -= dt;
        if (bufferedAttackTimer > 0f)
            bufferedAttackTimer -= dt;

        if (comboResetTimer > 0f)
        {
            comboResetTimer -= dt;
            if (comboResetTimer <= 0f)
                comboStep = 0;
        }

        // [E] swaps cleanly between Crimson Katana & Demon-Slayer Greatsword
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            ToggleSword();
        }

        // [LMB] buffers and executes snappy 3-hit melee combos
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            bufferedAttackTimer = inputBufferDuration;
        }

        if (bufferedAttackTimer > 0f && swingCooldownTimer <= 0f)
        {
            bufferedAttackTimer = 0f;
            ExecuteSwordSlash();
        }

        UpdateWeaponMaterializeVisual(dt);
    }

    public void ToggleSword()
    {
        activeSword = activeSword == SwordType.Katana ? SwordType.Greatsword : SwordType.Katana;
        comboStep = 0;
        comboResetTimer = 0f;

        bool isHeavy = activeSword == SwordType.Greatsword;
        MaterializeWeapon(flash: true);
        AnimeAudioManager.PlayWeaponSwap(isHeavy);

        if (anim != null)
            SetAnimBoolSafe("IsGreatsword", isHeavy);

        if (CombatArenaManager.Instance != null)
        {
            CombatArenaManager.Instance.ShowBanner(
                isHeavy ? "SUMMONED: DEMON GREATSWORD" : "SUMMONED: CRIMSON KATANA",
                isHeavy ? new Color(0.95f, 0.35f, 1f) : new Color(1f, 0.45f, 0.22f),
                0.95f
            );
        }
    }

    private void ExecuteSwordSlash()
    {
        bool isHeavy = activeSword == SwordType.Greatsword;
        int currentHit = comboStep; // 0 = Hit 1, 1 = Hit 2, 2 = Finisher
        bool isFinisher = currentHit == 2;

        // Advance combo state
        comboStep = (comboStep + 1) % 3;
        comboResetTimer = comboResetWindow;
        swingCooldownTimer = isHeavy
            ? (isFinisher ? greatswordFinisherCooldown : greatswordSwingCooldown)
            : (isFinisher ? katanaFinisherCooldown : katanaSwingCooldown);

        // Face cursor side smoothly if player clicks left/right of character
        float facingSign = GetAttackFacingSign();
        if (controller != null)
            controller.SetFacingDirection(facingSign);

        // Materialize blade in hand
        MaterializeWeapon(flash: !weaponMaterialized);

        // Drive Mixamo Upper-Body sword layer with snappy CrossFade & weapon-specific speed (Katana fast / Greatsword weighty!)
        if (anim != null)
        {
            SetAnimBoolSafe("IsGreatsword", isHeavy);
            SetAnimFloatSafe("SwordSpeedMult", isHeavy ? 0.92f : 1.32f);
            SetAnimIntSafe("SwordComboIndex", currentHit);
            if (hasMixamoSwordStates && anim.layerCount > 1)
            {
                anim.CrossFadeInFixedTime($"Sword Slash {currentHit + 1}", 0.025f, 1, 0f);
            }
            else
            {
                SetAnimTriggerSafe("SwordSlashTrigger");
            }
        }
        if (animeJuice != null && !hasMixamoSwordStates)
        {
            animeJuice.TriggerProceduralSwordSwipe(currentHit, facingSign, isHeavy);
        }

        // Crisp forward combat step-in on ground OR aerial juggle stall in mid-air!
        if (rb != null && controller != null)
        {
            if (controller.IsGrounded && !controller.IsSliding)
            {
                float stepSpeed = isHeavy ? (isFinisher ? 8.5f : 5.2f) : (isFinisher ? 9.5f : 6.5f);
                rb.linearVelocity = new Vector3(facingSign * stepSpeed, rb.linearVelocity.y, 0f);
            }
            else if (!controller.IsGrounded && !controller.IsFlying && !controller.IsGroundSlamming)
            {
                // Brief anime air-hang so you can juggle floating enemies cleanly!
                rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.75f + facingSign * 2.2f, Mathf.Max(rb.linearVelocity.y, 3.4f), 0f);
            }
        }

        // Sync slash arc, SFX, and hitbox to the exact arm-whip frame (~0.06s Katana / ~0.095s Greatsword)
        float whipDelay = hasMixamoSwordStates ? (isHeavy ? 0.095f : 0.062f) : 0f;
        StartCoroutine(ExecuteWhipSyncRoutine(whipDelay, facingSign, currentHit, isHeavy, isFinisher));
    }

    private IEnumerator ExecuteWhipSyncRoutine(float delay, float facingSign, int currentHit, bool isHeavy, bool isFinisher)
    {
        if (delay > 0.001f)
            yield return new WaitForSeconds(delay);

        // Play crisp weapon swing audio right on the whip!
        if (isHeavy) AnimeAudioManager.PlayGreatswordSwing(currentHit);
        else AnimeAudioManager.PlayKatanaSwing(currentHit);

        // Spawn sweeping HDR curved anime blade arc in exact sync with the blade passing mid-swing!
        Vector3 slashCenter = transform.position + new Vector3(facingSign * (isHeavy ? 1.55f : 1.25f), 1.15f, 0f);
        StartCoroutine(SpawnSwordArcRoutine(slashCenter, facingSign, currentHit, isHeavy));

        // Subtle wind tremor on heavy finishers
        if (isFinisher)
        {
            AnimeVFXLibrary.TriggerGrassWave(slashCenter, 0.35f, isHeavy ? 14f : 9f, 0.38f, isHeavy ? 1.75f : 1.15f, 3.4f, facingSign);
            if (isHeavy) AnimeBloodFX.SpawnTreeLeafBurst(slashCenter, Vector3.right * facingSign, 7f, 0.85f);
        }

        // Perform hit detection for enemies & parryable projectiles
        PerformMeleeHitCheck(facingSign, currentHit, isHeavy, isFinisher);
    }

    private void PerformMeleeHitCheck(float facingSign, int hitIndex, bool isHeavy, bool isFinisher)
    {
        float reach = isHeavy ? greatswordReach : katanaReach;
        float radius = isHeavy ? greatswordHitRadius : katanaHitRadius;
        Vector3 hitOrigin = transform.position + new Vector3(facingSign * (reach * 0.56f), 1.12f, 0f);

        Collider[] hits = Physics.OverlapSphere(hitOrigin, radius, ~0, QueryTriggerInteraction.Collide);

        var hitEnemies = new HashSet<EnemyBaseAI>();
        var parriedBolts = new HashSet<ArcaneProjectile>();

        foreach (Collider col in hits)
        {
            if (col == null || col.transform.root == transform.root) continue;

            // 1. Sword Parry incoming arcane bolts!
            ArcaneProjectile proj = col.GetComponentInParent<ArcaneProjectile>();
            if (proj != null && !proj.isDeflected && !parriedBolts.Contains(proj))
            {
                parriedBolts.Add(proj);
                Vector3 deflectDir = new Vector3(facingSign, 0.12f, 0f).normalized;
                if (proj.Deflect(deflectDir, transform))
                {
                    AnimeAudioManager.PlaySwordParry();
                    if (smoothCam != null) smoothCam.TriggerSlashImpact(deflectDir, 0.34f);
                    if (CombatArenaManager.Instance != null)
                        CombatArenaManager.Instance.ShowBanner("SWORD PARRY!!", new Color(1f, 0.86f, 0.32f), 1.1f);
                }
                continue;
            }

            if (col.isTrigger) continue;

            // 2. Strike enemies!
            EnemyBaseAI enemy = col.GetComponentInParent<EnemyBaseAI>();
            if (enemy != null && !enemy.IsDead && !hitEnemies.Contains(enemy))
            {
                hitEnemies.Add(enemy);
            }
        }

        int landedHits = 0;
        int dmg = isHeavy
            ? (hitIndex == 0 ? 1 : (hitIndex == 1 ? 2 : 3))
            : (hitIndex == 2 ? 2 : 1);
        float knockX = isHeavy
            ? (isFinisher ? 11.5f : 6.5f)
            : (isFinisher ? 8.0f : 4.2f);
        float launchY = isFinisher
            ? (isHeavy ? 13.5f : 11.8f)
            : (hitIndex == 1 ? 5.8f : 2.2f);
        bool canBreakShield = isHeavy && isFinisher;

        Vector3 hitDir = new Vector3(facingSign, isFinisher ? 0.45f : 0.12f, 0f).normalized;

        foreach (EnemyBaseAI enemy in hitEnemies)
        {
            if (enemy.TakeMeleeHit(dmg, hitDir, knockX, launchY, canBreakShield, isFinisher, isHeavy))
                landedHits++;
        }

        if (landedHits > 0)
        {
            AnimeAudioManager.PlaySwordHit(isHeavy || isFinisher);
            if (smoothCam != null)
                smoothCam.TriggerSlashImpact(hitDir, (isHeavy ? 0.34f : 0.20f) * (isFinisher ? 1.45f : 1f));
            if (postFX != null && (isFinisher || isHeavy))
                postFX.TriggerSliceImpact(isFinisher ? 0.65f : 0.35f);

            float hitStop = isFinisher ? (isHeavy ? 0.055f : 0.042f) : (isHeavy ? 0.032f : 0.022f);
            StartCoroutine(MeleeHitStopRoutine(hitStop));
        }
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
            : (transform.GetChild(0) != null && transform.GetChild(0).eulerAngles.y > 180f ? -1f : 1f);
    }

    private IEnumerator MeleeHitStopRoutine(float duration)
    {
        if (Time.timeScale <= 0.08f) yield break;
        float prev = Time.timeScale;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        if (!GamePauseMenu.IsPaused && (controller == null || !controller.isCleaveTimeStopped) && Time.timeScale < 0.1f)
            Time.timeScale = Mathf.Clamp(prev, 0.5f, 1f);
    }

    // ==================== SUMMONED ANIME BLADE VISUALS ====================

    private void MaterializeWeapon(bool flash)
    {
        weaponVisibleTimer = dissolveIdleDelay;
        bool freshSummon = !weaponMaterialized;
        if (!weaponMaterialized)
        {
            weaponMaterialized = true;
            weaponSummonScale = 0.05f;
        }
        else if (flash)
        {
            weaponSummonScale = 0.12f;
        }
        SetWeaponVisualActive(true);

        if ((flash || freshSummon) && weaponAnchor != null)
        {
            SpawnSwordSummonVFX(activeSword == SwordType.Greatsword);
        }
    }

    private void SetWeaponVisualActive(bool active)
    {
        if (katanaVisual != null) katanaVisual.SetActive(active && activeSword == SwordType.Katana);
        if (greatswordVisual != null) greatswordVisual.SetActive(active && activeSword == SwordType.Greatsword);
    }

    private void UpdateWeaponMaterializeVisual(float dt)
    {
        bool suppressDrawnPose = (controller != null && (controller.IsFlying || controller.IsWallSliding || controller.IsGroundSlamming))
            || (animeJuice != null && animeJuice.IsSpellOrWallArmIKActive);

        if (anim != null)
            SetAnimBoolSafe("IsWeaponDrawn", weaponMaterialized && !suppressDrawnPose);

        if (!weaponMaterialized || weaponAnchor == null) return;

        weaponVisibleTimer -= dt;
        if (weaponVisibleTimer > 0f)
        {
            // Hilt locks in instantly while blade shoots lengthwise out of mana like a forged anime weapon!
            weaponSummonScale = Mathf.Lerp(weaponSummonScale, 1f, 1f - Mathf.Exp(-28f * dt));
            float xz = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(weaponSummonScale * 1.8f));
            weaponAnchor.localScale = new Vector3(xz, weaponSummonScale, xz);
        }
        else
        {
            weaponSummonScale = Mathf.MoveTowards(weaponSummonScale, 0f, dt * 6.5f);
            weaponAnchor.localScale = new Vector3(Mathf.Max(0.15f, weaponSummonScale), weaponSummonScale, Mathf.Max(0.15f, weaponSummonScale));
            if (weaponSummonScale <= 0.01f)
            {
                SpawnSwordDissolveBurst(activeSword == SwordType.Greatsword);
                weaponMaterialized = false;
                SetWeaponVisualActive(false);
                if (anim != null) SetAnimBoolSafe("IsWeaponDrawn", false);
            }
        }
    }

    private void SpawnSwordSummonVFX(bool isGreatsword)
    {
        Vector3 hiltPos = weaponAnchor.position;
        Vector3 bladeDir = weaponAnchor.up;
        Quaternion ringRot = Quaternion.LookRotation(bladeDir.sqrMagnitude > 0.01f ? bladeDir : Vector3.up);

        Color coreHDR = isGreatsword ? new Color(5.5f, 3.2f, 7f, 1f) : new Color(7f, 5.5f, 3.2f, 1f);
        Color glowHDR = isGreatsword ? new Color(4.8f, 0.45f, 6.2f, 1f) : new Color(6.5f, 1.1f, 0.22f, 1f);
        Color lightCol = isGreatsword ? new Color(0.88f, 0.25f, 1f) : new Color(1f, 0.45f, 0.14f);

        // 1. Dual expanding arcane rune summon rings radiating around the hilt & blade!
        AnimeVFXLibrary.SpawnKineticRing(hiltPos, ringRot, glowHDR, 0.14f, isGreatsword ? 2.4f : 1.85f, 0.28f);
        AnimeVFXLibrary.SpawnKineticRing(hiltPos + bladeDir * 0.45f, ringRot, coreHDR, 0.10f, isGreatsword ? 1.75f : 1.35f, 0.22f);

        // 2. Crisp HDR star flare + screen-space air distortion pop at the hand!
        AnimeVFXLibrary.SpawnImpactFlare(
            hiltPos + Vector3.back * 0.35f,
            coreHDR,
            glowHDR,
            isGreatsword ? 2.8f : 2.15f,
            0.24f,
            withDistortionRing: true
        );

        // 3. Dynamic HDR light flash illuminating character & meadow
        AnimeVFXLibrary.SpawnFlashLight(hiltPos + Vector3.back * 0.55f, lightCol, isGreatsword ? 11f : 8.5f, 8.5f, 0.24f);

        // 4. Forging spark needles & rising mana embers erupting along the entire length of the blade!
        GameObject fx = new GameObject("SwordSummonSparks");
        fx.transform.position = hiltPos + bladeDir * (isGreatsword ? 0.72f : 0.55f);
        fx.transform.rotation = ringRot;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 11.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, lightCol);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.18f, 0.18f, isGreatsword ? 1.6f : 1.2f);

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.065f;
        ren.lengthScale = 2.4f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 27;

        ps.Emit(isGreatsword ? 34 : 24);
        Destroy(fx, 0.85f);
    }

    private void SpawnSwordDissolveBurst(bool isGreatsword)
    {
        if (weaponAnchor == null) return;
        Vector3 mid = weaponAnchor.position + weaponAnchor.up * 0.55f;
        Color tint = isGreatsword ? new Color(0.85f, 0.25f, 1f, 0.9f) : new Color(1f, 0.48f, 0.15f, 0.9f);

        GameObject fx = new GameObject("SwordDissolveEmbers");
        fx.transform.position = mid;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.72f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
        main.gravityModifier = -0.35f;
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, tint);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.45f;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 25;

        ps.Emit(18);
        Destroy(fx, 1.0f);
    }

    private void BuildSummonedSwords()
    {
        Transform handBone = null;
        if (anim != null && anim.isHuman)
            handBone = anim.GetBoneTransform(HumanBodyBones.RightHand);

        GameObject anchorObj = new GameObject("SummonedSwordAnchor");
        anchorObj.transform.SetParent(handBone != null ? handBone : transform, false);

        if (handBone != null)
        {
            // Compute exact anatomically aligned palm grip from Vampire A Lusth's finger bones:
            // +Y = blade length (out index/thumb side of fist, tilted slightly forward for natural katana/greatsword hold)
            // +Z = sharp glowing cutting edge (pointing straight forward out the knuckles along the swing plane!)
            Transform mid = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Transform idx = anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            Transform lit = anim.GetBoneTransform(HumanBodyBones.RightLittleProximal);

            if (mid != null && idx != null && lit != null)
            {
                Vector3 fingersLocal = handBone.InverseTransformDirection((mid.position - handBone.position).normalized);
                Vector3 pinkyToIndex = handBone.InverseTransformDirection((idx.position - lit.position).normalized);
                Vector3 bladeUpLocal = Vector3.Slerp(pinkyToIndex, fingersLocal, 0.16f).normalized;
                Vector3 edgeForwardLocal = Vector3.ProjectOnPlane(fingersLocal, bladeUpLocal).normalized;

                anchorObj.transform.localPosition = handBone.InverseTransformPoint((handBone.position + mid.position) * 0.5f);
                anchorObj.transform.localRotation = Quaternion.LookRotation(edgeForwardLocal, bladeUpLocal);
            }
            else
            {
                anchorObj.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                anchorObj.transform.localRotation = Quaternion.Euler(296f, 90f, 0f);
            }
        }
        else
        {
            anchorObj.transform.localPosition = new Vector3(0.4f, 1.1f, 0.3f);
            anchorObj.transform.localRotation = Quaternion.identity;
        }
        weaponAnchor = anchorObj.transform;

        Shader toonShader = Shader.Find("MagicGame/StylizedLowPolyToon") ?? Shader.Find("Universal Render Pipeline/Lit");
        matDarkMetal = MakeSwordMat(toonShader, new Color(0.11f, 0.10f, 0.15f), new Color(0.04f, 0.03f, 0.08f), new Color(0.9f, 0.3f, 0.35f), Color.black);
        matSteel = MakeSwordMat(toonShader, new Color(0.68f, 0.72f, 0.80f), new Color(0.28f, 0.30f, 0.42f), Color.white, Color.black);
        matBronze = MakeSwordMat(toonShader, new Color(0.72f, 0.54f, 0.24f), new Color(0.32f, 0.22f, 0.10f), new Color(1f, 0.85f, 0.45f), Color.black);
        matKatanaGlow = MakeSwordMat(toonShader, new Color(1f, 0.22f, 0.12f), new Color(0.5f, 0.05f, 0.05f), Color.white, new Color(5.2f, 0.85f, 0.22f));
        matGreatswordRune = MakeSwordMat(toonShader, new Color(0.88f, 0.18f, 0.92f), new Color(0.35f, 0.04f, 0.45f), Color.white, new Color(4.6f, 0.55f, 5.4f));

        katanaVisual = BuildCrimsonKatana(weaponAnchor);
        greatswordVisual = BuildDemonGreatsword(weaponAnchor);
    }

    private Material MakeSwordMat(Shader s, Color baseCol, Color shadowCol, Color rimCol, Color emission)
    {
        Material m = new Material(s);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", shadowCol);
        if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", rimCol);
        if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", 0.65f);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
        return m;
    }

    private GameObject BuildCrimsonKatana(Transform parent)
    {
        GameObject root = new GameObject("CrimsonKatana");
        root.transform.SetParent(parent, false);

        // Two-handed wrapped anime katana hilt + pommel so both hands grip cleanly!
        AddSwordPart(root.transform, PrimitiveType.Cube, "Hilt", new Vector3(0f, -0.19f, 0f), new Vector3(0.044f, 0.40f, 0.050f), Quaternion.identity, matDarkMetal);
        AddSwordPart(root.transform, PrimitiveType.Cube, "Pommel", new Vector3(0f, -0.40f, 0f), new Vector3(0.058f, 0.045f, 0.062f), Quaternion.identity, matBronze);
        // Ornate tsuba guard
        AddSwordPart(root.transform, PrimitiveType.Cube, "Tsuba", new Vector3(0f, 0.02f, 0f), new Vector3(0.15f, 0.026f, 0.17f), Quaternion.Euler(0f, 45f, 0f), matBronze);
        // Dark obsidian spine + slightly angled upper curve
        AddSwordPart(root.transform, PrimitiveType.Cube, "BladeLower", new Vector3(0f, 0.48f, -0.008f), new Vector3(0.024f, 0.92f, 0.060f), Quaternion.identity, matDarkMetal);
        AddSwordPart(root.transform, PrimitiveType.Cube, "BladeUpper", new Vector3(0f, 1.12f, -0.034f), new Vector3(0.020f, 0.46f, 0.050f), Quaternion.Euler(-5f, 0f, 0f), matDarkMetal);
        // Razor glowing crimson-gold cutting edge
        AddSwordPart(root.transform, PrimitiveType.Cube, "GlowEdgeLower", new Vector3(0f, 0.49f, 0.026f), new Vector3(0.011f, 0.90f, 0.024f), Quaternion.identity, matKatanaGlow);
        AddSwordPart(root.transform, PrimitiveType.Cube, "GlowEdgeUpper", new Vector3(0f, 1.15f, 0.002f), new Vector3(0.009f, 0.48f, 0.024f), Quaternion.Euler(-5f, 0f, 0f), matKatanaGlow);

        return root;
    }

    private GameObject BuildDemonGreatsword(Transform parent)
    {
        GameObject root = new GameObject("DemonGreatsword");
        root.transform.SetParent(parent, false);

        // Heavy two-hand grip + spiked pommel
        AddSwordPart(root.transform, PrimitiveType.Cube, "Hilt", new Vector3(0f, -0.22f, 0f), new Vector3(0.056f, 0.44f, 0.062f), Quaternion.identity, matDarkMetal);
        AddSwordPart(root.transform, PrimitiveType.Cube, "Pommel", new Vector3(0f, -0.46f, 0f), new Vector3(0.095f, 0.08f, 0.095f), Quaternion.Euler(0f, 45f, 45f), matBronze);
        // Massive horned Black Clover crossguard
        AddSwordPart(root.transform, PrimitiveType.Cube, "Crossguard", new Vector3(0f, 0.03f, 0f), new Vector3(0.11f, 0.075f, 0.44f), Quaternion.identity, matBronze);
        // Huge notched matte-black broadblade
        AddSwordPart(root.transform, PrimitiveType.Cube, "BroadBladeBase", new Vector3(0f, 0.68f, 0f), new Vector3(0.044f, 1.24f, 0.28f), Quaternion.identity, matDarkMetal);
        AddSwordPart(root.transform, PrimitiveType.Cube, "BroadBladeTip", new Vector3(0f, 1.48f, 0f), new Vector3(0.036f, 0.46f, 0.22f), Quaternion.Euler(0f, 0f, 0f), matDarkMetal);
        AddSwordPart(root.transform, PrimitiveType.Cube, "SteelCenterRidge", new Vector3(0f, 0.78f, 0f), new Vector3(0.056f, 1.32f, 0.075f), Quaternion.identity, matSteel);
        // Glowing anti-magic crimson-violet runes along the blade
        AddSwordPart(root.transform, PrimitiveType.Cube, "RuneCore1", new Vector3(0f, 0.42f, 0f), new Vector3(0.064f, 0.14f, 0.14f), Quaternion.Euler(45f, 0f, 0f), matGreatswordRune);
        AddSwordPart(root.transform, PrimitiveType.Cube, "RuneCore2", new Vector3(0f, 0.86f, 0f), new Vector3(0.064f, 0.16f, 0.16f), Quaternion.Euler(45f, 0f, 0f), matGreatswordRune);
        AddSwordPart(root.transform, PrimitiveType.Cube, "RuneEdge", new Vector3(0f, 0.85f, 0.145f), new Vector3(0.016f, 1.48f, 0.032f), Quaternion.identity, matGreatswordRune);

        return root;
    }

    private void AddSwordPart(Transform parent, PrimitiveType type, string partName, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = partName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;
        obj.transform.localScale = scale;
        Destroy(obj.GetComponent<Collider>());
        var r = obj.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ==================== SWEEPING CURVED ANIME SLASH ARC VFX ====================

    private IEnumerator SpawnSwordArcRoutine(Vector3 center, float facingSign, int hitIndex, bool isHeavy)
    {
        GameObject arcObj = new GameObject("AnimeSwordSlashArc");
        Mesh mesh = new Mesh { name = "SwordSlashArcMesh" };
        MeshFilter mf = arcObj.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        Color coreHDR = isHeavy ? new Color(6f, 4.2f, 6.5f, 1f) : new Color(6.5f, 5.8f, 4.8f, 1f);
        Color edgeHDR = isHeavy ? new Color(5.5f, 0.45f, 4.8f, 1f) : new Color(6.5f, 0.9f, 0.18f, 1f);

        Material mat = AnimeVFXLibrary.CreateEnergySlashMaterial(
            coreHDR,
            edgeHDR,
            new Vector2(4.2f, 2.0f),
            new Vector2(-9f, 0.5f),
            0.26f,
            0.78f,
            0.12f
        );

        MeshRenderer mr = arcObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sortingOrder = 26;

        // Distinct anime slash angle per combo hit (Hit 1 = downward slash, Hit 2 = reverse upward, Hit 3 = massive vertical crescent!)
        float radius = isHeavy ? 2.85f : 2.15f;
        float thickness = isHeavy ? 1.15f : 0.72f;
        float startAng, endAng;
        if (hitIndex == 0)
        {
            startAng = facingSign > 0f ? 68f : 112f;
            endAng = facingSign > 0f ? -62f : 242f;
        }
        else if (hitIndex == 1)
        {
            startAng = facingSign > 0f ? -72f : 252f;
            endAng = facingSign > 0f ? 82f : 98f;
        }
        else
        {
            radius *= 1.25f;
            thickness *= 1.35f;
            startAng = facingSign > 0f ? 115f : 65f;
            endAng = facingSign > 0f ? -95f : 275f;
        }

        int dissolveId = Shader.PropertyToID("_Dissolve");
        float duration = isHeavy ? 0.24f : 0.18f;
        float elapsed = 0f;
        const int segs = 16;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float sweep = 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 2.1f), 3f);
            float fade = 1f - (t * t);

            if (mat.HasProperty(dissolveId))
                mat.SetFloat(dissolveId, Mathf.Pow(t, 1.25f));

            float curEnd = Mathf.Lerp(startAng, endAng, sweep);
            float curStart = Mathf.Lerp(startAng, curEnd, Mathf.Clamp01((t - 0.18f) * 1.15f));

            BuildArcMesh(mesh, center + Vector3.back * 0.45f, curStart, curEnd, radius - thickness * fade, radius, segs, fade);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        Destroy(mat);
        Destroy(mesh);
        Destroy(arcObj);
    }

    private void BuildArcMesh(Mesh mesh, Vector3 center, float startDeg, float endDeg, float innerR, float outerR, int segs, float alpha)
    {
        Vector3[] verts = new Vector3[(segs + 1) * 2];
        Vector2[] uvs = new Vector2[(segs + 1) * 2];
        Color[] cols = new Color[(segs + 1) * 2];
        int[] tris = new int[segs * 6];

        for (int i = 0; i <= segs; i++)
        {
            float u = (float)i / segs;
            float rad = Mathf.Lerp(startDeg, endDeg, u) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);

            // Taper tip & tail smoothly like a razor anime crescent
            float taper = Mathf.Sin(u * Mathf.PI);
            float localInner = Mathf.Lerp(outerR, innerR, taper);

            verts[i * 2] = center + dir * localInner;
            verts[i * 2 + 1] = center + dir * outerR;
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
            Color c = new Color(1f, 1f, 1f, alpha * taper);
            cols[i * 2] = c;
            cols[i * 2 + 1] = c;

            if (i < segs)
            {
                int b = i * 6;
                int v = i * 2;
                tris[b] = v;
                tris[b + 1] = v + 1;
                tris[b + 2] = v + 3;
                tris[b + 3] = v;
                tris[b + 4] = v + 3;
                tris[b + 5] = v + 2;
            }
        }

        mesh.Clear();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = cols;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    private void SetAnimBoolSafe(string param, bool val)
    {
        foreach (var p in anim.parameters)
            if (p.name == param) { anim.SetBool(param, val); return; }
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
