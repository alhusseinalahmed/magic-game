using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Karlson2DController : MonoBehaviour
{
    [Header("Movement & Momentum")]
    public float maxMoveSpeed = 14f;
    public float moveAcceleration = 95f;
    public float airControlMultiplier = 0.65f;
    public float counterMovementStrength = 14f;
    public float extraGravity = 28f;

    [Header("Jumping, Double Jump & Wall Slide")]
    public float jumpForce = 15f;
    public int maxAirJumps = 1;
    public float doubleJumpForce = 17.2f;
    public bool refreshAirJumpOnWallJump = true;
    public float wallJumpHorizontalForce = 13.5f;
    public float wallJumpUpForce = 14.5f;
    public float maxWallSlideSpeed = 3.6f;
    public float wallCoyoteTime = 0.14f;
    public float wallJumpControlLockTime = 0.13f;
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.12f;

    [Header("Crouch & Slide")]
    public float slideBoostForce = 10f;
    public float slideFriction = 1.4f;
    public float minSlideStartSpeed = 5f;
    public float minSlideStopSpeed = 2.2f;

    [Header("Rocket Ground-Slam (Press S in Air)")]
    public float slamStartSpeed = 16f;
    public float slamAcceleration = 105f;
    public float slamMaxSpeed = 44f;
    public float slamShockwaveRadius = 6.0f;
    public float slamShockwaveImpulse = 16f;

    [Header("Super Charge Jump (Hold Space on Ground -> Release!)")]
    public float superJumpHoldThreshold = 0.15f;
    public float superJumpChargeTime = 0.58f;
    public float superJumpMinCharge = 0.12f;
    public float superJumpMinForce = 21.5f;
    public float superJumpMaxForce = 31.5f;
    public float superJumpHorizontalAssist = 4.5f;

    [Header("Anime Flight & Infinite Hover (Press Q to Toggle)")]
    public float flightMaxMana = 2.8f;
    public float flightGroundRegenRate = 6.0f;
    public float flightUndergroundGroundRegen = 0.55f;
    public float flightHoverRegenRate = 0.25f;
    public float flightMoveDrainRate = 0.65f;
    public float flightMoveSpeed = 13.5f;
    public float flightAcceleration = 55f;
    public float flightHoverBobAmplitude = 0.35f;
    public float flightBoostSpeed = 36f;
    public float flightBoostDuration = 0.38f;
    public float flightBoostCooldown = 0.65f;
    public float flightBoostManaCost = 0.75f;

    [Header("Karlson 2D Idle Slow-Mo (Optional - Off by default for Chill Mining)")]
    public bool enableIdleSlowMo = false;
    [Range(0.1f, 1f)] public float idleTimeScale = 0.5f;
    public float timeScaleLerpSpeed = 16f;

    [Header("Detection & Visuals")]
    public LayerMask groundLayer;
    public Transform visualRoot;
    public Animator animator;

    [HideInInspector] public bool isCleaveTimeStopped = false;

    public bool IsGrounded => isGrounded;
    public bool IsSliding => isSliding;
    public bool IsCrouching => isCrouching;
    public bool IsWallSliding => isWallSliding;
    public bool IsGroundSlamming => isGroundSlamming;
    public bool IsChargingSuperJump => isChargingSuperJump;
    public float SuperJumpCharge => superJumpCharge;
    public bool IsFlying => isFlying;
    public bool IsFlightBoosting => flightBoostTimer > 0f;
    public Vector2 FlightVelocity => isFlying ? new Vector2(rb != null ? rb.linearVelocity.x : 0f, rb != null ? rb.linearVelocity.y : 0f) : Vector2.zero;
    public float FlightManaNormalized => flightMaxMana > 0.01f ? Mathf.Clamp01(flightMana / flightMaxMana) : 0f;
    public bool IsHovering => isFlying;
    public float HoverEnergyNormalized => FlightManaNormalized;
    public bool IsIdleSlowMoActive => isIdleSlowMoActive;
    public int WallDirection => wallDirection;
    public Vector3 WallContactPoint => wallContactPoint;
    public float MoveInput => moveInput;

    private Rigidbody rb;
    private CapsuleCollider col;
    private LayerMask effectiveGroundMask;
    private LayerMask effectiveStandableMask;
    private bool hasGroundCollisionContact;
    private float defaultHeight;
    private Vector3 defaultCenter;

    private float moveInput;
    private float verticalInput;
    private bool isGrounded;
    private bool isTouchingWall;
    private int wallDirection; // -1 = left wall, 1 = right wall
    private Vector3 wallContactPoint;
    private bool isWallSliding;
    private bool isGroundSlamming;
    private float slamCurrentSpeed;
    private float slamStartHeight;
    private float lastAirVerticalVel;
    private bool isCrouching;
    private bool isSliding;
    private bool isChargingSuperJump;
    private float superJumpCharge;
    private bool isSuperJumping;
    private bool isHoldingSpaceOnGround;
    private float spaceHoldElapsed;
    private float pendingReleaseSuperCharge;
    private bool isFlying;
    private bool isFlightToggled;
    private float flightMana;
    private float flightElapsed;
    private float flightBoostTimer;
    private float flightBoostCooldownTimer;
    private Vector2 flightBoostDir;
    private float smoothedAnimFlightSpeed;
    private bool isIdleSlowMoActive;
    private float idleSlowMoSettleTimer;
    private PostFXJuiceController postFX;

    private int airJumpsRemaining;
    private float coyoteTimer;
    private float wallCoyoteTimer;
    private int lastWallDirection;
    private float wallJumpLockTimer;
    private float jumpBufferTimer;
    private float groundIgnoreTimer;
    private float skidCooldownTimer;
    private float defaultFixedDeltaTime;
    private float currentFacingY = 90f;

    private AnimeCharacterJuice animeJuice; 
    private bool wasGrounded;

    public void SetFacingDirection(float directionX)
    {
        if (Mathf.Abs(directionX) < 0.01f) return;

        currentFacingY = directionX >= 0f ? 90f : -90f;
        if (animeJuice != null)
        {
            animeJuice.SetFacingAngleImmediate(currentFacingY);
        }
        else if (visualRoot != null)
        {
            Vector3 euler = visualRoot.localEulerAngles;
            visualRoot.localEulerAngles = new Vector3(euler.x, currentFacingY, euler.z);
        }
    }

    private void Awake()
    {
        animeJuice = GetComponentInChildren<AnimeCharacterJuice>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        defaultHeight = col.height;
        defaultCenter = col.center;
        defaultFixedDeltaTime = Time.fixedDeltaTime;

        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        PhysicsMaterial frictionlessMat = new PhysicsMaterial("PlayerFrictionless")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        col.material = frictionlessMat;

        if (groundLayer.value == 0)
            effectiveGroundMask = ~LayerMask.GetMask("Ignore Raycast");
        else
            effectiveGroundMask = groundLayer;

        // Allow standing cleanly on both Ground AND Sliceable props/crates/debris so player never hangs in Falling Idle
        int sliceableBit = LayerMask.GetMask("Sliceable");
        effectiveStandableMask = effectiveGroundMask | sliceableBit;

        airJumpsRemaining = maxAirJumps;
        flightMana = flightMaxMana;
    }

    public void RefillFlightMana(float normalizedAmount = 1f)
    {
        flightMana = Mathf.Clamp(flightMana + flightMaxMana * normalizedAmount, 0f, flightMaxMana);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision.transform.root == transform.root) return;
        int objLayerMask = 1 << collision.gameObject.layer;
        if ((effectiveStandableMask.value & objLayerMask) == 0) return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.55f)
            {
                hasGroundCollisionContact = true;
                break;
            }
        }
    }

    private void Update()
    {
        if (GamePauseMenu.IsPaused || MagicGame.Mining.MiningHUDAndShopUI.IsShopOpen)
        {
            moveInput = 0f;
            verticalInput = 0f;
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        float right = (kb.dKey.isPressed || kb.rightArrowKey.isPressed) ? 1f : 0f;
        float left = (kb.aKey.isPressed || kb.leftArrowKey.isPressed) ? 1f : 0f;
        moveInput = right - left;

        float up = (kb.wKey.isPressed || kb.upArrowKey.isPressed) ? 1f : 0f;
        float down = (kb.sKey.isPressed || kb.downArrowKey.isPressed) ? 1f : 0f;
        verticalInput = up - down;

        bool wJumpPressed = !isFlying && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame);
        bool wJumpReleased = !isFlying && (kb.wKey.wasReleasedThisFrame || kb.upArrowKey.wasReleasedThisFrame);

        // Spacebar on ground: Quick tap (< 0.15s) = crisp normal jump; Hold & Release = Super Charge Jump!
        // Spacebar in air: Instant Wall-Jump / Double-Jump on press!
        if (!isFlying && !isCleaveTimeStopped)
        {
            if (kb.spaceKey.wasPressedThisFrame)
            {
                if (isGrounded || coyoteTimer > 0f)
                {
                    isHoldingSpaceOnGround = true;
                    spaceHoldElapsed = 0f;
                }
                else
                {
                    jumpBufferTimer = jumpBufferTime;
                }
            }

            if (isHoldingSpaceOnGround)
            {
                if (kb.spaceKey.isPressed && (isGrounded || coyoteTimer > 0f))
                {
                    spaceHoldElapsed += Time.unscaledDeltaTime;
                }
                else if (kb.spaceKey.wasReleasedThisFrame)
                {
                    isHoldingSpaceOnGround = false;
                    pendingReleaseSuperCharge = isChargingSuperJump ? superJumpCharge : 0f;
                    jumpBufferTimer = jumpBufferTime;
                }
                else if (!kb.spaceKey.isPressed)
                {
                    isHoldingSpaceOnGround = false;
                }
                else if (!isGrounded && coyoteTimer <= 0f)
                {
                    // Walked off a ledge while holding Space: cancel ground charge cleanly
                    isHoldingSpaceOnGround = false;
                }
            }
        }
        else
        {
            isHoldingSpaceOnGround = false;
        }

        if (wJumpPressed)
        {
            pendingReleaseSuperCharge = 0f;
            jumpBufferTimer = jumpBufferTime;
        }
        else if (jumpBufferTimer > 0f && !kb.spaceKey.wasReleasedThisFrame)
        {
            jumpBufferTimer -= Time.unscaledDeltaTime;
        }

        if (isSuperJumping && (rb.linearVelocity.y <= 0f || isGrounded))
            isSuperJumping = false;

        if ((wJumpReleased || (kb.spaceKey.wasReleasedThisFrame && !isChargingSuperJump && pendingReleaseSuperCharge <= 0f))
            && rb.linearVelocity.y > 0f && !isSuperJumping && !isFlying && !isGrounded)
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, rb.linearVelocity.y * 0.5f, 0f);

        // Dedicated Q key toggles Flight & Infinite Hover cleanly (zero conflict with Space or W!)
        if (kb.qKey.wasPressedThisFrame && !isCleaveTimeStopped)
        {
            if (isFlightToggled || isFlying)
            {
                isFlightToggled = false;
                isFlying = false;
                flightBoostTimer = 0f;
            }
            else
            {
                isFlightToggled = true;
                isFlying = true;
                isGroundSlamming = false;
                isWallSliding = false;
                isSliding = false;
                isCrouching = false;
                col.height = defaultHeight;
                col.center = defaultCenter;
                if (animeJuice != null) animeJuice.SetGroundSlamming(false);

                // If activated from the ground, smoothly lift off into a regal hover!
                if (isGrounded)
                {
                    isGrounded = false;
                    groundIgnoreTimer = 0.14f;
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.5f, 5.5f, 0f);
                }
            }
        }

        if (flightBoostCooldownTimer > 0f)
            flightBoostCooldownTimer -= Time.unscaledDeltaTime;

        // Shift while flying triggers explosive Crimson Flight Boost Dash!
        bool boostPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
        if (boostPressed && isFlying && flightBoostCooldownTimer <= 0f && flightMana >= flightBoostManaCost && !isCleaveTimeStopped)
        {
            StartFlightBoost();
        }

        // Rocket Ground-Slam: S/Down in air when NOT flying, OR C/Ctrl while flying to slam straight out of flight!
        bool slamPressed = (!isFlying && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
            || (isFlying && (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame));
        if (slamPressed && !isGrounded && !isWallSliding && !isGroundSlamming && !isCleaveTimeStopped)
        {
            isFlightToggled = false;
            isFlying = false;
            flightBoostTimer = 0f;
            StartGroundSlam();
        }

        // S / DownArrow in air steers flight or triggers Ground-Slam; on ground it crouches/slides and charges Super Jump!
        bool crouchHeld = kb.leftCtrlKey.isPressed || kb.cKey.isPressed
            || (isGrounded && !isGroundSlamming && (kb.sKey.isPressed || kb.downArrowKey.isPressed));
        if (skidCooldownTimer > 0f)
            skidCooldownTimer -= Time.unscaledDeltaTime;

        HandleCrouchInput(crouchHeld);
        UpdateSuperJumpCharge();
        HandleKarlsonTimeScale();
        UpdateVisualsAndAnimations();
    }

    private void StartFlightBoost()
    {
        flightMana = Mathf.Max(0f, flightMana - flightBoostManaCost);
        flightBoostTimer = flightBoostDuration;
        flightBoostCooldownTimer = flightBoostCooldown;

        Vector2 dir = new Vector2(moveInput, verticalInput);
        if (dir.sqrMagnitude < 0.05f)
            dir = new Vector2(currentFacingY >= 0f ? 1f : -1f, 0.1f);
        flightBoostDir = dir.normalized;

        if (Mathf.Abs(flightBoostDir.x) > 0.1f)
            SetFacingDirection(flightBoostDir.x);

        rb.linearVelocity = new Vector3(flightBoostDir.x * flightBoostSpeed, flightBoostDir.y * flightBoostSpeed, 0f);

        if (animeJuice != null)
            animeJuice.OnFlightBoostDash(new Vector3(flightBoostDir.x, flightBoostDir.y, 0f));
    }

    private void UpdateSuperJumpCharge()
    {
        bool canCharge = isGrounded && isHoldingSpaceOnGround && spaceHoldElapsed >= superJumpHoldThreshold
            && !isSliding && !isGroundSlamming && !isFlying && !isCleaveTimeStopped;
        if (canCharge)
        {
            isChargingSuperJump = true;
            superJumpCharge = Mathf.Clamp01(superJumpCharge + Time.unscaledDeltaTime / Mathf.Max(0.15f, superJumpChargeTime));
        }
        else
        {
            isChargingSuperJump = false;
            superJumpCharge = Mathf.MoveTowards(superJumpCharge, 0f, Time.unscaledDeltaTime * 5.0f);
        }

        if (animeJuice != null)
            animeJuice.SetSuperJumpCharge(isChargingSuperJump && superJumpCharge > 0.04f, superJumpCharge);
    }

    private void FixedUpdate()
    {
        if (wallJumpLockTimer > 0f)
            wallJumpLockTimer -= Time.fixedDeltaTime;

        CheckEnvironment();
        ApplyMovement();
        ApplyWallSlideAndGravity();

        if (jumpBufferTimer > 0f)
        {
            if (coyoteTimer > 0f)
            {
                float capturedCharge = Mathf.Max(pendingReleaseSuperCharge, superJumpCharge);
                pendingReleaseSuperCharge = 0f;
                if (capturedCharge >= superJumpMinCharge)
                {
                    float chargeLevel = Mathf.InverseLerp(superJumpMinCharge, 1f, capturedCharge);
                    float launchUp = Mathf.Lerp(superJumpMinForce, superJumpMaxForce, chargeLevel);
                    float launchX = rb.linearVelocity.x + moveInput * superJumpHorizontalAssist;
                    superJumpCharge = 0f;
                    isChargingSuperJump = false;
                    isSuperJumping = true;
                    isCrouching = false;
                    col.height = defaultHeight;
                    col.center = defaultCenter;
                    PerformJump(new Vector3(launchX, launchUp, 0f), JumpKind.Super, 0, capturedCharge);
                }
                else
                {
                    PerformJump(Vector3.up * jumpForce, JumpKind.Ground, 0);
                }
            }
            else if ((isTouchingWall || wallCoyoteTimer > 0f) && !isGrounded)
            {
                int kickWallDir = isTouchingWall ? wallDirection : lastWallDirection;
                if (kickWallDir == 0) kickWallDir = 1;
                Vector3 wallJumpDir = new Vector3(-kickWallDir * wallJumpHorizontalForce, wallJumpUpForce, 0f);
                PerformJump(wallJumpDir, JumpKind.Wall, kickWallDir);
            }
            else if (airJumpsRemaining > 0)
            {
                airJumpsRemaining--;
                PerformJump(Vector3.up * doubleJumpForce, JumpKind.Double, 0);
            }
        }
    }

    private void CheckEnvironment()
    {
        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.fixedDeltaTime;
            isGrounded = false;
        }
        else
        {
            Vector3 bottomSphereLocal = col.center + Vector3.down * Mathf.Max(0f, (col.height * 0.5f) - col.radius);
            Vector3 sphereOrigin = transform.TransformPoint(bottomSphereLocal);
            float castRadius = col.radius * 0.92f;
            float castDist = rb.linearVelocity.y <= 0.35f ? 0.16f : 0.07f;

            isGrounded = hasGroundCollisionContact && rb.linearVelocity.y <= 1.2f;

            if (!isGrounded)
            {
                // Downward SphereCast catches seams, slightly uneven flagstones, and fast descents immediately
                if (Physics.SphereCast(sphereOrigin + Vector3.up * 0.04f, castRadius, Vector3.down, out RaycastHit hit, castDist + 0.04f, effectiveStandableMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.root != transform.root && hit.normal.y > 0.55f && rb.linearVelocity.y <= 1.2f)
                        isGrounded = true;
                }
            }

            if (!isGrounded)
            {
                Collider[] groundHits = Physics.OverlapSphere(sphereOrigin + Vector3.down * 0.08f, castRadius, effectiveStandableMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < groundHits.Length; i++)
                {
                    if (groundHits[i].transform.root != transform.root)
                    {
                        isGrounded = true;
                        break;
                    }
                }
            }
        }
        hasGroundCollisionContact = false;

        if (isGrounded)
        {
            if (!wasGrounded)
            {
                if (isGroundSlamming)
                {
                    CompleteGroundSlam();
                }
                else if (animeJuice != null)
                {
                    animeJuice.OnLandSquash(lastAirVerticalVel);
                }
            }
        }
        else
        {
            lastAirVerticalVel = rb.linearVelocity.y;
        }

        wasGrounded = isGrounded;

        if (isGrounded)
        {
            coyoteTimer = coyoteTime;
            airJumpsRemaining = maxAirJumps;
            float regenRate = transform.position.y >= -0.8f ? flightGroundRegenRate : flightUndergroundGroundRegen;
            flightMana = Mathf.Min(flightMaxMana, flightMana + regenRate * Time.fixedDeltaTime);
            isFlying = false;
            isFlightToggled = false;
            flightBoostTimer = 0f;
            wallCoyoteTimer = 0f;
            isWallSliding = false;
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;
        }

        Vector3 chest = transform.position + Vector3.up * (col.height * 0.5f);
        float wallCheckDist = col.radius + 0.18f;

        if (Physics.Raycast(chest, Vector3.right, out RaycastHit rightHit, wallCheckDist, effectiveGroundMask) && rightHit.transform.root != transform.root)
        {
            isTouchingWall = true;
            wallDirection = 1;
            wallContactPoint = rightHit.point;
        }
        else if (Physics.Raycast(chest, Vector3.left, out RaycastHit leftHit, wallCheckDist, effectiveGroundMask) && leftHit.transform.root != transform.root)
        {
            isTouchingWall = true;
            wallDirection = -1;
            wallContactPoint = leftHit.point;
        }
        else
        {
            isTouchingWall = false;
            wallDirection = 0;
        }

        if (isTouchingWall && !isGrounded)
        {
            wallCoyoteTimer = wallCoyoteTime;
            lastWallDirection = wallDirection;
        }
        else if (wallCoyoteTimer > 0f)
        {
            wallCoyoteTimer -= Time.fixedDeltaTime;
        }

        // Wall-slide engages when airborne, touching wall, descending, not flying, and not pushing away
        bool pushingAway = Mathf.Abs(moveInput) > 0.25f && Mathf.Sign(moveInput) == -wallDirection;
        isWallSliding = !isGrounded && !isFlying && isTouchingWall && rb.linearVelocity.y <= 0.6f && wallJumpLockTimer <= 0f && !pushingAway;
    }

    private void ApplyMovement()
    {
        if (isFlying) return; // Handled smoothly in 8 directions by ApplyWallSlideAndGravity

        float vx = rb.linearVelocity.x;

        if (isSliding)
        {
            rb.AddForce(new Vector3(-vx * slideFriction, 0f, 0f), ForceMode.Acceleration);
            if (Mathf.Abs(vx) < minSlideStopSpeed || !isCrouching || !isGrounded)
                isSliding = false;
            return;
        }

        float airMult = wallJumpLockTimer > 0f ? airControlMultiplier * 0.18f : airControlMultiplier;
        float accel = isGrounded ? moveAcceleration : moveAcceleration * airMult;
        float targetMaxSpeed = isCrouching ? maxMoveSpeed * 0.45f : maxMoveSpeed;

        if (Mathf.Abs(moveInput) > 0.01f)
        {
            if (Mathf.Sign(moveInput) != Mathf.Sign(vx) || Mathf.Abs(vx) < targetMaxSpeed)
            {
                rb.AddForce(new Vector3(moveInput * accel, 0f, 0f), ForceMode.Acceleration);
            }
        }

        if (isGrounded && (Mathf.Abs(moveInput) < 0.01f || Mathf.Sign(moveInput) != Mathf.Sign(vx)))
        {
            if (Mathf.Abs(moveInput) < 0.01f && Mathf.Abs(vx) < 0.5f)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            else
            {
                rb.AddForce(new Vector3(-vx * counterMovementStrength, 0f, 0f), ForceMode.Acceleration);
            }
        }
    }

    private void ApplyWallSlideAndGravity()
    {
        if (isGroundSlamming)
        {
            isFlying = false;
            isFlightToggled = false;
            slamCurrentSpeed = Mathf.Min(slamMaxSpeed, slamCurrentSpeed + slamAcceleration * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.90f, -slamCurrentSpeed, 0f);
            return;
        }

        if (isWallSliding)
        {
            isFlying = false;
            isFlightToggled = false;
            if (rb.linearVelocity.y < -maxWallSlideSpeed)
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, -maxWallSlideSpeed, 0f);
            return;
        }

        // Dedicated Q Flight & Infinite Hover: NEVER cancelled by Cleave time-stop!
        if (isFlightToggled && !isGrounded)
        {
            isFlying = true;
            // Cancel gravity completely while hovering/flying — including during Cleave time-stop so you never drop!
            rb.AddForce(-Physics.gravity, ForceMode.Acceleration);

            if (isCleaveTimeStopped)
            {
                rb.linearVelocity = Vector3.zero;
                return;
            }

            flightElapsed += Time.fixedDeltaTime;

            if (flightBoostTimer > 0f)
            {
                flightBoostTimer -= Time.fixedDeltaTime;
                // Maintain explosive velocity during boost, easing gracefully at the very tail so momentum feels super fluid!
                float boostT = Mathf.Clamp01(flightBoostTimer / Mathf.Max(0.01f, flightBoostDuration));
                float curSpeed = Mathf.Lerp(flightMoveSpeed * 1.45f, flightBoostSpeed, Mathf.Pow(boostT, 0.45f));
                rb.linearVelocity = new Vector3(flightBoostDir.x * curSpeed, flightBoostDir.y * curSpeed, 0f);
                return;
            }

            Vector2 wishDir = new Vector2(moveInput, verticalInput);
            bool hasMoveInput = wishDir.sqrMagnitude > 0.04f;

            if (hasMoveInput && flightMana > 0f)
            {
                flightMana = Mathf.Max(0f, flightMana - flightMoveDrainRate * Time.fixedDeltaTime);
                wishDir = wishDir.normalized;
                Vector3 desiredVel = new Vector3(wishDir.x * flightMoveSpeed, wishDir.y * flightMoveSpeed, 0f);
                rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, desiredVel, flightAcceleration * Time.fixedDeltaTime);
            }
            else
            {
                // Infinite eerie hover! Zero mana drain (and gentle mana recovery) when hovering still!
                if (!hasMoveInput)
                    flightMana = Mathf.Min(flightMaxMana, flightMana + flightHoverRegenRate * Time.fixedDeltaTime);

                float bobY = Mathf.Sin(flightElapsed * 4.2f) * flightHoverBobAmplitude;
                Vector3 hoverVel = new Vector3(0f, bobY, 0f);
                rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, hoverVel, Time.fixedDeltaTime * 9.5f);
            }
            return;
        }

        isFlying = false;
        isFlightToggled = false;
        flightElapsed = 0f;

        if (!isGrounded)
            rb.AddForce(Vector3.down * extraGravity, ForceMode.Acceleration);
    }

    private enum JumpKind { Ground, Wall, Double, Super }

    private void PerformJump(Vector3 velocityImpulse, JumpKind kind, int wallDir, float superCharge01 = 0f)
    {
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        isSliding = false;
        isWallSliding = false;
        if (isGroundSlamming)
        {
            isGroundSlamming = false;
            if (animeJuice != null) animeJuice.SetGroundSlamming(false);
        }
        isGrounded = false;
        groundIgnoreTimer = 0.1f;

        Vector3 vel = rb.linearVelocity;
        if (kind == JumpKind.Wall)
        {
            wallCoyoteTimer = 0f;
            wallJumpLockTimer = wallJumpControlLockTime;
            if (refreshAirJumpOnWallJump)
                airJumpsRemaining = maxAirJumps;
            flightMana = Mathf.Min(flightMaxMana, flightMana + flightMaxMana * 0.5f);
            isFlying = false;
            isFlightToggled = false;

            vel.x = velocityImpulse.x;
            vel.y = velocityImpulse.y;
            SetFacingDirection(-wallDir);
        }
        else if (kind == JumpKind.Double)
        {
            // Snappy mid-air horizontal redirect if pressing a direction on double jump
            if (Mathf.Abs(moveInput) > 0.1f)
            {
                float targetAirX = moveInput * maxMoveSpeed * 0.82f;
                if (Mathf.Sign(moveInput) != Mathf.Sign(vel.x) || Mathf.Abs(vel.x) < Mathf.Abs(targetAirX))
                    vel.x = Mathf.Lerp(vel.x, targetAirX, 0.65f);
                SetFacingDirection(moveInput);
            }
            vel.y = velocityImpulse.y;
        }
        else if (kind == JumpKind.Super)
        {
            vel.x = velocityImpulse.x;
            vel.y = velocityImpulse.y;
            airJumpsRemaining = maxAirJumps;
            TriggerAnimSafe("SuperJumpTrigger");
        }
        else
        {
            if (velocityImpulse.x != 0f) vel.x = velocityImpulse.x;
            vel.y = velocityImpulse.y;
        }

        rb.linearVelocity = vel;

        if (animeJuice != null)
        {
            if (kind == JumpKind.Wall)
                animeJuice.OnWallJump(wallDir);
            else if (kind == JumpKind.Double)
                animeJuice.OnDoubleJump(moveInput);
            else if (kind == JumpKind.Super)
                animeJuice.OnSuperJumpLaunch(superCharge01);
            else
                animeJuice.OnJumpStretch();
        }
    }

    private void HandleCrouchInput(bool crouchHeld)
    {
        if (crouchHeld && !isCrouching)
        {
            isCrouching = true;
            col.height = defaultHeight * 0.5f;
            col.center = defaultCenter * 0.5f;

            if (isGrounded && Mathf.Abs(rb.linearVelocity.x) >= minSlideStartSpeed)
            {
                isSliding = true;
                float dir = Mathf.Sign(rb.linearVelocity.x);
                rb.AddForce(new Vector3(dir * slideBoostForce, 0f, 0f), ForceMode.Impulse);
            }
        }
        else if (!crouchHeld && isCrouching)
        {
            Vector3 headOrigin = transform.position + Vector3.up * (col.height * 0.9f);
            float clearance = (defaultHeight - col.height) + 0.1f;

            if (!Physics.SphereCast(headOrigin, col.radius * 0.8f, Vector3.up, out RaycastHit hit, clearance, effectiveGroundMask) || hit.transform.root == transform.root)
            {
                isCrouching = false;
                isSliding = false;
                col.height = defaultHeight;
                col.center = defaultCenter;
            }
        }
    }

    private void HandleKarlsonTimeScale()
    {
        if (GamePauseMenu.IsPaused || MagicGame.Mining.MiningHUDAndShopUI.IsShopOpen)
        {
            moveInput = 0f;
            verticalInput = 0f;
            return;
        }
        if (isCleaveTimeStopped)
        {
            if (isIdleSlowMoActive)
            {
                isIdleSlowMoActive = false;
                AnimeAudioManager.SetIdleSlowMoLoop(false);
                if (postFX != null) postFX.SetIdleSlowMo(false);
            }
            return;
        }

        float targetScale = 1f;
        bool isGroundedIdle = isGrounded && !isSliding && !isChargingSuperJump
            && Mathf.Abs(moveInput) < 0.05f && jumpBufferTimer <= 0f;

        bool wantsSlowMo = enableIdleSlowMo && isGroundedIdle;
        if (wantsSlowMo)
        {
            idleSlowMoSettleTimer += Time.unscaledDeltaTime;
            targetScale = idleTimeScale;
        }
        else
        {
            idleSlowMoSettleTimer = 0f;
        }

        bool activeSlowMo = wantsSlowMo && idleSlowMoSettleTimer >= 0.06f;
        if (activeSlowMo != isIdleSlowMoActive)
        {
            isIdleSlowMoActive = activeSlowMo;
            if (activeSlowMo)
            {
                AnimeAudioManager.PlaySlowMoEnter();
                AnimeAudioManager.SetIdleSlowMoLoop(true);
            }
            else
            {
                AnimeAudioManager.PlaySlowMoExit();
                AnimeAudioManager.SetIdleSlowMoLoop(false);
            }
            if (postFX != null)
                postFX.SetIdleSlowMo(activeSlowMo);
        }

        Time.timeScale = Mathf.Lerp(Time.timeScale, targetScale, Time.unscaledDeltaTime * timeScaleLerpSpeed);
        Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
    }

    private void UpdateVisualsAndAnimations()
    {
        if (isGroundSlamming)
        {
            slamCurrentSpeed = Mathf.Min(slamMaxSpeed, slamCurrentSpeed + slamAcceleration * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.90f, -slamCurrentSpeed, 0f);
            return;
        }

        if (isWallSliding)
        {
            // Face the brick wall while wall-sliding so palms brace cleanly against it
            currentFacingY = wallDirection > 0 ? 90f : -90f;
        }
        else if (wallJumpLockTimer <= 0f && Mathf.Abs(moveInput) > 0.05f)
        {
            currentFacingY = moveInput > 0f ? 90f : -90f;
        }

        // High-speed ground turnaround skid burst (reversing direction while sprinting)
        if (isGrounded && !isSliding && skidCooldownTimer <= 0f
            && Mathf.Abs(moveInput) > 0.1f && Mathf.Abs(rb.linearVelocity.x) > 7.2f
            && Mathf.Sign(moveInput) != Mathf.Sign(rb.linearVelocity.x))
        {
            skidCooldownTimer = 0.24f;
            if (animeJuice != null)
                animeJuice.OnTurnaroundSkid(Mathf.Sign(rb.linearVelocity.x));
        }

        if (animeJuice != null)
        {
            animeJuice.SetTargetFacingAngle(currentFacingY);
            animeJuice.SetSliding(isSliding);
            animeJuice.SetCrouching(isCrouching && !isSliding && isGrounded);
            animeJuice.SetWallSliding(isWallSliding, wallDirection, wallContactPoint);
            animeJuice.SetGroundSlamming(isGroundSlamming);
            animeJuice.SetFlightState(isFlying, FlightVelocity, IsFlightBoosting);
        }
        else if (visualRoot != null)
        {
            Quaternion targetRot = Quaternion.Euler(0f, currentFacingY, 0f);
            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, targetRot, Time.unscaledDeltaTime * 20f);
        }

        if (animator != null)
        {
            // Drop Speed immediately when keys are released so Running -> Idle has zero lag
            float absVx = Mathf.Abs(rb.linearVelocity.x);
            float animSpeed = Mathf.Abs(moveInput) > 0.05f ? absVx : 0f;
            float runMult = Mathf.Clamp(absVx / 8.5f, 0.72f, 1.55f);

            animator.SetFloat("Speed", animSpeed);
            animator.SetFloat("RunSpeedMult", runMult);
            animator.SetFloat("VerticalVel", rb.linearVelocity.y);
            animator.SetBool("IsGrounded", isGrounded);
            animator.SetBool("IsSliding", isSliding);
            SetAnimBoolSafe("IsCrouching", isCrouching && !isSliding && isGrounded);
            SetAnimBoolSafe("IsFlying", isFlying);

            // Drive FlightSpeed from intentional steering/boost (0 when hovering still -> locks cleanly onto Male Dynamic Pose with ZERO flicker!)
            bool hasFlightSteer = new Vector2(moveInput, verticalInput).sqrMagnitude > 0.04f || flightBoostTimer > 0f;
            float targetAnimFlightSpeed = (isFlying && hasFlightSteer) ? rb.linearVelocity.magnitude : 0f;
            smoothedAnimFlightSpeed = Mathf.Lerp(smoothedAnimFlightSpeed, targetAnimFlightSpeed, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            if (!hasFlightSteer && smoothedAnimFlightSpeed < 0.2f) smoothedAnimFlightSpeed = 0f;
            SetAnimFloatSafe("FlightSpeed", smoothedAnimFlightSpeed);

            SetAnimBoolSafe("IsChargingSuperJump", isChargingSuperJump);
            SetAnimBoolSafe("IsSuperJumping", isSuperJumping);
        }
    }

    private readonly System.Collections.Generic.HashSet<int> animParamHashes = new System.Collections.Generic.HashSet<int>();
    private bool animParamsCached;

    private void CacheAnimParams()
    {
        if (animParamsCached || animator == null) return;
        animParamsCached = true;
        foreach (var p in animator.parameters)
            animParamHashes.Add(p.nameHash);
    }

    private void SetAnimBoolSafe(string param, bool value)
    {
        CacheAnimParams();
        int h = Animator.StringToHash(param);
        if (animParamHashes.Contains(h))
            animator.SetBool(h, value);
    }

    private void SetAnimFloatSafe(string param, float value)
    {
        CacheAnimParams();
        int h = Animator.StringToHash(param);
        if (animParamHashes.Contains(h))
            animator.SetFloat(h, value);
    }

    public void TriggerAnimSafe(string param)
    {
        if (animator == null) return;
        CacheAnimParams();
        int h = Animator.StringToHash(param);
        if (animParamHashes.Contains(h))
            animator.SetTrigger(h);
    }

    private void StartGroundSlam()
    {
        isGroundSlamming = true;
        isSliding = false;
        isCrouching = false;
        slamStartHeight = transform.position.y;
        slamCurrentSpeed = Mathf.Max(slamStartSpeed, -rb.linearVelocity.y + 6f);
        rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.2f, -slamCurrentSpeed, 0f);

        if (animeJuice != null)
            animeJuice.OnGroundSlamStart();
    }

    private void CompleteGroundSlam()
    {
        isGroundSlamming = false;
        float dropHeight = Mathf.Max(0.5f, slamStartHeight - transform.position.y);
        float intensity = Mathf.Clamp((slamCurrentSpeed / slamMaxSpeed) * 0.65f + (dropHeight / 10f) * 0.45f, 0.6f, 1.35f);

        rb.linearVelocity = new Vector3(rb.linearVelocity.x * 0.25f, 0f, 0f);
        ApplySlamShockwave(intensity);

        // Meteor Drill: punch straight down through underground mine layers!
        var mineGrid = MagicGame.Mining.MineWorldGrid.Instance;
        if (mineGrid != null)
        {
            var prog = MagicGame.Mining.MiningProgressionManager.Instance;
            int drillLayers = prog != null ? prog.MeteorDrillLayers : 1;
            int pickTier = prog != null ? prog.PickaxeTier : 1;
            float drillDmg = (prog != null ? prog.PickaxeDamage : 22f) * (2.6f * intensity);
            int broken = mineGrid.DrillDownwardColumns(transform.position, drillLayers, pickTier, drillDmg);
            if (broken > 0)
            {
                AnimeAudioManager.PlayBlockBreak(isOre: true);
                MagicGame.Mining.MiningHUDAndShopUI.SpawnFloatingText(transform.position + Vector3.up * 1.4f, $"METEOR DRILL! ({broken} BLOCKS)", new Color(1f, 0.65f, 0.22f));
            }
        }

        if (animeJuice != null)
            animeJuice.OnGroundSlamLand(intensity);
    }

    private void ApplySlamShockwave(float intensity)
    {
        Vector3 origin = transform.position + Vector3.up * 0.35f;
        Collider[] hits = Physics.OverlapSphere(origin, slamShockwaveRadius, ~0, QueryTriggerInteraction.Ignore);
        var blasted = new System.Collections.Generic.HashSet<Rigidbody>();

        foreach (Collider c in hits)
        {
            if (c.transform.root == transform.root) continue;
            Rigidbody body = c.attachedRigidbody;
            if (body == null || body.isKinematic || blasted.Contains(body)) continue;

            blasted.Add(body);
            Vector3 toObj = c.bounds.center - origin;
            toObj.z = 0f;
            float dist = toObj.magnitude;
            Vector3 pushDir = dist > 0.05f ? toObj.normalized : Vector3.up;
            float falloff = Mathf.Lerp(1.1f, 0.35f, Mathf.Clamp01(dist / slamShockwaveRadius));

            Vector3 impulse = (pushDir * (slamShockwaveImpulse * 0.7f) + Vector3.up * (slamShockwaveImpulse * 0.85f)) * falloff * intensity;
            EnemyBaseAI enemy = body.GetComponentInParent<EnemyBaseAI>();
            if (enemy != null)
            {
                enemy.OnTelekineticLaunch(impulse, breakShield: true);
                continue;
            }

            body.AddForce(impulse, ForceMode.Impulse);
            body.AddTorque(new Vector3(0f, 0f, Random.Range(-10f, 10f)), ForceMode.Impulse);
        }
    }

    private void OnDrawGizmosSelected()
    {
        CapsuleCollider c = GetComponent<CapsuleCollider>();
        if (c == null) return;

        Vector3 bottomSphereLocal = c.center + Vector3.down * Mathf.Max(0f, (c.height * 0.5f) - c.radius);
        Vector3 checkPos = transform.TransformPoint(bottomSphereLocal) + Vector3.down * 0.06f;

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(checkPos, c.radius * 0.9f);
    }
}