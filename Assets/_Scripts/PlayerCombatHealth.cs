using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using MagicGame.Mining;

/// <summary>
/// Manages player health, brief invulnerability frames, hurt feedback, respawn ([R]),
/// and the clean stylized combat HUD (HP crystal pips, wave status, combo & style callouts).
/// </summary>
public class PlayerCombatHealth : MonoBehaviour
{
    [Header("Health & Invulnerability")]
    public int maxHealth = 5;
    public float invulnerabilityDuration = 1.15f;
    public float hurtKnockbackForce = 11f;
    public float hurtKnockbackUp = 5.5f;
    public float hurtHitStopDuration = 0.04f;

    [Header("Respawn")]
    public Vector3 respawnPosition = new Vector3(0f, 0.25f, 0f);
    public bool captureStartAsRespawn = true;

    public int CurrentHealth { get; private set; }
    public bool IsInvulnerable => invulnTimer > 0f;
    public bool IsDead { get; private set; }

    private float invulnTimer;
    private float damageFlashAlpha;
    private Rigidbody rb;
    private Karlson2DController controller;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;
    private Renderer[] visualRenderers;

    private GUIStyle bannerStyle;
    private Texture2D whiteTex;

    private void Awake()
    {
        CurrentHealth = maxHealth;
        rb = GetComponent<Rigidbody>();
        controller = GetComponent<Karlson2DController>();
        if (Camera.main != null)
            smoothCam = Camera.main.GetComponent<SmoothCamera25D>();
        postFX = FindAnyObjectByType<PostFXJuiceController>();
        visualRenderers = GetComponentsInChildren<Renderer>(true);

        if (captureStartAsRespawn)
            respawnPosition = transform.position;
    }

    private void Update()
    {
        if (invulnTimer > 0f)
        {
            invulnTimer -= Time.unscaledDeltaTime;
            bool blinkVisible = invulnTimer <= 0f || Mathf.FloorToInt(invulnTimer * 18f) % 2 == 0;
            SetVisualVisibility(blinkVisible);
        }

        if (damageFlashAlpha > 0f)
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.unscaledDeltaTime * 2.4f);

        if (GamePauseMenu.IsPaused || MiningHUDAndShopUI.IsShopOpen) return;

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            RespawnPlayer(resetArena: false);
        }
    }

    public bool TakeDamage(int amount, Vector3 knockbackDirection)
    {
        if (IsDead || IsInvulnerable || amount <= 0)
            return false;

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        invulnTimer = invulnerabilityDuration;
        damageFlashAlpha = 0.42f;

        Vector3 dir = knockbackDirection;
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = Vector3.left;
        else
            dir.Normalize();

        if (rb != null)
        {
            rb.linearVelocity = new Vector3(dir.x * hurtKnockbackForce, hurtKnockbackUp, 0f);
        }

        if (smoothCam != null)
            smoothCam.TriggerSlashImpact(dir, 0.52f);

        if (postFX != null)
            postFX.TriggerHurtFlash(0.95f);

        AnimeAudioManager.PlayPlayerHurt();
        AnimeVFXLibrary.SpawnImpactFlare(
            transform.position + Vector3.up * 1.1f + Vector3.back * 0.5f,
            new Color(5.5f, 3.2f, 3.2f, 1f),
            new Color(5.5f, 0.45f, 0.25f, 1f),
            2.2f,
            0.22f,
            withDistortionRing: true
        );

        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.BreakCombo();

        if (controller != null)
            controller.TriggerAnimSafe("HitTrigger");

        if (CurrentHealth <= 0)
        {
            IsDead = true;
            if (controller != null && controller.animator != null)
                controller.TriggerAnimSafe("DeathTrigger");
            StartCoroutine(DeathRespawnRoutine());
        }
        else if (hurtHitStopDuration > 0f)
        {
            StartCoroutine(HurtHitStopRoutine(hurtHitStopDuration));
        }

        return true;
    }

    public void HealFull()
    {
        CurrentHealth = maxHealth;
        IsDead = false;
        invulnTimer = 0f;
        SetVisualVisibility(true);
    }

    public bool HealOne()
    {
        if (IsDead || CurrentHealth >= maxHealth)
            return false;

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + 1);
        AnimeVFXLibrary.SpawnFlashLight(
            transform.position + Vector3.up * 1.1f + Vector3.back * 0.5f,
            new Color(0.32f, 1f, 0.58f),
            7.5f,
            7f,
            0.26f
        );
        return true;
    }

    public void RespawnPlayer(bool resetArena)
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        IsDead = false;
        CurrentHealth = maxHealth;
        invulnTimer = 0.6f;
        SetVisualVisibility(true);

        transform.position = respawnPosition;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        AnimeVFXLibrary.SpawnImpactFlare(
            respawnPosition + Vector3.up * 1.0f + Vector3.back * 0.4f,
            new Color(4f, 5.5f, 6.5f, 1f),
            new Color(0.4f, 2.8f, 6f, 1f),
            2.6f,
            0.3f,
            withDistortionRing: true
        );

        if (controller != null)
            controller.RefillFlightMana(1f);

        if (resetArena && CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ResetArena();
    }

    public void SetMaxHealthFromUpgrade(int newMax)
    {
        int diff = newMax - maxHealth;
        maxHealth = Mathf.Max(3, newMax);
        if (diff > 0)
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + diff);
        else
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth);
    }

    private IEnumerator DeathRespawnRoutine()
    {
        int droppedCount = 0;
        if (MiningProgressionManager.Instance != null)
            droppedCount = MiningProgressionManager.Instance.DropSmallPortionOnKnockout(0.20f);

        string msg = droppedCount > 0
            ? $"RESCUED TO SURFACE! (-{droppedCount} UNBANKED ORE)"
            : "RESCUED TO THE SUNLIT MEADOW!";
        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ShowBanner(msg, new Color(1f, 0.65f, 0.32f), 1.85f);

        yield return new WaitForSecondsRealtime(1.05f);
        RespawnPlayer(resetArena: false);
    }

    private IEnumerator HurtHitStopRoutine(float duration)
    {
        float prevScale = Time.timeScale;
        if (prevScale <= 0.05f) yield break;

        Time.timeScale = 0.06f;
        yield return new WaitForSecondsRealtime(duration);
        if (Time.timeScale < 0.1f)
            Time.timeScale = 1f;
    }

    private void SetVisualVisibility(bool visible)
    {
        if (visualRenderers == null) return;
        for (int i = 0; i < visualRenderers.Length; i++)
        {
            if (visualRenderers[i] != null && visualRenderers[i] is SkinnedMeshRenderer)
                visualRenderers[i].enabled = visible;
        }
    }

    private void EnsureGuiResources()
    {
        if (whiteTex == null)
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        if (bannerStyle == null)
        {
            bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }

    private void OnGUI()
    {
        if (GamePauseMenu.IsPaused) return;
        EnsureGuiResources();

        // Subtle crimson screen-edge flash when hurt by a Cave Vault Guardian
        if (damageFlashAlpha > 0.01f)
        {
            GUI.color = new Color(0.95f, 0.16f, 0.12f, damageFlashAlpha * 0.42f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTex);
            GUI.color = Color.white;
        }

        // Center-top milestone / event callout banner (Depth records, Geode Cleave Jackpots, Vaults!)
        var arena = CombatArenaManager.Instance;
        if (arena != null && arena.HasActiveBanner)
        {
            float alpha = arena.BannerAlpha;
            float yLift = (1f - alpha) * 14f;
            Rect shadowRect = new Rect(0f, 76f - yLift + 2f, Screen.width, 38f);
            Rect mainRect = new Rect(0f, 76f - yLift, Screen.width, 38f);

            bannerStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.72f);
            GUI.Label(shadowRect, arena.BannerText, bannerStyle);

            Color c = arena.BannerColor;
            bannerStyle.normal.textColor = new Color(c.r, c.g, c.b, alpha);
            GUI.Label(mainRect, arena.BannerText, bannerStyle);
        }
    }

    private void OnDestroy()
    {
        if (whiteTex != null)
            Destroy(whiteTex);
    }
}
