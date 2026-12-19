using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Procedural 2.5D chunked destructible 3D block grid beneath the sunlit meadow.
    /// Features 4 depth biomes, glowing protruding ore crystals, recessed 3D cavern backwalls,
    /// embedded Giant Sliceable Crystal Geodes, and rare buried Vaults with sleeping Guardians.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class MineWorldGrid : MonoBehaviour
    {
        public static MineWorldGrid Instance { get; private set; }

        [Header("Grid Dimensions")]
        public int gridWidth = 56;
        public int gridDepth = 84;
        public float blockSize = 1.5f;
        public float originX = -42f;
        public float topY = 0f;
        public int chunkSize = 12;

        [Header("Hand-Painted Cozy Medieval Block Material")]
        public Material customMineBlockMaterial;

        [Header("Mine Entrance Shaft (Grid X Columns)")]
        public int shaftMinX = 28; // World X = 0.0
        public int shaftMaxX = 31; // World X = 6.0 (4 blocks = 6m wide)

        [Header("Optional Enemy Prefabs for Buried Vaults")]
        public GameObject strikerPrefab;
        public GameObject casterPrefab;
        public GameObject shieldedHeavyPrefab;

        [Header("Seed (0 = Random Each Reset)")]
        public int worldSeed = 1337;

        public float MineMinX => originX;
        public float MineMaxX => originX + gridWidth * blockSize;
        public float MineBottomY => topY - gridDepth * blockSize;

        private MineBlockType[,] blocks;
        private float[,] blockHp;
        private float[,] blockMaxHp;
        private bool[,] vaultTile;

        private int chunksX;
        private int chunksY;
        private MineChunk[,] chunks;

        private Material blockToonMat;
        private Material oreGlowMat;
        private Material highlightMat;
        private Material crackOverlayMat;

        private GameObject chunksRoot;
        private GameObject specialsRoot;
        private GameObject highlightCube;
        private MeshRenderer highlightRenderer;
        private Vector2Int lastHighlightCell = new Vector2Int(-1, -1);

        private Transform playerTransform;
        private Light playerLantern;
        private Color surfaceFogColor;
        private float surfaceFogDensity;
        private Color surfaceAmbientSky;
        private Color surfaceAmbientEq;
        private Color surfaceAmbientGround;
        private bool capturedSurfaceAtmo;

        private int groundLayer;
        private readonly List<Light> cullableUndergroundLights = new List<Light>(32);
        private float lightCullTimer;
        private Camera mainCamRef;

        private class MineChunk
        {
            public GameObject go;
            public MeshFilter mf;
            public MeshRenderer mr;
            public MeshCollider mc;
            public Mesh renderMesh;
            public Mesh colliderMesh;
            public bool dirty;
        }

        private void Awake()
        {
            Instance = this;
            groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 0;

            CreateSharedMaterials();
            CreateHighlightReticle();
        }

        private void Start()
        {
            CaptureSurfaceAtmosphere();
            ResolveEnemyPrefabs();
            AttachPlayerLantern();
            GenerateMine(worldSeed != 0 ? worldSeed : Random.Range(100, 999999));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (blockToonMat != null) Destroy(blockToonMat);
            if (oreGlowMat != null) Destroy(oreGlowMat);
            if (highlightMat != null) Destroy(highlightMat);
            if (crackOverlayMat != null) Destroy(crackOverlayMat);
        }

        private void CaptureSurfaceAtmosphere()
        {
            if (capturedSurfaceAtmo) return;
            capturedSurfaceAtmo = true;
            surfaceFogColor = RenderSettings.fogColor;
            surfaceFogDensity = RenderSettings.fogDensity;
            surfaceAmbientSky = RenderSettings.ambientSkyColor;
            surfaceAmbientEq = RenderSettings.ambientEquatorColor;
            surfaceAmbientGround = RenderSettings.ambientGroundColor;
        }

        private void ResolveEnemyPrefabs()
        {
            if (strikerPrefab != null && casterPrefab != null && shieldedHeavyPrefab != null) return;
            var arena = CombatArenaManager.Instance ?? FindAnyObjectByType<CombatArenaManager>();
            if (arena != null)
            {
                if (strikerPrefab == null) strikerPrefab = arena.strikerPrefab;
                if (casterPrefab == null) casterPrefab = arena.casterPrefab;
                if (shieldedHeavyPrefab == null) shieldedHeavyPrefab = arena.shieldedHeavyPrefab;
            }
        }

        private void AttachPlayerLantern()
        {
            var ctrl = FindAnyObjectByType<Karlson2DController>();
            if (ctrl == null) return;
            playerTransform = ctrl.transform;

            Transform existing = playerTransform.Find("MinerArcaneLantern");
            if (existing != null)
            {
                playerLantern = existing.GetComponent<Light>();
                return;
            }

            GameObject lObj = new GameObject("MinerArcaneLantern");
            lObj.transform.SetParent(playerTransform, false);
            lObj.transform.localPosition = new Vector3(0f, 1.35f, -1.6f);
            playerLantern = lObj.AddComponent<Light>();
            playerLantern.type = LightType.Point;
            playerLantern.color = new Color(1.0f, 0.90f, 0.72f);
            playerLantern.intensity = 0f;
            playerLantern.range = 17f;
            playerLantern.shadows = LightShadows.None;
        }

        private void CreateSharedMaterials()
        {
            if (customMineBlockMaterial != null)
            {
                blockToonMat = new Material(customMineBlockMaterial);
            }
            else
            {
                Shader cozy = Shader.Find("MagicGame/CozyMedievalMineBlock") ?? Shader.Find("MagicGame/StylizedLowPolyToon") ?? Shader.Find("Universal Render Pipeline/Lit");
                blockToonMat = new Material(cozy);
                if (blockToonMat.HasProperty("_BaseColor")) blockToonMat.SetColor("_BaseColor", Color.white);
                if (blockToonMat.HasProperty("_ShadowColor")) blockToonMat.SetColor("_ShadowColor", new Color(0.40f, 0.34f, 0.50f, 1f));
                if (blockToonMat.HasProperty("_HighlightColor")) blockToonMat.SetColor("_HighlightColor", new Color(1.0f, 0.96f, 0.88f, 1f));
            }

            // Bright vertex-colored glowing ore crystals protruding from ore blocks!
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            oreGlowMat = new Material(unlit);
            if (oreGlowMat.HasProperty("_Surface")) oreGlowMat.SetFloat("_Surface", 0f);
            if (oreGlowMat.HasProperty("_BaseColor")) oreGlowMat.SetColor("_BaseColor", Color.white);
            if (oreGlowMat.HasProperty("_Color")) oreGlowMat.SetColor("_Color", Color.white);

            Shader hlShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (hlShader == null) hlShader = Shader.Find("Sprites/Default");
            highlightMat = new Material(hlShader);
            if (highlightMat.HasProperty("_Surface")) highlightMat.SetFloat("_Surface", 1f);
            if (highlightMat.HasProperty("_Blend")) highlightMat.SetFloat("_Blend", 0f);
            if (highlightMat.HasProperty("_BaseColor")) highlightMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.35f, 0.32f));
        }

        private void CreateHighlightReticle()
        {
            highlightCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            highlightCube.name = "MineTargetHighlight";
            highlightCube.transform.SetParent(transform, false);
            highlightCube.transform.localScale = new Vector3(blockSize * 1.03f, blockSize * 1.03f, 2.02f);
            Destroy(highlightCube.GetComponent<Collider>());
            highlightRenderer = highlightCube.GetComponent<MeshRenderer>();
            highlightRenderer.sharedMaterial = highlightMat;
            highlightRenderer.shadowCastingMode = ShadowCastingMode.Off;
            highlightRenderer.receiveShadows = false;
            highlightCube.SetActive(false);
        }

        private void Update()
        {
            UpdateUndergroundAtmosphere();
            UpdateLightDistanceCulling();
            RebuildDirtyChunks();
        }

        private void UpdateLightDistanceCulling()
        {
            lightCullTimer -= Time.unscaledDeltaTime;
            if (lightCullTimer > 0f) return;
            lightCullTimer = 0.18f;

            if (mainCamRef == null) mainCamRef = Camera.main;
            Vector3 refPos = playerTransform != null ? playerTransform.position : (mainCamRef != null ? mainCamRef.transform.position : Vector3.zero);
            const float cullDistSq = 23f * 23f;

            for (int i = cullableUndergroundLights.Count - 1; i >= 0; i--)
            {
                Light l = cullableUndergroundLights[i];
                if (l == null)
                {
                    cullableUndergroundLights.RemoveAt(i);
                    continue;
                }
                Vector3 lp = l.transform.position;
                float dx = lp.x - refPos.x;
                float dy = lp.y - refPos.y;
                bool active = (dx * dx + dy * dy) <= cullDistSq;
                if (l.enabled != active) l.enabled = active;
            }
        }

        private void UpdateUndergroundAtmosphere()
        {
            if (playerTransform == null)
            {
                AttachPlayerLantern();
                return;
            }

            float py = playerTransform.position.y;
            float depthMeters = Mathf.Max(0f, -py);

            // Track max depth record!
            if (MiningProgressionManager.Instance != null && depthMeters >= 2f)
                MiningProgressionManager.Instance.UpdateDepthMeters(depthMeters);

            // Smooth underground lighting transition so sunlit meadow stays bright & airy while caves glow warmly!
            float underground01 = Mathf.Clamp01((-py - 0.5f) / 6.5f);
            MineBiome biome = MiningCatalog.GetBiomeForDepthMeters(depthMeters);

            Color targetCaveFog;
            Color targetLanternColor;
            switch (biome)
            {
                case MineBiome.SunlitTopsoil:
                    targetCaveFog = new Color(0.24f, 0.19f, 0.17f);
                    targetLanternColor = new Color(1.0f, 0.88f, 0.65f);
                    break;
                case MineBiome.MossyCaverns:
                    targetCaveFog = new Color(0.11f, 0.21f, 0.22f);
                    targetLanternColor = new Color(0.75f, 1.0f, 0.88f);
                    break;
                case MineBiome.ObsidianDeeps:
                    targetCaveFog = new Color(0.14f, 0.08f, 0.22f);
                    targetLanternColor = new Color(0.95f, 0.72f, 1.0f);
                    break;
                default:
                    targetCaveFog = new Color(0.20f, 0.10f, 0.18f);
                    targetLanternColor = new Color(1.0f, 0.84f, 0.45f);
                    break;
            }

            RenderSettings.fogColor = Color.Lerp(surfaceFogColor, targetCaveFog, underground01);
            RenderSettings.fogDensity = Mathf.Lerp(surfaceFogDensity, 0.015f, underground01);
            RenderSettings.ambientSkyColor = Color.Lerp(surfaceAmbientSky, targetCaveFog * 2.4f, underground01);
            RenderSettings.ambientEquatorColor = Color.Lerp(surfaceAmbientEq, targetCaveFog * 2.1f, underground01);
            RenderSettings.ambientGroundColor = Color.Lerp(surfaceAmbientGround, targetCaveFog * 1.4f, underground01);

            if (playerLantern != null)
            {
                playerLantern.color = Color.Lerp(playerLantern.color, targetLanternColor, Time.deltaTime * 5f);
                playerLantern.intensity = Mathf.Lerp(0f, 9.5f, underground01);
                playerLantern.range = Mathf.Lerp(8f, 18.5f, underground01);
            }
        }

        /// <summary>
        /// Generates a fresh procedural mine with 4 biomes, organic caves, guaranteed starter ores,
        /// Giant Sliceable Crystal Geodes, and 4 Buried Treasure Vaults with Guardians!
        /// </summary>
        public void GenerateMine(int seed)
        {
            worldSeed = seed;
            Random.State prevState = Random.state;
            Random.InitState(seed);

            ClearExistingMine();

            blocks = new MineBlockType[gridWidth, gridDepth];
            blockHp = new float[gridWidth, gridDepth];
            blockMaxHp = new float[gridWidth, gridDepth];
            vaultTile = new bool[gridWidth, gridDepth];

            float noiseOffX = Random.Range(0f, 500f);
            float noiseOffY = Random.Range(0f, 500f);
            float oreOffX = Random.Range(500f, 1000f);
            float oreOffY = Random.Range(500f, 1000f);

            // 1. Fill stratified biomes + veins + natural hollow caves
            for (int y = 0; y < gridDepth; y++)
            {
                float depthMeters = (y + 0.5f) * blockSize;
                for (int x = 0; x < gridWidth; x++)
                {
                    // Indestructible side walls & bottom bedrock
                    if (x == 0 || x == gridWidth - 1 || y >= gridDepth - 2)
                    {
                        SetBlockRaw(x, y, MineBlockType.Bedrock);
                        continue;
                    }

                    // Natural organic caves below 6m
                    float caveNoise = Mathf.PerlinNoise((x + noiseOffX) * 0.145f, (y + noiseOffY) * 0.145f);
                    float caveThreshold = y < 5 ? 0.99f : (y < 22 ? 0.72f : 0.67f);
                    if (caveNoise > caveThreshold)
                    {
                        SetBlockRaw(x, y, MineBlockType.Empty);
                        continue;
                    }

                    MineBlockType baseBlock = ChooseBaseRockForDepth(y, depthMeters, x, noiseOffX, noiseOffY);
                    MineBlockType oreRoll = RollOreForDepth(y, depthMeters, x, oreOffX, oreOffY);
                    SetBlockRaw(x, y, oreRoll != MineBlockType.Empty ? oreRoll : baseBlock);
                }
            }

            // 2. Carve inviting Mine Entrance Pit right below the Timber Headframe (shaftMinX..shaftMaxX)
            for (int x = shaftMinX; x <= shaftMaxX; x++)
            {
                SetBlockRaw(x, 0, MineBlockType.Empty); // Clean 1-block recessed lip
                SetBlockRaw(x, 1, x == shaftMinX + 1 || x == shaftMinX + 2 ? MineBlockType.Topsoil : MineBlockType.Dirt);
            }

            // Guarantee rich visible Copper & Iron pockets right beneath the entrance so first 15 seconds feel amazing!
            SetBlockRaw(shaftMinX, 2, MineBlockType.CopperOre);
            SetBlockRaw(shaftMinX + 1, 2, MineBlockType.CopperOre);
            SetBlockRaw(shaftMinX + 2, 3, MineBlockType.CopperOre);
            SetBlockRaw(shaftMinX + 3, 2, MineBlockType.CopperOre);
            SetBlockRaw(shaftMinX + 1, 4, MineBlockType.IronOre);
            SetBlockRaw(shaftMinX + 2, 4, MineBlockType.CopperOre);
            SetBlockRaw(shaftMinX - 1, 3, MineBlockType.CopperOre);
            SetBlockRaw(shaftMaxX + 1, 3, MineBlockType.CopperOre);

            // Guarantee a cozy starter crystal alcove at ~10m depth with a Sliceable Starter Crystal Geode!
            CarvePocket(shaftMinX + 1, 7, 2, 1);
            SpawnGeodeAtCell(shaftMinX + 1, 7, OreType.Amethyst, 55f, 5, 1.15f, false);

            // 3. Carve 4 Buried Treasure Vaults with glowing lanterns, Giant Geodes & Mixamo Zombie Vault Guardians!
            BuildTreasureVault(20, 16, OreType.Amethyst, EnemyArchetype.Striker, 1);
            BuildTreasureVault(39, 32, OreType.Gold, EnemyArchetype.Caster, 1);
            BuildTreasureVault(22, 52, OreType.Ruby, EnemyArchetype.ShieldedHeavy, 1);
            BuildTreasureVault(37, 68, OreType.Mythril, EnemyArchetype.ShieldedHeavy, 2);

            // 3b. Build 3 SteamWorld Dig 2-inspired Underground Arcane Waystones (Fast-Travel Stations!)
            BuildWaystoneStation(30, 16, "Mossy Caverns", 24);
            BuildWaystoneStation(29, 36, "Obsidian Gate", 54);
            BuildWaystoneStation(30, 57, "Arcane Outpost", 86);

            // 3c. Hide 10 sparkling Ancient Relic Caches in rock pockets for exploration dopamine!
            int relicsPlaced = 0;
            for (int attempt = 0; attempt < 200 && relicsPlaced < 10; attempt++)
            {
                int rx = Random.Range(5, gridWidth - 5);
                int ry = Random.Range(6, gridDepth - 8);
                if (!vaultTile[rx, ry] && blocks[rx, ry] != MineBlockType.Empty && blocks[rx, ry] != MineBlockType.Bedrock)
                {
                    SetBlockRaw(rx, ry, MineBlockType.AncientRelic);
                    relicsPlaced++;
                }
            }

            // 4. Carve the Grand Ancient Core Chamber near bottom (depth ~115m)!
            BuildAncientCoreChamber(30, gridDepth - 7);

            // 4b. Decorate natural caves with glowing biome stalactites & wooden mine support props!
            DecorateNaturalCavernsWithProps();

            // 5. Scatter ~12 bonus Giant Sliceable Crystal Geodes in natural caves at all depths
            int geodesPlaced = 0;
            for (int attempt = 0; attempt < 260 && geodesPlaced < 12; attempt++)
            {
                int gx = Random.Range(3, gridWidth - 3);
                int gy = Random.Range(9, gridDepth - 10);
                if (vaultTile[gx, gy]) continue;
                if (blocks[gx, gy] == MineBlockType.Empty && blocks[gx, gy + 1] != MineBlockType.Empty && blocks[gx, gy - 1] == MineBlockType.Empty)
                {
                    OreType gOre = GetGeodeOreForDepth(gy * blockSize);
                    float gHp = 60f + gy * 3.8f;
                    SpawnGeodeAtCell(gx, gy, gOre, gHp, 6 + gy / 14, 1.25f, false);
                    vaultTile[gx, gy] = true; // Prevent double-spawning right next to it
                    geodesPlaced++;
                }
            }

            // 6. Instantiate & build all chunk meshes
            chunksX = Mathf.CeilToInt(gridWidth / (float)chunkSize);
            chunksY = Mathf.CeilToInt(gridDepth / (float)chunkSize);
            chunks = new MineChunk[chunksX, chunksY];

            chunksRoot = new GameObject("MineChunks");
            chunksRoot.transform.SetParent(transform, false);

            for (int cy = 0; cy < chunksY; cy++)
            {
                for (int cx = 0; cx < chunksX; cx++)
                {
                    MineChunk chunk = CreateChunkObject(cx, cy);
                    chunks[cx, cy] = chunk;
                    RebuildChunk(cx, cy);
                }
            }

            Random.state = prevState;
        }

        private void ClearExistingMine()
        {
            cullableUndergroundLights.Clear();
            if (chunksRoot != null)
            {
                Destroy(chunksRoot);
                chunksRoot = null;
            }
            if (specialsRoot != null)
            {
                Destroy(specialsRoot);
                specialsRoot = null;
            }
            specialsRoot = new GameObject("MineSpecials_GeodesAndVaults");
            specialsRoot.transform.SetParent(transform, false);

            // Clear stray pickups from previous mine layout
            var oldPickups = OrePickup.ActivePickups.ToArray();
            for (int i = 0; i < oldPickups.Length; i++)
            {
                if (oldPickups[i] != null) Destroy(oldPickups[i].gameObject);
            }
        }

        private MineBlockType ChooseBaseRockForDepth(int y, float depthMeters, int x, float ox, float oy)
        {
            float n = Mathf.PerlinNoise((x + ox) * 0.22f, (y + oy) * 0.22f);
            if (y <= 1) return MineBlockType.Topsoil;
            if (depthMeters < 10f) return n > 0.65f ? MineBlockType.ClayStone : MineBlockType.Dirt;
            if (depthMeters < 22f) return n > 0.42f ? MineBlockType.ClayStone : MineBlockType.Dirt;
            if (depthMeters < 52f) return n > 0.35f ? MineBlockType.MossRock : MineBlockType.ClayStone;
            if (depthMeters < 86f) return n > 0.30f ? MineBlockType.DeepSlate : MineBlockType.MossRock;
            return n > 0.28f ? MineBlockType.Obsidian : MineBlockType.DeepSlate;
        }

        private MineBlockType RollOreForDepth(int y, float depthMeters, int x, float ox, float oy)
        {
            if (y < 2) return MineBlockType.Empty;
            float n = Mathf.PerlinNoise((x + ox) * 0.31f, (y + oy) * 0.31f);
            float r = Random.value;

            if (depthMeters < 22f)
            {
                if (n > 0.66f && r < 0.72f) return MineBlockType.CopperOre;
                if (depthMeters > 9f && n > 0.72f && r < 0.45f) return MineBlockType.IronOre;
                if (depthMeters > 15f && r < 0.035f) return MineBlockType.AmethystOre;
            }
            else if (depthMeters < 52f)
            {
                if (n > 0.68f && r < 0.55f) return MineBlockType.IronOre;
                if (n > 0.65f && r < 0.48f) return MineBlockType.AmethystOre;
                if (depthMeters > 34f && r < 0.055f) return MineBlockType.GoldOre;
            }
            else if (depthMeters < 86f)
            {
                if (n > 0.66f && r < 0.55f) return MineBlockType.GoldOre;
                if (n > 0.68f && r < 0.44f) return MineBlockType.RubyOre;
                if (depthMeters > 70f && r < 0.055f) return MineBlockType.MythrilOre;
            }
            else
            {
                if (n > 0.65f && r < 0.55f) return MineBlockType.MythrilOre;
                if (n > 0.70f && r < 0.38f) return MineBlockType.RubyOre;
                if (depthMeters > 100f && r < 0.08f) return MineBlockType.CoreCrystalOre;
            }
            return MineBlockType.Empty;
        }

        private OreType GetGeodeOreForDepth(float depthMeters)
        {
            if (depthMeters < 24f) return OreType.Amethyst;
            if (depthMeters < 54f) return OreType.Gold;
            if (depthMeters < 88f) return OreType.Ruby;
            return OreType.Mythril;
        }

        private void CarvePocket(int cx, int cy, int halfW, int halfH)
        {
            for (int y = cy - halfH; y <= cy + halfH; y++)
            {
                for (int x = cx - halfW; x <= cx + halfW; x++)
                {
                    if (InBounds(x, y) && blocks[x, y] != MineBlockType.Bedrock)
                        SetBlockRaw(x, y, MineBlockType.Empty);
                }
            }
        }

        private void BuildTreasureVault(int cx, int cy, OreType geodeOre, EnemyArchetype guardianType, int guardianCount)
        {
            int halfW = 3;
            int halfH = 2;
            for (int y = cy - halfH - 1; y <= cy + halfH + 1; y++)
            {
                for (int x = cx - halfW - 1; x <= cx + halfW + 1; x++)
                {
                    if (!InBounds(x, y)) continue;
                    vaultTile[x, y] = true;
                    bool isBorder = (x == cx - halfW - 1 || x == cx + halfW + 1 || y == cy - halfH - 1 || y == cy + halfH + 1);
                    if (isBorder)
                        SetBlockRaw(x, y, MineBlockType.VaultBrick);
                    else
                        SetBlockRaw(x, y, MineBlockType.Empty);
                }
            }

            // Warm cozy vault torch light
            Vector3 center = CellToWorldCenter(cx, cy);
            CreateVaultLantern(center + new Vector3(0f, 0.9f, -1.2f), new Color(1.0f, 0.82f, 0.42f), 9.5f, 13f);

            // Centerpiece Giant Sliceable Crystal Geode!
            SpawnGeodeAtCell(cx, cy + 1, geodeOre, 85f + cy * 3.5f, 8 + cy / 10, 1.45f, false);

            // Spawn sleeping Vault Guardian(s) inside the chamber
            for (int i = 0; i < guardianCount; i++)
            {
                float xOff = (i == 0 ? -2.2f : 2.2f);
                SpawnVaultGuardian(guardianType, new Vector3(center.x + xOff, CellToWorldCenter(cx, cy + 1).y - 0.35f, 0f));
            }
        }

        private void BuildWaystoneStation(int cx, int cy, string name, int depthM)
        {
            // Carve a cozy 5x3 cavern outpost with timber frame, warm lantern, and Arcane Waystone!
            for (int y = cy - 1; y <= cy + 1; y++)
            {
                for (int x = cx - 2; x <= cx + 2; x++)
                {
                    if (!InBounds(x, y) || blocks[x, y] == MineBlockType.Bedrock) continue;
                    vaultTile[x, y] = true;
                    SetBlockRaw(x, y, MineBlockType.Empty);
                }
            }
            // Solid floor under the Waystone so player lands safely
            for (int x = cx - 2; x <= cx + 2; x++)
            {
                if (InBounds(x, cy + 2) && blocks[x, cy + 2] == MineBlockType.Empty)
                    SetBlockRaw(x, cy + 2, MineBlockType.VaultBrick);
            }

            Vector3 floorPos = CellToWorldCenter(cx, cy + 1) + Vector3.down * (blockSize * 0.5f);
            ArcaneWaystone ws = ArcaneWaystone.Spawn(floorPos, name, depthM, surfacePad: false, specialsRoot.transform);
            Light wl = ws.GetComponentInChildren<Light>(true);
            if (wl != null) cullableUndergroundLights.Add(wl);
        }

        private void DecorateNaturalCavernsWithProps()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mossCrystalMat = new Material(lit);
            mossCrystalMat.color = new Color(0.28f, 0.94f, 0.72f);
            if (mossCrystalMat.HasProperty("_EmissionColor"))
            {
                mossCrystalMat.EnableKeyword("_EMISSION");
                mossCrystalMat.SetColor("_EmissionColor", new Color(0.20f, 0.85f, 0.65f) * 1.1f);
            }

            Material obsidianCrystalMat = new Material(lit);
            obsidianCrystalMat.color = new Color(0.84f, 0.34f, 1.0f);
            if (obsidianCrystalMat.HasProperty("_EmissionColor"))
            {
                obsidianCrystalMat.EnableKeyword("_EMISSION");
                obsidianCrystalMat.SetColor("_EmissionColor", new Color(0.75f, 0.22f, 1.0f) * 1.25f);
            }

            int props = 0;
            for (int y = 6; y < gridDepth - 6 && props < 24; y += 3)
            {
                for (int x = 3; x < gridWidth - 3 && props < 24; x += 4)
                {
                    if (vaultTile[x, y]) continue;
                    // Hanging stalactite / glowing cave crystal on ceiling of hollow caverns (placed behind at Z = +0.72!)
                    if (blocks[x, y] == MineBlockType.Empty && blocks[x, y - 1] != MineBlockType.Empty)
                    {
                        float depthM = y * blockSize;
                        GameObject spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        spire.name = "CaveCrystalSpire";
                        spire.transform.SetParent(specialsRoot.transform, false);
                        Vector3 pos = CellToWorldCenter(x, y);
                        spire.transform.position = new Vector3(pos.x, pos.y + blockSize * 0.25f, 0.78f);
                        spire.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
                        spire.transform.localScale = new Vector3(0.24f, Random.Range(0.55f, 1.05f), 0.24f);
                        Destroy(spire.GetComponent<Collider>());
                        var mr = spire.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = depthM < 52f ? mossCrystalMat : obsidianCrystalMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        props++;
                    }
                }
            }
        }

        private void BuildAncientCoreChamber(int cx, int cy)
        {
            int halfW = 5;
            int halfH = 3;
            for (int y = cy - halfH - 1; y <= cy + halfH + 1; y++)
            {
                for (int x = cx - halfW - 1; x <= cx + halfW + 1; x++)
                {
                    if (!InBounds(x, y)) continue;
                    vaultTile[x, y] = true;
                    bool isBorder = (x == cx - halfW - 1 || x == cx + halfW + 1 || y == cy - halfH - 1 || y == cy + halfH + 1);
                    if (isBorder && blocks[x, y] != MineBlockType.Bedrock)
                        SetBlockRaw(x, y, MineBlockType.VaultBrick);
                    else if (!isBorder)
                        SetBlockRaw(x, y, MineBlockType.Empty);
                }
            }

            Vector3 center = CellToWorldCenter(cx, cy);
            CreateVaultLantern(center + new Vector3(0f, 1.5f, -1.6f), new Color(1.0f, 0.85f, 0.38f), 16f, 20f);
            SpawnGeodeAtCell(cx, cy + 1, OreType.CoreShard, 420f, 16, 2.0f, megaCore: true);
            SpawnVaultGuardian(EnemyArchetype.ShieldedHeavy, new Vector3(center.x - 4.2f, center.y - 1.2f, 0f));
            SpawnVaultGuardian(EnemyArchetype.Caster, new Vector3(center.x + 4.2f, center.y + 0.8f, 0f));
        }

        private void CreateVaultLantern(Vector3 pos, Color col, float intensity, float range)
        {
            GameObject lObj = new GameObject("VaultLantern");
            lObj.transform.SetParent(specialsRoot.transform, false);
            lObj.transform.position = pos;
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            cullableUndergroundLights.Add(l);
        }

        private void SpawnGeodeAtCell(int x, int y, OreType ore, float hp, int baseYield, float scale, bool megaCore)
        {
            Vector3 pos = CellToWorldCenter(x, y);
            GiantCrystalGeode g = GiantCrystalGeode.Spawn(pos, ore, hp, baseYield, scale, megaCore);
            g.transform.SetParent(specialsRoot.transform, true);
            Light gl = g.GetComponentInChildren<Light>(true);
            if (gl != null) cullableUndergroundLights.Add(gl);
        }

        private void SpawnVaultGuardian(EnemyArchetype type, Vector3 pos)
        {
            GameObject prefab = type == EnemyArchetype.Caster ? casterPrefab
                : (type == EnemyArchetype.ShieldedHeavy ? shieldedHeavyPrefab : strikerPrefab);
            if (prefab == null) return;

            GameObject enemyObj = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity, specialsRoot.transform);
            EnemyBaseAI ai = enemyObj.GetComponent<EnemyBaseAI>();
            if (ai != null)
            {
                // Keep vault guardians strictly dormant until the player breaches their vault!
                ai.detectionRange = 9.2f;
                ai.verticalDetectionLimit = 5.5f;
                ai.patrolRange = 2.4f;
            }
        }

        private void SetBlockRaw(int x, int y, MineBlockType type)
        {
            blocks[x, y] = type;
            BlockDefinition def = MiningCatalog.GetBlock(type);
            blockMaxHp[x, y] = def.maxHp;
            blockHp[x, y] = def.maxHp;
        }

        public bool InBounds(int x, int y) => x >= 0 && x < gridWidth && y >= 0 && y < gridDepth;

        public MineBlockType GetBlock(int x, int y) => InBounds(x, y) ? blocks[x, y] : MineBlockType.Empty;

        public bool IsSolid(int x, int y) => InBounds(x, y) && blocks[x, y] != MineBlockType.Empty;

        public Vector3 CellToWorldCenter(int x, int y)
        {
            return new Vector3(
                originX + (x + 0.5f) * blockSize,
                topY - (y + 0.5f) * blockSize,
                0f
            );
        }

        public Vector2Int WorldToCell(Vector3 worldPos)
        {
            int gx = Mathf.FloorToInt((worldPos.x - originX) / blockSize);
            int gy = Mathf.FloorToInt((topY - worldPos.y) / blockSize);
            return new Vector2Int(gx, gy);
        }

        /// <summary>
        /// Highlights the targeted block under the player's Pickaxe aim (gold if mineable, red if higher tier needed).
        /// </summary>
        public void SetHighlightedCell(Vector2Int cell, bool visible, bool canMine)
        {
            if (highlightCube == null) return;
            if (!visible || !InBounds(cell.x, cell.y) || blocks[cell.x, cell.y] == MineBlockType.Empty)
            {
                if (highlightCube.activeSelf) highlightCube.SetActive(false);
                lastHighlightCell = new Vector2Int(-1, -1);
                return;
            }

            if (!highlightCube.activeSelf) highlightCube.SetActive(true);
            if (cell != lastHighlightCell)
            {
                highlightCube.transform.position = CellToWorldCenter(cell.x, cell.y);
                lastHighlightCell = cell;
            }

            Color c = canMine
                ? new Color(1.0f, 0.92f, 0.32f, 0.24f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f))
                : new Color(1.0f, 0.22f, 0.18f, 0.32f);
            if (highlightMat.HasProperty("_BaseColor")) highlightMat.SetColor("_BaseColor", c);
        }

        public enum MineHitResult
        {
            Missed,
            TierTooLow,
            Damaged,
            Broken
        }

        /// <summary>
        /// Applies Pickaxe / Drill / Spell damage to a grid cell, spawning juicy chips, ores, and updating chunk mesh.
        /// </summary>
        public MineHitResult DamageBlock(int x, int y, float damage, int pickaxeTier, Vector3 hitDir, bool bypassTierCheck = false)
        {
            if (!InBounds(x, y)) return MineHitResult.Missed;
            MineBlockType type = blocks[x, y];
            if (type == MineBlockType.Empty) return MineHitResult.Missed;

            BlockDefinition def = MiningCatalog.GetBlock(type);
            if (def.indestructible)
                return MineHitResult.TierTooLow;

            if (!bypassTierCheck && pickaxeTier < def.minPickaxeTier)
            {
                Vector3 wp = CellToWorldCenter(x, y);
                MiningHUDAndShopUI.SpawnFloatingText(wp + Vector3.up * 0.5f, $"NEED TIER {def.minPickaxeTier} PICK!", new Color(1f, 0.38f, 0.28f));
                return MineHitResult.TierTooLow;
            }

            blockHp[x, y] -= damage;
            Vector3 center = CellToWorldCenter(x, y);
            bool isOre = MiningCatalog.IsOreBlock(type);

            if (blockHp[x, y] <= 0f)
            {
                blocks[x, y] = MineBlockType.Empty;
                blockHp[x, y] = 0f;
                MarkChunkAndNeighborsDirty(x, y);

                // Explosive physical 3D rock/earth rubble chunks + cozy dust cloud!
                BlockDebrisFX.SpawnBlockShatter(center, hitDir, def.topColor, def.sideColor, isOre);

                if (isOre && def.dropOre != OreType.None)
                {
                    AnimeBloodFX.SpawnCrystalShardBurst(center, hitDir.sqrMagnitude > 0.01f ? hitDir : Vector3.up, def.oreGlowColor, Color.white, 1.15f);
                    float fortuneChance = MiningProgressionManager.Instance != null ? MiningProgressionManager.Instance.ExtraOreChance : 0f;
                    int dropCount = Random.Range(def.minDrops, def.maxDrops + 1);
                    if (Random.value < fortuneChance) dropCount++;

                    for (int i = 0; i < dropCount; i++)
                    {
                        Vector3 pop = new Vector3(Random.Range(-3.5f, 3.5f), Random.Range(4.8f, 8.2f), 0f);
                        OrePickup.Spawn(def.dropOre, center + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.15f, 0.22f), 0f), pop);
                    }
                    AnimeVFXLibrary.SpawnImpactFlare(center + Vector3.back * 0.35f, def.oreGlowColor * 3.5f, def.oreGlowColor * 2f, 1.45f, 0.20f, false);
                    if (type == MineBlockType.AncientRelic && MiningProgressionManager.Instance != null)
                    {
                        int bonus = Mathf.RoundToInt(95 + (y * blockSize) * 4.5f);
                        MiningProgressionManager.Instance.AddBonusGold(bonus);
                        AnimeAudioManager.PlayGeodeJackpot();
                        MiningHUDAndShopUI.SpawnFloatingText(center + Vector3.up * 0.8f, $"RELIC FOUND! +${bonus}!", new Color(1f, 0.92f, 0.30f), 1.4f);
                    }
                }

                if (MiningProgressionManager.Instance != null)
                    MiningProgressionManager.Instance.RecordBlockMined();

                return MineHitResult.Broken;
            }
            else
            {
                // Mark chunk dirty so damaged block visually darkens/cracks!
                MarkChunkDirty(x, y);
                BlockDebrisFX.SpawnBlockChip(center, hitDir, def.sideColor, def.topColor);
                if (isOre)
                    AnimeBloodFX.SpawnCrystalShardBurst(center, -hitDir, def.oreGlowColor, Color.white * 0.9f, 0.55f);
                return MineHitResult.Damaged;
            }
        }

        /// <summary>
        /// Cleave slices straight through normal blocks (except Bedrock), vaporizing & ruining any ores inside (ZERO ore drops!).
        /// Creates a fun strategic choice: Cleave for fast emergency tunneling vs. Pickaxe for collecting ore!
        /// </summary>
        public int CleaveBlocksAlongLine(Vector3 startWorld, Vector3 endWorld, float slashHalfThickness)
        {
            Vector3 delta = endWorld - startWorld;
            delta.z = 0f;
            float len = delta.magnitude;
            if (len < 0.2f) return 0;

            Vector3 dir = delta / len;
            int steps = Mathf.Max(2, Mathf.CeilToInt(len / 0.45f));
            var hitCells = new HashSet<Vector2Int>();

            for (int i = 0; i <= steps; i++)
            {
                Vector3 sample = startWorld + dir * (len * (i / (float)steps));
                Vector2Int c = WorldToCell(sample);
                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int gx = c.x + ox;
                        int gy = c.y + oy;
                        if (!InBounds(gx, gy) || blocks[gx, gy] == MineBlockType.Empty) continue;
                        Vector3 cellCenter = CellToWorldCenter(gx, gy);
                        // Distance from cell center to line segment
                        float proj = Mathf.Clamp(Vector3.Dot(cellCenter - startWorld, dir), 0f, len);
                        Vector3 closest = startWorld + dir * proj;
                        float dist2D = Vector2.Distance(new Vector2(cellCenter.x, cellCenter.y), new Vector2(closest.x, closest.y));
                        if (dist2D <= blockSize * 0.52f + slashHalfThickness)
                            hitCells.Add(new Vector2Int(gx, gy));
                    }
                }
            }

            int destroyed = 0;
            int ruinedOres = 0;
            Vector3 lastRuinedOrePos = Vector3.zero;

            foreach (Vector2Int cell in hitCells)
            {
                MineBlockType type = blocks[cell.x, cell.y];
                BlockDefinition def = MiningCatalog.GetBlock(type);
                if (def.indestructible) continue;

                bool wasOre = MiningCatalog.IsOreBlock(type);
                blocks[cell.x, cell.y] = MineBlockType.Empty;
                blockHp[cell.x, cell.y] = 0f;
                MarkChunkAndNeighborsDirty(cell.x, cell.y);
                destroyed++;

                Vector3 center = CellToWorldCenter(cell.x, cell.y);
                if (wasOre)
                {
                    ruinedOres++;
                    lastRuinedOrePos = center;
                }

                // Scorched charred rubble chunks (capped so big Cleaves stay silky smooth!)
                if (destroyed <= 10)
                    BlockDebrisFX.SpawnBlockShatter(center, dir, new Color(0.24f, 0.16f, 0.14f), def.sideColor * 0.55f, isOre: false);
            }

            if (ruinedOres > 0)
                MiningHUDAndShopUI.SpawnFloatingText(lastRuinedOrePos + Vector3.up * 0.6f, $"CLEAVE RUINED {ruinedOres} ORE!", new Color(1f, 0.45f, 0.18f), 1.25f);

            return destroyed;
        }

        /// <summary>
        /// Blasts a circular cluster of blocks (Seismic Pickaxe Strike or Meteor Drill impact!).
        /// Returns count of blocks broken.
        /// </summary>
        public int DamageBlocksInRadius(Vector3 worldCenter, float radius, float damage, int pickaxeTier)
        {
            int brokenCount = 0;
            Vector2Int minC = WorldToCell(worldCenter + new Vector3(-radius, radius, 0f));
            Vector2Int maxC = WorldToCell(worldCenter + new Vector3(radius, -radius, 0f));

            for (int y = minC.y; y <= maxC.y; y++)
            {
                for (int x = minC.x; x <= maxC.x; x++)
                {
                    if (!InBounds(x, y) || blocks[x, y] == MineBlockType.Empty) continue;
                    Vector3 cellPos = CellToWorldCenter(x, y);
                    Vector3 delta = cellPos - worldCenter;
                    delta.z = 0f;
                    if (delta.magnitude <= radius + blockSize * 0.35f)
                    {
                        if (DamageBlock(x, y, damage, pickaxeTier, delta.normalized) == MineHitResult.Broken)
                            brokenCount++;
                    }
                }
            }
            return brokenCount;
        }

        /// <summary>
        /// Meteor Drill Slam: punches cleanly straight downward through N layers beneath the player!
        /// </summary>
        public int DrillDownwardColumns(Vector3 impactPoint, int layersDeep, int pickaxeTier, float drillDamage)
        {
            Vector2Int startCell = WorldToCell(impactPoint + Vector3.down * 0.45f);
            int broken = 0;

            for (int dy = 0; dy < layersDeep; dy++)
            {
                int cy = startCell.y + dy;
                bool layerStopped = true;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = startCell.x + dx;
                    if (!InBounds(cx, cy)) continue;
                    // Center column gets full drill power, side columns get 65%
                    float dmg = dx == 0 ? drillDamage : drillDamage * 0.65f;
                    MineHitResult res = DamageBlock(cx, cy, dmg, pickaxeTier, Vector3.down);
                    if (res == MineHitResult.Broken)
                    {
                        broken++;
                        layerStopped = false;
                    }
                    else if (blocks[cx, cy] == MineBlockType.Empty)
                    {
                        layerStopped = false;
                    }
                }
                if (layerStopped && dy > 0) break;
            }
            return broken;
        }

        private MineChunk CreateChunkObject(int cx, int cy)
        {
            GameObject go = new GameObject($"MineChunk_{cx}_{cy}");
            go.transform.SetParent(chunksRoot.transform, false);
            go.layer = groundLayer;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { blockToonMat, oreGlowMat };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.cookingOptions = MeshColliderCookingOptions.None;

            return new MineChunk
            {
                go = go,
                mf = mf,
                mr = mr,
                mc = mc,
                renderMesh = new Mesh { name = $"MineChunkMesh_{cx}_{cy}" },
                colliderMesh = new Mesh { name = $"MineChunkCol_{cx}_{cy}" },
                dirty = true
            };
        }

        private void MarkChunkDirty(int gx, int gy)
        {
            int cx = gx / chunkSize;
            int cy = gy / chunkSize;
            if (cx >= 0 && cx < chunksX && cy >= 0 && cy < chunksY && chunks[cx, cy] != null)
                chunks[cx, cy].dirty = true;
        }

        private void MarkChunkAndNeighborsDirty(int gx, int gy)
        {
            MarkChunkDirty(gx, gy);
            if (gx > 0) MarkChunkDirty(gx - 1, gy);
            if (gx < gridWidth - 1) MarkChunkDirty(gx + 1, gy);
            if (gy > 0) MarkChunkDirty(gx, gy - 1);
            if (gy < gridDepth - 1) MarkChunkDirty(gx, gy + 1);
        }

        private void RebuildDirtyChunks()
        {
            if (chunks == null) return;
            for (int cy = 0; cy < chunksY; cy++)
            {
                for (int cx = 0; cx < chunksX; cx++)
                {
                    if (chunks[cx, cy] != null && chunks[cx, cy].dirty)
                        RebuildChunk(cx, cy);
                }
            }
        }

        private readonly List<Vector3> tmpVerts = new List<Vector3>(2048);
        private readonly List<Vector3> tmpNorms = new List<Vector3>(2048);
        private readonly List<Color> tmpCols = new List<Color>(2048);
        private readonly List<int> tmpTris0 = new List<int>(3072);
        private readonly List<int> tmpTris1 = new List<int>(1024);
        private readonly List<Vector3> tmpColVerts = new List<Vector3>(1024);
        private readonly List<int> tmpColTris = new List<int>(1536);

        private void RebuildChunk(int cx, int cy)
        {
            MineChunk chunk = chunks[cx, cy];
            chunk.dirty = false;

            tmpVerts.Clear();
            tmpNorms.Clear();
            tmpCols.Clear();
            tmpTris0.Clear();
            tmpTris1.Clear();
            tmpColVerts.Clear();
            tmpColTris.Clear();

            int startX = cx * chunkSize;
            int endX = Mathf.Min(gridWidth, startX + chunkSize);
            int startY = cy * chunkSize;
            int endY = Mathf.Min(gridDepth, startY + chunkSize);

            float half = blockSize * 0.5f;
            float zFront = -0.96f;
            float zBack = 1.02f;
            float zCavernWall = 1.06f;

            for (int y = startY; y < endY; y++)
            {
                float depthM = (y + 0.5f) * blockSize;
                Color bgWallCol = GetCavernBackwallColor(depthM, y);

                for (int x = startX; x < endX; x++)
                {
                    Vector3 center = CellToWorldCenter(x, y);
                    MineBlockType type = blocks[x, y];

                    // Subtle deterministic color jitter per cell so rock walls feel handcrafted!
                    float jitter = (((x * 73856093) ^ (y * 19349663)) & 31) / 31f;
                    float shade = Mathf.Lerp(0.92f, 1.08f, jitter);

                    if (type == MineBlockType.Empty)
                    {
                        // Draw dark recessed cavern backwall behind dug tunnels & inside the shaft mouth so sky never peeks through!
                        Color wc = vaultTile[x, y]
                            ? new Color(0.28f, 0.24f, 0.19f) * shade
                            : bgWallCol * shade;
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y - half, zCavernWall),
                            new Vector3(center.x - half, center.y + half, zCavernWall),
                            new Vector3(center.x + half, center.y + half, zCavernWall),
                            new Vector3(center.x + half, center.y - half, zCavernWall),
                            Vector3.back, wc);
                        continue;
                    }

                    BlockDefinition def = MiningCatalog.GetBlock(type);
                    float hpFrac = blockMaxHp[x, y] > 0.01f ? Mathf.Clamp01(blockHp[x, y] / blockMaxHp[x, y]) : 1f;
                    float damageDarken = Mathf.Lerp(0.55f, 1.0f, hpFrac);

                    Color frontCol = def.sideColor * shade * damageDarken;
                    Color topCol = def.topColor * shade * damageDarken;
                    Color edgeCol = def.sideColor * 0.84f * shade * damageDarken;

                    // Encode soil-vs-stone hand-painted texture blend in vertex color alpha!
                    float stoneBlend = (type == MineBlockType.Topsoil || type == MineBlockType.Dirt || type == MineBlockType.CopperOre) ? 0.12f
                        : ((type == MineBlockType.ClayStone || type == MineBlockType.MossRock || type == MineBlockType.IronOre) ? 0.62f : 1.0f);
                    frontCol.a = stoneBlend;
                    topCol.a = stoneBlend;
                    edgeCol.a = stoneBlend;

                    // Sculpted 3D faceted low-poly rock/earth relief (organic angled bevels & real normals so blocks look handcrafted, not flat tiles!)
                    EmitSculptedBlockFront(center, half, zFront, frontCol, topCol, x, y, type, shade);

                    // Natural hanging green turf overhang lip on top row of the surface cross-section!
                    if (y == 0)
                    {
                        Color turfCol = new Color(0.28f, 0.68f, 0.18f) * shade;
                        float drip = 0.24f + jitter * 0.22f;
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y + half - drip, zFront - 0.14f),
                            new Vector3(center.x - half, center.y + half + 0.02f, zFront - 0.14f),
                            new Vector3(center.x + half, center.y + half + 0.02f, zFront - 0.14f),
                            new Vector3(center.x + half, center.y + half - drip * 0.82f, zFront - 0.14f),
                            Vector3.back, turfCol);
                    }
                    // Cozy mossy lip on exposed underground MossRock ceilings/floors!
                    else if (type == MineBlockType.MossRock && !IsSolid(x, y - 1))
                    {
                        Color mossCol = new Color(0.24f, 0.64f, 0.32f) * shade;
                        float drip = 0.18f + jitter * 0.18f;
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y + half - drip, zFront - 0.13f),
                            new Vector3(center.x - half, center.y + half + 0.01f, zFront - 0.13f),
                            new Vector3(center.x + half, center.y + half + 0.01f, zFront - 0.13f),
                            new Vector3(center.x + half, center.y + half - drip * 0.75f, zFront - 0.13f),
                            Vector3.back, mossCol);
                    }

                    // Top face (exposed if above is empty or top row)
                    if (y == 0 || !IsSolid(x, y - 1))
                    {
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y + half, zFront),
                            new Vector3(center.x - half, center.y + half, zBack),
                            new Vector3(center.x + half, center.y + half, zBack),
                            new Vector3(center.x + half, center.y + half, zFront),
                            Vector3.up, topCol);

                        AddColliderQuad(
                            new Vector3(center.x - half, center.y + half, -1.1f),
                            new Vector3(center.x - half, center.y + half, 1.1f),
                            new Vector3(center.x + half, center.y + half, 1.1f),
                            new Vector3(center.x + half, center.y + half, -1.1f));
                    }

                    // Bottom face
                    if (y < gridDepth - 1 && !IsSolid(x, y + 1))
                    {
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y - half, zBack),
                            new Vector3(center.x - half, center.y - half, zFront),
                            new Vector3(center.x + half, center.y - half, zFront),
                            new Vector3(center.x + half, center.y - half, zBack),
                            Vector3.down, edgeCol * 0.82f);

                        AddColliderQuad(
                            new Vector3(center.x - half, center.y - half, 1.1f),
                            new Vector3(center.x - half, center.y - half, -1.1f),
                            new Vector3(center.x + half, center.y - half, -1.1f),
                            new Vector3(center.x + half, center.y - half, 1.1f));
                    }

                    // Left face
                    if (x > 0 && !IsSolid(x - 1, y))
                    {
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x - half, center.y - half, zBack),
                            new Vector3(center.x - half, center.y + half, zBack),
                            new Vector3(center.x - half, center.y + half, zFront),
                            new Vector3(center.x - half, center.y - half, zFront),
                            Vector3.left, edgeCol);

                        AddColliderQuad(
                            new Vector3(center.x - half, center.y - half, 1.1f),
                            new Vector3(center.x - half, center.y + half, 1.1f),
                            new Vector3(center.x - half, center.y + half, -1.1f),
                            new Vector3(center.x - half, center.y - half, -1.1f));
                    }

                    // Right face
                    if (x < gridWidth - 1 && !IsSolid(x + 1, y))
                    {
                        AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                            new Vector3(center.x + half, center.y - half, zFront),
                            new Vector3(center.x + half, center.y + half, zFront),
                            new Vector3(center.x + half, center.y + half, zBack),
                            new Vector3(center.x + half, center.y - half, zBack),
                            Vector3.right, edgeCol);

                        AddColliderQuad(
                            new Vector3(center.x + half, center.y - half, -1.1f),
                            new Vector3(center.x + half, center.y + half, -1.1f),
                            new Vector3(center.x + half, center.y + half, 1.1f),
                            new Vector3(center.x + half, center.y - half, 1.1f));
                    }

                    // Crisp visual fracture cracks on damaged blocks (SteamWorld Dig 2 tactile feedback!)
                    if (hpFrac < 0.96f)
                    {
                        EmitBlockCracks(center, zFront - 0.17f, 1f - hpFrac);
                    }

                    // Glowing protruding crystal nuggets on Ore blocks (Submesh 1!)
                    if (MiningCatalog.IsOreBlock(type))
                    {
                        EmitOreNuggets(center, zFront - 0.13f, def.oreGlowColor, x, y);
                    }
                    else if (type == MineBlockType.VaultBrick)
                    {
                        // Subtle golden rune trim bar on Ancient Vault stones
                        EmitRuneStrip(center, zFront - 0.13f, new Color(0.95f, 0.78f, 0.30f));
                    }
                }
            }

            chunk.renderMesh.Clear();
            chunk.renderMesh.subMeshCount = 2;
            chunk.renderMesh.SetVertices(tmpVerts);
            chunk.renderMesh.SetNormals(tmpNorms);
            chunk.renderMesh.SetColors(tmpCols);
            chunk.renderMesh.SetTriangles(tmpTris0, 0);
            chunk.renderMesh.SetTriangles(tmpTris1, 1);
            chunk.renderMesh.RecalculateBounds();
            chunk.mf.sharedMesh = chunk.renderMesh;

            chunk.colliderMesh.Clear();
            if (tmpColVerts.Count > 0)
            {
                chunk.colliderMesh.SetVertices(tmpColVerts);
                chunk.colliderMesh.SetTriangles(tmpColTris, 0);
                chunk.colliderMesh.RecalculateBounds();
                chunk.mc.sharedMesh = null;
                chunk.mc.sharedMesh = chunk.colliderMesh;
                chunk.mc.enabled = true;
            }
            else
            {
                chunk.mc.sharedMesh = null;
                chunk.mc.enabled = false;
            }
        }

        private void EmitOreNuggets(Vector3 center, float zFront, Color glowCol, int gx, int gy)
        {
            // 3 sparkling diamond-shaped crystal facets popping boldly out of every ore block!
            int h = (gx * 374761393) ^ (gy * 668265263);
            for (int i = 0; i < 3; i++)
            {
                float ox = (((h >> (i * 4)) & 15) / 15f - 0.5f) * (blockSize * 0.52f);
                float oy = (((h >> (i * 4 + 2)) & 15) / 15f - 0.5f) * (blockSize * 0.52f);
                float r = 0.22f + (i == 0 ? 0.08f : 0f);

                Vector3 c = new Vector3(center.x + ox, center.y + oy, zFront - 0.03f);
                Vector3 tip = new Vector3(c.x, c.y, zFront - 0.26f);
                Vector3 top = c + new Vector3(0f, r, 0f);
                Vector3 right = c + new Vector3(r * 0.85f, 0f, 0f);
                Vector3 bot = c + new Vector3(0f, -r, 0f);
                Vector3 left = c + new Vector3(-r * 0.85f, 0f, 0f);

                Color bright = Color.Lerp(glowCol, Color.white, 0.42f);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris1, tip, top, right, Vector3.back, bright);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris1, tip, right, bot, Vector3.back, glowCol);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris1, tip, bot, left, Vector3.back, glowCol * 0.82f);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris1, tip, left, top, Vector3.back, bright);
            }
        }

        private void EmitSculptedBlockFront(Vector3 center, float half, float zBase, Color frontCol, Color topCol, int gx, int gy, MineBlockType type, float shade)
        {
            // Seamless connected-strata front rock surface (SteamWorld Dig 2 style — NO repetitive waffle pyramid grid!):
            // Interior solid walls blend smoothly across cells with soft layered earth/stone strata,
            // while ONLY exposed cavern rims (adjacent to Empty air) get crisp rounded 3D rock edge bevels!
            bool openTop = gy > 0 && !IsSolid(gx, gy - 1);
            bool openBot = gy < gridDepth - 1 && !IsSolid(gx, gy + 1);
            bool openLeft = gx > 0 && !IsSolid(gx - 1, gy);
            bool openRight = gx < gridWidth - 1 && !IsSolid(gx + 1, gy);

            // Subtle smooth horizontal geological strata waves across the earth (natural layered soil/sediment!)
            float strataWave = Mathf.PerlinNoise(gx * 0.16f + 13.7f, gy * 0.42f + 7.1f);
            float strataShade = Mathf.Lerp(0.90f, 1.10f, strataWave);
            Color baseWallCol = frontCol * strataShade;

            // Only pull corners inward along EXPOSED cavern edges so solid underground earth forms one cohesive natural wall!
            float bevelInset = half * 0.22f;
            float zSurface = zBase - 0.08f;

            float xL = center.x - half;
            float xR = center.x + half;
            float yB = center.y - half;
            float yT = center.y + half;

            float ixL = openLeft ? xL + bevelInset : xL;
            float ixR = openRight ? xR - bevelInset : xR;
            float iyB = openBot ? yB + bevelInset : yB;
            float iyT = openTop ? yT - bevelInset : yT;

            Vector3 iBL = new Vector3(ixL, iyB, zSurface);
            Vector3 iTL = new Vector3(ixL, iyT, zSurface);
            Vector3 iTR = new Vector3(ixR, iyT, zSurface);
            Vector3 iBR = new Vector3(ixR, iyB, zSurface);

            // Main smooth natural rock/soil face
            AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0, iBL, iTL, iTR, iBR, Vector3.back, baseWallCol);

            // Crisp angled 3D edge bevels ONLY along exposed cavern walls/ceilings/floors!
            if (openTop)
            {
                Color topRim = Color.Lerp(baseWallCol, topCol, 0.65f) * 1.12f;
                AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                    iTL, new Vector3(xL, yT, zBase), new Vector3(xR, yT, zBase), iTR,
                    new Vector3(0f, 0.55f, -0.83f), topRim);
            }
            if (openBot)
            {
                AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                    new Vector3(xL, yB, zBase), iBL, iBR, new Vector3(xR, yB, zBase),
                    new Vector3(0f, -0.55f, -0.83f), baseWallCol * 0.72f);
            }
            if (openLeft)
            {
                AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                    new Vector3(xL, yB, zBase), new Vector3(xL, yT, zBase), iTL, iBL,
                    new Vector3(-0.55f, 0f, -0.83f), baseWallCol * 0.88f);
            }
            if (openRight)
            {
                AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                    iBR, iTR, new Vector3(xR, yT, zBase), new Vector3(xR, yB, zBase),
                    new Vector3(0.55f, 0f, -0.83f), baseWallCol * 0.80f);
            }

            // Scattered organic stone pebbles & medieval soil speckles (breaks up monotony naturally!)
            int h = (gx * 73856093) ^ (gy * 19349663) ^ 0x5f3759df;
            if (((h >> 12) & 3) == 0 && type != MineBlockType.VaultBrick && type != MineBlockType.Bedrock)
            {
                float px = (((h >> 14) & 7) / 7f - 0.5f) * (half * 1.1f);
                float py = (((h >> 17) & 7) / 7f - 0.5f) * (half * 1.1f);
                float pr = 0.13f + (((h >> 20) & 3) / 3f) * 0.11f;
                Vector3 pc = new Vector3(center.x + px, center.y + py, zSurface - 0.01f);
                Vector3 pTip = new Vector3(pc.x, pc.y, zSurface - 0.08f);
                Color pebCol = Color.Lerp(baseWallCol, new Color(0.50f, 0.46f, 0.42f), 0.48f) * shade;

                Vector3 pT = pc + new Vector3(0f, pr, 0f);
                Vector3 pR = pc + new Vector3(pr * 1.2f, 0f, 0f);
                Vector3 pB = pc + new Vector3(0f, -pr * 0.85f, 0f);
                Vector3 pL = pc + new Vector3(-pr * 1.15f, 0f, 0f);

                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris0, pTip, pT, pR, new Vector3(0.35f, 0.45f, -0.82f), pebCol * 1.12f);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris0, pTip, pR, pB, new Vector3(0.4f, -0.4f, -0.82f), pebCol * 0.85f);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris0, pTip, pB, pL, new Vector3(-0.4f, -0.4f, -0.82f), pebCol * 0.78f);
                AddTri(tmpVerts, tmpNorms, tmpCols, tmpTris0, pTip, pL, pT, new Vector3(-0.35f, 0.45f, -0.82f), pebCol * 1.04f);
            }
        }

        private void EmitBlockCracks(Vector3 center, float z, float dmg01)
        {
            Color crackCol = new Color(0.06f, 0.04f, 0.05f);
            float w = 0.045f + dmg01 * 0.03f;
            float span = blockSize * (0.28f + dmg01 * 0.16f);

            // Stage 1: Diagonal fracture line
            AddCrackBar(center + new Vector3(-span, span * 0.65f, z), center + new Vector3(span * 0.75f, -span * 0.85f, z), w, crackCol);

            // Stage 2: Cross fracture line (>35% damaged)
            if (dmg01 > 0.35f)
                AddCrackBar(center + new Vector3(span * 0.85f, span * 0.55f, z), center + new Vector3(-span * 0.75f, -span * 0.65f, z), w, crackCol);

            // Stage 3: Deep shatter splinter (>68% damaged)
            if (dmg01 > 0.68f)
                AddCrackBar(center + new Vector3(-span * 0.9f, -span * 0.1f, z), center + new Vector3(span * 0.9f, span * 0.15f, z), w * 0.9f, crackCol);
        }

        private void AddCrackBar(Vector3 p0, Vector3 p1, float halfThick, Color col)
        {
            Vector3 d = (p1 - p0);
            d.z = 0f;
            Vector3 perp = new Vector3(-d.y, d.x, 0f).normalized * halfThick;
            AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris0,
                p0 - perp, p0 + perp, p1 + perp, p1 - perp,
                Vector3.back, col);
        }

        private void EmitRuneStrip(Vector3 center, float zFront, Color gold)
        {
            float w = blockSize * 0.36f;
            float h = 0.055f;
            float z = zFront - 0.015f;
            AddQuad(tmpVerts, tmpNorms, tmpCols, tmpTris1,
                new Vector3(center.x - w, center.y - h, z),
                new Vector3(center.x - w, center.y + h, z),
                new Vector3(center.x + w, center.y + h, z),
                new Vector3(center.x + w, center.y - h, z),
                Vector3.back, gold);
        }

        private Color GetCavernBackwallColor(float depthMeters, int y)
        {
            if (depthMeters < 22f) return new Color(0.24f, 0.17f, 0.13f);
            if (depthMeters < 52f) return new Color(0.14f, 0.22f, 0.21f);
            if (depthMeters < 86f) return new Color(0.14f, 0.11f, 0.21f);
            return new Color(0.20f, 0.10f, 0.24f);
        }

        private static void AddQuad(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color col)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(normal); norms.Add(normal); norms.Add(normal); norms.Add(normal);
            cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static void AddTri(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color col)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(normal); norms.Add(normal); norms.Add(normal);
            cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private void AddColliderQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = tmpColVerts.Count;
            tmpColVerts.Add(a); tmpColVerts.Add(b); tmpColVerts.Add(c); tmpColVerts.Add(d);
            tmpColTris.Add(idx); tmpColTris.Add(idx + 1); tmpColTris.Add(idx + 2);
            tmpColTris.Add(idx); tmpColTris.Add(idx + 2); tmpColTris.Add(idx + 3);
        }
    }
}
