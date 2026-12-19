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

            Material stoneMat = MakeToonMat(new Color(0.56f, 0.53f, 0.48f));
            Material woodMat = MakeToonMat(new Color(0.45f, 0.27f, 0.14f));
            Material darkIronMat = MakeToonMat(new Color(0.22f, 0.23f, 0.28f));
            Material goldMat = MakeEmissiveMat(new Color(1.0f, 0.82f, 0.22f), new Color(1.6f, 1.1f, 0.2f));
            Material emberMat = MakeEmissiveMat(new Color(1.0f, 0.45f, 0.12f), new Color(3.2f, 1.1f, 0.2f));
            Material cyanCrystalMat = MakeEmissiveMat(new Color(0.30f, 0.95f, 1.0f), new Color(0.6f, 2.4f, 2.8f));

            // 1. AUTO-SELL ORE CRUSHER PAD (X = -2.8, Y = 0)
            GameObject sellRoot = new GameObject("AutoSellCrusherPad");
            sellRoot.transform.SetParent(root.transform, false);
            sellRoot.transform.position = sellPadPos;

            MakePart(sellRoot.transform, PrimitiveType.Cube, "BaseSlab", new Vector3(0f, 0.08f, 0.1f), new Vector3(3.1f, 0.18f, 2.8f), stoneMat);
            MakePart(sellRoot.transform, PrimitiveType.Cube, "GoldRunePlate", new Vector3(0f, 0.19f, 0.1f), new Vector3(2.4f, 0.06f, 2.2f), goldMat);
            MakePart(sellRoot.transform, PrimitiveType.Cube, "BackHopperPedestal", new Vector3(0f, 0.65f, 1.05f), new Vector3(1.1f, 1.2f, 0.85f), darkIronMat);

            GameObject crystal = MakePart(sellRoot.transform, PrimitiveType.Cube, "HopperCrystal", new Vector3(0f, 1.45f, 0.9f), new Vector3(0.55f, 0.55f, 0.55f), goldMat);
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

            // 2. UPGRADE FORGE & ANVIL (X = -8.5, Y = 0)
            GameObject forgeRoot = new GameObject("UpgradeForgeStation");
            forgeRoot.transform.SetParent(root.transform, false);
            forgeRoot.transform.position = forgePos;

            MakePart(forgeRoot.transform, PrimitiveType.Cube, "ForgeFloor", new Vector3(0f, 0.08f, 0.8f), new Vector3(4.2f, 0.18f, 3.2f), stoneMat);
            // Hearth & Glowing Coal Brazier in background (Z = +1.55 so player runs cleanly in front!)
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "HearthBody", new Vector3(-0.6f, 1.1f, 1.6f), new Vector3(1.9f, 2.2f, 1.3f), stoneMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "Chimney", new Vector3(-0.6f, 2.85f, 1.75f), new Vector3(1.05f, 1.6f, 0.95f), stoneMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "GlowingCoals", new Vector3(-0.6f, 0.95f, 1.12f), new Vector3(1.15f, 0.55f, 0.48f), emberMat);
            // Chunky Blacksmith Anvil!
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "AnvilBase", new Vector3(0.95f, 0.42f, 1.25f), new Vector3(0.85f, 0.72f, 0.65f), darkIronMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "AnvilTop", new Vector3(0.95f, 0.88f, 1.25f), new Vector3(1.35f, 0.28f, 0.72f), darkIronMat);
            // Wooden Awning Roof
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "PostLeft", new Vector3(-1.85f, 1.5f, 1.55f), new Vector3(0.22f, 3.0f, 0.22f), woodMat);
            MakePart(forgeRoot.transform, PrimitiveType.Cube, "PostRight", new Vector3(1.85f, 1.5f, 1.55f), new Vector3(0.22f, 3.0f, 0.22f), woodMat);
            GameObject roof = MakePart(forgeRoot.transform, PrimitiveType.Cube, "ForgeRoof", new Vector3(0f, 3.05f, 1.35f), new Vector3(4.3f, 0.22f, 2.5f), woodMat);
            roof.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            GameObject fLightObj = new GameObject("ForgeLight");
            fLightObj.transform.SetParent(forgeRoot.transform, false);
            fLightObj.transform.localPosition = new Vector3(-0.4f, 1.5f, 0.5f);
            forgeLight = fLightObj.AddComponent<Light>();
            forgeLight.type = LightType.Point;
            forgeLight.color = new Color(1.0f, 0.55f, 0.18f);
            forgeLight.intensity = 6.5f;
            forgeLight.range = 10f;
            forgeLight.shadows = LightShadows.None;

            // 3. TIMBER MINE ENTRANCE HEADFRAME (framing shaft X = 0 .. 6)
            GameObject shaftRoot = new GameObject("MineEntranceHeadframe");
            shaftRoot.transform.SetParent(root.transform, false);
            shaftRoot.transform.position = shaftCenterPos;

            // Left & Right sturdy timber support towers (placed behind Z = +1.35 so player movement & camera stay 100% clear!)
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftPostL", new Vector3(-3.2f, 2.1f, 1.35f), new Vector3(0.38f, 4.3f, 0.38f), woodMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftPostR", new Vector3(3.2f, 2.1f, 1.35f), new Vector3(0.38f, 4.3f, 0.38f), woodMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftCrossBeam", new Vector3(0f, 4.1f, 1.35f), new Vector3(7.4f, 0.42f, 0.48f), woodMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftHeaderBanner", new Vector3(0f, 4.55f, 1.25f), new Vector3(4.4f, 0.55f, 0.22f), darkIronMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "ShaftCrystalBeacon", new Vector3(0f, 4.55f, 1.12f), new Vector3(0.45f, 0.45f, 0.25f), cyanCrystalMat);

            // Warm hanging mine lanterns on both posts
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "LanternL", new Vector3(-2.65f, 3.45f, 1.2f), new Vector3(0.32f, 0.42f, 0.32f), emberMat);
            MakePart(shaftRoot.transform, PrimitiveType.Cube, "LanternR", new Vector3(2.65f, 3.45f, 1.2f), new Vector3(0.32f, 0.42f, 0.32f), emberMat);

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
