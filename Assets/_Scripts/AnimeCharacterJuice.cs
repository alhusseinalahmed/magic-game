using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AnimeCharacterJuice : MonoBehaviour
{
    [Header("References")]
    public Rigidbody playerRigidbody;
    public Transform rightHandBone;
    public Material trailMaterial;

    [Header("Anime Squash & Stretch")]
    public Vector3 jumpStretchScale = new Vector3(0.82f, 1.24f, 0.82f);
    public Vector3 landSquashScale = new Vector3(1.26f, 0.74f, 1.26f);
    public float springStiffness = 260f;
    public float springDamping = 18f;

    [Header("Velocity, Flip & Wall-Brace Feel")]
    public float maxRunLeanAngle = 14f;
    public float maxAirPitchAngle = 10f;
    public float leanSmoothSpeed = 14f;
    public float facingTurnSpeed = 24f;
    public float doubleJumpFlipDuration = 0.28f;
    public float flipPivotHeight = 1.0f;
    public float wallSlideLeanAngle = -14f;
    public float wallJumpKickPitch = 24f;
    [Range(0f, 1f)] public float wallBraceIKWeight = 0.88f;
    [ColorUsage(true, true)] public Color doubleJumpRingColor = new Color(0.55f, 3.2f, 5.5f, 1f);
    [ColorUsage(true, true)] public Color doubleJumpAccentColor = new Color(4.5f, 2.6f, 0.45f, 1f);

    [Header("Rocket Ground-Slam Dive & Hero Landing")]
    public float slamDivePitch = 28f;
    public float slamHeroLandDuration = 0.22f;
    public float slamHeroLandHipDrop = 0.50f;
    public float slamCameraShake = 0.48f;
    public float slamHitStopDuration = 0.04f;
    [ColorUsage(true, true)] public Color slamImpactCoreColor = new Color(6f, 4.5f, 2f, 1f);
    [ColorUsage(true, true)] public Color slamImpactRingColor = new Color(6f, 1.8f, 0.22f, 1f);
    [ColorUsage(true, true)] public Color slamImpactCyanAccent = new Color(0.5f, 3.4f, 6f, 1f);

    [Header("Crouch IK, Landing Dip & Spell Spine Recoil")]
    public float crouchHipDrop = 0.40f;
    public float maxLandingDip = 0.28f;
    public float landingDipStiffness = 220f;
    public float landingDipDamping = 20f;
    public float turnaroundSkidTilt = -16f;
    public float cleaveSpineTwistYaw = 22f;
    public float aardSpineRecoilPitch = -18f;
    public float spineRecoilRecoverySpeed = 12f;

    [Header("Head / Upper-Chest Look IK")]
    public float lookIKBlendSpeed = 20f;
    [Range(0f, 0.5f)] public float spineLookWeight = 0.15f;

    [Header("Spell Arm IK & Cleave Swipe")]
    public bool enableSpellArmIK = true;
    [Range(0f, 1f)] public float maxArmIKWeight = 0.95f;
    [Range(0.45f, 1f)] public float aimReachFraction = 0.84f;
    [Range(0.15f, 0.8f)] public float cleaveSwipeArcFraction = 0.68f;
    public float armIKBlendInSpeed = 24f;
    public float armIKBlendOutSpeed = 10f;
    public float cleaveSwipeDuration = 0.12f;
    public float cleaveFollowThroughHold = 0.08f;
    public float aardThrustDuration = 0.16f;
    [Range(0f, 1f)] public float elbowHintWeight = 0.6f;
    public bool useBothHandsForAard = true;

    [Header("Glowing Hand Slash Trail")]
    [ColorUsage(true, true)] public Color cleaveTrailColor = new Color(6f, 1.6f, 0.2f, 1f);
    [ColorUsage(true, true)] public Color aardTrailColor = new Color(0.5f, 3.5f, 7f, 1f);
    public float trailActiveDuration = 0.26f;

    [Header("High-Speed Anime Afterimages & Movement VFX")]
    public bool enableAfterimages = true;
    public float afterimageSpeedThreshold = 12.2f;
    public float afterimageSpawnInterval = 0.065f;
    public float afterimageLifetime = 0.22f;
    [ColorUsage(true, true)] public Color sprintAfterimageColor = new Color(0.35f, 2.6f, 5.5f, 1f);
    [ColorUsage(true, true)] public Color slideAfterimageColor = new Color(4.5f, 1.6f, 0.25f, 1f);

    private enum ArmIKMode
    {
        None,
        CleaveAim,
        CleaveSwipe,
        AardAim,
        AardThrust
    }

    private Animator anim;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;
    private TrailRenderer handTrail;
    private ParticleSystem handChargeAura;
    private ParticleSystem slideSparks;
    private ParticleSystem wallSlideSparks;
    private ParticleSystem slamDiveWindFX;
    private ParticleSystem superChargeParticles;
    private ParticleSystem vampireHoverParticles;
    private Transform magicBroomRoot;
    private ParticleSystem broomTailSparkles;
    private float broomScaleCurrent;
    private bool isSuperChargingVFX;
    private bool superChargePeakFlashed;
    private bool isHoveringVFX;
    private float hoverIKWeight;
    private float hoverGhostTimer;
    private Vector2 currentFlightVel;
    private bool isFlightBoostingVFX;
    private float flightBankPitchCurrent;
    private float superJumpPoseTimer;
    private float superJumpPoseWeight;
    private SkinnedMeshRenderer[] skinnedMeshes;
    private float afterimageTimer;
    private bool isSlidingVFX;
    private bool isCrouchingVFX;
    private bool isWallSlidingVFX;
    private bool isGroundSlammingVFX;
    private float slamHeroLandTimer;
    private float slamHeroLandWeight;
    private float footstepDistanceAccum;
    private Karlson2DController parentController;
    private int wallSlideDir;
    private Vector3 wallSlideContactWorld;
    private float currentWallBraceIKWeight;

    private float crouchIKWeight;
    private float landingDipOffset;
    private float landingDipVelocity;
    private float footSoleOffset = 0.09f;
    private Transform leftFootBone;
    private Transform rightFootBone;
    private Transform spineRecoilBone;
    private float spineRecoilPitch;
    private float spineTwistYaw;
    private float skidTiltCurrent;

    private Vector3 baseLocalPos;
    private float currentFacingY = 90f;
    private float targetFacingY = 90f;
    private float currentPitchX;
    private float wallJumpKickPitchCurrent;
    private bool isFlipping;
    private float flipElapsed;

    private Transform rightUpperArmBone;
    private Transform rightLowerArmBone;
    private Transform leftUpperArmBone;
    private float armLength = 0.62f;

    private Vector3 baseLocalScale;
    private Vector3 scaleOffset;
    private Vector3 scaleVelocity;

    private bool isAimingLook;
    private Vector3 worldAimPoint;
    private float currentLookIKWeight;
    private float trailTimer;

    private ArmIKMode armIKMode = ArmIKMode.None;
    private ArmIKMode lastActiveArmMode = ArmIKMode.CleaveAim;
    private float currentRightArmIKWeight;
    private float currentLeftArmIKWeight;

    private Vector3 cleaveStartWorld;
    private Vector3 cleaveEndWorld;
    private Vector3 swipeMidDir = Vector3.right;
    private Vector3 swipeSlashDir = Vector3.down;
    private float swipeStartS;
    private float currentSwipeS;
    private float actionElapsed;
    private Vector3 aardAimDir = Vector3.right;

    private Vector3 smoothedAimDir = Vector3.right;
    private Vector3 smoothedSlashDir = Vector3.zero;
    private float smoothedWindUpS;
    private bool aimFilterInitialized;

    private void Awake()
    {
        anim = GetComponent<Animator>();
        baseLocalScale = transform.localScale;
        baseLocalPos = transform.localPosition;
        currentFacingY = transform.localEulerAngles.y;
        targetFacingY = currentFacingY;

        if (playerRigidbody == null)
            playerRigidbody = GetComponentInParent<Rigidbody>();
        parentController = GetComponentInParent<Karlson2DController>();

        Camera cam = Camera.main;
        if (cam != null)
            smoothCam = cam.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();

        if (anim.isHuman)
        {
            if (rightHandBone == null)
                rightHandBone = anim.GetBoneTransform(HumanBodyBones.RightHand);

            rightUpperArmBone = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightLowerArmBone = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftUpperArmBone = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftFootBone = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFootBone = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            spineRecoilBone = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (spineRecoilBone == null)
                spineRecoilBone = anim.GetBoneTransform(HumanBodyBones.Chest);

            if (leftFootBone != null)
            {
                float sole = leftFootBone.position.y - transform.position.y;
                if (sole >= 0.02f && sole < 0.35f)
                    footSoleOffset = sole;
            }

            if (rightUpperArmBone != null && rightLowerArmBone != null && rightHandBone != null)
            {
                float measured = Vector3.Distance(rightUpperArmBone.position, rightLowerArmBone.position)
                               + Vector3.Distance(rightLowerArmBone.position, rightHandBone.position);
                if (measured > 0.15f)
                    armLength = measured;
            }
        }

        skinnedMeshes = GetComponentsInChildren<SkinnedMeshRenderer>();
        SetupHandTrail();
        SetupHandChargeAura();
        SetupSlideSparks();
        SetupWallSlideSparks();
        SetupSlamDiveWindFX();
        SetupSuperChargeParticles();
        SetupVampireHoverParticles();
    }

    private void SetupVampireHoverParticles()
    {
        GameObject obj = new GameObject("VampireHoverMist");
        obj.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
        obj.transform.localPosition = new Vector3(0f, 0.35f, -0.08f);

        vampireHoverParticles = obj.AddComponent<ParticleSystem>();
        vampireHoverParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = vampireHoverParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
        main.gravityModifier = -0.32f; // Dark crimson-violet mist floats upward around the vampire's cloak!
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.75f, 0.08f, 0.28f, 0.85f),
            new Color(0.28f, 0.06f, 0.48f, 0.78f)
        );
        main.maxParticles = 60;

        var em = vampireHoverParticles.emission;
        em.rateOverTime = 36f;

        var sh = vampireHoverParticles.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.62f;

        var noise = vampireHoverParticles.noise;
        noise.enabled = true;
        noise.strength = 1.25f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = 1.1f;

        var colLife = vampireHoverParticles.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.95f, 0.14f, 0.34f), 0f),
                new GradientColorKey(new Color(0.38f, 0.06f, 0.52f), 0.6f),
                new GradientColorKey(new Color(0.12f, 0.02f, 0.18f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.2f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var ren = vampireHoverParticles.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 21;
    }

    private void SetupSuperChargeParticles()
    {
        GameObject obj = new GameObject("SuperJumpChargeVortex");
        obj.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
        obj.transform.localPosition = new Vector3(0f, 0.2f, -0.1f);

        superChargeParticles = obj.AddComponent<ParticleSystem>();
        superChargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = superChargeParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.45f, 0.96f, 1f, 1f),
            new Color(1f, 0.84f, 0.28f, 0.95f)
        );
        main.maxParticles = 64;

        var em = superChargeParticles.emission;
        em.rateOverTime = 38f;

        var sh = superChargeParticles.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 1.25f;
        sh.radiusThickness = 0.35f;

        var vel = superChargeParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.radial = -2.8f;
        vel.orbitalY = 6.2f;
        vel.y = 2.4f;

        var ren = superChargeParticles.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.055f;
        ren.lengthScale = 2.0f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 25;
    }

    private void SetupHandTrail()
    {
        if (rightHandBone == null) return;

        GameObject trailObj = new GameObject("AnimeHandTrail");
        trailObj.transform.SetParent(rightHandBone, false);
        trailObj.transform.localPosition = Vector3.zero;

        handTrail = trailObj.AddComponent<TrailRenderer>();
        handTrail.time = 0.2f;
        handTrail.minVertexDistance = 0.03f;
        handTrail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.42f),
            new Keyframe(0.35f, 0.28f),
            new Keyframe(1f, 0f)
        );
        handTrail.textureMode = LineTextureMode.Stretch;
        handTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        handTrail.receiveShadows = false;
        handTrail.sortingOrder = 24;
        handTrail.sharedMaterial = AnimeVFXLibrary.HandTrailMat;
        handTrail.emitting = false;
    }

    private void SetupHandChargeAura()
    {
        if (rightHandBone == null) return;

        GameObject auraObj = new GameObject("HandChargeAura");
        auraObj.transform.SetParent(rightHandBone, false);
        auraObj.transform.localPosition = Vector3.zero;

        handChargeAura = auraObj.AddComponent<ParticleSystem>();
        handChargeAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = handChargeAura.main;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.maxParticles = 32;

        var emission = handChargeAura.emission;
        emission.rateOverTime = 40f;

        var shape = handChargeAura.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.14f;

        var sizeLife = handChargeAura.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var ren = handChargeAura.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
        ren.sortingOrder = 26;
    }

    private void SetupSlideSparks()
    {
        GameObject slideObj = new GameObject("SlideFrictionSparks");
        slideObj.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
        slideObj.transform.localPosition = new Vector3(0f, 0.08f, -0.15f);

        slideSparks = slideObj.AddComponent<ParticleSystem>();
        slideSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = slideSparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.gravityModifier = 0.7f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.96f, 0.75f, 1f),
            new Color(1f, 0.55f, 0.15f, 1f)
        );

        var emission = slideSparks.emission;
        emission.rateOverTime = 45f;

        var shape = slideSparks.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = 0.12f;

        var ren = slideSparks.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.06f;
        ren.lengthScale = 2.1f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 22;
    }

    private void SetupSlamDiveWindFX()
    {
        GameObject obj = new GameObject("GroundSlamDiveWind");
        obj.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
        obj.transform.localPosition = new Vector3(0f, 0.6f, -0.2f);
        obj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // Shoot streaks upward as player rockets downward

        slamDiveWindFX = obj.AddComponent<ParticleSystem>();
        slamDiveWindFX.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = slamDiveWindFX.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.92f, 0.65f, 1f),
            new Color(1f, 0.45f, 0.12f, 0.95f)
        );

        var emission = slamDiveWindFX.emission;
        emission.rateOverTime = 70f;

        var shape = slamDiveWindFX.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.55f;

        var ren = slamDiveWindFX.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.08f;
        ren.lengthScale = 3.0f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 24;
    }

    private void SetupWallSlideSparks()
    {
        GameObject obj = new GameObject("WallSlideFrictionSparks");
        obj.transform.SetParent(transform.parent != null ? transform.parent : transform, false);

        wallSlideSparks = obj.AddComponent<ParticleSystem>();
        wallSlideSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = wallSlideSparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.gravityModifier = 0.55f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.95f, 0.98f, 1.0f, 1f),
            new Color(1.0f, 0.62f, 0.22f, 1f)
        );

        var emission = wallSlideSparks.emission;
        emission.rateOverTime = 34f;

        var shape = wallSlideSparks.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.14f;

        var ren = wallSlideSparks.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.06f;
        ren.lengthScale = 2.0f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 22;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // 1. Damped spring recovery for squash & stretch
        Vector3 springForce = (-springStiffness * scaleOffset) - (springDamping * scaleVelocity);
        scaleVelocity += springForce * dt;
        scaleOffset += scaleVelocity * dt;
        transform.localScale = baseLocalScale + Vector3.Scale(baseLocalScale, scaleOffset);

        // 2. Dynamic anime momentum lean
        UpdateMomentumLean(dt);

        // 3. Smoothly blend head look-at weight
        float targetLook = isAimingLook ? 1f : 0f;
        currentLookIKWeight = Mathf.Lerp(currentLookIKWeight, targetLook, dt * lookIKBlendSpeed);

        // 4. Update procedural spell arm IK & Cleave swipe state
        UpdateArmIKState(dt);

        // 5. Hand trail timer
        if (trailTimer > 0f)
        {
            trailTimer -= dt;
            if (trailTimer <= 0f && handTrail != null)
                handTrail.emitting = false;
        }

        // 6. High-speed anime afterimages & slide spark direction
        UpdateAfterimagesAndSlideVFX(dt);

        // 7. Crouch IK weight, landing knee-dip spring, slide pose hold, and spell spine recoil decay
        UpdatePolishSprings(dt);

        // 8. Velocity-synced stone footsteps
        UpdateFootstepAudio();
    }

    private void UpdateFootstepAudio()
    {
        if (playerRigidbody == null || parentController == null) return;
        bool runningOnGround = parentController.IsGrounded && !isSlidingVFX && !isWallSlidingVFX && !isGroundSlammingVFX;
        float absVx = Mathf.Abs(playerRigidbody.linearVelocity.x);

        if (runningOnGround && absVx > 1.4f && Mathf.Abs(parentController.MoveInput) > 0.05f)
        {
            footstepDistanceAccum += absVx * Time.deltaTime;
            float strideDist = isCrouchingVFX ? 1.65f : 2.45f;
            if (footstepDistanceAccum >= strideDist)
            {
                footstepDistanceAccum = 0f;
                AnimeAudioManager.PlayFootstep();
            }
        }
        else
        {
            footstepDistanceAccum = 1.6f; // First step triggers briskly on takeoff
        }
    }

    private void UpdatePolishSprings(float dt)
    {
        float targetCrouch = isCrouchingVFX ? 1f : 0f;
        crouchIKWeight = Mathf.Lerp(crouchIKWeight, targetCrouch, 1f - Mathf.Exp(-16f * dt));

        float targetHover = isHoveringVFX ? 1f : 0f;
        hoverIKWeight = Mathf.Lerp(hoverIKWeight, targetHover, 1f - Mathf.Exp(-12f * dt));

        // Materialize / vanish the enchanted Magic Flying Broom cleanly!
        if (magicBroomRoot != null)
        {
            broomScaleCurrent = Mathf.Lerp(broomScaleCurrent, targetHover, 1f - Mathf.Exp(-(isHoveringVFX ? 18f : 22f) * dt));
            bool showBroom = broomScaleCurrent > 0.02f;
            if (magicBroomRoot.gameObject.activeSelf != showBroom)
                magicBroomRoot.gameObject.SetActive(showBroom);
            if (showBroom)
            {
                float gentleRoll = Mathf.Sin(Time.time * 5.2f) * 3.5f;
                magicBroomRoot.localScale = Vector3.one * broomScaleCurrent;
                magicBroomRoot.localRotation = Quaternion.Euler(isFlightBoostingVFX ? -4f : 4f, 0f, gentleRoll);
            }
        }

        if (superJumpPoseTimer > 0f)
            superJumpPoseTimer = Mathf.Max(0f, superJumpPoseTimer - dt);
        float targetSuperPose = superJumpPoseTimer > 0f ? 1f : 0f;
        superJumpPoseWeight = Mathf.Lerp(superJumpPoseWeight, targetSuperPose, 1f - Mathf.Exp(-(targetSuperPose > 0f ? 28f : 10f) * dt));

        // Full 8-directional anime flight alignment: upright Male Dynamic Pose when hovering still,
        // smoothly rotating head & body directly along the (vx, vy) flight vector as you fly!
        float targetFlightBank = 0f;
        if (isHoveringVFX)
        {
            float speedMag = currentFlightVel.magnitude;
            float alignBlend = Mathf.InverseLerp(1.5f, 6.2f, speedMag);
            if (alignBlend > 0.01f)
            {
                // Mixamo Flying points horizontally along local +Z; negative pitchX tilts head UP, positive pitchX tilts head DOWN
                float angleDeg = Mathf.Atan2(currentFlightVel.y, Mathf.Max(0.15f, Mathf.Abs(currentFlightVel.x))) * Mathf.Rad2Deg;
                float alignedPitch = Mathf.Clamp(-angleDeg, -82f, 75f);
                targetFlightBank = Mathf.Lerp(-4f, alignedPitch, alignBlend);
            }
            else
            {
                targetFlightBank = -4f; // Subtle eerie arch accentuating Male Dynamic Pose hover
            }
        }
        flightBankPitchCurrent = Mathf.Lerp(flightBankPitchCurrent, targetFlightBank, 1f - Mathf.Exp(-16f * dt));

        if (isHoveringVFX && enableAfterimages && Time.timeScale >= 0.05f)
        {
            hoverGhostTimer -= dt;
            if (hoverGhostTimer <= 0f)
            {
                hoverGhostTimer = isFlightBoostingVFX ? 0.045f : (currentFlightVel.magnitude > 4f ? 0.12f : 0.24f);
                SpawnAfterimageGhost(new Color(2.8f, 0.24f, 0.82f, 1f));
            }
        }
        else
        {
            hoverGhostTimer = 0.05f;
        }

        // Damped spring recovery for weighty landing knee-dip
        float dipForce = (-landingDipStiffness * landingDipOffset) - (landingDipDamping * landingDipVelocity);
        landingDipVelocity += dipForce * dt;
        landingDipOffset += landingDipVelocity * dt;
        if (Mathf.Abs(landingDipOffset) < 0.002f && Mathf.Abs(landingDipVelocity) < 0.02f)
        {
            landingDipOffset = 0f;
            landingDipVelocity = 0f;
        }

        // Recover turnaround skid counter-lean, hero-landing pose, and spell spine twist/recoil
        if (slamHeroLandTimer > 0f)
            slamHeroLandTimer = Mathf.Max(0f, slamHeroLandTimer - dt);

        float targetHeroLand = slamHeroLandTimer > 0f ? 1f : 0f;
        slamHeroLandWeight = Mathf.Lerp(slamHeroLandWeight, targetHeroLand, 1f - Mathf.Exp(-(targetHeroLand > 0f ? 32f : 11f) * dt));

        float recoilDecay = 1f - Mathf.Exp(-spineRecoilRecoverySpeed * dt);
        skidTiltCurrent = Mathf.Lerp(skidTiltCurrent, 0f, 1f - Mathf.Exp(-13f * dt));
        spineRecoilPitch = Mathf.Lerp(spineRecoilPitch, 0f, recoilDecay);
        spineTwistYaw = Mathf.Lerp(spineTwistYaw, 0f, recoilDecay);

        // Hold Running Slide cleanly on its low-slide peak pose so long slides never stand up mid-slide
        if (anim != null)
        {
            if (isSlidingVFX)
            {
                AnimatorStateInfo st = anim.GetCurrentAnimatorStateInfo(0);
                if (st.IsName("Running Slide") && st.normalizedTime >= 0.42f)
                    anim.SetFloat("SlideSpeedMult", 0.02f);
            }
            else
            {
                anim.SetFloat("SlideSpeedMult", 1.25f);
            }
        }
    }

    private void LateUpdate()
    {
        // Additive upper-chest twist/recoil layered cleanly after Animator & IK evaluation
        if (spineRecoilBone != null && (Mathf.Abs(spineRecoilPitch) > 0.05f || Mathf.Abs(spineTwistYaw) > 0.05f))
        {
            spineRecoilBone.localRotation *= Quaternion.Euler(spineRecoilPitch, spineTwistYaw, 0f);
        }
    }

    private void UpdateAfterimagesAndSlideVFX(float dt)
    {
        if (playerRigidbody == null) return;

        float speed = playerRigidbody.linearVelocity.magnitude;
        float vx = playerRigidbody.linearVelocity.x;

        if (slideSparks != null && isSlidingVFX && Mathf.Abs(vx) > 0.5f)
        {
            Vector3 backDir = new Vector3(-Mathf.Sign(vx), 0.45f, 0f).normalized;
            slideSparks.transform.rotation = Quaternion.LookRotation(backDir);
        }

        if (!enableAfterimages || Time.timeScale < 0.05f) return;

        bool fastEnough = speed >= afterimageSpeedThreshold || isSlidingVFX || isGroundSlammingVFX;
        if (fastEnough)
        {
            afterimageTimer -= dt;
            if (afterimageTimer <= 0f)
            {
                afterimageTimer = isGroundSlammingVFX ? afterimageSpawnInterval * 0.55f : afterimageSpawnInterval;
                Color rim = (isSlidingVFX || isGroundSlammingVFX) ? slideAfterimageColor : sprintAfterimageColor;
                SpawnAfterimageGhost(rim);
            }
        }
        else
        {
            afterimageTimer = 0f;
        }
    }

    public void SpawnAfterimageGhost(Color rimHDRColor)
    {
        if (skinnedMeshes == null || skinnedMeshes.Length == 0) return;

        Color coreTint = rimHDRColor * 0.2f;
        for (int i = 0; i < skinnedMeshes.Length; i++)
        {
            SkinnedMeshRenderer smr = skinnedMeshes[i];
            if (smr == null || !smr.enabled) continue;

            Mesh baked = new Mesh { name = "AnimeAfterimageMesh" };
            smr.BakeMesh(baked);

            GameObject ghost = new GameObject("AnimeAfterimageGhost");
            ghost.transform.position = smr.transform.position;
            ghost.transform.rotation = smr.transform.rotation;
            ghost.transform.localScale = Vector3.one;

            MeshFilter mf = ghost.AddComponent<MeshFilter>();
            mf.sharedMesh = baked;

            MeshRenderer mr = ghost.AddComponent<MeshRenderer>();
            Material mat = AnimeVFXLibrary.CreateAfterimageInstance(rimHDRColor, coreTint, 0.72f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(FadeAfterimageRoutine(ghost, baked, mat, afterimageLifetime));
        }
    }

    private System.Collections.IEnumerator FadeAfterimageRoutine(GameObject ghost, Mesh mesh, Material mat, float duration)
    {
        int alphaId = Shader.PropertyToID("_Alpha");
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / Mathf.Max(0.01f, duration);
            float a = (1f - t) * (1f - t) * 0.72f;
            if (mat != null && mat.HasProperty(alphaId))
                mat.SetFloat(alphaId, a);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (mat != null) Destroy(mat);
        if (mesh != null) Destroy(mesh);
        if (ghost != null) Destroy(ghost);
    }

    private void SetHandChargeActive(bool active, Color hdrColor)
    {
        if (handChargeAura == null) return;

        if (active)
        {
            var main = handChargeAura.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, hdrColor);
            if (!handChargeAura.isPlaying)
                handChargeAura.Play();
        }
        else if (handChargeAura.isPlaying)
        {
            handChargeAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    public bool IsSpellOrWallArmIKActive =>
        currentRightArmIKWeight > 0.02f || currentLeftArmIKWeight > 0.02f || currentWallBraceIKWeight > 0.02f;

    public void SetTargetFacingAngle(float angleY)
    {
        targetFacingY = angleY;
    }

    public void SetFacingAngleImmediate(float angleY)
    {
        targetFacingY = angleY;
        currentFacingY = angleY;
    }

    public void SetWallSliding(bool sliding, int wallDir, Vector3 contactPoint)
    {
        wallSlideDir = wallDir;
        wallSlideContactWorld = contactPoint;

        if (sliding && isFlipping)
            isFlipping = false;

        if (isWallSlidingVFX != sliding)
        {
            isWallSlidingVFX = sliding;
            AnimeAudioManager.SetWallSlideLoop(sliding);
            if (wallSlideSparks != null)
            {
                if (sliding) wallSlideSparks.Play();
                else wallSlideSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (sliding && wallSlideSparks != null)
        {
            wallSlideSparks.transform.position = new Vector3(
                contactPoint.x - wallDir * 0.04f,
                transform.position.y + 1.25f,
                -0.12f
            );
            Vector3 sprayDir = new Vector3(-wallDir * 0.55f, 0.85f, 0f).normalized;
            wallSlideSparks.transform.rotation = Quaternion.LookRotation(sprayDir);
        }
    }

    public void SetGroundSlamming(bool slamming)
    {
        if (isGroundSlammingVFX == slamming) return;
        isGroundSlammingVFX = slamming;

        if (slamDiveWindFX != null)
        {
            if (slamming) slamDiveWindFX.Play();
            else slamDiveWindFX.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    public void SetVampireHover(bool hovering)
    {
        SetFlightState(hovering, Vector2.zero, false);
    }

    public void SetFlightState(bool flying, Vector2 flightVel, bool boosting)
    {
        currentFlightVel = flightVel;
        isFlightBoostingVFX = boosting;

        if (isHoveringVFX == flying) return;
        isHoveringVFX = flying;
        AnimeAudioManager.SetHoverLoop(flying);

        if (flying && magicBroomRoot == null)
            BuildMagicBroomVisual();

        if (broomTailSparkles != null)
        {
            if (flying) broomTailSparkles.Play();
            else broomTailSparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (vampireHoverParticles != null)
        {
            if (flying) vampireHoverParticles.Play();
            else vampireHoverParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (flying)
        {
            isFlipping = false;
            superJumpPoseTimer = 0f;
            AnimeAudioManager.PlayHoverEnter();
            Vector3 footPos = transform.position + Vector3.up * 0.15f;
            AnimeVFXLibrary.SpawnKineticRing(
                footPos,
                Quaternion.Euler(90f, 0f, 0f),
                new Color(3.2f, 0.32f, 1.15f, 1f),
                0.3f,
                2.5f,
                0.28f
            );
            AnimeVFXLibrary.SpawnFlashLight(footPos + Vector3.up * 0.7f, new Color(0.85f, 0.15f, 0.45f), 4.5f, 5.5f, 0.22f);
        }
    }

    public void OnFlightBoostDash(Vector3 boostDir)
    {
        Vector3 dir = boostDir.sqrMagnitude > 0.01f ? boostDir.normalized : transform.forward;
        scaleOffset = new Vector3(-0.30f, 0.16f, 0.42f);
        scaleVelocity = Vector3.zero;

        Vector3 origin = transform.position + Vector3.up * 1.0f;

        // Cinematic lag-then-catchup camera + wide FOV surge + Post-FX speed warp!
        if (smoothCam != null)
            smoothCam.TriggerFlightBoostCamera(dir, 0.46f);
        if (postFX != null)
            postFX.TriggerAardImpact(1.05f);

        // Supersonic sonic-boom audio + environmental meadow/tree/cloud shockwave!
        AnimeAudioManager.PlaySuperJumpLaunch(1.0f);
        AnimeAudioManager.PlaySeriousPunchBoom();
        AnimeVFXLibrary.TriggerGrassWave(origin, 0.5f, 22f, 0.54f, 2.25f, 5.0f, dir.x);
        AnimeVFXLibrary.TriggerSkyCloudShock(dir.x, 0.85f, 2.8f);
        AnimeBloodFX.SpawnTreeLeafBurst(origin, dir, 12f, 1.45f);

        // Explosive Mach-cone rings + HDR star-flare + screen-space distortion burst!
        Quaternion dirRot = Quaternion.LookRotation(dir);
        AnimeVFXLibrary.SpawnKineticRing(origin, dirRot, new Color(6.5f, 1.4f, 4.5f, 1f), 0.4f, 5.2f, 0.34f);
        AnimeVFXLibrary.SpawnKineticRing(origin + dir * 0.9f, dirRot, new Color(4.5f, 5.5f, 7.0f, 1f), 0.25f, 3.8f, 0.26f);
        AnimeVFXLibrary.SpawnImpactFlare(
            origin + Vector3.back * 0.35f,
            new Color(7f, 5.5f, 6.8f, 1f),
            new Color(5.8f, 0.45f, 2.6f, 1f),
            4.2f,
            0.30f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(origin + Vector3.back * 0.6f, new Color(1f, 0.28f, 0.78f), 14f, 14f, 0.32f);

        SpawnFlightBoostJetNeedles(origin, -dir);
        StartCoroutine(SupersonicBoostTrailRoutine(dir));
    }

    /// <summary>
    /// Builds a cozy medieval enchanted Wizard Broom right beneath the player's hips (+Z forward, -Z straw bristles)
    /// that materializes with golden-violet sparkles during Q Flight!
    /// </summary>
    private void BuildMagicBroomVisual()
    {
        GameObject root = new GameObject("EnchantedMagicBroom");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 0.72f, -0.02f);
        root.transform.localScale = Vector3.zero;
        magicBroomRoot = root.transform;

        Shader toon = Shader.Find("MagicGame/StylizedLowPolyToon") ?? Shader.Find("Universal Render Pipeline/Lit");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material oakMat = new Material(toon);
        Color oakCol = new Color(0.42f, 0.24f, 0.12f);
        oakMat.color = oakCol;
        if (oakMat.HasProperty("_BaseColor")) oakMat.SetColor("_BaseColor", oakCol);

        Material strawMat = new Material(toon);
        Color strawCol = new Color(0.86f, 0.68f, 0.28f);
        strawMat.color = strawCol;
        if (strawMat.HasProperty("_BaseColor")) strawMat.SetColor("_BaseColor", strawCol);

        Material goldBandMat = new Material(lit);
        Color goldCol = new Color(1.0f, 0.80f, 0.22f);
        goldBandMat.color = goldCol;
        if (goldBandMat.HasProperty("_BaseColor")) goldBandMat.SetColor("_BaseColor", goldCol);
        if (goldBandMat.HasProperty("_EmissionColor")) { goldBandMat.EnableKeyword("_EMISSION"); goldBandMat.SetColor("_EmissionColor", goldCol * 0.9f); }

        Material crystalMat = new Material(lit);
        Color cCol = new Color(0.75f, 0.35f, 1.0f);
        crystalMat.color = cCol;
        if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", cCol);
        if (crystalMat.HasProperty("_EmissionColor")) { crystalMat.EnableKeyword("_EMISSION"); crystalMat.SetColor("_EmissionColor", cCol * 2.4f); }

        // 1. Gnarled Wooden Broomstick Shaft (aligned along character local +Z forward!)
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cylinder, "BroomShaft", new Vector3(0f, 0f, 0.10f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.085f, 1.05f, 0.085f), oakMat);

        // 2. Front Enchanted Crystal Tip (+Z nose)
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cylinder, "NoseBand", new Vector3(0f, 0f, 1.02f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.11f, 0.06f, 0.11f), goldBandMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "NoseCrystal", new Vector3(0f, 0f, 1.18f), Quaternion.Euler(45f, 45f, 45f), new Vector3(0.14f, 0.14f, 0.14f), crystalMat);

        // 3. Arcane Gold Binding Bands at Tail Neck (-Z)
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cylinder, "TailBand1", new Vector3(0f, 0f, -0.68f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.14f, 0.06f, 0.14f), goldBandMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cylinder, "TailBand2", new Vector3(0f, 0f, -0.82f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.18f, 0.05f, 0.18f), goldBandMat);

        // 4. Layered Golden Straw Bristle Fan (-Z tail!)
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "BristleCore", new Vector3(0f, 0f, -1.16f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.24f, 0.24f, 0.68f), strawMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "BristleTop", new Vector3(0f, 0.10f, -1.24f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.26f, 0.12f, 0.64f), strawMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "BristleBot", new Vector3(0f, -0.10f, -1.24f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.26f, 0.12f, 0.64f), strawMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "BristleL", new Vector3(-0.10f, 0f, -1.24f), Quaternion.Euler(0f, 12f, 0f), new Vector3(0.12f, 0.24f, 0.64f), strawMat);
        CreateBroomPart(magicBroomRoot, PrimitiveType.Cube, "BristleR", new Vector3(0.10f, 0f, -1.24f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.12f, 0.24f, 0.64f), strawMat);

        // 5. Sparkling Golden-Violet Starlight Trail pouring from the straw bristles!
        GameObject fxObj = new GameObject("BroomTailSparkles");
        fxObj.transform.SetParent(magicBroomRoot, false);
        fxObj.transform.localPosition = new Vector3(0f, 0f, -1.48f);
        broomTailSparkles = fxObj.AddComponent<ParticleSystem>();
        broomTailSparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = broomTailSparkles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.88f, 0.35f, 1f),
            new Color(0.85f, 0.32f, 1.0f, 0.95f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 70;

        var em = broomTailSparkles.emission;
        em.rateOverTime = 36f;

        var sh = broomTailSparkles.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 22f;
        sh.radius = 0.16f;
        fxObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var colLife = broomTailSparkles.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.92f, 0.45f), 0f), new GradientColorKey(new Color(0.82f, 0.30f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        var ren = broomTailSparkles.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.StarFlareMat;
        ren.sortingOrder = 22;
    }

    private static void CreateBroomPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        Destroy(go.GetComponent<Collider>());
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void SpawnFlightBoostJetNeedles(Vector3 origin, Vector3 backDir)
    {
        GameObject fx = new GameObject("FlightBoostSonicNeedles");
        fx.transform.position = origin + Vector3.back * 0.25f;
        fx.transform.rotation = Quaternion.LookRotation(backDir);

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.50f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 36f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            Color.white,
            new Color(1f, 0.25f, 0.78f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 24f;
        sh.radius = 0.45f;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.09f;
        ren.lengthScale = 3.6f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 26;

        ps.Emit(52);
        Destroy(fx, 0.9f);
    }

    private System.Collections.IEnumerator SupersonicBoostTrailRoutine(Vector3 dir)
    {
        Quaternion dirRot = Quaternion.LookRotation(dir);
        for (int i = 0; i < 8; i++)
        {
            SpawnAfterimageGhost(i % 2 == 0 ? new Color(4.2f, 0.35f, 1.55f, 1f) : new Color(2.5f, 4.5f, 7.0f, 1f));
            if (i == 2 || i == 5)
            {
                AnimeVFXLibrary.SpawnKineticRing(
                    transform.position + Vector3.up * 1.0f,
                    dirRot,
                    new Color(4.5f, 0.8f, 3.2f, 1f),
                    0.25f,
                    3.2f,
                    0.22f
                );
            }
            yield return new WaitForSecondsRealtime(0.042f);
        }
    }

    public void SetSuperJumpCharge(bool charging, float charge01)
    {
        AnimeAudioManager.SetSuperJumpCharge(charging, charge01);

        if (isSuperChargingVFX != charging)
        {
            isSuperChargingVFX = charging;
            if (!charging) superChargePeakFlashed = false;

            if (superChargeParticles != null)
            {
                if (charging) superChargeParticles.Play();
                else superChargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (charging)
        {
            // Deep springy coil compression + escalating power tremor as charge approaches 100%
            float jitter = charge01 > 0.7f ? Mathf.Sin(Time.unscaledTime * 55f) * 0.025f * charge01 : 0f;
            scaleOffset = new Vector3(0.22f * charge01 + jitter, -0.24f * charge01, 0.22f * charge01 - jitter);

            if (superChargeParticles != null)
            {
                var em = superChargeParticles.emission;
                em.rateOverTime = Mathf.Lerp(22f, 75f, charge01);
            }

            if (charge01 >= 0.99f && !superChargePeakFlashed)
            {
                superChargePeakFlashed = true;
                Vector3 footPos = transform.position + Vector3.up * 0.12f;
                AnimeVFXLibrary.SpawnKineticRing(
                    footPos,
                    Quaternion.Euler(90f, 0f, 0f),
                    new Color(1.6f, 3.8f, 5.5f, 1f),
                    0.35f,
                    3.2f,
                    0.24f
                );
                AnimeVFXLibrary.SpawnFlashLight(footPos + Vector3.up * 0.5f, new Color(0.45f, 0.95f, 1f), 7f, 6.5f, 0.18f);
            }
        }
    }

    public void OnSuperJumpLaunch(float charge01)
    {
        SetSuperJumpCharge(false, 0f);
        isFlipping = false;
        superJumpPoseTimer = Mathf.Lerp(0.38f, 0.62f, Mathf.Clamp01(charge01));

        float power = Mathf.Clamp(charge01, 0.35f, 1f);
        // Dramatic rocket-launch stretch
        scaleOffset = new Vector3(-0.28f * power, 0.44f * power, -0.28f * power);
        scaleVelocity = Vector3.zero;

        Vector3 launchPos = transform.position + Vector3.up * 0.1f;

        // Strong anime camera shake + upward launch kick + Post-FX shockwave warp!
        if (smoothCam != null)
            smoothCam.TriggerSlashImpact(Vector3.up, Mathf.Lerp(0.42f, 0.74f, power));
        if (postFX != null)
            postFX.TriggerSuperJumpImpact(power);

        AnimeAudioManager.PlaySuperJumpLaunch(power);

        // Flatten grass & shake nearby trees from liftoff blast!
        AnimeVFXLibrary.TriggerGrassWave(launchPos, 0.4f, Mathf.Lerp(9f, 17f, power), 0.52f, Mathf.Lerp(1.25f, 2.1f, power), 4.2f, 0f);
        AnimeBloodFX.SpawnTreeLeafBurst(launchPos, Vector3.up, 10f, power);

        // Dual sonic-boom ground rings + distortion flare + launch flash light
        AnimeVFXLibrary.SpawnKineticRing(
            launchPos,
            Quaternion.Euler(90f, 0f, 0f),
            new Color(4.5f, 4.8f, 2.4f, 1f),
            0.5f,
            5.6f * power,
            0.34f
        );
        AnimeVFXLibrary.SpawnKineticRing(
            launchPos + Vector3.up * 0.25f,
            Quaternion.Euler(90f, 0f, 0f),
            new Color(1.2f, 4.2f, 6.0f, 1f),
            0.35f,
            4.1f * power,
            0.28f
        );
        AnimeVFXLibrary.SpawnImpactFlare(
            launchPos + Vector3.up * 0.4f + Vector3.back * 0.4f,
            new Color(5.5f, 6.2f, 7f, 1f),
            new Color(0.45f, 3.2f, 6.5f, 1f),
            3.6f * power,
            0.28f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(launchPos + Vector3.up * 0.7f + Vector3.back * 0.7f, new Color(0.55f, 0.92f, 1f), 13f * power, 12f, 0.3f);

        SpawnSuperJumpUpdraftFX(launchPos, power);
        StartCoroutine(SuperJumpAfterimageBurstRoutine());
    }

    private void SpawnSuperJumpUpdraftFX(Vector3 origin, float power)
    {
        GameObject fx = new GameObject("SuperJumpUpdraft");
        fx.transform.position = origin + Vector3.back * 0.2f;

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(9f * power, 22f * power);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.98f, 0.85f, 1f),
            new Color(0.35f, 0.92f, 1f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 36f;
        sh.radius = 0.55f;
        fx.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.08f;
        ren.lengthScale = 3.0f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 26;

        ps.Emit(Mathf.RoundToInt(38 * power));
        Destroy(fx, 1.0f);
    }

    private System.Collections.IEnumerator SuperJumpAfterimageBurstRoutine()
    {
        for (int i = 0; i < 4; i++)
        {
            SpawnAfterimageGhost(new Color(0.45f, 2.8f, 4.8f, 1f));
            yield return new WaitForSecondsRealtime(0.055f);
        }
    }

    public void OnGroundSlamStart()
    {
        isFlipping = false;
        SetGroundSlamming(true);
        scaleOffset = new Vector3(-0.22f, 0.30f, -0.22f);
        scaleVelocity = Vector3.zero;
        SpawnAfterimageGhost(slideAfterimageColor);
        AnimeAudioManager.PlaySlamLaunch();
    }

    public void OnGroundSlamLand(float intensity)
    {
        SetGroundSlamming(false);
        isFlipping = false;
        slamHeroLandTimer = slamHeroLandDuration * Mathf.Clamp(intensity, 0.85f, 1.3f);

        // Massive anime superhero landing squash + deep knee-dip spring
        scaleOffset = new Vector3(0.36f, -0.34f, 0.36f) * Mathf.Clamp(intensity, 0.75f, 1.25f);
        scaleVelocity = Vector3.zero;
        landingDipOffset = -slamHeroLandHipDrop * Mathf.Clamp(intensity, 0.8f, 1.15f);
        landingDipVelocity = -2.2f * intensity;

        Vector3 impactPos = transform.position + Vector3.up * 0.08f;

        // Camera downward slam kick + trauma shake & fiery Post-FX pulse
        if (smoothCam != null)
            smoothCam.TriggerSlashImpact(Vector3.down, slamCameraShake * Mathf.Clamp(intensity, 0.75f, 1.3f));
        if (postFX != null)
            postFX.TriggerSliceImpact(Mathf.Clamp01(0.85f * intensity));

        // Brief punchy anime impact hit-stop
        if (slamHitStopDuration > 0f)
            StartCoroutine(SlamHitStopRoutine(slamHitStopDuration));

        // Dynamic HDR fiery flash illuminating nearby castle bricks
        AnimeVFXLibrary.SpawnFlashLight(impactPos + new Vector3(0f, 0.8f, -0.8f), new Color(1f, 0.6f, 0.18f), 14f * intensity, 12f, 0.32f);

        // Dual expanding fiery & cyan ground shockwave rings + vertical splash distortion flare!
        AnimeVFXLibrary.SpawnKineticRing(
            impactPos,
            Quaternion.Euler(90f, 0f, 0f),
            slamImpactRingColor,
            0.6f,
            5.8f * intensity,
            0.34f
        );
        AnimeVFXLibrary.SpawnKineticRing(
            impactPos + Vector3.up * 0.06f,
            Quaternion.Euler(90f, 0f, 0f),
            slamImpactCyanAccent,
            0.4f,
            4.2f * intensity,
            0.26f
        );
        AnimeVFXLibrary.SpawnImpactFlare(
            impactPos + new Vector3(0f, 0.35f, -0.6f),
            slamImpactCoreColor,
            slamImpactRingColor,
            3.2f * intensity,
            0.30f,
            withDistortionRing: true
        );

        SpawnSlamSplashBurst(impactPos, intensity);
        AnimeVFXLibrary.TriggerGrassWave(impactPos, 0.5f, 10.5f * intensity, 0.55f, 1.55f * intensity, 3.6f, 0f);
        AnimeAudioManager.PlaySlamImpact(intensity);
    }

    private System.Collections.IEnumerator SlamHitStopRoutine(float duration)
    {
        if (Time.timeScale < 0.05f) yield break;
        float prevScale = Time.timeScale;
        Time.timeScale = 0.03f;
        yield return new WaitForSecondsRealtime(duration);
        if (Time.timeScale < 0.05f)
            Time.timeScale = Mathf.Max(0.5f, prevScale);
    }

    private void SpawnSlamSplashBurst(Vector3 origin, float intensity)
    {
        // 1. Wide radial fiery-gold stretched sparks blasting sideways along the castle floor!
        GameObject sparkObj = new GameObject("GroundSlamSparks");
        sparkObj.transform.position = origin + Vector3.back * 0.3f;
        sparkObj.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem ps = sparkObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f * intensity, 22f * intensity);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.gravityModifier = 1.15f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.96f, 0.75f, 1f),
            new Color(1f, 0.45f, 0.1f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 72f;
        shape.radius = 0.45f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.48f, 0.1f), 0.4f), new GradientColorKey(new Color(0.7f, 0.12f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.075f;
        ren.lengthScale = 2.6f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 26;

        ps.Emit(Mathf.RoundToInt(34 * intensity));
        Destroy(sparkObj, 1.2f);

        // 2. Heavy anime stone-dust plume splashing outward from boots
        SpawnDustBurst(origin, Vector3.up, Mathf.RoundToInt(18 * intensity), 7.5f * intensity);
    }

    public void SetCrouching(bool crouching)
    {
        isCrouchingVFX = crouching;
    }

    public void OnTurnaroundSkid(float oldMoveDir)
    {
        skidTiltCurrent = turnaroundSkidTilt;
        scaleOffset = new Vector3(0.14f, -0.14f, 0.14f);
        scaleVelocity = Vector3.zero;

        Vector3 feetPos = transform.position + Vector3.up * 0.08f;
        Vector3 skidDir = new Vector3(oldMoveDir, 0.35f, 0f).normalized;
        SpawnDustBurst(feetPos, skidDir, 9, 4.2f);
        AnimeAudioManager.PlaySkid();
    }

    public void SetSliding(bool sliding)
    {
        if (isSlidingVFX == sliding) return;
        isSlidingVFX = sliding;
        AnimeAudioManager.SetSlideLoop(sliding);

        if (anim != null && sliding)
            anim.SetFloat("SlideSpeedMult", 1.25f);

        if (slideSparks != null)
        {
            if (sliding) slideSparks.Play();
            else slideSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void UpdateArmIKState(float dt)
    {
        if (!enableSpellArmIK)
        {
            currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, 0f, dt * armIKBlendOutSpeed);
            currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, 0f, dt * armIKBlendOutSpeed);
            return;
        }

        float smoothT = 1f - Mathf.Exp(-30f * dt);
        float blendInT = 1f - Mathf.Exp(-armIKBlendInSpeed * dt);
        float blendOutT = 1f - Mathf.Exp(-armIKBlendOutSpeed * dt);

        switch (armIKMode)
        {
            case ArmIKMode.CleaveAim:
            {
                Vector3 shoulder = GetRightShoulderPosition();
                Vector3 mid = (cleaveStartWorld + cleaveEndWorld) * 0.5f;
                Vector3 targetMidDir = GetXYDirection(shoulder, mid);
                Vector3 rawSlash = new Vector3(cleaveEndWorld.x - cleaveStartWorld.x, cleaveEndWorld.y - cleaveStartWorld.y, 0f);
                float dragLen = rawSlash.magnitude;
                Vector3 targetSlashDir = dragLen > 0.05f ? (rawSlash / dragLen) : Vector3.zero;
                float targetWindUpS = -0.75f * Mathf.Clamp01((dragLen - 0.15f) / 1.25f);

                if (!aimFilterInitialized)
                {
                    smoothedAimDir = targetMidDir;
                    smoothedSlashDir = targetSlashDir;
                    smoothedWindUpS = targetWindUpS;
                    aimFilterInitialized = true;
                }
                else
                {
                    smoothedAimDir = Vector3.Lerp(smoothedAimDir, targetMidDir, smoothT).normalized;
                    if (smoothedAimDir.sqrMagnitude < 0.001f) smoothedAimDir = targetMidDir;
                    smoothedSlashDir = Vector3.Lerp(smoothedSlashDir, targetSlashDir, smoothT);
                    smoothedWindUpS = Mathf.Lerp(smoothedWindUpS, targetWindUpS, smoothT);
                }

                currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, maxArmIKWeight, blendInT);
                currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, 0f, blendOutT);
                break;
            }

            case ArmIKMode.CleaveSwipe:
            {
                actionElapsed += dt;
                float swipeDur = Mathf.Max(0.01f, cleaveSwipeDuration);
                float u = Mathf.Clamp01(actionElapsed / swipeDur);
                // Explosive anime ease-out cubic: fast whip across the cut, crisp stop in follow-through
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                currentSwipeS = Mathf.Lerp(swipeStartS, 1f, eased);

                currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, maxArmIKWeight, 1f - Mathf.Exp(-35f * dt));
                currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, 0f, blendOutT);

                if (actionElapsed >= swipeDur + Mathf.Max(0f, cleaveFollowThroughHold))
                    armIKMode = ArmIKMode.None;
                break;
            }

            case ArmIKMode.AardAim:
            {
                Vector3 shoulder = GetRightShoulderPosition();
                Vector3 targetDir = GetXYDirection(shoulder, worldAimPoint);

                if (!aimFilterInitialized)
                {
                    aardAimDir = targetDir;
                    aimFilterInitialized = true;
                }
                else
                {
                    aardAimDir = Vector3.Lerp(aardAimDir, targetDir, smoothT).normalized;
                    if (aardAimDir.sqrMagnitude < 0.001f) aardAimDir = targetDir;
                }

                currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, maxArmIKWeight, blendInT);
                float leftTarget = useBothHandsForAard ? maxArmIKWeight * 0.85f : 0f;
                currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, leftTarget, blendInT);
                break;
            }

            case ArmIKMode.AardThrust:
            {
                actionElapsed += dt;
                currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, maxArmIKWeight, 1f - Mathf.Exp(-35f * dt));
                float leftTarget = useBothHandsForAard ? maxArmIKWeight * 0.85f : 0f;
                currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, leftTarget, 1f - Mathf.Exp(-35f * dt));

                if (actionElapsed >= Mathf.Max(0.02f, aardThrustDuration))
                    armIKMode = ArmIKMode.None;
                break;
            }

            default:
            {
                currentRightArmIKWeight = Mathf.Lerp(currentRightArmIKWeight, 0f, blendOutT);
                currentLeftArmIKWeight = Mathf.Lerp(currentLeftArmIKWeight, 0f, blendOutT);
                break;
            }
        }
    }

    private void UpdateMomentumLean(float dt)
    {
        if (playerRigidbody == null) return;

        // Smooth facing yaw owned cleanly here so flip/lean rotations never fight Karlson2DController
        currentFacingY = Mathf.LerpAngle(currentFacingY, targetFacingY, 1f - Mathf.Exp(-facingTurnSpeed * dt));

        // Decay wall-jump kick-off pitch burst
        if (Mathf.Abs(wallJumpKickPitchCurrent) > 0.05f)
            wallJumpKickPitchCurrent = Mathf.Lerp(wallJumpKickPitchCurrent, 0f, 1f - Mathf.Exp(-14f * dt));
        else
            wallJumpKickPitchCurrent = 0f;

        // Smooth wall-brace Hand IK weight (yields automatically whenever a spell is aiming/casting!)
        bool canWallBrace = isWallSlidingVFX && armIKMode == ArmIKMode.None && currentRightArmIKWeight < 0.08f;
        float targetBrace = canWallBrace ? wallBraceIKWeight : 0f;
        currentWallBraceIKWeight = Mathf.Lerp(currentWallBraceIKWeight, targetBrace, 1f - Mathf.Exp(-20f * dt));

        // Base forward sprint lean + air pitch (or wall-slide / meteor dive pitch)
        float targetPitchX;
        if (isGroundSlammingVFX)
        {
            targetPitchX = slamDivePitch;
        }
        else if (isWallSlidingVFX)
        {
            targetPitchX = wallSlideLeanAngle;
        }
        else
        {
            float vx = playerRigidbody.linearVelocity.x;
            float vy = playerRigidbody.linearVelocity.y;
            float speedRatio = Mathf.Clamp(Mathf.Abs(vx) / 14f, 0f, 1f);
            targetPitchX = isHoveringVFX ? 0f : speedRatio * maxRunLeanAngle;
            if (!isHoveringVFX)
                targetPitchX += Mathf.Clamp(-vy / 16f, -1f, 1f) * maxAirPitchAngle * 0.45f;
        }

        currentPitchX = Mathf.Lerp(currentPitchX, targetPitchX, 1f - Mathf.Exp(-leanSmoothSpeed * dt));

        // Double-jump 360-degree anime front-flip around character's hip center
        float flipAngleX = 0f;
        if (isFlipping)
        {
            flipElapsed += dt;
            float dur = Mathf.Max(0.08f, doubleJumpFlipDuration);
            float u = Mathf.Clamp01(flipElapsed / dur);
            // Explosive launch into somersault, crisp snap upright at completion
            float eased = 1f - Mathf.Pow(1f - u, 2.5f);
            flipAngleX = 360f * eased;

            if (u >= 1f)
            {
                isFlipping = false;
                flipAngleX = 0f;
            }
        }

        float totalPitchX = currentPitchX + wallJumpKickPitchCurrent + skidTiltCurrent + flipAngleX + flightBankPitchCurrent;
        Quaternion finalRot = Quaternion.Euler(0f, currentFacingY, 0f) * Quaternion.Euler(totalPitchX, 0f, 0f);
        transform.localRotation = finalRot;

        // Rotate around hip center (pivotY = flipPivotHeight) during front-flip AND angled flight so character rotates cleanly around torso center!
        if (isFlipping || (isHoveringVFX && Mathf.Abs(flightBankPitchCurrent) > 5f))
        {
            Vector3 pivot = new Vector3(0f, flipPivotHeight, 0f);
            Vector3 rotatedPivot = finalRot * pivot;
            Vector3 hoverBob = isHoveringVFX ? Vector3.up * (Mathf.Sin(Time.time * 4.5f) * 0.05f * hoverIKWeight) : Vector3.zero;
            transform.localPosition = baseLocalPos + (pivot - rotatedPivot) + hoverBob;
        }
        else
        {
            Vector3 hoverBob = Vector3.up * (Mathf.Sin(Time.time * 4.5f) * 0.08f * hoverIKWeight);
            transform.localPosition = Vector3.Lerp(transform.localPosition, baseLocalPos + hoverBob, 1f - Mathf.Exp(-24f * dt));
        }
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (anim == null || !anim.isHuman) return;

        // Layer 0 (Base Layer): Procedural Crouch hip-drop & weighty Landing knee-dip with grounded feet!
        if (layerIndex == 0)
        {
            ApplyCrouchAndLandingDipIK();
            if (anim.layerCount > 1) return;
        }

        if (anim.layerCount > 1 && layerIndex != 1) return;

        if (currentLookIKWeight > 0.01f)
        {
            // Keep target at least at chest height so the spine never bends downward toward the floor
            Vector3 clampedLookTarget = worldAimPoint;
            float minChestY = transform.position.y + 1.0f;
            if (clampedLookTarget.y < minChestY)
                clampedLookTarget.y = minChestY;

            anim.SetLookAtWeight(currentLookIKWeight * 0.8f, spineLookWeight, 0.85f);
            anim.SetLookAtPosition(clampedLookTarget);
        }
        else
        {
            anim.SetLookAtWeight(0f);
        }

        if (currentRightArmIKWeight > 0.01f || currentLeftArmIKWeight > 0.01f)
        {
            ApplySpellArmIK();
        }
        else if (slamHeroLandWeight > 0.02f)
        {
            ApplyHeroLandingHandIK();
        }
        else if (superJumpPoseWeight > 0.02f)
        {
            ApplySuperJumpRocketHandIK();
        }
        else if (currentWallBraceIKWeight > 0.01f)
        {
            ApplyWallBraceHandIK();
        }
        else
        {
            // Let Mixamo's Male Dynamic Pose / Floating / Flying drive arms naturally while flying (spells still override via ApplySpellArmIK!)
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
        }
    }

    private void ApplySuperJumpRocketHandIK()
    {
        // High-force anime rocket launch: Right fist driven straight skyward, left arm swept back-down for aerodynamic power!
        Vector3 rShoulder = GetRightShoulderPosition();
        Vector3 lShoulder = GetLeftShoulderPosition();

        Vector3 rFistSky = rShoulder + Vector3.up * (armLength * 0.96f) + transform.forward * 0.14f;
        Vector3 lArmSweep = lShoulder - transform.forward * (armLength * 0.45f) + Vector3.down * (armLength * 0.55f) - transform.right * 0.22f;
        Vector3 rElbow = rShoulder + transform.right * 0.16f + Vector3.up * 0.25f + transform.forward * 0.12f;
        Vector3 lElbow = lShoulder - transform.right * 0.26f - transform.forward * 0.25f;

        float w = superJumpPoseWeight * 0.92f;
        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
        anim.SetIKPosition(AvatarIKGoal.RightHand, rFistSky);
        anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w * 0.7f);
        anim.SetIKHintPosition(AvatarIKHint.RightElbow, rElbow);

        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w * 0.85f);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, lArmSweep);
        anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w * 0.65f);
        anim.SetIKHintPosition(AvatarIKHint.LeftElbow, lElbow);
    }

    private void ApplyVampireHoverHandIK()
    {
        // Regal vampire levitation poise: hands gracefully spread slightly out & downward, elbows drawn subtly back
        Vector3 rShoulder = GetRightShoulderPosition();
        Vector3 lShoulder = GetLeftShoulderPosition();
        float gentleFloat = Mathf.Sin(Time.time * 4.2f) * 0.05f;

        Vector3 rHand = rShoulder + transform.right * (armLength * 0.62f) + transform.forward * 0.16f + Vector3.down * (0.28f - gentleFloat);
        Vector3 lHand = lShoulder - transform.right * (armLength * 0.62f) + transform.forward * 0.16f + Vector3.down * (0.28f + gentleFloat);
        Vector3 rElbow = rShoulder + transform.right * 0.34f - transform.forward * 0.22f + Vector3.down * 0.12f;
        Vector3 lElbow = lShoulder - transform.right * 0.34f - transform.forward * 0.22f + Vector3.down * 0.12f;

        float w = hoverIKWeight * 0.82f;
        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
        anim.SetIKPosition(AvatarIKGoal.RightHand, rHand);
        anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w * 0.7f);
        anim.SetIKHintPosition(AvatarIKHint.RightElbow, rElbow);

        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, lHand);
        anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w * 0.7f);
        anim.SetIKHintPosition(AvatarIKHint.LeftElbow, lElbow);
    }

    private void ApplyHeroLandingHandIK()
    {
        // Classic anime superhero 3-point landing: Right fist slammed onto the castle bricks, left arm swept back for balance!
        Vector3 rShoulder = GetRightShoulderPosition();
        Vector3 lShoulder = GetLeftShoulderPosition();

        Vector3 rFistOnGround = transform.position + transform.forward * 0.42f + transform.right * 0.22f + Vector3.up * 0.09f;
        Vector3 lBalanceArm = lShoulder - transform.forward * (armLength * 0.55f) - transform.right * (armLength * 0.42f) + Vector3.up * 0.15f;

        Vector3 rElbow = rShoulder + transform.right * 0.35f - transform.forward * 0.2f + Vector3.down * 0.15f;
        Vector3 lElbow = lShoulder - transform.right * 0.4f - transform.forward * 0.25f + Vector3.up * 0.12f;

        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, slamHeroLandWeight * 0.95f);
        anim.SetIKPosition(AvatarIKGoal.RightHand, rFistOnGround);
        anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, slamHeroLandWeight * 0.7f);
        anim.SetIKHintPosition(AvatarIKHint.RightElbow, rElbow);

        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, slamHeroLandWeight * 0.85f);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, lBalanceArm);
        anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, slamHeroLandWeight * 0.65f);
        anim.SetIKHintPosition(AvatarIKHint.LeftElbow, lElbow);
    }

    private void ApplyCrouchAndLandingDipIK()
    {
        // Only apply procedural hip-dip for landing impact & superhero ground-slam (Mixamo Crouch Idle/Walk now drives crouch knees naturally!)
        float heroDrop = -slamHeroLandHipDrop * slamHeroLandWeight;
        float totalHipDrop = Mathf.Min(landingDipOffset, heroDrop);
        float dipWeight = Mathf.Clamp01(Mathf.Abs(landingDipOffset) / 0.06f);
        float footPinWeight = Mathf.Max(dipWeight, slamHeroLandWeight);

        if (footPinWeight <= 0.01f || isFlipping || isSlidingVFX || isWallSlidingVFX || isCrouchingVFX)
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, 0f);
            anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightKnee, 0f);
            return;
        }

        // Lower body hips while pinning feet solidly onto the floor so the knees bend physically!
        anim.bodyPosition += Vector3.up * totalHipDrop;
        float torsoForwardTilt = 28f * slamHeroLandWeight;
        if (torsoForwardTilt > 0.5f)
            anim.bodyRotation = anim.bodyRotation * Quaternion.Euler(torsoForwardTilt, 0f, 0f);

        float floorY = transform.position.y + footSoleOffset;

        if (leftFootBone != null)
        {
            Vector3 lf = leftFootBone.position;
            lf.y = Mathf.Max(lf.y, floorY);
            Vector3 lKnee = lf + transform.forward * 0.55f + Vector3.up * 0.42f - transform.right * 0.08f;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, footPinWeight);
            anim.SetIKPosition(AvatarIKGoal.LeftFoot, lf);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, footPinWeight * 0.85f);
            anim.SetIKHintPosition(AvatarIKHint.LeftKnee, lKnee);
        }

        if (rightFootBone != null)
        {
            Vector3 rf = rightFootBone.position;
            rf.y = Mathf.Max(rf.y, floorY);
            Vector3 rKnee = rf + transform.forward * 0.55f + Vector3.up * 0.42f + transform.right * 0.08f;
            anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, footPinWeight);
            anim.SetIKPosition(AvatarIKGoal.RightFoot, rf);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightKnee, footPinWeight * 0.85f);
            anim.SetIKHintPosition(AvatarIKHint.RightKnee, rKnee);
        }
    }

    private void ApplyWallBraceHandIK()
    {
        float wallX = wallSlideContactWorld.x - wallSlideDir * 0.04f;
        Vector3 rShoulder = GetRightShoulderPosition();
        Vector3 lShoulder = GetLeftShoulderPosition();

        // Staggered 2-hand anime parkour wall-brace: right palm slightly higher, left palm slightly lower on bricks
        Vector3 rTarget = new Vector3(wallX, rShoulder.y + 0.14f, rShoulder.z + transform.right.z * 0.04f);
        Vector3 lTarget = new Vector3(wallX, lShoulder.y - 0.12f, lShoulder.z - transform.right.z * 0.04f);

        // Clamp hand distance within natural arm reach so shoulders never over-stretch
        Vector3 rDelta = rTarget - rShoulder;
        if (rDelta.magnitude > armLength * 0.92f)
            rTarget = rShoulder + rDelta.normalized * (armLength * 0.92f);

        Vector3 lDelta = lTarget - lShoulder;
        if (lDelta.magnitude > armLength * 0.92f)
            lTarget = lShoulder + lDelta.normalized * (armLength * 0.92f);

        Vector3 rElbow = rShoulder + transform.right * (armLength * 0.45f) - transform.forward * (armLength * 0.35f) + Vector3.down * (armLength * 0.3f);
        Vector3 lElbow = lShoulder - transform.right * (armLength * 0.45f) - transform.forward * (armLength * 0.35f) + Vector3.down * (armLength * 0.35f);

        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, currentWallBraceIKWeight);
        anim.SetIKPosition(AvatarIKGoal.RightHand, rTarget);
        anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, currentWallBraceIKWeight * 0.65f);
        anim.SetIKHintPosition(AvatarIKHint.RightElbow, rElbow);

        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, currentWallBraceIKWeight * 0.85f);
        anim.SetIKPosition(AvatarIKGoal.LeftHand, lTarget);
        anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, currentWallBraceIKWeight * 0.65f);
        anim.SetIKHintPosition(AvatarIKHint.LeftElbow, lElbow);
    }

    private void ApplySpellArmIK()
    {
        ArmIKMode evalMode = armIKMode != ArmIKMode.None ? armIKMode : lastActiveArmMode;

        if (currentRightArmIKWeight > 0.01f)
        {
            Vector3 rightShoulder = GetRightShoulderPosition();
            Vector3 rightTarget;

            switch (evalMode)
            {
                case ArmIKMode.CleaveAim:
                    rightTarget = ComputeCleaveHandTarget(rightShoulder, smoothedAimDir, smoothedSlashDir, smoothedWindUpS);
                    break;

                case ArmIKMode.CleaveSwipe:
                    rightTarget = ComputeCleaveHandTarget(rightShoulder, swipeMidDir, swipeSlashDir, currentSwipeS);
                    break;

                case ArmIKMode.AardThrust:
                {
                    float u = Mathf.Clamp01(actionElapsed / Mathf.Max(0.02f, aardThrustDuration));
                    float eased = 1f - Mathf.Pow(1f - u, 3f);
                    float reachFrac = Mathf.Lerp(aimReachFraction * 0.82f, 0.96f, eased);
                    rightTarget = ComputeAardHandTarget(rightShoulder, aardAimDir, reachFrac, true);
                    break;
                }

                default: // AardAim
                    rightTarget = ComputeAardHandTarget(rightShoulder, aardAimDir, aimReachFraction * 0.85f, true);
                    break;
            }

            Vector3 handDir = (rightTarget - rightShoulder).normalized;
            Vector3 rightElbowHint = rightShoulder
                + handDir * (armLength * 0.35f)
                + transform.right * (armLength * 0.55f)
                - transform.forward * (armLength * 0.35f)
                + Vector3.down * (armLength * 0.25f);

            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, currentRightArmIKWeight);
            anim.SetIKPosition(AvatarIKGoal.RightHand, rightTarget);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, currentRightArmIKWeight * elbowHintWeight);
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, rightElbowHint);
        }
        else
        {
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
        }

        if (currentLeftArmIKWeight > 0.01f)
        {
            Vector3 leftShoulder = GetLeftShoulderPosition();
            float reachFrac = aimReachFraction * 0.82f;
            if (evalMode == ArmIKMode.AardThrust)
            {
                float u = Mathf.Clamp01(actionElapsed / Mathf.Max(0.02f, aardThrustDuration));
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                reachFrac = Mathf.Lerp(aimReachFraction * 0.8f, 0.94f, eased);
            }

            Vector3 leftTarget = ComputeAardHandTarget(leftShoulder, aardAimDir, reachFrac, false);
            Vector3 leftHandDir = (leftTarget - leftShoulder).normalized;
            Vector3 leftElbowHint = leftShoulder
                + leftHandDir * (armLength * 0.35f)
                - transform.right * (armLength * 0.55f)
                - transform.forward * (armLength * 0.35f)
                + Vector3.down * (armLength * 0.25f);

            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, currentLeftArmIKWeight);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, leftTarget);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, currentLeftArmIKWeight * elbowHintWeight);
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, leftElbowHint);
        }
        else
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
        }
    }

    private Vector3 ComputeCleaveHandTarget(Vector3 shoulder, Vector3 midDir, Vector3 slashDir, float s)
    {
        float baseReach = armLength * aimReachFraction;
        // Cap swipe arc relative to baseReach so reverse horizontal slashes never invert behind the shoulder
        float swipeRadius = Mathf.Min(armLength * cleaveSwipeArcFraction, baseReach * 0.85f);

        Vector3 offsetXY = midDir * baseReach + slashDir * (s * swipeRadius);
        float minReach = armLength * 0.42f;
        float maxReach = armLength * 0.96f;
        float mag = offsetXY.magnitude;

        if (mag < 0.001f)
            offsetXY = midDir * baseReach;
        else
            offsetXY = (offsetXY / mag) * Mathf.Clamp(mag, minReach, maxReach);

        // Keep hand slightly outside torso silhouette so overhead/downward cuts never clip through chest
        float lateralOffset = armLength * 0.14f;
        return shoulder + offsetXY + transform.right * lateralOffset;
    }

    private Vector3 ComputeAardHandTarget(Vector3 shoulder, Vector3 aimDir, float reachFrac, bool isRightHand)
    {
        float reach = armLength * Mathf.Clamp(reachFrac, 0.45f, 0.96f);
        float sideSign = isRightHand ? 1f : -1f;
        // Slight inward convergence toward centerline for a cohesive 2-handed push pose
        Vector3 lateral = transform.right * (sideSign * armLength * 0.06f);
        return shoulder + aimDir * reach + lateral;
    }

    private Vector3 GetRightShoulderPosition()
    {
        if (rightUpperArmBone != null)
            return rightUpperArmBone.position;
        return transform.position + Vector3.up * 1.4f + transform.right * 0.18f;
    }

    private Vector3 GetLeftShoulderPosition()
    {
        if (leftUpperArmBone != null)
            return leftUpperArmBone.position;
        return transform.position + Vector3.up * 1.4f - transform.right * 0.18f;
    }

    private Vector3 GetXYDirection(Vector3 from, Vector3 to)
    {
        Vector3 delta = new Vector3(to.x - from.x, to.y - from.y, 0f);
        if (delta.sqrMagnitude > 0.0001f)
            return delta.normalized;

        Vector3 fwd = new Vector3(transform.forward.x, transform.forward.y, 0f);
        return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.right;
    }

    public void OnJumpStretch()
    {
        scaleOffset = jumpStretchScale - Vector3.one;
        scaleVelocity = Vector3.zero;

        Vector3 feetPos = transform.position + Vector3.up * 0.06f;
        AnimeVFXLibrary.SpawnKineticRing(
            feetPos,
            Quaternion.Euler(90f, 0f, 0f),
            new Color(1.6f, 2.2f, 2.8f, 0.85f),
            0.35f,
            1.65f,
            0.22f
        );
        SpawnDustBurst(feetPos, Vector3.up, 8, 2.8f);
        AnimeAudioManager.PlayJump();
    }

    public void OnDoubleJump(float moveInputX)
    {
        // Trigger snappy hip-centered 360 anime front-flip + strong tuck-to-stretch spring
        isFlipping = true;
        flipElapsed = 0f;
        scaleOffset = new Vector3(0.24f, -0.28f, 0.24f);
        scaleVelocity = new Vector3(-3.2f, 5.2f, -3.2f);

        Vector3 feetPos = transform.position + Vector3.up * 0.08f;

        // Dynamic HDR flash light under boots that illuminates nearby castle bricks
        AnimeVFXLibrary.SpawnFlashLight(feetPos + Vector3.back * 0.6f, new Color(0.35f, 0.85f, 1f), 7.5f, 8.5f, 0.22f);

        // Double-layered glowing mid-air arcane mana foothold rings (cyan core + golden outer halo)
        AnimeVFXLibrary.SpawnKineticRing(
            feetPos,
            Quaternion.Euler(90f, 0f, 0f),
            doubleJumpRingColor,
            0.42f,
            2.95f,
            0.28f
        );
        AnimeVFXLibrary.SpawnKineticRing(
            feetPos + Vector3.down * 0.06f,
            Quaternion.Euler(90f, 0f, 0f),
            doubleJumpAccentColor,
            0.65f,
            2.15f,
            0.22f
        );
        AnimeVFXLibrary.SpawnImpactFlare(
            feetPos + Vector3.back * 0.35f,
            new Color(5f, 6f, 7.5f, 1f),
            doubleJumpRingColor,
            1.85f,
            0.22f,
            withDistortionRing: false
        );

        SpawnDoubleJumpSparks(feetPos);
        SpawnAfterimageGhost(sprintAfterimageColor);
        AnimeAudioManager.PlayDoubleJump();
    }

    private void SpawnDoubleJumpSparks(Vector3 origin)
    {
        GameObject fx = new GameObject("DoubleJumpManaSparks");
        fx.transform.position = origin + Vector3.back * 0.2f;
        fx.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 10.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.85f, 0.98f, 1f, 1f),
            new Color(1f, 0.82f, 0.32f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.45f;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.renderMode = ParticleSystemRenderMode.Stretch;
        ren.velocityScale = 0.06f;
        ren.lengthScale = 2.2f;
        ren.sharedMaterial = AnimeVFXLibrary.SparkNeedleMat;
        ren.sortingOrder = 24;

        ps.Emit(18);
        Destroy(fx, 0.7f);
    }

    public void OnWallJump(int wallDir)
    {
        isFlipping = false;
        wallJumpKickPitchCurrent = wallJumpKickPitch;
        scaleOffset = jumpStretchScale - Vector3.one;
        scaleVelocity = Vector3.zero;

        Vector3 wallPos = transform.position + Vector3.up * 0.9f + Vector3.right * (wallDir * 0.38f);
        Quaternion wallRot = Quaternion.Euler(0f, wallDir > 0 ? -90f : 90f, 0f);

        AnimeVFXLibrary.SpawnKineticRing(
            wallPos,
            wallRot,
            new Color(0.6f, 2.8f, 4.5f, 0.95f),
            0.3f,
            1.8f,
            0.22f
        );
        SpawnDustBurst(wallPos, Vector3.right * -wallDir, 10, 4.5f);
        SpawnAfterimageGhost(sprintAfterimageColor);
        AnimeAudioManager.PlayWallJump();
    }

    public void OnLandSquash(float impactSpeed)
    {
        isFlipping = false;
        wallJumpKickPitchCurrent = 0f;
        float intensity = Mathf.Clamp(Mathf.Abs(impactSpeed) / 18f, 0.35f, 1.15f);
        scaleOffset = Vector3.Lerp(Vector3.zero, landSquashScale - Vector3.one, intensity);
        scaleVelocity = Vector3.zero;

        // Weighty physical knee-dip proportional to drop speed
        landingDipOffset = -maxLandingDip * Mathf.Clamp01(intensity * 0.9f);
        landingDipVelocity = -1.2f * intensity;

        Vector3 feetPos = transform.position + Vector3.up * 0.05f;
        if (intensity > 0.45f)
        {
            AnimeVFXLibrary.SpawnKineticRing(
                feetPos,
                Quaternion.Euler(90f, 0f, 0f),
                new Color(1.4f, 1.5f, 1.8f, 0.7f * intensity),
                0.3f,
                1.5f + intensity * 0.9f,
                0.22f
            );
        }
        SpawnDustBurst(feetPos, Vector3.up, Mathf.RoundToInt(6 + intensity * 8), 2.2f + intensity * 2.5f);
        if (intensity > 0.5f)
            AnimeVFXLibrary.TriggerGrassWave(feetPos, 0.3f, 3.8f + intensity * 2.2f, 0.35f, 0.75f * intensity, 2.2f, 0f);
        AnimeAudioManager.PlayLand(intensity);
    }

    private void SpawnDustBurst(Vector3 origin, Vector3 normalDir, int count, float maxSpeed)
    {
        GameObject obj = new GameObject("AnimeMovementDust");
        obj.transform.position = origin + Vector3.back * 0.15f;
        obj.transform.rotation = Quaternion.LookRotation(normalDir);

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(maxSpeed * 0.35f, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
        main.startColor = new Color(0.85f, 0.9f, 0.96f, 0.55f);
        main.gravityModifier = -0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.2f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.dampen = 0.3f;
        limitVel.limit = 0.8f;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.45f));

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.8f, 0.9f), 1f) },
            new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        var ren = ps.GetComponent<ParticleSystemRenderer>();
        ren.sharedMaterial = AnimeVFXLibrary.DustPuffMat;
        ren.sortingOrder = 17;

        ps.Emit(count);
        Destroy(obj, 0.7f);
    }

    public void SetCleaveAiming(bool aiming, Vector3 aimWorldPos)
    {
        SetCleaveAiming(aiming, aimWorldPos, aimWorldPos);
    }

    public void SetCleaveAiming(bool aiming, Vector3 cutStartWorld, Vector3 cutEndWorld)
    {
        isAimingLook = aiming;
        cleaveStartWorld = cutStartWorld;
        cleaveEndWorld = cutEndWorld;
        worldAimPoint = (cutStartWorld + cutEndWorld) * 0.5f;

        if (aiming)
        {
            if (armIKMode != ArmIKMode.CleaveAim)
                aimFilterInitialized = false;
            armIKMode = ArmIKMode.CleaveAim;
            lastActiveArmMode = ArmIKMode.CleaveAim;
            SetHandChargeActive(true, new Color(1f, 0.52f, 0.12f, 1f));
        }
        else if (armIKMode == ArmIKMode.CleaveAim)
        {
            armIKMode = ArmIKMode.None;
            aimFilterInitialized = false;
            SetHandChargeActive(false, Color.white);
        }

        if (anim != null)
            anim.updateMode = aiming ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
    }

    public void SetAardAiming(bool aiming, Vector3 aimWorldPos)
    {
        isAimingLook = aiming;
        worldAimPoint = aimWorldPos;

        if (aiming)
        {
            if (armIKMode != ArmIKMode.AardAim)
                aimFilterInitialized = false;
            armIKMode = ArmIKMode.AardAim;
            lastActiveArmMode = ArmIKMode.AardAim;
            SetHandChargeActive(true, new Color(0.25f, 0.85f, 1f, 1f));
        }
        else if (armIKMode == ArmIKMode.AardAim)
        {
            armIKMode = ArmIKMode.None;
            aimFilterInitialized = false;
            SetHandChargeActive(false, Color.white);
        }
    }

    public void TriggerCleaveSlash(Vector3 aimWorldPos)
    {
        TriggerCleaveSlash(aimWorldPos, aimWorldPos + Vector3.down);
    }

    public void TriggerCleaveSlash(Vector3 cutStartWorld, Vector3 cutEndWorld)
    {
        cleaveStartWorld = cutStartWorld;
        cleaveEndWorld = cutEndWorld;
        worldAimPoint = (cutStartWorld + cutEndWorld) * 0.5f;
        isAimingLook = false;
        SetHandChargeActive(false, Color.white);

        Vector3 shoulder = GetRightShoulderPosition();
        swipeMidDir = GetXYDirection(shoulder, worldAimPoint);

        Vector3 rawSlash = new Vector3(cutEndWorld.x - cutStartWorld.x, cutEndWorld.y - cutStartWorld.y, 0f);
        swipeSlashDir = rawSlash.sqrMagnitude > 0.001f ? rawSlash.normalized : Vector3.down;

        // Start swipe seamlessly from the current aim wind-up (or default cocked-back angle)
        swipeStartS = (armIKMode == ArmIKMode.CleaveAim && aimFilterInitialized) ? smoothedWindUpS : -0.75f;
        currentSwipeS = swipeStartS;
        actionElapsed = 0f;

        armIKMode = ArmIKMode.CleaveSwipe;
        lastActiveArmMode = ArmIKMode.CleaveSwipe;
        aimFilterInitialized = false;
        if (enableSpellArmIK)
            currentRightArmIKWeight = maxArmIKWeight;

        if (anim != null)
        {
            anim.updateMode = AnimatorUpdateMode.Normal;
            anim.SetTrigger("TriggerCleave");
        }

        scaleOffset = new Vector3(-0.12f, 0.16f, -0.12f);
        // Upper-body follow-through spine twist & pitch matching the exact 360 Cleave cut direction!
        float facingSign = Mathf.Sign(transform.forward.x);
        spineTwistYaw = (swipeSlashDir.x * facingSign >= 0f ? 1f : -1f) * cleaveSpineTwistYaw;
        spineRecoilPitch = Mathf.Clamp(-swipeSlashDir.y * 14f, -14f, 14f);
        ActivateHandTrail(cleaveTrailColor);
    }

    public void TriggerAardCast(Vector3 aimWorldPos)
    {
        worldAimPoint = aimWorldPos;
        isAimingLook = false;
        SetHandChargeActive(false, Color.white);

        Vector3 shoulder = GetRightShoulderPosition();
        aardAimDir = GetXYDirection(shoulder, aimWorldPos);
        actionElapsed = 0f;

        armIKMode = ArmIKMode.AardThrust;
        lastActiveArmMode = ArmIKMode.AardThrust;
        aimFilterInitialized = false;
        if (enableSpellArmIK)
        {
            currentRightArmIKWeight = maxArmIKWeight;
            if (useBothHandsForAard)
                currentLeftArmIKWeight = maxArmIKWeight * 0.85f;
        }

        if (anim != null)
        {
            anim.updateMode = AnimatorUpdateMode.Normal;
            anim.SetTrigger("TriggerAard");
        }

        scaleOffset = new Vector3(0.14f, -0.1f, 0.14f);
        // Snappy backward torso recoil from the telekinetic blast force!
        spineRecoilPitch = aardSpineRecoilPitch;
        spineTwistYaw = 0f;
        ActivateHandTrail(aardTrailColor);
    }

    public void TriggerPickaxeSwing(Vector3 aimWorldPos, float speedMult, Color trailHDR, bool flipSwing)
    {
        // Let the Mixamo Layer 1 Upperbody swing animation own the arm cleanly (no flat IK override!),
        // while adding crisp spine aim-pitch toward ceilings/floors, squash-stretch punch, and hand trail!
        worldAimPoint = aimWorldPos;
        isAimingLook = false;
        SetHandChargeActive(false, Color.white);

        if (armIKMode == ArmIKMode.CleaveSwipe)
            armIKMode = ArmIKMode.None;

        Vector3 shoulder = GetRightShoulderPosition();
        Vector3 aimDir = GetXYDirection(shoulder, aimWorldPos);

        scaleOffset = new Vector3(-0.07f, 0.09f, -0.07f);
        float facingSign = Mathf.Sign(transform.forward.x);
        spineTwistYaw = (flipSwing ? -1f : 1f) * 12f * facingSign;
        // Aim upper chest cleanly upward when mining ceilings, downward when mining floors!
        spineRecoilPitch = Mathf.Clamp(-aimDir.y * 28f, -26f, 28f);
        ActivateHandTrail(trailHDR);
    }

    private void ActivateHandTrail(Color hdrColor)
    {
        if (handTrail == null) return;
        handTrail.Clear();
        handTrail.startColor = hdrColor;
        handTrail.endColor = new Color(hdrColor.r, hdrColor.g, hdrColor.b, 0f);
        handTrail.emitting = true;
        trailTimer = trailActiveDuration;
    }
}