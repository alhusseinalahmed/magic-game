using UnityEngine;

[RequireComponent(typeof(Camera))]
public class SmoothCamera25D : MonoBehaviour
{
    [Header("Target & Base Offset")]
    public Transform target;
    public Vector3 baseOffset = new Vector3(0f, 2.2f, -14f);

    [Header("Smooth Tracking")]
    public float horizontalSmoothTime = 0.12f;
    public float verticalSmoothTime = 0.18f;

    [Header("Karlson Speed FOV, Look-Ahead & Tilt")]
    public float lookAheadDistance = 3.2f;
    public float lookAheadSmoothSpeed = 6f;
    public float speedZoomOut = 2.8f;
    public float speedThreshold = 13f;
    public float baseFOV = 60f;
    public float sprintFOVBoost = 6.5f;
    public float maxMovementTilt = 2.2f;
    public float tiltSmoothSpeed = 8f;

    [Header("Cleave Time-Stop Focus Zoom")]
    public float cleaveAimZPush = 2.2f;
    public float cleaveAimFOVDelta = -5f;
    public float cleaveZoomSpeed = 10f;

    [Header("Optional Level Bounds")]
    public bool clampToBounds = false;
    public Vector2 minXY = new Vector2(-50f, -10f);
    public Vector2 maxXY = new Vector2(200f, 50f);

    [Header("Screen Shake & Directional Slash Kick")]
    public float shakeDecay = 2.8f;
    public float maxShakeOffset = 0.65f;
    public float maxShakeRoll = 2.5f;
    public float directionalKickStrength = 0.55f;
    public float directionalKickRecovery = 14f;

    private Camera cam;
    private Rigidbody targetRb;
    private Vector3 currentVelocity;
    private float currentLookAheadX;
    private float currentSpeedZoomZ;
    private float currentCleaveZoomZ;
    private float currentTiltAngle;
    private Vector3 currentKickOffset;
    private float shakeTrauma;
    private bool isCleaveAiming;
    private float killZoomPunchZ;
    private float killZoomPunchFOV;
    private float boostLagTimer;
    private float boostFOVBoost;
    private float boostPullbackZ;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Start()
    {
        if (target != null)
        {
            targetRb = target.GetComponent<Rigidbody>();
            transform.position = target.position + baseOffset;
        }
        if (cam != null)
        {
            cam.fieldOfView = baseFOV;
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        float dt = Time.unscaledDeltaTime;
        float targetVelX = targetRb != null ? targetRb.linearVelocity.x : 0f;
        float speedRatio = Mathf.Clamp01(Mathf.Abs(targetVelX) / speedThreshold);

        // 1. Velocity look-ahead
        float desiredLookAhead = Mathf.Abs(targetVelX) > 0.5f
            ? Mathf.Sign(targetVelX) * lookAheadDistance * speedRatio
            : 0f;
        currentLookAheadX = Mathf.Lerp(currentLookAheadX, desiredLookAhead, dt * lookAheadSmoothSpeed);

        // 2. Speed pullback vs. Cleave time-stop focus zoom
        float desiredSpeedZoom = -speedZoomOut * speedRatio;
        currentSpeedZoomZ = Mathf.Lerp(currentSpeedZoomZ, desiredSpeedZoom, dt * 4f);

        float desiredCleaveZoom = isCleaveAiming ? cleaveAimZPush : 0f;
        currentCleaveZoomZ = Mathf.Lerp(currentCleaveZoomZ, desiredCleaveZoom, dt * cleaveZoomSpeed);
        killZoomPunchZ = Mathf.Lerp(killZoomPunchZ, 0f, dt * 7.5f);
        killZoomPunchFOV = Mathf.Lerp(killZoomPunchFOV, 0f, dt * 7.5f);
        if (boostLagTimer > 0f) boostLagTimer = Mathf.Max(0f, boostLagTimer - dt);
        boostFOVBoost = Mathf.Lerp(boostFOVBoost, 0f, dt * 4.2f);
        boostPullbackZ = Mathf.Lerp(boostPullbackZ, 0f, dt * 3.8f);

        // 3. Dynamic Field of View
        if (cam != null)
        {
            float targetFOV = baseFOV + (sprintFOVBoost * speedRatio) + (isCleaveAiming ? cleaveAimFOVDelta : 0f) + killZoomPunchFOV + boostFOVBoost;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, dt * 10f);
        }

        // 4. Subtle Dutch tilt into movement direction
        float desiredTilt = Mathf.Abs(targetVelX) > 0.5f
            ? -Mathf.Sign(targetVelX) * maxMovementTilt * speedRatio
            : 0f;
        currentTiltAngle = Mathf.Lerp(currentTiltAngle, desiredTilt, dt * tiltSmoothSpeed);

        // 5. Smooth follow position (elastic cinematic lag during supersonic Flight Boost so player blasts ahead before camera catches up!)
        Vector3 desiredPos = new Vector3(
            target.position.x + baseOffset.x + currentLookAheadX,
            target.position.y + baseOffset.y,
            baseOffset.z + currentSpeedZoomZ + currentCleaveZoomZ + killZoomPunchZ + boostPullbackZ
        );

        if (clampToBounds)
        {
            desiredPos.x = Mathf.Clamp(desiredPos.x, minXY.x, maxXY.x);
            desiredPos.y = Mathf.Clamp(desiredPos.y, minXY.y, maxXY.y);
        }

        float lagFactor = boostLagTimer > 0f ? 2.85f : 1f;
        float smoothX = Mathf.SmoothDamp(transform.position.x, desiredPos.x, ref currentVelocity.x, horizontalSmoothTime * lagFactor, Mathf.Infinity, dt);
        float smoothY = Mathf.SmoothDamp(transform.position.y, desiredPos.y, ref currentVelocity.y, verticalSmoothTime * lagFactor, Mathf.Infinity, dt);

        // 6. Recover directional slash kickback
        currentKickOffset = Vector3.Lerp(currentKickOffset, Vector3.zero, dt * directionalKickRecovery);

        Vector3 finalPos = new Vector3(smoothX, smoothY, desiredPos.z) + currentKickOffset;

        // 7. Apply positional + rotational Perlin shake
        float shakeRoll = 0f;
        if (shakeTrauma > 0f)
        {
            float shakeAmount = shakeTrauma * shakeTrauma;
            float t = Time.unscaledTime * 38f;

            float offsetX = (Mathf.PerlinNoise(t, 0f) * 2f - 1f) * maxShakeOffset * shakeAmount;
            float offsetY = (Mathf.PerlinNoise(0f, t) * 2f - 1f) * maxShakeOffset * shakeAmount;
            shakeRoll = (Mathf.PerlinNoise(t, t) * 2f - 1f) * maxShakeRoll * shakeAmount;

            finalPos += new Vector3(offsetX, offsetY, 0f);
            shakeTrauma = Mathf.Max(0f, shakeTrauma - shakeDecay * dt);
        }

        transform.position = finalPos;
        transform.localRotation = Quaternion.Euler(0f, 0f, currentTiltAngle + shakeRoll);
    }

    public void SetCleaveAiming(bool aiming)
    {
        isCleaveAiming = aiming;
    }

    public void TriggerShake(float intensity)
    {
        shakeTrauma = Mathf.Clamp01(shakeTrauma + intensity);
    }

    public void TriggerSlashImpact(Vector3 slashDirection, float shakeIntensity)
    {
        TriggerShake(shakeIntensity);
        Vector2 dir2D = new Vector2(slashDirection.x, slashDirection.y).normalized;
        currentKickOffset += new Vector3(dir2D.x, dir2D.y, 0f) * directionalKickStrength;
    }

    public void TriggerKillZoomPunch(Vector3 slashDirection, float intensity = 1f)
    {
        float clamped = Mathf.Clamp(intensity, 0.7f, 1.8f);
        TriggerSlashImpact(slashDirection, Mathf.Clamp01(0.55f * clamped));
        killZoomPunchZ = Mathf.Min(2.4f, killZoomPunchZ + 1.45f * clamped);
        killZoomPunchFOV = Mathf.Max(-8.5f, killZoomPunchFOV - 4.8f * clamped);
    }

    /// <summary>
    /// Cinematic supersonic Flight Boost camera: widens FOV, pulls back, kicks opposite to launch,
    /// and introduces elastic follow-lag so the player rockets ahead before the camera catches up!
    /// </summary>
    public void TriggerFlightBoostCamera(Vector3 boostDirection, float lagDuration = 0.44f)
    {
        TriggerSlashImpact(-boostDirection, 0.62f);
        boostLagTimer = Mathf.Max(boostLagTimer, lagDuration);
        boostFOVBoost = 13.5f;
        boostPullbackZ = -2.6f;
    }
}