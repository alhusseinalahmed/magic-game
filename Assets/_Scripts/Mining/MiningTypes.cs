using UnityEngine;

namespace MagicGame.Mining
{
    public enum MineBiome
    {
        SunlitTopsoil = 0,
        MossyCaverns = 1,
        ObsidianDeeps = 2,
        ArcaneCore = 3
    }

    public enum MineBlockType : byte
    {
        Empty = 0,
        Topsoil = 1,
        Dirt = 2,
        ClayStone = 3,
        MossRock = 4,
        DeepSlate = 5,
        Obsidian = 6,
        Bedrock = 7,
        VaultBrick = 8,

        CopperOre = 20,
        IronOre = 21,
        AmethystOre = 22,
        GoldOre = 23,
        RubyOre = 24,
        MythrilOre = 25,
        CoreCrystalOre = 26,
        AncientRelic = 27
    }

    public enum OreType : byte
    {
        None = 0,
        Copper = 1,
        Iron = 2,
        Amethyst = 3,
        Gold = 4,
        Ruby = 5,
        Mythril = 6,
        CoreShard = 7
    }

    public struct BlockDefinition
    {
        public MineBlockType type;
        public string displayName;
        public float maxHp;
        public int minPickaxeTier;
        public Color topColor;
        public Color sideColor;
        public Color oreGlowColor;
        public OreType dropOre;
        public int minDrops;
        public int maxDrops;
        public bool indestructible;
    }

    public struct OreDefinition
    {
        public OreType type;
        public string displayName;
        public int baseValue;
        public Color baseColor;
        public Color glowHDR;
        public float gemScale;
    }

    public static class MiningCatalog
    {
        public static BlockDefinition GetBlock(MineBlockType type)
        {
            switch (type)
            {
                case MineBlockType.Topsoil:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Meadow Soil", maxHp = 18f, minPickaxeTier = 1,
                        topColor = new Color(0.28f, 0.64f, 0.18f), sideColor = new Color(0.36f, 0.22f, 0.12f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.Dirt:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Soft Earth", maxHp = 22f, minPickaxeTier = 1,
                        topColor = new Color(0.38f, 0.24f, 0.13f), sideColor = new Color(0.30f, 0.18f, 0.10f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.ClayStone:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Limestone", maxHp = 40f, minPickaxeTier = 1,
                        topColor = new Color(0.45f, 0.39f, 0.31f), sideColor = new Color(0.36f, 0.31f, 0.25f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.MossRock:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Moss Stone", maxHp = 74f, minPickaxeTier = 2,
                        topColor = new Color(0.32f, 0.55f, 0.40f), sideColor = new Color(0.29f, 0.38f, 0.36f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.DeepSlate:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Deep Slate", maxHp = 135f, minPickaxeTier = 3,
                        topColor = new Color(0.28f, 0.31f, 0.42f), sideColor = new Color(0.20f, 0.22f, 0.32f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.Obsidian:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Arcane Obsidian", maxHp = 235f, minPickaxeTier = 4,
                        topColor = new Color(0.22f, 0.14f, 0.32f), sideColor = new Color(0.14f, 0.08f, 0.22f),
                        oreGlowColor = new Color(0.62f, 0.25f, 0.95f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.VaultBrick:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Ancient Vault Stone", maxHp = 95f, minPickaxeTier = 1,
                        topColor = new Color(0.70f, 0.63f, 0.48f), sideColor = new Color(0.52f, 0.46f, 0.36f),
                        oreGlowColor = new Color(1.0f, 0.80f, 0.32f),
                        dropOre = OreType.None, minDrops = 0, maxDrops = 0
                    };
                case MineBlockType.Bedrock:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Bedrock", maxHp = 99999f, minPickaxeTier = 99,
                        topColor = new Color(0.11f, 0.11f, 0.15f), sideColor = new Color(0.08f, 0.08f, 0.11f),
                        indestructible = true
                    };
                case MineBlockType.CopperOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Copper Vein", maxHp = 32f, minPickaxeTier = 1,
                        topColor = new Color(0.42f, 0.28f, 0.18f), sideColor = new Color(0.34f, 0.22f, 0.14f),
                        oreGlowColor = new Color(1.0f, 0.56f, 0.16f),
                        dropOre = OreType.Copper, minDrops = 1, maxDrops = 2
                    };
                case MineBlockType.IronOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Iron Vein", maxHp = 58f, minPickaxeTier = 1,
                        topColor = new Color(0.36f, 0.38f, 0.44f), sideColor = new Color(0.27f, 0.30f, 0.36f),
                        oreGlowColor = new Color(0.68f, 0.90f, 1.0f),
                        dropOre = OreType.Iron, minDrops = 1, maxDrops = 2
                    };
                case MineBlockType.AmethystOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Amethyst Cluster", maxHp = 88f, minPickaxeTier = 2,
                        topColor = new Color(0.34f, 0.30f, 0.48f), sideColor = new Color(0.25f, 0.22f, 0.38f),
                        oreGlowColor = new Color(0.78f, 0.34f, 1.0f),
                        dropOre = OreType.Amethyst, minDrops = 1, maxDrops = 3
                    };
                case MineBlockType.GoldOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Gold Vein", maxHp = 148f, minPickaxeTier = 3,
                        topColor = new Color(0.36f, 0.33f, 0.38f), sideColor = new Color(0.24f, 0.23f, 0.30f),
                        oreGlowColor = new Color(1.0f, 0.84f, 0.20f),
                        dropOre = OreType.Gold, minDrops = 1, maxDrops = 3
                    };
                case MineBlockType.RubyOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Ruby Vein", maxHp = 215f, minPickaxeTier = 4,
                        topColor = new Color(0.30f, 0.18f, 0.28f), sideColor = new Color(0.20f, 0.12f, 0.20f),
                        oreGlowColor = new Color(1.0f, 0.20f, 0.38f),
                        dropOre = OreType.Ruby, minDrops = 1, maxDrops = 3
                    };
                case MineBlockType.MythrilOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Mythril Vein", maxHp = 310f, minPickaxeTier = 5,
                        topColor = new Color(0.18f, 0.26f, 0.36f), sideColor = new Color(0.12f, 0.18f, 0.28f),
                        oreGlowColor = new Color(0.22f, 0.96f, 0.92f),
                        dropOre = OreType.Mythril, minDrops = 1, maxDrops = 3
                    };
                case MineBlockType.CoreCrystalOre:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Ancient Core Vein", maxHp = 420f, minPickaxeTier = 5,
                        topColor = new Color(0.24f, 0.14f, 0.34f), sideColor = new Color(0.16f, 0.10f, 0.24f),
                        oreGlowColor = new Color(1.0f, 0.72f, 0.28f),
                        dropOre = OreType.CoreShard, minDrops = 1, maxDrops = 2
                    };
                case MineBlockType.AncientRelic:
                    return new BlockDefinition
                    {
                        type = type, displayName = "Buried Relic Cache", maxHp = 65f, minPickaxeTier = 1,
                        topColor = new Color(0.58f, 0.48f, 0.24f), sideColor = new Color(0.42f, 0.32f, 0.16f),
                        oreGlowColor = new Color(1.0f, 0.92f, 0.35f),
                        dropOre = OreType.Gold, minDrops = 2, maxDrops = 4
                    };
                default:
                    return new BlockDefinition { type = MineBlockType.Empty, displayName = "Air", maxHp = 1f };
            }
        }

        public static OreDefinition GetOre(OreType type)
        {
            switch (type)
            {
                case OreType.Copper:
                    return new OreDefinition
                    {
                        type = type, displayName = "Copper", baseValue = 8,
                        baseColor = new Color(0.95f, 0.54f, 0.22f),
                        glowHDR = new Color(3.2f, 1.45f, 0.45f, 1f), gemScale = 0.28f
                    };
                case OreType.Iron:
                    return new OreDefinition
                    {
                        type = type, displayName = "Iron", baseValue = 18,
                        baseColor = new Color(0.78f, 0.88f, 0.98f),
                        glowHDR = new Color(2.4f, 3.0f, 3.8f, 1f), gemScale = 0.30f
                    };
                case OreType.Amethyst:
                    return new OreDefinition
                    {
                        type = type, displayName = "Amethyst", baseValue = 42,
                        baseColor = new Color(0.76f, 0.32f, 1.0f),
                        glowHDR = new Color(3.4f, 1.1f, 5.2f, 1f), gemScale = 0.34f
                    };
                case OreType.Gold:
                    return new OreDefinition
                    {
                        type = type, displayName = "Gold", baseValue = 85,
                        baseColor = new Color(1.0f, 0.84f, 0.18f),
                        glowHDR = new Color(4.6f, 3.4f, 0.5f, 1f), gemScale = 0.35f
                    };
                case OreType.Ruby:
                    return new OreDefinition
                    {
                        type = type, displayName = "Ruby", baseValue = 165,
                        baseColor = new Color(1.0f, 0.18f, 0.36f),
                        glowHDR = new Color(5.2f, 0.75f, 1.4f, 1f), gemScale = 0.37f
                    };
                case OreType.Mythril:
                    return new OreDefinition
                    {
                        type = type, displayName = "Mythril", baseValue = 320,
                        baseColor = new Color(0.20f, 0.96f, 0.92f),
                        glowHDR = new Color(0.9f, 5.2f, 5.0f, 1f), gemScale = 0.40f
                    };
                case OreType.CoreShard:
                    return new OreDefinition
                    {
                        type = type, displayName = "Core Shard", baseValue = 750,
                        baseColor = new Color(1.0f, 0.86f, 0.42f),
                        glowHDR = new Color(5.8f, 4.2f, 1.2f, 1f), gemScale = 0.46f
                    };
                default:
                    return new OreDefinition
                    {
                        type = OreType.None, displayName = "Pebble", baseValue = 1,
                        baseColor = Color.gray, glowHDR = Color.white, gemScale = 0.22f
                    };
            }
        }

        public static MineBiome GetBiomeForDepthMeters(float depthMeters)
        {
            if (depthMeters < 22f) return MineBiome.SunlitTopsoil;
            if (depthMeters < 52f) return MineBiome.MossyCaverns;
            if (depthMeters < 86f) return MineBiome.ObsidianDeeps;
            return MineBiome.ArcaneCore;
        }

        public static string GetBiomeDisplayName(MineBiome biome)
        {
            switch (biome)
            {
                case MineBiome.SunlitTopsoil: return "Sunlit Topsoil";
                case MineBiome.MossyCaverns: return "Mossy Crystal Caverns";
                case MineBiome.ObsidianDeeps: return "Obsidian Deeps";
                default: return "The Arcane Core";
            }
        }

        public static Color GetBiomeAccentColor(MineBiome biome)
        {
            switch (biome)
            {
                case MineBiome.SunlitTopsoil: return new Color(0.58f, 0.92f, 0.45f);
                case MineBiome.MossyCaverns: return new Color(0.45f, 0.95f, 0.78f);
                case MineBiome.ObsidianDeeps: return new Color(0.84f, 0.45f, 1.0f);
                default: return new Color(1.0f, 0.80f, 0.32f);
            }
        }

        public static bool IsOreBlock(MineBlockType t)
        {
            return t >= MineBlockType.CopperOre && t <= MineBlockType.AncientRelic;
        }
    }
}
