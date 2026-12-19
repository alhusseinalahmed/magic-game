using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// SteamWorld Dig 2-inspired Underground Fast-Travel Waystone (Pneumatube).
    /// - Underground Waystones (-24m, -54m, -86m) ignite when discovered and warp you [E] straight to the Surface Sell Pad!
    /// - The Surface Waystone beside the Mine Entrance warps you [E] straight back down to your deepest unlocked Waystone!
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class ArcaneWaystone : MonoBehaviour
    {
        public static readonly List<ArcaneWaystone> AllWaystones = new List<ArcaneWaystone>();

        public string stationName = "Mossy Caverns";
        public int depthMeters = 24;
        public bool isSurfaceReturnPad = false;
        public bool isUnlocked = false;
        public float interactRadius = 2.65f;

        public bool IsPlayerNearby { get; private set; }

        private Transform playerTransform;
        private Karlson2DController playerController;
        private MeshRenderer crystalRenderer;
        private Material crystalMat;
        private Light beaconLight;
        private float interactCooldown;
        private bool lastGlowActive;
        private bool glowInitialized;

        public static ArcaneWaystone Spawn(Vector3 worldPos, string name, int depthM, bool surfacePad, Transform parent)
        {
            GameObject go = new GameObject(surfacePad ? "SurfaceWaystone" : $"Waystone_{depthM}m");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);

            ArcaneWaystone ws = go.AddComponent<ArcaneWaystone>();
            ws.stationName = name;
            ws.depthMeters = depthM;
            ws.isSurfaceReturnPad = surfacePad;
            ws.isUnlocked = surfacePad;
            ws.BuildVisuals();
            return ws;
        }

        public static ArcaneWaystone GetDeepestUnlockedUnderground()
        {
            ArcaneWaystone deepest = null;
            for (int i = 0; i < AllWaystones.Count; i++)
            {
                ArcaneWaystone w = AllWaystones[i];
                if (w == null || w.isSurfaceReturnPad || !w.isUnlocked) continue;
                if (deepest == null || w.depthMeters > deepest.depthMeters)
                    deepest = w;
            }
            return deepest;
        }

        private void OnEnable()
        {
            AllWaystones.Add(this);
        }

        private void OnDisable()
        {
            AllWaystones.Remove(this);
        }

        private void OnDestroy()
        {
            if (crystalMat != null) Destroy(crystalMat);
        }

        private void BuildVisuals()
        {
            Shader toon = Shader.Find("MagicGame/StylizedLowPolyToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material stoneMat = new Material(toon);
            Color stoneCol = new Color(0.32f, 0.36f, 0.46f);
            stoneMat.color = stoneCol;
            if (stoneMat.HasProperty("_BaseColor")) stoneMat.SetColor("_BaseColor", stoneCol);

            // Pedestal arch placed cleanly at Z = +0.85 so player walks/stands right in front with zero collision snag!
            GameObject basePed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basePed.transform.SetParent(transform, false);
            basePed.transform.localPosition = new Vector3(0f, 0.25f, 0.85f);
            basePed.transform.localScale = new Vector3(1.85f, 0.45f, 0.9f);
            Destroy(basePed.GetComponent<Collider>());
            basePed.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.transform.SetParent(transform, false);
            pillar.transform.localPosition = new Vector3(0f, 1.35f, 0.92f);
            pillar.transform.localScale = new Vector3(0.55f, 2.0f, 0.48f);
            Destroy(pillar.GetComponent<Collider>());
            pillar.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

            // Floating glowing Warp Crystal!
            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crystal.name = "WaystoneCrystal";
            crystal.transform.SetParent(transform, false);
            crystal.transform.localPosition = new Vector3(0f, 2.15f, 0.72f);
            crystal.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            crystal.transform.localScale = new Vector3(0.55f, 0.85f, 0.55f);
            Destroy(crystal.GetComponent<Collider>());

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            crystalMat = new Material(lit);
            crystalRenderer = crystal.GetComponent<MeshRenderer>();
            crystalRenderer.sharedMaterial = crystalMat;
            crystalRenderer.shadowCastingMode = ShadowCastingMode.Off;

            GameObject lObj = new GameObject("WaystoneLight");
            lObj.transform.SetParent(transform, false);
            lObj.transform.localPosition = new Vector3(0f, 1.9f, -0.4f);
            beaconLight = lObj.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.range = 11f;
            beaconLight.shadows = LightShadows.None;

            RefreshGlowState();
        }

        private void RefreshGlowState()
        {
            bool active = isSurfaceReturnPad ? GetDeepestUnlockedUnderground() != null : isUnlocked;
            if (glowInitialized && active == lastGlowActive) return;
            glowInitialized = true;
            lastGlowActive = active;

            Color col = active ? new Color(0.24f, 0.95f, 1.0f) : new Color(0.40f, 0.44f, 0.55f);
            if (crystalMat != null)
            {
                crystalMat.color = col;
                if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", col);
                if (crystalMat.HasProperty("_EmissionColor"))
                {
                    crystalMat.EnableKeyword("_EMISSION");
                    crystalMat.SetColor("_EmissionColor", active ? col * 2.4f : col * 0.25f);
                }
            }
            if (beaconLight != null)
            {
                beaconLight.color = col;
                beaconLight.intensity = active ? 8.5f : 2.2f;
            }
        }

        private void Update()
        {
            if (interactCooldown > 0f) interactCooldown -= Time.unscaledDeltaTime;

            if (crystalRenderer != null)
            {
                crystalRenderer.transform.Rotate(0f, (isUnlocked ? 95f : 22f) * Time.deltaTime, 0f, Space.World);
                crystalRenderer.transform.localPosition = new Vector3(0f, 2.15f + Mathf.Sin(Time.time * 3.2f + depthMeters) * 0.14f, 0.72f);
            }

            if (isSurfaceReturnPad) RefreshGlowState();

            if (playerTransform == null)
            {
                playerController = FindAnyObjectByType<Karlson2DController>();
                if (playerController != null) playerTransform = playerController.transform;
                return;
            }

            float dist = Vector2.Distance(
                new Vector2(playerTransform.position.x, playerTransform.position.y + 0.8f),
                new Vector2(transform.position.x, transform.position.y + 1.0f));
            IsPlayerNearby = dist <= interactRadius;

            // Auto-discover underground waystone the moment you reach it!
            if (!isSurfaceReturnPad && !isUnlocked && dist <= interactRadius + 1.4f)
            {
                isUnlocked = true;
                RefreshGlowState();
                AnimeAudioManager.PlayUpgradePurchase();
                AnimeVFXLibrary.SpawnImpactFlare(transform.position + Vector3.up * 1.8f + Vector3.back * 0.5f,
                    new Color(1.5f, 5.5f, 6.5f, 1f), new Color(0.2f, 3.2f, 6.0f, 1f), 3.6f, 0.42f, true);
                if (CombatArenaManager.Instance != null)
                    CombatArenaManager.Instance.ShowBanner($"WAYSTONE UNLOCKED: {stationName.ToUpper()} (-{depthMeters}m)!", new Color(0.32f, 0.96f, 1f), 2.1f);
            }

            if (IsPlayerNearby && interactCooldown <= 0f && !GamePauseMenu.IsPaused && !MiningHUDAndShopUI.IsShopOpen
                && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                TriggerWarp();
            }
        }

        private void TriggerWarp()
        {
            Vector3 targetPos;
            string toast;

            if (isSurfaceReturnPad)
            {
                ArcaneWaystone dest = GetDeepestUnlockedUnderground();
                if (dest == null)
                {
                    MiningHUDAndShopUI.SpawnFloatingText(transform.position + Vector3.up * 2.4f, "DISCOVER AN UNDERGROUND WAYSTONE FIRST!", new Color(0.75f, 0.92f, 1f));
                    interactCooldown = 0.6f;
                    return;
                }
                targetPos = dest.transform.position + Vector3.up * 0.35f;
                toast = $"WARPED TO {dest.stationName.ToUpper()} (-{dest.depthMeters}m)!";
                dest.interactCooldown = 0.8f;
            }
            else
            {
                targetPos = SurfaceMiningHub.Instance != null
                    ? SurfaceMiningHub.Instance.SellPadWorldPos + Vector3.up * 0.35f
                    : new Vector3(-2.8f, 0.35f, 0f);
                toast = "WARPED TO SURFACE SELL PAD!";
            }

            interactCooldown = 0.8f;
            Vector3 oldPos = playerTransform.position;
            AnimeVFXLibrary.SpawnImpactFlare(oldPos + Vector3.up * 1f, new Color(1.5f, 5f, 6f, 1f), new Color(0.3f, 3.5f, 6f, 1f), 2.8f, 0.3f, true);

            playerTransform.position = targetPos;
            if (playerTransform.TryGetComponent<Rigidbody>(out var rb))
                rb.linearVelocity = Vector3.zero;
            if (playerController != null)
                playerController.RefillFlightMana(1f);

            AnimeVFXLibrary.SpawnImpactFlare(targetPos + Vector3.up * 1f, new Color(4.5f, 5.5f, 2f, 1f), new Color(0.3f, 4f, 6f, 1f), 3.2f, 0.35f, true);
            AnimeAudioManager.PlayUpgradePurchase();
            MiningHUDAndShopUI.SpawnFloatingText(targetPos + Vector3.up * 2.1f, toast, new Color(0.38f, 0.98f, 1f));
        }
    }
}
