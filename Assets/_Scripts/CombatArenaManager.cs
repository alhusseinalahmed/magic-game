using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Orchestrates active enemies, escalating combat waves ([G] anywhere or [F] at the Ruined Church Shrine),
/// combo streaks, Cleave cooldown resets on stylish kills, and HUD callout banners.
/// </summary>
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class CombatArenaManager : MonoBehaviour
{
    public static CombatArenaManager Instance { get; private set; }

    [Header("Mode")]
    [Tooltip("Disabled in Mining Mode so endless surface waves never interrupt chill mining.")]
    public bool enableWaveArena = false;

    [Header("Enemy Prefabs")]
    public GameObject strikerPrefab;
    public GameObject casterPrefab;
    public GameObject shieldedHeavyPrefab;

    [Header("Curated Spawn Points (Z=0)")]
    public Vector3[] groundSpawnPoints = new[]
    {
        new Vector3(11.5f, 0.35f, 0f),
        new Vector3(22.5f, 0.35f, 0f),
        new Vector3(31.5f, 0.35f, 0f),
        new Vector3(-11.5f, 0.35f, 0f),
        new Vector3(-20.5f, 0.35f, 0f),
        new Vector3(39.0f, 0.35f, 0f)
    };

    public Vector3[] aerialSpawnPoints = new[]
    {
        new Vector3(16.5f, 4.2f, 0f),
        new Vector3(27.5f, 5.2f, 0f),
        new Vector3(-15.5f, 4.4f, 0f),
        new Vector3(36.0f, 4.8f, 0f)
    };

    [Header("Ruined Church Grace Altar Trigger")]
    public Vector3 shrinePosition = new Vector3(26.5f, 0.5f, 0f);
    public float shrineInteractRadius = 4.2f;

    public int CurrentWave { get; private set; } = 1;
    public int TotalKills { get; private set; }
    public int ComboCount { get; private set; }
    public int AliveEnemyCount => activeEnemies.Count;
    public float ComboNormalized => comboTimer > 0f ? Mathf.Clamp01(comboTimer / 4.5f) : 0f;

    public string StyleRankLabel
    {
        get
        {
            if (ComboCount >= 10) return "SSS";
            if (ComboCount >= 7) return "SS";
            if (ComboCount >= 5) return "S";
            if (ComboCount >= 3) return "A";
            if (ComboCount >= 2) return "B";
            if (ComboCount >= 1) return "C";
            return "";
        }
    }

    public Color StyleRankColor
    {
        get
        {
            if (ComboCount >= 10) return new Color(1f, 0.22f, 0.28f);
            if (ComboCount >= 7) return new Color(1f, 0.45f, 0.12f);
            if (ComboCount >= 5) return new Color(1f, 0.84f, 0.22f);
            if (ComboCount >= 3) return new Color(0.95f, 0.42f, 1f);
            if (ComboCount >= 2) return new Color(0.32f, 0.92f, 1f);
            return new Color(0.88f, 0.94f, 1f);
        }
    }

    public float StyleVfxMultiplier => Mathf.Clamp(1.0f + ComboCount * 0.045f, 1.0f, 1.45f);

    public bool HasActiveBanner => bannerTimer > 0f;
    public string BannerText { get; private set; }
    public Color BannerColor { get; private set; } = Color.white;
    public float BannerAlpha => bannerDuration > 0f ? Mathf.Clamp01(bannerTimer / Mathf.Min(0.45f, bannerDuration)) : 0f;

    private readonly HashSet<EnemyBaseAI> activeEnemies = new HashSet<EnemyBaseAI>();
    private float comboTimer;
    private float bannerTimer;
    private float bannerDuration;
    private bool waveClearedAnnounced;

    private CleaveSpell playerCleave;
    private PlayerCombatHealth playerHealth;
    private Karlson2DController playerController;
    private Transform playerTransform;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        playerCleave = FindAnyObjectByType<CleaveSpell>();
        playerHealth = FindAnyObjectByType<PlayerCombatHealth>();
        playerController = FindAnyObjectByType<Karlson2DController>();
        if (playerController != null) playerTransform = playerController.transform;

        // Register any starter enemies already placed in the scene
        EnemyBaseAI[] initialEnemies = FindObjectsByType<EnemyBaseAI>();
        for (int i = 0; i < initialEnemies.Length; i++)
        {
            if (initialEnemies[i] != null && !initialEnemies[i].IsDead)
                activeEnemies.Add(initialEnemies[i]);
        }

        if (enableWaveArena && activeEnemies.Count > 0)
            ShowBanner("WAVE 1 — MEADOW AMBUSH!", new Color(1f, 0.85f, 0.4f), 1.8f);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (GamePauseMenu.IsPaused) return;

        float dt = Time.unscaledDeltaTime;

        if (comboTimer > 0f)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f)
                ComboCount = 0;
        }

        if (bannerTimer > 0f)
            bannerTimer -= dt;

        if (!enableWaveArena || Keyboard.current == null) return;

        bool triggerNextWave = Keyboard.current.gKey.wasPressedThisFrame;
        if (!triggerNextWave && Keyboard.current.fKey.wasPressedThisFrame && playerTransform != null)
        {
            if (Vector3.Distance(playerTransform.position, shrinePosition) <= shrineInteractRadius)
                triggerNextWave = true;
        }

        if (triggerNextWave)
        {
            SpawnNextWave();
        }
    }

    public void RegisterEnemy(EnemyBaseAI enemy)
    {
        if (enemy != null && !enemy.IsDead)
        {
            activeEnemies.Add(enemy);
            waveClearedAnnounced = false;
        }
    }

    public void UnregisterEnemy(EnemyBaseAI enemy)
    {
        if (enemy != null)
            activeEnemies.Remove(enemy);
    }

    public void BreakCombo()
    {
        ComboCount = 0;
        comboTimer = 0f;
    }

    public void ShowBanner(string message, Color color, float duration = 1.25f)
    {
        BannerText = message;
        BannerColor = color;
        bannerDuration = Mathf.Max(0.25f, duration);
        bannerTimer = bannerDuration;
    }

    public void NotifyProjectileSliced()
    {
        ComboCount++;
        comboTimer = 4.5f;
        if (playerCleave != null)
            playerCleave.ResetCooldown();

        ShowBanner("BOLT SLICED!  [CLEAVE REFRESH]", new Color(1f, 0.78f, 0.25f), 1.05f);
    }

    public void NotifyMultiKill(int enemiesInOneSlash)
    {
        if (playerCleave != null)
            playerCleave.ResetCooldown();

        bool healed = playerHealth != null && playerHealth.HealOne();
        string suffix = healed ? "  [+1 HP • REFRESH]" : "  [REFRESH]";

        string title = enemiesInOneSlash >= 4 ? "DIMENSION CLEAVE!!"
            : enemiesInOneSlash == 3 ? "TRIPLE SEVER!!"
            : "DOUBLE SEVER!";

        ShowBanner(title + suffix, new Color(1f, 0.3f, 0.2f), 1.65f);
    }

    public void NotifyEnemyKilled(EnemyBaseAI enemy, bool wasAirborne, string method, Color? customColor = null)
    {
        if (enemy != null)
            activeEnemies.Remove(enemy);

        TotalKills++;
        ComboCount++;
        comboTimer = 4.5f;

        bool refreshCleave = wasAirborne || ComboCount >= 2;
        if (refreshCleave && playerCleave != null)
            playerCleave.ResetCooldown();

        // Refill 100% Flight Mana on every kill so players can stay airborne indefinitely in aerial combat chains!
        if (playerController != null)
            playerController.RefillFlightMana(1f);

        if (method == "CLEAVE")
        {
            if (wasAirborne)
                ShowBanner("AERIAL CLEAVE!  [REFRESH]", new Color(1f, 0.85f, 0.28f), 1.15f);
            else if (ComboCount >= 3)
                ShowBanner($"BLOODLESS COMBO x{ComboCount}!", new Color(1f, 0.58f, 0.18f), 1.15f);
            else if (enemy != null && enemy.archetype == EnemyArchetype.ShieldedHeavy)
                ShowBanner("GUARDIAN SEVERED!", new Color(1f, 0.75f, 0.25f), 1.2f);
        }
        else
        {
            ShowBanner(method, customColor ?? new Color(0.4f, 0.95f, 1f), 1.2f);
        }

        if (activeEnemies.Count == 0 && !waveClearedAnnounced)
        {
            waveClearedAnnounced = true;
            AnimeAudioManager.PlayWaveClear();
            ShowBanner($"WAVE {CurrentWave} CLEARED!  PRESS [G] FOR WAVE {CurrentWave + 1}", new Color(0.45f, 1f, 0.65f), 2.6f);
        }
    }

    public void SpawnNextWave()
    {
        if (activeEnemies.Count > 0)
            CurrentWave++;
        else if (waveClearedAnnounced)
            CurrentWave++;

        waveClearedAnnounced = false;

        int strikers = Mathf.Clamp(1 + (CurrentWave + 1) / 2, 1, 4);
        int casters = Mathf.Clamp(CurrentWave / 2 + 1, 1, 3);
        int heavies = CurrentWave >= 2 ? Mathf.Clamp(CurrentWave / 2, 1, 2) : 0;

        List<Vector3> usedGround = PickSpreadSpawnPoints(groundSpawnPoints, strikers + heavies);
        List<Vector3> usedAerial = PickSpreadSpawnPoints(aerialSpawnPoints, casters);

        int groundIdx = 0;
        for (int i = 0; i < strikers; i++)
        {
            Vector3 pt = usedGround[groundIdx++ % usedGround.Count] + new Vector3(Random.Range(-1.2f, 1.2f), 0f, 0f);
            SpawnEnemyWithWarp(strikerPrefab, pt, new Color(1f, 0.28f, 0.2f));
        }

        for (int i = 0; i < heavies; i++)
        {
            Vector3 pt = usedGround[groundIdx++ % usedGround.Count] + new Vector3(Random.Range(-1.2f, 1.2f), 0f, 0f);
            SpawnEnemyWithWarp(shieldedHeavyPrefab, pt, new Color(0.25f, 0.85f, 1f));
        }

        for (int i = 0; i < casters; i++)
        {
            Vector3 pt = usedAerial[i % usedAerial.Count] + new Vector3(Random.Range(-1.5f, 1.5f), 0f, 0f);
            SpawnEnemyWithWarp(casterPrefab, pt, new Color(0.95f, 0.35f, 1f));
        }

        ShowBanner($"WAVE {CurrentWave}  —  {activeEnemies.Count} FOES APPROACH!", new Color(1f, 0.85f, 0.35f), 1.9f);
    }

    public void ResetArena()
    {
        // Clean up remaining enemies and active projectiles
        var toRemove = new List<EnemyBaseAI>(activeEnemies);
        for (int i = 0; i < toRemove.Count; i++)
        {
            if (toRemove[i] != null)
                Destroy(toRemove[i].gameObject);
        }
        activeEnemies.Clear();

        ArcaneProjectile[] bolts = FindObjectsByType<ArcaneProjectile>();
        for (int i = 0; i < bolts.Length; i++)
        {
            if (bolts[i] != null)
                Destroy(bolts[i].gameObject);
        }

        ComboCount = 0;
        comboTimer = 0f;
        CurrentWave = 1;
        waveClearedAnnounced = false;

        // Respawn starter encounter cleanly
        SpawnStarterEncounter();
    }

    private void SpawnStarterEncounter()
    {
        SpawnEnemyWithWarp(strikerPrefab, new Vector3(11.5f, 0.35f, 0f), new Color(1f, 0.28f, 0.2f));
        SpawnEnemyWithWarp(strikerPrefab, new Vector3(-12.5f, 0.35f, 0f), new Color(1f, 0.28f, 0.2f));
        SpawnEnemyWithWarp(casterPrefab, new Vector3(18.5f, 4.4f, 0f), new Color(0.95f, 0.35f, 1f));
        SpawnEnemyWithWarp(shieldedHeavyPrefab, new Vector3(26.5f, 0.35f, 0f), new Color(0.25f, 0.85f, 1f));

        ShowBanner("WAVE 1 — MEADOW AMBUSH!", new Color(1f, 0.85f, 0.4f), 1.8f);
    }

    private void SpawnEnemyWithWarp(GameObject prefab, Vector3 pos, Color fxColor)
    {
        if (prefab == null) return;
        pos.z = 0f;

        GameObject inst = Instantiate(prefab, pos, Quaternion.Euler(0f, -90f, 0f));
        if (inst.TryGetComponent<EnemyBaseAI>(out var ai))
            activeEnemies.Add(ai);

        AnimeVFXLibrary.SpawnImpactFlare(
            pos + Vector3.up * 1.1f + Vector3.back * 0.4f,
            new Color(5f, 5f, 5f, 1f),
            new Color(fxColor.r * 5f, fxColor.g * 5f, fxColor.b * 5f, 1f),
            2.6f,
            0.35f,
            withDistortionRing: true
        );
        AnimeVFXLibrary.SpawnFlashLight(pos + Vector3.up * 1.2f + Vector3.back * 0.6f, fxColor, 7.5f, 7f, 0.25f);
    }

    private List<Vector3> PickSpreadSpawnPoints(Vector3[] pool, int needed)
    {
        var result = new List<Vector3>();
        if (pool == null || pool.Length == 0)
        {
            result.Add(new Vector3(12f, 0.5f, 0f));
            return result;
        }

        // Prefer points at least 6m away from the player so enemies never pop right on top of the player
        Vector3 playerPos = playerTransform != null ? playerTransform.position : Vector3.zero;
        var candidates = new List<Vector3>();
        for (int i = 0; i < pool.Length; i++)
        {
            if (Mathf.Abs(pool[i].x - playerPos.x) >= 6.5f)
                candidates.Add(pool[i]);
        }

        if (candidates.Count == 0)
            candidates.AddRange(pool);

        for (int i = 0; i < Mathf.Max(1, needed); i++)
            result.Add(candidates[i % candidates.Count]);

        return result;
    }
}
