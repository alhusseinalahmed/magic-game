using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MagicGame.Mining
{
    public enum UpgradeKind
    {
        PickaxeTier = 0,
        SwingSpeed = 1,
        Backpack = 2,
        FlightWings = 3,
        GeodeCleaver = 4,
        MagnetVacuum = 5,
        MeteorDrill = 6,
        VitalityRecall = 7
    }

    public struct UpgradeInfo
    {
        public UpgradeKind kind;
        public string title;
        public string subtitle;
        public int level;
        public int maxLevel;
        public int nextCost;
        public string currentStatText;
        public string nextStatText;
        public Color accentColor;
    }

    public struct BackpackEntry
    {
        public OreType ore;
        public int value;
    }

    /// <summary>
    /// Central economy, backpack inventory, 8 multi-tier upgrades, depth milestones, and automatic JSON save/load.
    /// Pushes upgraded stats directly into Pickaxe, Flight, Spells, Drill, and Player Health!
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class MiningProgressionManager : MonoBehaviour
    {
        public static MiningProgressionManager Instance { get; private set; }

        [Serializable]
        private class SaveData
        {
            public int gold = 0;
            public int totalGoldEarned = 0;
            public int maxDepthMeters = 0;
            public int blocksMined = 0;
            public int geodesCleaved = 0;
            public int[] upgradeLevels = { 1, 1, 1, 1, 1, 1, 1, 1 };
        }

        private SaveData data = new SaveData();
        private readonly List<BackpackEntry> backpack = new List<BackpackEntry>(64);
        private int lastAnnouncedDepthMilestone = 0;

        public int Gold => data.gold;
        public int TotalGoldEarned => data.totalGoldEarned;
        public int MaxDepthMeters => data.maxDepthMeters;
        public int BlocksMined => data.blocksMined;
        public int GeodesCleaved => data.geodesCleaved;

        public int BackpackCount => backpack.Count;
        public int BackpackCapacity => GetBackpackCapacityForLevel(GetLevel(UpgradeKind.Backpack));
        public bool IsBackpackFull => backpack.Count >= BackpackCapacity;
        public bool HasOreInBackpack => backpack.Count > 0;

        public int BackpackEstimatedValue
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < backpack.Count; i++) sum += backpack[i].value;
                return sum;
            }
        }

        // Derived Gameplay Stats
        public int PickaxeTier => GetLevel(UpgradeKind.PickaxeTier);
        public float PickaxeDamage => GetPickaxeDamageForLevel(PickaxeTier);
        public float PickaxeSplashRadius => PickaxeTier >= 4 ? (PickaxeTier >= 6 ? 2.45f : (PickaxeTier == 5 ? 1.85f : 1.35f)) : 0f;
        public float PickaxeSwingInterval => GetSwingIntervalForLevel(GetLevel(UpgradeKind.SwingSpeed));
        public bool HasSeismicCombo => GetLevel(UpgradeKind.SwingSpeed) >= 2;
        public float SeismicRadius => 1.55f + (GetLevel(UpgradeKind.SwingSpeed) - 1) * 0.55f;
        public float ExtraOreChance => (PickaxeTier - 1) * 0.14f;

        public float FlightMaxFuel => GetFlightFuelForLevel(GetLevel(UpgradeKind.FlightWings));
        public float FlightBoostSpeed => 36f + (GetLevel(UpgradeKind.FlightWings) - 1) * 5.2f;
        public float FlightUndergroundRegen => 0.45f + (GetLevel(UpgradeKind.FlightWings) - 1) * 0.32f;

        public float CleaveCooldown => Mathf.Lerp(5.2f, 1.4f, (GetLevel(UpgradeKind.GeodeCleaver) - 1) / 4f);
        public float CleaveJackpotMultiplier => 2.0f + (GetLevel(UpgradeKind.GeodeCleaver) - 1) * 0.75f;

        public float MagnetRadius => 2.9f + (GetLevel(UpgradeKind.MagnetVacuum) - 1) * 1.35f;
        public float AardVacuumRange => 11.5f + (GetLevel(UpgradeKind.MagnetVacuum) - 1) * 3.0f;

        public int MeteorDrillLayers => GetDrillLayersForLevel(GetLevel(UpgradeKind.MeteorDrill));
        public int MaxPlayerHealth => 4 + GetLevel(UpgradeKind.VitalityRecall);
        public bool RecallUnlocked => GetLevel(UpgradeKind.VitalityRecall) >= 2;
        public float RecallCooldown => Mathf.Max(4f, 18f - (GetLevel(UpgradeKind.VitalityRecall) - 2) * 6f);

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "magic_mining_save.json");

        public event Action OnUpgradesChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadSave();
        }

        private void Start()
        {
            ApplyStatsToPlayerSystems();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public int GetLevel(UpgradeKind kind)
        {
            EnsureUpgradeArray();
            return Mathf.Clamp(data.upgradeLevels[(int)kind], 1, GetMaxLevel(kind));
        }

        public int GetMaxLevel(UpgradeKind kind)
        {
            switch (kind)
            {
                case UpgradeKind.PickaxeTier: return 6;
                case UpgradeKind.SwingSpeed: return 5;
                case UpgradeKind.Backpack: return 6;
                case UpgradeKind.FlightWings: return 6;
                case UpgradeKind.GeodeCleaver: return 5;
                case UpgradeKind.MagnetVacuum: return 5;
                case UpgradeKind.MeteorDrill: return 5;
                case UpgradeKind.VitalityRecall: return 4;
                default: return 5;
            }
        }

        public int GetUpgradeCost(UpgradeKind kind)
        {
            int lv = GetLevel(kind);
            if (lv >= GetMaxLevel(kind)) return 0;

            int[] costs;
            switch (kind)
            {
                case UpgradeKind.PickaxeTier:    costs = new[] { 45, 160, 480, 1250, 2900 }; break;
                case UpgradeKind.SwingSpeed:     costs = new[] { 35, 120, 360, 950 }; break;
                case UpgradeKind.Backpack:       costs = new[] { 30, 95, 260, 680, 1650 }; break;
                case UpgradeKind.FlightWings:    costs = new[] { 40, 130, 380, 980, 2200 }; break;
                case UpgradeKind.GeodeCleaver:   costs = new[] { 75, 240, 650, 1600 }; break;
                case UpgradeKind.MagnetVacuum:   costs = new[] { 35, 115, 340, 880 }; break;
                case UpgradeKind.MeteorDrill:    costs = new[] { 55, 185, 520, 1350 }; break;
                case UpgradeKind.VitalityRecall: costs = new[] { 65, 250, 750 }; break;
                default:                         costs = new[] { 50, 150, 400, 900 }; break;
            }

            int idx = Mathf.Clamp(lv - 1, 0, costs.Length - 1);
            return costs[idx];
        }

        public UpgradeInfo GetUpgradeInfo(UpgradeKind kind)
        {
            int lv = GetLevel(kind);
            int max = GetMaxLevel(kind);
            bool isMax = lv >= max;
            int cost = GetUpgradeCost(kind);

            switch (kind)
            {
                case UpgradeKind.PickaxeTier:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = GetPickaxeNameForTier(lv),
                        subtitle = "Unlocks deeper rock tiers, huge hit damage & AoE shatter.",
                        currentStatText = $"Tier {lv} • {GetPickaxeDamageForLevel(lv):0} DMG",
                        nextStatText = isMax ? "MAXED!" : $"{GetPickaxeNameForTier(lv + 1)} ({GetPickaxeDamageForLevel(lv + 1):0} DMG)",
                        accentColor = GetPickaxeAccentColor(lv)
                    };
                case UpgradeKind.SwingSpeed:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Turbo Swing & Seismic",
                        subtitle = "Faster swings + every 4th hit blasts a Seismic Shockwave!",
                        currentStatText = $"{1f / GetSwingIntervalForLevel(lv):0.0}/s" + (lv >= 2 ? " • Seismic ON" : ""),
                        nextStatText = isMax ? "MAXED!" : $"{1f / GetSwingIntervalForLevel(lv + 1):0.0}/s + Bigger Seismic",
                        accentColor = new Color(1.0f, 0.72f, 0.24f)
                    };
                case UpgradeKind.Backpack:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Gem Backpack",
                        subtitle = "Carry more precious ore per dive before cashing out.",
                        currentStatText = $"{GetBackpackCapacityForLevel(lv)} Ores",
                        nextStatText = isMax ? "MAXED!" : $"{GetBackpackCapacityForLevel(lv + 1)} Ores",
                        accentColor = new Color(0.95f, 0.62f, 0.30f)
                    };
                case UpgradeKind.FlightWings:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Arcane Flight Wings [Q]",
                        subtitle = "More Flight Fuel & faster Supersonic Boost [Shift] escape!",
                        currentStatText = $"{GetFlightFuelForLevel(lv):0.0}s Fuel",
                        nextStatText = isMax ? "MAXED!" : $"{GetFlightFuelForLevel(lv + 1):0.0}s Fuel + Faster Boost",
                        accentColor = new Color(0.95f, 0.35f, 0.78f)
                    };
                case UpgradeKind.GeodeCleaver:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Geode Cleaver [RMB 1]",
                        subtitle = "Slice giant geodes in half for massive jackpot gem showers!",
                        currentStatText = $"x{CleaveJackpotMultiplier:0.0} Jackpot • {CleaveCooldown:0.0}s CD",
                        nextStatText = isMax ? "MAXED!" : $"x{2.0f + lv * 0.75f:0.0} Jackpot • Faster CD",
                        accentColor = new Color(1.0f, 0.48f, 0.16f)
                    };
                case UpgradeKind.MagnetVacuum:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Magnet & Shock-Vac [RMB 2]",
                        subtitle = "Wider automatic gem magnet & longer Aard Vacuum pulse.",
                        currentStatText = $"{MagnetRadius:0.0}m Magnet",
                        nextStatText = isMax ? "MAXED!" : $"{2.9f + lv * 1.35f:0.0}m Magnet + Wider Vac",
                        accentColor = new Color(0.32f, 0.88f, 1.0f)
                    };
                case UpgradeKind.MeteorDrill:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Meteor Drill [S in Air]",
                        subtitle = "Rocket ground-slam smashes straight down through solid rock!",
                        currentStatText = $"{GetDrillLayersForLevel(lv)} Layer{(GetDrillLayersForLevel(lv) == 1 ? "" : "s")}",
                        nextStatText = isMax ? "MAXED!" : $"{GetDrillLayersForLevel(lv + 1)} Layers Deep!",
                        accentColor = new Color(1.0f, 0.42f, 0.22f)
                    };
                default:
                    return new UpgradeInfo
                    {
                        kind = kind, level = lv, maxLevel = max, nextCost = cost,
                        title = "Vitality & Recall [T]",
                        subtitle = "Boost Max HP vs Vault Guardians + unlock [T] Surface Warp!",
                        currentStatText = $"{MaxPlayerHealth} HP" + (RecallUnlocked ? " • [T] Warp ON" : ""),
                        nextStatText = isMax ? "MAXED!" : $"{MaxPlayerHealth + 1} HP" + (lv == 1 ? " + Unlock [T] Warp!" : " + Faster Warp"),
                        accentColor = new Color(0.36f, 0.96f, 0.58f)
                    };
            }
        }

        public bool TryBuyUpgrade(UpgradeKind kind)
        {
            int lv = GetLevel(kind);
            if (lv >= GetMaxLevel(kind)) return false;

            int cost = GetUpgradeCost(kind);
            if (data.gold < cost) return false;

            data.gold -= cost;
            data.upgradeLevels[(int)kind] = lv + 1;
            SaveNow();
            ApplyStatsToPlayerSystems();
            OnUpgradesChanged?.Invoke();

            AnimeAudioManager.PlayUpgradePurchase();

            if (CombatArenaManager.Instance != null)
            {
                UpgradeInfo info = GetUpgradeInfo(kind);
                CombatArenaManager.Instance.ShowBanner($"UPGRADED: {info.title.ToUpper()} (LV {info.level})!", info.accentColor, 1.6f);
            }
            return true;
        }

        public bool TryAddOreToBackpack(OreType ore, int value)
        {
            if (IsBackpackFull) return false;
            backpack.Add(new BackpackEntry { ore = ore, value = Mathf.Max(1, value) });
            return true;
        }

        public bool TryPopNextOreForSell(out BackpackEntry entry)
        {
            if (backpack.Count == 0)
            {
                entry = default;
                return false;
            }
            int last = backpack.Count - 1;
            entry = backpack[last];
            backpack.RemoveAt(last);
            data.gold += entry.value;
            data.totalGoldEarned += entry.value;
            if (backpack.Count == 0)
                SaveNow();
            return true;
        }

        public void AddBonusGold(int amount)
        {
            if (amount <= 0) return;
            data.gold += amount;
            data.totalGoldEarned += amount;
            SaveNow();
        }

        public int DropSmallPortionOnKnockout(float fraction)
        {
            if (backpack.Count == 0) return 0;
            int toDrop = Mathf.Max(1, Mathf.FloorToInt(backpack.Count * Mathf.Clamp01(fraction)));
            toDrop = Mathf.Min(toDrop, backpack.Count);
            backpack.RemoveRange(backpack.Count - toDrop, toDrop);
            return toDrop;
        }

        public void RecordBlockMined()
        {
            data.blocksMined++;
        }

        public void RecordGeodeCleaved()
        {
            data.geodesCleaved++;
            SaveNow();
        }

        public void UpdateDepthMeters(float depthMeters)
        {
            int d = Mathf.FloorToInt(depthMeters);
            if (d > data.maxDepthMeters)
            {
                data.maxDepthMeters = d;
                int milestone = (d / 25) * 25;
                if (milestone >= 25 && milestone > lastAnnouncedDepthMilestone)
                {
                    lastAnnouncedDepthMilestone = milestone;
                    SaveNow();
                    MineBiome biome = MiningCatalog.GetBiomeForDepthMeters(d);
                    if (CombatArenaManager.Instance != null)
                        CombatArenaManager.Instance.ShowBanner($"NEW DEPTH: {milestone}m — {MiningCatalog.GetBiomeDisplayName(biome).ToUpper()}!", MiningCatalog.GetBiomeAccentColor(biome), 2.0f);
                }
            }
        }

        public void ApplyStatsToPlayerSystems()
        {
            var ctrl = FindAnyObjectByType<Karlson2DController>();
            if (ctrl != null)
            {
                ctrl.flightMaxMana = FlightMaxFuel;
                ctrl.flightBoostSpeed = FlightBoostSpeed;
                ctrl.flightUndergroundGroundRegen = FlightUndergroundRegen;
                ctrl.RefillFlightMana(1f);
            }

            var cleave = FindAnyObjectByType<CleaveSpell>();
            if (cleave != null)
                cleave.cooldown = CleaveCooldown;

            var aard = FindAnyObjectByType<AardSpell>();
            if (aard != null)
                aard.blastRange = AardVacuumRange;

            var health = FindAnyObjectByType<PlayerCombatHealth>();
            if (health != null)
                health.SetMaxHealthFromUpgrade(MaxPlayerHealth);

            var pickaxe = FindAnyObjectByType<MiningToolController>();
            if (pickaxe != null)
                pickaxe.RefreshPickaxeVisualTier(PickaxeTier);
        }

        public void ResetSaveData()
        {
            data = new SaveData();
            backpack.Clear();
            lastAnnouncedDepthMilestone = 0;
            try
            {
                if (File.Exists(SaveFilePath))
                    File.Delete(SaveFilePath);
            }
            catch { /* Ignore IO errors */ }

            ApplyStatsToPlayerSystems();
            OnUpgradesChanged?.Invoke();

            if (MineWorldGrid.Instance != null)
                MineWorldGrid.Instance.GenerateMine(UnityEngine.Random.Range(100, 999999));

            if (CombatArenaManager.Instance != null)
                CombatArenaManager.Instance.ShowBanner("FRESH MINING CAREER STARTED!", new Color(0.55f, 0.96f, 0.65f), 1.6f);
        }

        public void SaveNow()
        {
            try
            {
                EnsureUpgradeArray();
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MiningProgressionManager] Could not save JSON: {ex.Message}");
            }
        }

        private void LoadSave()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath);
                    SaveData loaded = JsonUtility.FromJson<SaveData>(json);
                    if (loaded != null)
                    {
                        data = loaded;
                        EnsureUpgradeArray();
                        lastAnnouncedDepthMilestone = (data.maxDepthMeters / 25) * 25;
                    }
                }
            }
            catch
            {
                data = new SaveData();
            }
            EnsureUpgradeArray();
        }

        private void EnsureUpgradeArray()
        {
            if (data.upgradeLevels == null || data.upgradeLevels.Length < 8)
            {
                int[] arr = new int[8];
                for (int i = 0; i < 8; i++)
                    arr[i] = (data.upgradeLevels != null && i < data.upgradeLevels.Length) ? Mathf.Max(1, data.upgradeLevels[i]) : 1;
                data.upgradeLevels = arr;
            }
        }

        public static string GetPickaxeNameForTier(int tier)
        {
            switch (tier)
            {
                case 1: return "Rusty Iron Pick";
                case 2: return "Tempered Steel Pick";
                case 3: return "Runic Crystal Pick";
                case 4: return "Plasma Shock-Pick";
                case 5: return "Starlight Cleaver-Pick";
                default: return "Arcane Nova Drill";
            }
        }

        public static Color GetPickaxeAccentColor(int tier)
        {
            switch (tier)
            {
                case 1: return new Color(0.84f, 0.66f, 0.45f);
                case 2: return new Color(0.76f, 0.88f, 0.98f);
                case 3: return new Color(0.32f, 0.92f, 1.0f);
                case 4: return new Color(0.88f, 0.36f, 1.0f);
                case 5: return new Color(1.0f, 0.78f, 0.24f);
                default: return new Color(1.0f, 0.32f, 0.56f);
            }
        }

        private static float GetPickaxeDamageForLevel(int lv)
        {
            float[] dmg = { 16f, 30f, 54f, 92f, 148f, 235f };
            return dmg[Mathf.Clamp(lv - 1, 0, dmg.Length - 1)];
        }

        private static float GetSwingIntervalForLevel(int lv)
        {
            float[] intervals = { 0.29f, 0.24f, 0.195f, 0.155f, 0.12f };
            return intervals[Mathf.Clamp(lv - 1, 0, intervals.Length - 1)];
        }

        private static int GetBackpackCapacityForLevel(int lv)
        {
            int[] caps = { 14, 24, 40, 64, 96, 150 };
            return caps[Mathf.Clamp(lv - 1, 0, caps.Length - 1)];
        }

        private static float GetFlightFuelForLevel(int lv)
        {
            float[] fuels = { 2.8f, 5.0f, 8.2f, 12.5f, 18.0f, 26.0f };
            return fuels[Mathf.Clamp(lv - 1, 0, fuels.Length - 1)];
        }

        private static int GetDrillLayersForLevel(int lv)
        {
            int[] layers = { 1, 2, 4, 6, 9 };
            return layers[Mathf.Clamp(lv - 1, 0, layers.Length - 1)];
        }
    }
}
