using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Builds and drives the Surface Mining Hub right on the sunlit meadow beside the Mine Entrance:
    ///   1. Auto-Sell Ore Crusher Pad (X = -2.8): stepping on it triggers a rapid-fire gem-to-gold fountain!
    ///   2. Upgrade Forge & Anvil (X = -8.5): press [E] nearby (or [B] on the surface) to open the Upgrade Shop!
    ///   3. Timber Mine Entrance Headframe (X = 0..6): warm lantern-lit frame marking the shaft into the depths!
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class SurfaceMiningHub : MonoBehaviour
    {
        public static SurfaceMiningHub Instance { get; private set; }

        [Header("Surface Hub Positions (Z = 0)")]
        public Vector3 sellPadPos = new Vector3(-2.8f, 0f, 0f);
        public Vector3 forgePos = new Vector3(-8.5f, 0f, 0f);
        public Vector3 shaftCenterPos = new Vector3(3.0f, 0f, 0f);
        public float sellPadRadius = 2.15f;
        public float forgeInteractRadius = 3.2f;

        public Vector3 SellPadWorldPos => sellPadPos;
        public bool IsPlayerNearForge { get; private set; }
        public bool IsPlayerOnSellPad { get; private set; }

        private Transform playerTransform;
        private Karlson2DController playerController;
        private PlayerCombatHealth playerHealth;

        private Transform hopperCrystal;
        private Light sellPadLight;
        private Light forgeLight;
        private float sellTickTimer;
        private int cashoutStreak;
        private float cashoutResetTimer;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            BuildSurfaceHubStructures();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (playerTransform == null)
            {
                playerController = FindAnyObjectByType<Karlson2DController>();
                if (playerController != null)
                {
                    playerTransform = playerController.transform;
                    playerHealth = playerController.GetComponent<PlayerCombatHealth>();
                }
                return;
            }

            // Animate spinning crystal hopper & warm forge flicker
            if (hopperCrystal != null)
            {
                hopperCrystal.Rotate(0f, 110f * Time.deltaTime, 35f * Time.deltaTime, Space.Self);
                hopperCrystal.localPosition = new Vector3(0f, 1.45f + Mathf.Sin(Time.time * 3.5f) * 0.14f, 0.9f);
            }
            if (forgeLight != null)
                forgeLight.intensity = 6.5f + Mathf.Sin(Time.time * 11f) * 0.9f + Mathf.Sin(Time.time * 23f) * 0.4f;

            Vector3 p = playerTransform.position;
            float distSell = Vector2.Distance(new Vector2(p.x, p.y), new Vector2(sellPadPos.x, sellPadPos.y));
            float distForge = Vector2.Distance(new Vector2(p.x, p.y), new Vector2(forgePos.x, forgePos.y));

            IsPlayerOnSellPad = distSell <= sellPadRadius && Mathf.Abs(p.y - sellPadPos.y) <= 2.2f;
            IsPlayerNearForge = distForge <= forgeInteractRadius && Mathf.Abs(p.y - forgePos.y) <= 2.8f;

            // Surface auto-heal & fuel top-off when standing at Sell Pad or Forge!
            if (IsPlayerOnSellPad || IsPlayerNearForge)
            {
                if (playerHealth != null && playerHealth.CurrentHealth < playerHealth.maxHealth)
                    playerHealth.HealFull();
                if (playerController != null)
                    playerController.RefillFlightMana(0.35f * Time.deltaTime);
            }

            // Rapid-fire Auto-Sell Gem Fountain when standing on the Sell Pad!
            if (cashoutResetTimer > 0f)
            {
                cashoutResetTimer -= Time.deltaTime;
                if (cashoutResetTimer <= 0f) cashoutStreak = 0;
            }

            MiningProgressionManager prog = MiningProgressionManager.Instance;
            if (IsPlayerOnSellPad && prog != null && prog.HasOreInBackpack && !GamePauseMenu.IsPaused)
            {
                sellTickTimer -= Time.deltaTime;
                if (sellTickTimer <= 0f)
                {
                    sellTickTimer = 0.055f;
                    if (prog.TryPopNextOreForSell(out BackpackEntry sold))
                    {
                        cashoutStreak = Mathf.Min(18, cashoutStreak + 1);
                        cashoutResetTimer = 0.7f;

                        OreDefinition def = MiningCatalog.GetOre(sold.ore);
                        AnimeAudioManager.PlayCoinCashout(cashoutStreak);

                        Vector3 fxPos = sellPadPos + new Vector3(Random.Range(-0.7f, 0.7f), 1.15f, -0.3f);
                        AnimeVFXLibrary.SpawnImpactFlare(fxPos, new Color(5.5f, 4.2f, 0.8f, 1f), def.baseColor * 2.5f, 0.95f, 0.18f, false);
                        AnimeBloodFX.SpawnCrystalShardBurst(fxPos, Vector3.up, new Color(1f, 0.86f, 0.24f), def.baseColor, 0.55f);
                        MiningHUDAndShopUI.SpawnFloatingText(fxPos + Vector3.up * 0.4f, $"+${sold.value}", new Color(1f, 0.90f, 0.28f));

                        if (sellPadLight != null) sellPadLight.intensity = 12f;
                    }
                }
            }

            if (sellPadLight != null)
                sellPadLight.intensity = Mathf.Lerp(sellPadLight.intensity, 4.5f, Time.deltaTime * 6f);

            // [E] near Forge (or [B] anywhere on the surface!) toggles Upgrade Shop
            if (!GamePauseMenu.IsPaused && Keyboard.current != null)
            {
                bool onSurface = p.y >= -1.8f;
                if ((IsPlayerNearForge && Keyboard.current.eKey.wasPressedThisFrame)
                    || (onSurface && Keyboard.current.bKey.wasPressedThisFrame))
                {
                    MiningHUDAndShopUI.ToggleShop();
                }
            }
        }

        private void BuildSurfaceHubStructures()
        {
            if (transform.Find("SurfaceHubVisuals") != null) return;

            GameObject root = new GameObject("SurfaceHubVisuals");
            root.transform.SetParent(transform, false);

            Material cobbleMat = MakeToonMat(new Color(0.60f, 0.56f, 0.50f));
            Material stoneDarkMat = MakeToonMat(new Color(0.42f, 0.40f, 0.38f));
            Material plasterMat = MakeToonMat(new Color(0.92f, 0.87f, 0.76f));
            Material oakWoodMat = MakeToonMat(new Color(0.46f, 0.28f, 0.14f));
            Material darkTimberMat = MakeToonMat(new Color(0.30f, 0.18f, 0.10f));
            Material terracottaMat = MakeToonMat(new Color(0.78f, 0.34f, 0.18f));
            Material ironMat = MakeToonMat(new Color(0.22f, 0.23f, 0.28f));
            Material mountainRockMat = MakeToonMat(new Color(0.44f, 0.48f, 0.54f));
            Material snowPeakMat = MakeToonMat(new Color(0.95f, 0.97f, 1.0f));
            Material goldMat = MakeEmissiveMat(new Color(1.0f, 0.82f, 0.22f), new Color(1.6f, 1.1f, 0.2f));
            Material emberMat = MakeEmissiveMat(new Color(1.0f, 0.45f, 0.12f), new Color(3.2f, 1.1f, 0.2f));
            Material cyanCrystalMat = MakeEmissiveMat(new Color(0.30f, 0.95f, 1.0f), new Color(0.6f, 2.4f, 2.8f));

            // 1. COZY MEDIEVAL ORE CART & AUTO-SELL PAD (X = -2.8, Y = 0)
            GameObject sellRoot = new GameObject("AutoSellCrusherPad");
            sellRoot.transform.SetParent(root.transform, false);
            sellRoot.transform.position = sellPadPos;

            // Stepped cobblestone & timber trading pad
            MakePart(sellRoot.transform, PrimitiveType.Cube, "CobbleBase", new Vector3(0f, 0.08f, 0.15f), new Vector3(3.3f, 0.18f, 2.9f), cobbleMat);
            MakePart(sellRoot.transform, PrimitiveType.Cube, "GoldRunePlate", new Vector3(0f, 0.19f, 0.10f), new Vector3(2.35f, 0.05f, 2.1f), goldMat);
            // Medieval Wooden Ore Hopper Cart in back (Z = +1.15)
            MakePart(sellRoot.transform, PrimitiveType.Cube, "CartBox", new Vector3(0f, 0.62f, 1.18f), new Vector3(1.55f, 0.82f, 0.95f), oakWoodMat);
            MakePart(sellRoot.transform, PrimitiveType.Cube, "CartTrimL", new Vector3(-0.76f, 0.62f, 1.18f), new Vector3(0.08f, 0.86f, 1.0f), ironMat);
            MakePart(sellRoot.transform, PrimitiveType.Cube, "CartTrimR", new Vector3(0.76f, 0.62f, 1.18f), new Vector3(0.08f, 0.86f, 1.0f), ironMat);
            MakePart(sellRoot.transform, PrimitiveType.Cylinder, "CartWheelL", new Vector3(-0.52f, 0.24f, 0.72f), new Vector3(0.42f, 0.08f, 0.42f), darkTimberMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakePart(sellRoot.transform, PrimitiveType.Cylinder, "CartWheelR", new Vector3(0.52f, 0.24f, 0.72f), new Vector3(0.42f, 0.08f, 0.42f), darkTimberMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            GameObject crystal = MakePart(sellRoot.transform, PrimitiveType.Cube, "HopperCrystal", new Vector3(0f, 1.45f, 0.95f), new Vector3(0.52f, 0.52f, 0.52f), goldMat);
            crystal.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            hopperCrystal = crystal.transform;

            GameObject sellLightObj = new GameObject("SellPadLight");
            sellLightObj.transform.SetParent(sellRoot.transform, false);
            sellLightObj.transform.localPosition = new Vector3(0f, 1.6f, 0.3f);
            sellPadLight = sellLightObj.AddComponent<Light>();
            sellPadLight.type = LightType.Point;
            sellPadLight.color = new Color(1f, 0.86f, 0.35f);
            sellPadLight.intensity = 4.5f;
            sellPadLight.range = 8f;
            sellPadLight.shadows = LightShadows.None;

            // 2. COZY MEDIEVAL BLACKSMITH FORGE (X = -8.5, Y = 0) — Terracotta shingled roof, timber framing, chimney smoke & oak barrels!
            GameObject forgeRoot = new GameObject("UpgradeForgeStation");
            forgeRoot.transform.SetParent(root.transform, false);
            forgeRoot.transform.position = forgePos;

            MakePart(forgeRoot.transform, PrimitiveType.Cube, "ForgeCobbleDeck", new Vector3(0f, 0.08f, 0.95f), new Vector3(4.8f, 0.18f, 3.6f), cobbleMat);
            // Half-timbered plaster back workshop wall
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "WorkshopBackWall", new Vector3(0f, 1.45f, 2.35f), new Vector3(4.2f, 2.7f, 0.45f), plasterMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "TimberBeamMid", new Vector3(0f, 1.45f, 2.12f), new Vector3(4.28f, 0.18f, 0.12f), darkTimberMat);
            // Stone Blacksmith Furnace & Tapered Chimney
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "HearthBody", new Vector3(-0.95f, 1.05f, 1.68f), new Vector3(1.65f, 2.1f, 1.25f), stoneDarkMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "ChimneyShaft", new Vector3(-0.95f, 3.05f, 1.82f), new Vector3(0.95f, 2.15f, 0.92f), cobbleMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "ChimneyCap", new Vector3(-0.95f, 4.18f, 1.82f), new Vector3(1.18f, 0.22f, 1.12f), stoneDarkMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "GlowingCoals", new Vector3(-0.95f, 0.92f, 1.12f), new Vector3(1.05f, 0.55f, 0.35f), emberMat);
            // Gentle rising medieval chimney smoke!
            CreateChimneySmoke(forgeRoot.transform, new Vector3(-0.95f, 4.35f, 1.82f));

            // Blacksmith Anvil + Water Quench Barrel
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "AnvilBase", new Vector3(0.75f, 0.40f, 1.25f), new Vector3(0.78f, 0.65f, 0.62f), ironMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "AnvilHorn", new Vector3(0.75f, 0.84f, 1.25f), new Vector3(1.32f, 0.26f, 0.66f), ironMat);
            CreateOakBarrel(forgeRoot.transform, new Vector3(1.95f, 0.48f, 1.35f), oakWoodMat, ironMat);
            CreateOakBarrel(forgeRoot.transform, new Vector3(-2.15f, 0.48f, 1.35f), oakWoodMat, ironMat);

            // Sturdy Timber Posts & Peaked Terracotta Shingled Roof!
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "PostLeft", new Vector3(-2.05f, 1.55f, 1.15f), new Vector3(0.24f, 3.1f, 0.24f), darkTimberMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "PostRight", new Vector3(2.05f, 1.55f, 1.15f), new Vector3(0.24f, 3.1f, 0.24f), darkTimberMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "EaveBeam", new Vector3(0f, 2.98f, 1.15f), new Vector3(4.65f, 0.22f, 0.26f), darkTimberMat);

            GameObject roofFront = MakePart(forgeRoot.transform, PrimitiveType.Cube, "RoofSlopeFront", new Vector3(0f, 3.45f, 1.25f), new Vector3(4.95f, 0.22f, 2.1f), terracottaMat);
            roofFront.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            GameObject roofBack = MakePart(forgeRoot.transform, PrimitiveType.Cube, "RoofSlopeBack", new Vector3(0f, 3.45f, 2.45f), new Vector3(4.95f, 0.22f, 2.1f), terracottaMat);
            roofBack.transform.localRotation = Quaternion.Euler(-26f, 0f, 0f);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "RoofRidgeTimber", new Vector3(0f, 3.92f, 1.85f), new Vector3(5.15f, 0.24f, 0.26f), darkTimberMat);

            GameObject fLightObj = new GameObject("ForgeLight");
            fLightObj.transform.SetParent(forgeRoot.transform, false);
            fLightObj.transform.localPosition = new Vector3(-0.7f, 1.5f, 0.5f);
            forgeLight = fLightObj.AddComponent<Light>();
            forgeLight.type = LightType.Point;
            forgeLight.color = new Color(1.0f, 0.55f, 0.18f);
            forgeLight.intensity = 6.5f;
            forgeLight.range = 10f;
            forgeLight.shadows = LightShadows.None;

            // 3. COZY TIMBER MINE ENTRANCE HEADFRAME (X = 0 .. 6) with braced struts, crates & lanterns
            GameObject shaftRoot = new GameObject("MineEntranceHeadframe");
            shaftRoot.transform.SetParent(root.transform, false);
            shaftRoot.transform.position = shaftCenterPos;

            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftPostL", new Vector3(-3.2f, 2.1f, 1.35f), new Vector3(0.42f, 4.3f, 0.42f), darkTimberMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftPostR", new Vector3(3.2f, 2.1f, 1.35f), new Vector3(0.42f, 4.3f, 0.42f), darkTimberMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftCrossBeam", new Vector3(0f, 4.1f, 1.35f), new Vector3(7.6f, 0.44f, 0.50f), darkTimberMat);
            // Diagonal medieval timber knee-braces!
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "BraceL", new Vector3(-2.55f, 3.45f, 1.35f), new Vector3(1.25f, 0.22f, 0.24f), oakWoodMat).transform.localRotation = Quaternion.Euler(0f, 0f, 42f);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "BraceR", new Vector3(2.55f, 3.45f, 1.35f), new Vector3(1.25f, 0.22f, 0.24f), oakWoodMat).transform.localRotation = Quaternion.Euler(0f, 0f, -42f);
            // Terracotta rain awning over mine sign!
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftAwning", new Vector3(0f, 4.55f, 1.35f), new Vector3(7.8f, 0.20f, 1.15f), terracottaMat).transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftCrystalBeacon", new Vector3(0f, 4.12f, 1.05f), new Vector3(0.42f, 0.42f, 0.25f), cyanCrystalMat);

            MakePart(shaftRoot.transform, PrimitiveType.Cube, "LanternL", new Vector3(-2.65f, 3.25f, 1.2f), new Vector3(0.32f, 0.42f, 0.32f), emberMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "LanternR", new Vector3(2.65f, 3.25f, 1.2f), new Vector3(0.32f, 0.42f, 0.32f), emberMat);
            // Cozy mining barrels & supply crate beside entrance
            CreateOakBarrel(shaftRoot.transform, new Vector3(-3.85f, 0.48f, 1.55f), oakWoodMat, ironMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "SupplyCrate", new Vector3(3.85f, 0.44f, 1.65f), new Vector3(0.88f, 0.88f, 0.88f), oakWoodMat);

            GameObject shaftLightObj = new GameObject("ShaftEntranceLight");
            shaftLightObj.transform.SetParent(shaftRoot.transform, false);
            shaftLightObj.transform.localPosition = new Vector3(0f, 2.6f, 0.4f);
            Light sLight = shaftLightObj.AddComponent<Light>();
            sLight.type = LightType.Point;
            sLight.color = new Color(1.0f, 0.85f, 0.48f);
            sLight.intensity = 6.5f;
            sLight.range = 12f;
            sLight.shadows = LightShadows.None;

            // 4. SURFACE RETURN WAYSTONE right beside the Mine Entrance (X = +7.8, Y = 0)
            ArcaneWaystone.Spawn(new Vector3(7.8f, 0f, 0f), "Surface Hub", 0, surfacePad: true, root.transform);

            // 5. COZY MEDIEVAL VILLAGE FENCING & LAMPPOSTS along the sunny background road (Z = +2.6)
            BuildWoodenFenceRun(root.transform, new Vector3(-16.5f, 0f, 2.6f), 5, oakWoodMat, darkTimberMat);
            BuildWoodenFenceRun(root.transform, new Vector3(9.5f, 0f, 2.6f), 4, oakWoodMat, darkTimberMat);
            BuildMedievalLamppost(root.transform, new Vector3(-5.5f, 0f, 2.4f), darkTimberMat, emberMat);
            BuildMedievalLamppost(root.transform, new Vector3(10.8f, 0f, 2.4f), darkTimberMat, emberMat);

            // 6. DISTANT SNOW-CAPPED STYLIZED ALPINE PEAKS (classic cozy medieval vista!)
            BuildAlpinePeak(root.transform, new Vector3(-18f, -2f, 44f), 20f, 26f, mountainRockMat, snowPeakMat);
            BuildAlpinePeak(root.transform, new Vector3(6f, -2f, 50f), 24f, 32f, mountainRockMat, snowPeakMat);
            BuildAlpinePeak(root.transform, new Vector3(30f, -2f, 46f), 18f, 23f, mountainRockMat, snowPeakMat);
        }

        private static void CreateOakBarrel(Transform parent, Vector3 pos, Material woodMat, Material ironMat)
        {
            GameObject b = new GameObject("OakBarrel");
            b.transform.SetParent(parent, false);
            b.transform.localPosition = pos;
            MakePart(b.transform, PrimitiveType.Cylinder, "Body", Vector3.zero, new Vector3(0.68f, 0.48f, 0.68f), woodMat);
            MakePart(b.transform, PrimitiveType.Cylinder, "BandTop", new Vector3(0f, 0.24f, 0f), new Vector3(0.71f, 0.05f, 0.71f), ironMat);
            MakePart(b.transform, PrimitiveType.Cylinder, "BandBot", new Vector3(0f, -0.24f, 0f), new Vector3(0.71f, 0.05f, 0.71f), ironMat);
        }

        private static void BuildWoodenFenceRun(Transform parent, Vector3 startPos, int segments, Material railMat, Material postMat)
        {
            GameObject f = new GameObject("MedievalFence");
            f.transform.SetParent(parent, false);
            f.transform.localPosition = startPos;
            float segW = 1.6f;
            for (int i = 0; i <= segments; i++)
                MakePart(f.transform, PrimitiveType.Cube, $"Post_{i}", new Vector3(i * segW, 0.55f, 0f), new Vector3(0.16f, 1.1f, 0.16f), postMat);
            float totalW = segments * segW;
            MakePart(f.transform, PrimitiveType.Cube, "RailTop", new Vector3(totalW * 0.5f, 0.85f, 0f), new Vector3(totalW, 0.11f, 0.09f), railMat);
            MakePart(f.transform, PrimitiveType.Cube, "RailMid", new Vector3(totalW * 0.5f, 0.45f, 0f), new Vector3(totalW, 0.11f, 0.09f), railMat);
        }

        private static void BuildMedievalLamppost(Transform parent, Vector3 pos, Material woodMat, Material lanternMat)
        {
            GameObject lp = new GameObject("MedievalLamppost");
            lp.transform.SetParent(parent, false);
            lp.transform.localPosition = pos;
            MakePart(lp.transform, PrimitiveType.Cube, "Pole", new Vector3(0f, 1.75f, 0f), new Vector3(0.18f, 3.5f, 0.18f), woodMat);
            MakePart(lp.transform, PrimitiveType.Cube, "Arm", new Vector3(0.38f, 3.35f, 0f), new Vector3(0.85f, 0.14f, 0.14f), woodMat);
            MakePart(lp.transform, PrimitiveType.Cube, "Lantern", new Vector3(0.72f, 3.02f, 0f), new Vector3(0.28f, 0.38f, 0.28f), lanternMat);
        }

        private static void BuildAlpinePeak(Transform parent, Vector3 pos, float width, float height, Material rockMat, Material snowMat)
        {
            GameObject peak = new GameObject("AlpineMountainPeak");
            peak.transform.SetParent(parent, false);
            peak.transform.localPosition = pos;

            // Stylized 4-sided low-poly mountain pyramid + snow cap!
            GameObject baseCone = CreatePyramidMeshObject("MountainBase", width, height, rockMat);
            baseCone.transform.SetParent(peak.transform, false);

            GameObject snowCap = CreatePyramidMeshObject("SnowCap", width * 0.44f, height * 0.44f, snowMat);
            snowCap.transform.SetParent(peak.transform, false);
            snowCap.transform.localPosition = new Vector3(0f, height * 0.57f, -0.05f);
        }

        private static GameObject CreatePyramidMeshObject(string name, float width, float height, Material mat)
        {
            GameObject go = new GameObject(name);
            Mesh m = new Mesh { name = name };
            float hw = width * 0.5f;
            Vector3 apex = new Vector3(0f, height, 0f);
            Vector3 b0 = new Vector3(-hw, 0f, -hw * 0.6f);
            Vector3 b1 = new Vector3(hw, 0f, -hw * 0.6f);
            Vector3 b2 = new Vector3(hw * 0.8f, 0f, hw * 0.6f);
            Vector3 b3 = new Vector3(-hw * 0.8f, 0f, hw * 0.6f);

            m.vertices = new[]
            {
                apex, b0, b1,
                apex, b1, b2,
                apex, b2, b3,
                apex, b3, b0
            };
            m.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
            m.RecalculateNormals();
            m.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void CreateChimneySmoke(Transform parent, Vector3 localPos)
        {
            GameObject smokeObj = new GameObject("ForgeChimneySmoke");
            smokeObj.transform.SetParent(parent, false);
            smokeObj.transform.localPosition = localPos;

            ParticleSystem ps = smokeObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = new Color(0.92f, 0.90f, 0.88f, 0.42f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            var em = ps.emission;
            em.rateOverTime = 5.5f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.22f;
            smokeObj.transform.localRotation = Quaternion.Euler(-82f, 25f, 0f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 2.2f));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.90f, 0.88f, 0.85f), 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = g;

            var ren = ps.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("MagicGame/AnimeSoftParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material m = new Material(s);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.94f, 0.92f, 0.90f, 0.55f));
            ren.sharedMaterial = m;
            ren.sortingOrder = 10;

            ps.Play();
        }

        private static GameObject MakePart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        private static Material MakeToonMat(Color col)
        {
            Shader s = Shader.Find("MagicGame/StylizedLowPolyToon");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            return m;
        }

        private static Material MakeEmissiveMat(Color baseCol, Color emission)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            Material m = new Material(s);
            m.color = baseCol;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }
    }
}
