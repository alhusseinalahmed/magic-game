using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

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
    private UnarmedCombatController unarmedController;
    private SmoothCamera25D smoothCam;
    private PostFXJuiceController postFX;
    private Renderer[] visualRenderers;

    private GUIStyle titleStyle;
    private GUIStyle bannerStyle;
    private GUIStyle subStyle;
    private GUIStyle hintStyle;
    private GUIStyle rankStyle;
    private Texture2D whiteTex;

    private void Awake()
    {
        CurrentHealth = maxHealth;
        rb = GetComponent<Rigidbody>();
        controller = GetComponent<Karlson2DController>();
        unarmedController = GetComponent<UnarmedCombatController>();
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

        if (GamePauseMenu.IsPaused) return;

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            RespawnPlayer(resetArena: true);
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

        if (resetArena && CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ResetArena();
    }

    private IEnumerator DeathRespawnRoutine()
    {
        if (CombatArenaManager.Instance != null)
            CombatArenaManager.Instance.ShowBanner("FALLEN — RISING AT THE MEADOW", new Color(1f, 0.35f, 0.28f), 1.35f);

        yield return new WaitForSecondsRealtime(1.1f);
        RespawnPlayer(resetArena: true);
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

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            titleStyle.normal.textColor = new Color(0.97f, 0.96f, 0.92f, 0.95f);

            subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            subStyle.normal.textColor = new Color(0.86f, 0.93f, 1f, 0.92f);

            bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.LowerLeft
            };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.78f);

            rankStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 44,
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }

    private void OnGUI()
    {
        if (GamePauseMenu.IsPaused) return;
        EnsureGuiResources();

        // Subtle crimson screen-edge vignette pulse when hurt
        if (damageFlashAlpha > 0.01f)
        {
            GUI.color = new Color(0.95f, 0.12f, 0.08f, damageFlashAlpha * 0.45f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTex);
            GUI.color = Color.white;
        }

        // Top-left HP crystal pips + Wave & Combo card
        float padX = 20f;
        float padY = 18f;

        GUI.color = new Color(0.05f, 0.07f, 0.11f, 0.52f);
        GUI.DrawTexture(new Rect(padX - 8f, padY - 6f, 250f, 76f), whiteTex);
        GUI.color = Color.white;

        // Draw 5 glowing health pips
        float pipSize = 22f;
        float pipGap = 8f;
        for (int i = 0; i < maxHealth; i++)
        {
            Rect r = new Rect(padX + i * (pipSize + pipGap), padY + 4f, pipSize, 12f);
            bool filled = i < CurrentHealth;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), whiteTex);

            if (filled)
                GUI.color = invulnTimer > 0f ? new Color(1f, 0.95f, 0.75f, 0.95f) : new Color(0.32f, 0.95f, 0.62f, 0.96f);
            else
                GUI.color = new Color(0.28f, 0.24f, 0.28f, 0.45f);

            GUI.DrawTexture(r, whiteTex);
        }
        GUI.color = Color.white;

        var arena = CombatArenaManager.Instance;
        if (arena != null)
        {
            string waveLine = arena.AliveEnemyCount > 0
                ? $"WAVE {arena.CurrentWave}  •  {arena.AliveEnemyCount} FOE{(arena.AliveEnemyCount == 1 ? "" : "S")}"
                : $"MEADOW CLEAR  •  PRESS [G] WAVE {arena.CurrentWave + 1}";

            GUI.Label(new Rect(padX, padY + 22f, 260f, 22f), waveLine, titleStyle);

            string statsLine = arena.ComboCount >= 2
                ? $"KILLS {arena.TotalKills}   |   COMBO x{arena.ComboCount}!"
                : $"KILLS {arena.TotalKills}";
            subStyle.normal.textColor = arena.ComboCount >= 2
                ? new Color(1f, 0.78f, 0.28f, 1f)
                : new Color(0.84f, 0.92f, 1f, 0.88f);
            GUI.Label(new Rect(padX, padY + 43f, 260f, 20f), statsLine, subStyle);

            if (unarmedController != null && (unarmedController.IsChargingSeriousPunch || unarmedController.BarrageHeat > 0.12f))
            {
                bool charging = unarmedController.IsChargingSeriousPunch;
                float meter = charging ? unarmedController.SeriousCharge01 : unarmedController.BarrageHeat;
                GUI.color = new Color(0.05f, 0.06f, 0.10f, 0.68f);
                GUI.DrawTexture(new Rect(padX - 8f, padY + 74f, 250f, 28f), whiteTex);
                GUI.color = charging
                    ? Color.Lerp(new Color(1f, 0.75f, 0.2f, 0.95f), new Color(1f, 0.25f, 0.12f, 1f), meter)
                    : Color.Lerp(new Color(1f, 0.65f, 0.18f, 0.95f), new Color(1f, 0.95f, 0.35f, 1f), meter);
                GUI.DrawTexture(new Rect(padX - 6f, padY + 95f, 246f * meter, 5f), whiteTex);
                GUI.color = Color.white;
                subStyle.normal.textColor = new Color(1f, 0.90f, 0.45f, 1f);
                string txt = charging
                    ? (meter >= 0.99f ? "SERIOUS PUNCH MAX!! RELEASE [LMB]" : "CHARGING SERIOUS PUNCH...")
                    : $"CONSECUTIVE PUNCHES  {unarmedController.PunchSpeedMultiplier:F1}x";
                GUI.Label(new Rect(padX, padY + 74f, 244f, 22f), txt, subStyle);
            }

            // Center-top anime combat style callout banner
            if (arena.HasActiveBanner)
            {
                float alpha = arena.BannerAlpha;
                float yLift = (1f - alpha) * 14f;
                Rect shadowRect = new Rect(0f, 84f - yLift + 2f, Screen.width, 38f);
                Rect mainRect = new Rect(0f, 84f - yLift, Screen.width, 38f);

                bannerStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.7f);
                GUI.Label(shadowRect, arena.BannerText, bannerStyle);

                Color c = arena.BannerColor;
                bannerStyle.normal.textColor = new Color(c.r, c.g, c.b, alpha);
                GUI.Label(mainRect, arena.BannerText, bannerStyle);
            }

            // Top-right anime Style Rank badge (C -> B -> A -> S -> SS -> SSS)
            if (arena.ComboCount >= 1)
            {
                float boxW = 124f;
                float boxH = 84f;
                float rx = Screen.width - boxW - 22f;
                float ry = 18f;

                GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.58f);
                GUI.DrawTexture(new Rect(rx, ry, boxW, boxH), whiteTex);

                Color rc = arena.StyleRankColor;
                rankStyle.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
                GUI.Label(new Rect(rx + 2f, ry + 4f, boxW, 52f), arena.StyleRankLabel, rankStyle);
                rankStyle.normal.textColor = rc;
                GUI.Label(new Rect(rx, ry + 2f, boxW, 52f), arena.StyleRankLabel, rankStyle);

                // Combo countdown bar
                float barW = (boxW - 20f) * arena.ComboNormalized;
                GUI.color = new Color(1f, 1f, 1f, 0.16f);
                GUI.DrawTexture(new Rect(rx + 10f, ry + 58f, boxW - 20f, 6f), whiteTex);
                GUI.color = rc;
                GUI.DrawTexture(new Rect(rx + 10f, ry + 58f, barW, 6f), whiteTex);
                GUI.color = Color.white;

                subStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 0.9f);
                GUI.Label(new Rect(rx + 12f, ry + 64f, boxW - 20f, 18f), $"STREAK x{arena.ComboCount}", subStyle);
            }
        }

        // Super Charge Jump live gauge (bottom-center above spell hotbar) & Idle Slow-Mo indicator
        if (controller != null)
        {
            if (controller.SuperJumpCharge > 0.05f)
            {
                float barW = 210f;
                float barH = 12f;
                float bx = (Screen.width - barW) * 0.5f;
                float by = Screen.height - 116f;
                float c01 = controller.SuperJumpCharge;
                bool full = c01 >= 0.99f;

                GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.72f);
                GUI.DrawTexture(new Rect(bx - 3f, by - 3f, barW + 6f, barH + 6f), whiteTex);

                GUI.color = full ? new Color(1f, 0.88f, 0.28f, 1f) : Color.Lerp(new Color(0.28f, 0.86f, 1f, 1f), new Color(1f, 0.84f, 0.28f, 1f), c01);
                GUI.DrawTexture(new Rect(bx, by, barW * c01, barH), whiteTex);
                GUI.color = Color.white;

                subStyle.alignment = TextAnchor.MiddleCenter;
                subStyle.normal.textColor = full ? new Color(1f, 0.92f, 0.42f, 1f) : new Color(0.75f, 0.96f, 1f, 0.95f);
                string lbl = full ? "SUPER JUMP MAX!  PRESS [SPACE]" : "CHARGING SUPER JUMP...";
                GUI.Label(new Rect(bx - 40f, by - 24f, barW + 80f, 20f), lbl, subStyle);
                subStyle.alignment = TextAnchor.MiddleLeft;
            }
            else if (controller.IsFlying || controller.FlightManaNormalized < 0.99f)
            {
                float barW = 196f;
                float barH = 10f;
                float bx = (Screen.width - barW) * 0.5f;
                float by = Screen.height - 114f;
                float e01 = controller.FlightManaNormalized;

                GUI.color = new Color(0.08f, 0.03f, 0.12f, 0.74f);
                GUI.DrawTexture(new Rect(bx - 3f, by - 3f, barW + 6f, barH + 6f), whiteTex);

                GUI.color = controller.IsFlightBoosting
                    ? new Color(1f, 0.42f, 0.85f, 1f)
                    : Color.Lerp(new Color(0.55f, 0.12f, 0.78f, 1f), new Color(0.95f, 0.18f, 0.46f, 1f), e01);
                GUI.DrawTexture(new Rect(bx, by, barW * e01, barH), whiteTex);
                GUI.color = Color.white;

                subStyle.alignment = TextAnchor.MiddleCenter;
                subStyle.normal.textColor = new Color(0.98f, 0.55f, 0.78f, 0.95f);
                string flabel = controller.IsFlying ? "FLIGHT [Q TO EXIT]  •  [SHIFT] BOOST" : "FLIGHT MANA";
                GUI.Label(new Rect(bx - 50f, by - 22f, barW + 100f, 20f), flabel, subStyle);
                subStyle.alignment = TextAnchor.MiddleLeft;
            }
            else if (controller.IsIdleSlowMoActive)
            {
                float pillW = 148f;
                float px = (Screen.width - pillW) * 0.5f;
                float py = 18f;
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5.2f);

                GUI.color = new Color(0.05f, 0.09f, 0.22f, 0.55f * pulse);
                GUI.DrawTexture(new Rect(px, py, pillW, 24f), whiteTex);
                GUI.color = Color.white;

                subStyle.alignment = TextAnchor.MiddleCenter;
                subStyle.normal.textColor = new Color(0.68f, 0.88f, 1f, 0.88f * pulse);
                GUI.Label(new Rect(px, py + 1f, pillW, 22f), "⧗  SLOW-MO", subStyle);
                subStyle.alignment = TextAnchor.MiddleLeft;
            }
        }

        // Subtle bottom-left combat controls reminder
        string hint = "[LMB] 4-Hit Shockwave Combo  |  [Spam LMB] Consecutive Barrage  |  [Hold LMB] Serious Punch  |  [RMB] Cleave/Aard  |  [Q] Flight";
        GUI.Label(new Rect(18f, Screen.height - 28f, Screen.width - 190f, 22f), hint, hintStyle);
    }

    private void OnDestroy()
    {
        if (whiteTex != null)
            Destroy(whiteTex);
    }
}
