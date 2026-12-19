using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Stylized Pause Menu (Esc / P) displaying all game controls, spells, movement mechanics,
/// combat synergies, plus live toggles for Idle Slow-Mo and Master Volume.
/// Auto-bootstraps in every scene so players always have instant access.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class GamePauseMenu : MonoBehaviour
{
    private static GamePauseMenu instance;
    public static bool IsPaused { get; private set; }

    private Karlson2DController playerController;
    private PlayerCombatHealth playerHealth;
    private SpellManager spellManager;
    private PostFXJuiceController postFX;

    private Texture2D whiteTex;
    private GUIStyle headerStyle;
    private GUIStyle sectionStyle;
    private GUIStyle keyColStyle;
    private GUIStyle descColStyle;
    private GUIStyle tipStyle;
    private GUIStyle buttonStyle;
    private GUIStyle hintBadgeStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static GamePauseMenu EnsureInstance()
    {
        if (instance != null) return instance;

        instance = FindAnyObjectByType<GamePauseMenu>();
        if (instance == null)
        {
            GameObject host = new GameObject("[GamePauseMenu]");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<GamePauseMenu>();
        }
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        IsPaused = false;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            if (IsPaused)
            {
                IsPaused = false;
                Time.timeScale = 1f;
            }
            instance = null;
        }
        if (whiteTex != null)
            Destroy(whiteTex);
    }

    private void RefreshSceneRefs()
    {
        if (playerController == null) playerController = FindAnyObjectByType<Karlson2DController>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerCombatHealth>();
        if (spellManager == null) spellManager = FindAnyObjectByType<SpellManager>();
        if (postFX == null) postFX = FindAnyObjectByType<PostFXJuiceController>();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
        {
            SetPaused(!IsPaused);
        }
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused) return;

        RefreshSceneRefs();
        IsPaused = paused;

        if (IsPaused)
        {
            if (spellManager != null && spellManager.ActiveSpell != null)
                spellManager.ActiveSpell.OnSpellCancelled();

            AnimeAudioManager.SetIdleSlowMoLoop(false);
            AnimeAudioManager.SetSuperJumpCharge(false, 0f);
            AnimeAudioManager.SetHoverLoop(false);
            AnimeAudioManager.SetSlideLoop(false);
            AnimeAudioManager.SetWallSlideLoop(false);
            if (postFX != null) postFX.SetIdleSlowMo(false);

            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    private void EnsureStyles()
    {
        if (whiteTex == null)
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        if (headerStyle != null) return;

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        headerStyle.normal.textColor = new Color(1f, 0.94f, 0.76f, 1f);

        sectionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        sectionStyle.normal.textColor = new Color(0.42f, 0.92f, 1f, 1f);

        keyColStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        keyColStyle.normal.textColor = new Color(1f, 0.84f, 0.42f, 1f);

        descColStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        descColStyle.normal.textColor = new Color(0.92f, 0.94f, 0.97f, 0.96f);

        tipStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true
        };
        tipStyle.normal.textColor = new Color(0.84f, 0.92f, 0.98f, 0.94f);

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        hintBadgeStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        hintBadgeStyle.normal.textColor = new Color(1f, 1f, 1f, 0.72f);
    }

    private void OnGUI()
    {
        EnsureStyles();
        RefreshSceneRefs();

        if (!IsPaused)
        {
            // Subtle unobtrusive top-right pause hint when playing
            GUI.Label(new Rect(Screen.width - 170f, Screen.height - 28f, 152f, 20f), "[ESC / P] Pause", hintBadgeStyle);
            return;
        }

        // Full-screen dark backdrop
        GUI.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTex);
        GUI.color = Color.white;

        float panelW = Mathf.Min(860f, Screen.width - 48f);
        float panelH = Mathf.Min(585f, Screen.height - 40f);
        float px = (Screen.width - panelW) * 0.5f;
        float py = (Screen.height - panelH) * 0.5f;

        // Main glass card & golden accent border
        GUI.color = new Color(0.07f, 0.09f, 0.14f, 0.95f);
        GUI.DrawTexture(new Rect(px, py, panelW, panelH), whiteTex);

        GUI.color = new Color(1f, 0.72f, 0.25f, 0.9f);
        GUI.DrawTexture(new Rect(px, py, panelW, 3f), whiteTex);
        GUI.DrawTexture(new Rect(px, py + panelH - 2f, panelW, 2f), whiteTex);
        GUI.color = Color.white;

        // Title
        GUI.Label(new Rect(px, py + 12f, panelW, 36f), "ARCANE MINER  —  PAUSED", headerStyle);

        // Action buttons row
        float btnY = py + 58f;
        float btnGap = 14f;
        float btnW = (panelW - 60f - btnGap * 2f) / 3f;
        float btnStartX = px + 30f;

        GUI.backgroundColor = new Color(0.28f, 0.85f, 0.55f, 1f);
        if (GUI.Button(new Rect(btnStartX, btnY, btnW, 36f), "RESUME  [ESC]", buttonStyle))
        {
            SetPaused(false);
        }

        GUI.backgroundColor = new Color(0.95f, 0.66f, 0.22f, 1f);
        if (GUI.Button(new Rect(btnStartX + (btnW + btnGap), btnY, btnW, 36f), "WARP TO SURFACE  [R]", buttonStyle))
        {
            SetPaused(false);
            if (playerHealth != null)
                playerHealth.RespawnPlayer(resetArena: false);
        }

        GUI.backgroundColor = new Color(0.88f, 0.30f, 0.28f, 1f);
        if (GUI.Button(new Rect(btnStartX + (btnW + btnGap) * 2f, btnY, btnW, 36f), "RESET SAVE & MINE", buttonStyle))
        {
            SetPaused(false);
            if (MagicGame.Mining.MiningProgressionManager.Instance != null)
                MagicGame.Mining.MiningProgressionManager.Instance.ResetSaveData();
            if (playerHealth != null)
                playerHealth.RespawnPlayer(resetArena: false);
        }
        GUI.backgroundColor = Color.white;

        // Quick Settings Strip (Idle Slow-Mo toggle + Master Volume slider)
        float setY = btnY + 48f;
        GUI.color = new Color(1f, 1f, 1f, 0.06f);
        GUI.DrawTexture(new Rect(px + 26f, setY, panelW - 52f, 40f), whiteTex);
        GUI.color = Color.white;

        if (playerController != null)
        {
            GUI.Label(new Rect(px + 38f, setY + 8f, 175f, 24f), "Idle Slow-Mo (Stand Still):", descColStyle);
            GUI.backgroundColor = playerController.enableIdleSlowMo
                ? new Color(0.35f, 0.88f, 1f, 1f)
                : new Color(0.45f, 0.45f, 0.5f, 1f);
            if (GUI.Button(new Rect(px + 216f, setY + 7f, 82f, 26f), playerController.enableIdleSlowMo ? "ON" : "OFF", buttonStyle))
            {
                playerController.enableIdleSlowMo = !playerController.enableIdleSlowMo;
            }
            GUI.backgroundColor = Color.white;
        }

        var audioMgr = AnimeAudioManager.EnsureInstance();
        if (audioMgr != null)
        {
            float volX = px + panelW * 0.52f;
            GUI.Label(new Rect(volX, setY + 8f, 130f, 24f), $"Master Audio: {Mathf.RoundToInt(audioMgr.masterVolume * 100f)}%", descColStyle);
            audioMgr.masterVolume = GUI.HorizontalSlider(new Rect(volX + 136f, setY + 14f, panelW * 0.42f - 150f, 18f), audioMgr.masterVolume, 0f, 1f);
        }

        // Two-Column Controls & Mechanics Reference
        float colTopY = setY + 54f;
        float colGap = 24f;
        float colW = (panelW - 60f - colGap) * 0.5f;
        float leftX = px + 30f;
        float rightX = leftX + colW + colGap;

        // Left Column: Movement & Acrobatics
        GUI.Label(new Rect(leftX, colTopY, colW, 24f), "MOVEMENT & ACROBATICS", sectionStyle);
        DrawControlRow(leftX, colTopY + 30f, colW, "A / D", "Sprint & Air Control");
        DrawControlRow(leftX, colTopY + 58f, colW, "Space / W", "Jump, Double Jump (360° Flip), Wall-Jump");
        DrawControlRow(leftX, colTopY + 86f, colW, "Q  +  WASD", "Magic Broom Flight (+ [Shift] Boost)");
        DrawControlRow(leftX, colTopY + 114f, colW, "Hold Space -> Release", "Super Charge Jump (Rocket Skyward!)");
        DrawControlRow(leftX, colTopY + 142f, colW, "S (Air) / C (Fly)", "Rocket Ground-Slam (Breaks Shields!)");
        DrawControlRow(leftX, colTopY + 170f, colW, "C / Ctrl / Stand", "Crouch, High-Speed Slide & Idle Slow-Mo");

        // Right Column: Mining & Arcane Tools
        GUI.Label(new Rect(rightX, colTopY, colW, 24f), "MINING & ARCANE TOOLS", sectionStyle);
        DrawControlRow(rightX, colTopY + 30f, colW, "Hold Left-Click", "Magic Pickaxe (Collects Ore — Cannot Harm Zombies)");
        DrawControlRow(rightX, colTopY + 58f, colW, "1 + Hold RMB", "Cleave (Slays Zombies, 2x-5x Geodes, Ruins Block Ore)");
        DrawControlRow(rightX, colTopY + 86f, colW, "2 + Hold RMB", "Aard Vacuum (Pull Gems & Break Shields; Blocked by Rock)");
        DrawControlRow(rightX, colTopY + 114f, colW, "E / B (Surface)", "Open Upgrade Forge / Use Arcane Waystones [E]");
        DrawControlRow(rightX, colTopY + 142f, colW, "T  /  R", "Recall Warp to Surface (Unlockable) / Respawn");
        DrawControlRow(rightX, colTopY + 170f, colW, "Esc / P", "Pause / Resume Game");

        // Bottom Mining & Combat Synergies Box
        float footY = colTopY + 224f;
        float footH = panelH - (footY - py) - 20f;
        GUI.color = new Color(1f, 0.72f, 0.25f, 0.08f);
        GUI.DrawTexture(new Rect(px + 26f, footY, panelW - 52f, footH), whiteTex);
        GUI.color = Color.white;

        GUI.Label(new Rect(px + 38f, footY + 6f, panelW - 76f, 22f), "MINING & VAULT GUARDIAN TIPS", sectionStyle);
        string tips =
            "• Use your Levitating Magic Pickaxe to mine ore blocks cleanly — Cleave blasts tunnels fast, but vaporizes ores inside normal blocks!\n" +
            "• Slice Giant Crystal Geodes with Cleave for massive 2x-5x Jackpot Gem Fountains, and use Cleave to slay Vault Zombies (Pickaxe cannot hurt them).\n" +
            "• Armored Crypt Brutes block Cleave until you shatter their Runic Shield with Aard [2 + RMB] or Meteor Drill [S in Air]!";
        GUI.Label(new Rect(px + 38f, footY + 28f, panelW - 76f, footH - 34f), tips, tipStyle);
    }

    private void DrawControlRow(float x, float y, float width, string keyLabel, string actionLabel)
    {
        float keyW = 136f;
        GUI.Label(new Rect(x, y, keyW, 24f), keyLabel, keyColStyle);
        GUI.Label(new Rect(x + keyW + 4f, y, width - keyW - 4f, 24f), actionLabel, descColStyle);
    }
}
