using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Upgradeable 3D Pickaxe & Mining Tool on LMB!
    /// - Procedurally builds & attaches a stylized glowing 3D Pickaxe into the player's Right Hand bone,
    ///   evolving its silhouette & HDR glow across Tiers 1 -> 6.
    /// - Supports snappy 8-directional mouse-aimed digging, Giant Crystal Geode mining, Cave Vault Guardian
    ///   melee defense, automatic every-4th-swing Seismic Shockwave Finisher (Swing Lv 2+), and [T] Surface Recall!
    /// </summary>
    public class MiningToolController : MonoBehaviour
    {
        [Header("Mining Reach & Feel")]
        public float mineReach = 4.1f;
        public float guardianHitRange = 3.1f;
        public float swingArcFlashDuration = 0.16f;

        public float RecallCooldownRemaining => recallCooldownTimer;
        public bool IsSwinging => swingCooldown > 0.02f;
        public int SeismicComboCounter => seismicSwingCounter;

        private Karlson2DController controller;
        private AnimeCharacterJuice animeJuice;
        private SmoothCamera25D smoothCam;
        private Camera mainCam;

        private Transform pickaxeRoot;
        private MeshRenderer handleRend;
        private MeshRenderer headRend;
        private MeshRenderer crystalCoreRend;
        private TrailRenderer tipTrail;
        private Material handleMat;
        private Material headMat;
        private Material coreMat;
        private int currentVisualTier = 1;

        private float swingCooldown;
        private int seismicSwingCounter;
        private float recallCooldownTimer;
        private bool swingAlternateFlip;
        private Animator playerAnimator;

        // Smooth 3-Phase Procedural Right-Arm Mining Chop Rig (zero jank, zero wrong-hand mirror!)
        private Transform rightUpperArmBone;
        private Transform rightLowerArmBone;
        private Transform rightHandBone;
        private Transform upperChestBone;
        private float chopAnimElapsed = 99f;
        private float chopAnimDuration = 0.28f;
        private float chopBlendWeight;
        private float chopAimPitchDeg;
        private float chopVariantRoll;
        private bool chopIsHeavy;
        private bool pendingImpactTriggered;
        private Vector3 pendingAimDir;
        private Vector2Int pendingAimCell;
        private bool pendingHasAimCell;
        private bool pendingIsSeismic;

        private Vector2Int currentAimCell = new Vector2Int(-1, -1);
        private bool hasAimCell;
        private Vector3 currentAimWorld;

        private void Awake()
        {
            controller = GetComponent<Karlson2DController>();
            animeJuice = GetComponentInChildren<AnimeCharacterJuice>();
            mainCam = Camera.main;
            if (mainCam != null)
                smoothCam = mainCam.GetComponent<SmoothCamera25D>();
        }

        private void Start()
        {
            BuildPickaxeVisual();
            int tier = MiningProgressionManager.Instance != null ? MiningProgressionManager.Instance.PickaxeTier : 1;
            RefreshPickaxeVisualTier(tier);
        }

        private void OnDestroy()
        {
            if (handleMat != null) Destroy(handleMat);
            if (headMat != null) Destroy(headMat);
            if (coreMat != null) Destroy(coreMat);
            if (pickaxeRoot != null) Destroy(pickaxeRoot.gameObject);
        }

        private void BuildPickaxeVisual()
        {
            playerAnimator = GetComponentInChildren<Animator>();
            Transform handBone = null;
            if (playerAnimator != null && playerAnimator.isHuman)
            {
                handBone = playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                rightUpperArmBone = playerAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLowerArmBone = playerAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHandBone = handBone;
                upperChestBone = playerAnimator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? playerAnimator.GetBoneTransform(HumanBodyBones.Chest);
            }
            if (handBone == null && animeJuice != null)
                handBone = animeJuice.rightHandBone;
            if (handBone == null) handBone = transform;

            GameObject root = new GameObject("UpgradeableMiningPickaxe");
            root.transform.SetParent(handBone, false);

            // Compute exact palm-grip basis directly from the Mixamo RightHand finger bones so
            // the handle sits squarely across the closed fist (+Y up handle) and the curved pick
            // spikes point straight outward along the chop plane (+Z forward)!
            Vector3 localPos = new Vector3(0.01f, 0.075f, 0.025f);
            Quaternion localRot = Quaternion.Euler(90f, 0f, -90f);

            if (playerAnimator != null && playerAnimator.isHuman)
            {
                Transform idxFinger = playerAnimator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                Transform pinkyFinger = playerAnimator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                Transform midFinger = playerAnimator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                if (idxFinger != null && pinkyFinger != null && midFinger != null)
                {
                    Vector3 palmCenterLocal = handBone.InverseTransformPoint((idxFinger.position + pinkyFinger.position) * 0.5f);
                    Vector3 acrossPalm = handBone.InverseTransformPoint(idxFinger.position) - handBone.InverseTransformPoint(pinkyFinger.position);
                    Vector3 fingerForward = handBone.InverseTransformPoint(midFinger.position);

                    if (acrossPalm.sqrMagnitude > 0.00001f && fingerForward.sqrMagnitude > 0.00001f)
                    {
                        // Handle extends from pinky -> index (thumb side up = +Y of pickaxe!)
                        Vector3 handleUp = acrossPalm.normalized;
                        // Pickaxe chopping spikes extend forward out the knuckle/finger direction (+Z of pickaxe!)
                        Vector3 bladeForward = Vector3.ProjectOnPlane(fingerForward, handleUp).normalized;
                        if (bladeForward.sqrMagnitude > 0.001f)
                        {
                            localPos = palmCenterLocal * 0.85f;
                            localRot = Quaternion.LookRotation(bladeForward, handleUp);
                        }
                    }
                }
            }

            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            root.transform.localScale = Vector3.one;
            pickaxeRoot = root.transform;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            handleMat = new Material(lit);
            headMat = new Material(lit);
            coreMat = new Material(lit);

            // 1. Sturdy Grip Handle (extends cleanly from palm pommel at -0.14 up to pick head at +0.62)
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "PickaxeHandle";
            handle.transform.SetParent(pickaxeRoot, false);
            handle.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            handle.transform.localScale = new Vector3(0.058f, 0.42f, 0.058f);
            Destroy(handle.GetComponent<Collider>());
            handleRend = handle.GetComponent<MeshRenderer>();
            handleRend.sharedMaterial = handleMat;
            handleRend.shadowCastingMode = ShadowCastingMode.Off;

            // Pommel cap at bottom of grip
            CreatePickTip(pickaxeRoot, new Vector3(0f, -0.18f, 0f), Quaternion.identity, new Vector3(0.085f, 0.065f, 0.085f));

            // 2. Curved Double-Spike Mining Pickaxe Head (oriented along +Z / -Z so spikes chop cleanly forward!)
            GameObject headPivot = new GameObject("PickaxeHeadPivot");
            headPivot.transform.SetParent(pickaxeRoot, false);
            headPivot.transform.localPosition = new Vector3(0f, 0.62f, 0f);

            // Central iron collar socket
            GameObject bladeMain = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bladeMain.name = "PickBladeCollar";
            bladeMain.transform.SetParent(headPivot.transform, false);
            bladeMain.transform.localScale = new Vector3(0.115f, 0.145f, 0.24f);
            Destroy(bladeMain.GetComponent<Collider>());
            headRend = bladeMain.GetComponent<MeshRenderer>();
            headRend.sharedMaterial = headMat;
            headRend.shadowCastingMode = ShadowCastingMode.Off;

            // Forward curved main pick spike (+Z, angled down slightly like a real heavy pickaxe!)
            CreatePickTip(headPivot.transform, new Vector3(0f, -0.025f, 0.24f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.072f, 0.092f, 0.30f));
            CreatePickTip(headPivot.transform, new Vector3(0f, -0.105f, 0.44f), Quaternion.Euler(30f, 0f, 0f), new Vector3(0.048f, 0.055f, 0.22f));

            // Rear counterweight chisel spike (-Z)
            CreatePickTip(headPivot.transform, new Vector3(0f, -0.02f, -0.22f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.082f, 0.085f, 0.26f));
            CreatePickTip(headPivot.transform, new Vector3(0f, -0.085f, -0.38f), Quaternion.Euler(-28f, 0f, 0f), new Vector3(0.095f, 0.042f, 0.16f));

            // 3. Glowing Arcane Crystal Socket embedded on both sides of the collar (scales & glows brighter every tier!)
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "PickArcaneCore";
            core.transform.SetParent(headPivot.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.03f, 0.02f);
            core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            core.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f);
            Destroy(core.GetComponent<Collider>());
            crystalCoreRend = core.GetComponent<MeshRenderer>();
            crystalCoreRend.sharedMaterial = coreMat;
            crystalCoreRend.shadowCastingMode = ShadowCastingMode.Off;

            // 4. Tip Trail Renderer right at the front chopping point (+Z tip!)
            GameObject tipObj = new GameObject("PickTipTrail");
            tipObj.transform.SetParent(headPivot.transform, false);
            tipObj.transform.localPosition = new Vector3(0f, -0.14f, 0.54f);
            tipTrail = tipObj.AddComponent<TrailRenderer>();
            tipTrail.time = 0.14f;
            tipTrail.startWidth = 0.22f;
            tipTrail.endWidth = 0.01f;
            tipTrail.emitting = false;
            tipTrail.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
            tipTrail.shadowCastingMode = ShadowCastingMode.Off;
            tipTrail.receiveShadows = false;
            tipTrail.sortingOrder = 21;
        }

        private void CreatePickTip(Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale)
        {
            GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tip.name = "PickTip";
            tip.transform.SetParent(parent, false);
            tip.transform.localPosition = localPos;
            tip.transform.localRotation = localRot;
            tip.transform.localScale = scale;
            Destroy(tip.GetComponent<Collider>());
            MeshRenderer r = tip.GetComponent<MeshRenderer>();
            r.sharedMaterial = headMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        public void RefreshPickaxeVisualTier(int tier)
        {
            currentVisualTier = Mathf.Clamp(tier, 1, 6);
            if (pickaxeRoot == null) return;

            Color accent = MiningProgressionManager.GetPickaxeAccentColor(currentVisualTier);
            Color woodColor = currentVisualTier <= 2 ? new Color(0.46f, 0.29f, 0.16f)
                : (currentVisualTier <= 4 ? new Color(0.22f, 0.24f, 0.34f) : new Color(0.16f, 0.10f, 0.26f));
            Color metalColor = currentVisualTier == 1 ? new Color(0.55f, 0.44f, 0.36f)
                : (currentVisualTier == 2 ? new Color(0.76f, 0.84f, 0.92f) : Color.Lerp(new Color(0.85f, 0.9f, 1f), accent, 0.55f));

            ApplyLitColor(handleMat, woodColor, Color.black, 0.35f, 0.1f);
            ApplyLitColor(headMat, metalColor, currentVisualTier >= 3 ? accent * (0.45f * (currentVisualTier - 2)) : Color.black, 0.82f, 0.65f);
            ApplyLitColor(coreMat, accent, accent * (0.6f + currentVisualTier * 0.55f), 0.95f, 0.2f);

            // Pickaxe physically grows slightly beefier & flashier as you upgrade!
            float scaleBoost = 1.0f + (currentVisualTier - 1) * 0.085f;
            pickaxeRoot.localScale = Vector3.one * scaleBoost;

            if (crystalCoreRend != null)
            {
                crystalCoreRend.gameObject.SetActive(currentVisualTier >= 2);
                crystalCoreRend.transform.localScale = Vector3.one * (0.12f + (currentVisualTier - 1) * 0.028f);
            }

            if (tipTrail != null)
            {
                tipTrail.startColor = accent;
                tipTrail.endColor = new Color(accent.r, accent.g, accent.b, 0f);
                tipTrail.startWidth = 0.18f + (currentVisualTier - 1) * 0.055f;
            }
        }

        private static void ApplyLitColor(Material mat, Color baseCol, Color emission, float smooth, float metal)
        {
            if (mat == null) return;
            mat.color = baseCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_EmissionColor"))
            {
                if (emission.maxColorComponent > 0.02f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission);
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        private void Update()
        {
            if (GamePauseMenu.IsPaused || MiningHUDAndShopUI.IsShopOpen)
            {
                if (MineWorldGrid.Instance != null)
                    MineWorldGrid.Instance.SetHighlightedCell(default, false, true);
                return;
            }

            if (swingCooldown > 0f) swingCooldown -= Time.unscaledDeltaTime;
            if (recallCooldownTimer > 0f) recallCooldownTimer = Mathf.Max(0f, recallCooldownTimer - Time.unscaledDeltaTime);

            UpdateAimHighlight();

            // [T] Surface Recall Warp (unlocked at Vitality & Recall Lv 2+)
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                TrySurfaceRecallWarp();

            // Hold or Tap LMB to swing Pickaxe smoothly!
            Mouse mouse = Mouse.current;
            bool lmbHeld = mouse != null && mouse.leftButton.isPressed;
            bool canSwing = controller == null || !controller.isCleaveTimeStopped;

            if (lmbHeld && canSwing && swingCooldown <= 0f)
            {
                StartPickaxeChop();
            }

            // Advance 3-phase chop animation and fire the rock impact at the exact downswing contact frame (u = 0.42)!
            if (chopAnimElapsed < chopAnimDuration)
            {
                chopAnimElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(chopAnimElapsed / Mathf.Max(0.08f, chopAnimDuration));
                if (!pendingImpactTriggered && u >= 0.40f)
                {
                    pendingImpactTriggered = true;
                    ExecutePickaxeImpact();
                }
            }
        }

        private void LateUpdate()
        {
            // Apply silky-smooth 3-phase right-arm mining chop directly after Animator evaluation
            // (yields cleanly whenever Cleave/Aard/Wall-Brace IK is active!)
            if (rightUpperArmBone == null || rightLowerArmBone == null || rightHandBone == null) return;
            if (animeJuice != null && animeJuice.IsSpellOrWallArmIKActive)
            {
                chopBlendWeight = Mathf.Lerp(chopBlendWeight, 0f, Time.unscaledDeltaTime * 24f);
                return;
            }

            float dt = Time.deltaTime;
            bool swinging = chopAnimElapsed < chopAnimDuration;
            float targetBlend = swinging ? 1f : 0f;
            chopBlendWeight = Mathf.Lerp(chopBlendWeight, targetBlend, 1f - Mathf.Exp(-(swinging ? 34f : 12f) * dt));
            if (chopBlendWeight < 0.01f) return;

            float u = Mathf.Clamp01(chopAnimElapsed / Mathf.Max(0.08f, chopAnimDuration));

            // 3-Phase Weighty Mining Chop Curve:
            //   0.00 -> 0.30 : Crisp overhead anticipation raise (arm cocks back cleanly)
            //   0.30 -> 0.56 : Fast decisive downward strike right into the rock block!
            //   0.56 -> 1.00 : Soft cushioned hit-recoil bounce back to ready!
            float swingAngle;
            float elbowBend;
            float wristSnap;
            if (u < 0.30f)
            {
                float t = u / 0.30f;
                float ease = 1f - (1f - t) * (1f - t);
                swingAngle = Mathf.Lerp(-12f, chopIsHeavy ? -112f : -88f, ease);
                elbowBend = Mathf.Lerp(26f, 68f, ease);
                wristSnap = Mathf.Lerp(0f, -32f, ease);
            }
            else if (u < 0.56f)
            {
                float t = (u - 0.30f) / 0.26f;
                float ease = t * t * (3f - 2f * t);
                swingAngle = Mathf.Lerp(chopIsHeavy ? -112f : -88f, chopIsHeavy ? 52f : 38f, ease);
                elbowBend = Mathf.Lerp(68f, 14f, ease);
                wristSnap = Mathf.Lerp(-32f, 34f, ease);
            }
            else
            {
                float t = (u - 0.56f) / 0.44f;
                float recoil = Mathf.Sin(t * Mathf.PI) * 14f;
                swingAngle = Mathf.Lerp(chopIsHeavy ? 52f : 38f, 6f, t) - recoil;
                elbowBend = Mathf.Lerp(14f, 32f, t);
                wristSnap = Mathf.Lerp(34f, 0f, t);
            }

            // World-space character right/forward axes so the chop cleanly arcs along the player's facing plane!
            Transform vis = playerAnimator != null ? playerAnimator.transform : transform;
            Vector3 charRight = vis.right;
            Vector3 charFwd = vis.forward;
            Vector3 charUp = vis.up;

            // Aim pitch tilts the whole chop plane smoothly toward ceilings (+up), walls (level), or floors (-down)!
            float totalPitch = swingAngle - chopAimPitchDeg * 0.65f;

            // Apply smooth additive shoulder pitch + subtle organic variant roll
            Quaternion upperDelta = Quaternion.AngleAxis(totalPitch * chopBlendWeight, charRight)
                * Quaternion.AngleAxis(chopVariantRoll * chopBlendWeight, charFwd);
            rightUpperArmBone.rotation = upperDelta * rightUpperArmBone.rotation;

            // Natural elbow cock on backswing -> crisp extension on strike!
            Quaternion elbowDelta = Quaternion.AngleAxis(-elbowBend * chopBlendWeight, charRight);
            rightLowerArmBone.rotation = elbowDelta * rightLowerArmBone.rotation;

            // Crisp wrist flick at impact so the curved pickaxe spike bites straight into the stone!
            Quaternion wristDelta = Quaternion.AngleAxis(wristSnap * chopBlendWeight, charRight);
            rightHandBone.rotation = wristDelta * rightHandBone.rotation;

            // Subtle upper-torso follow-through lean (cozy & weighty, zero wild spinning!)
            if (upperChestBone != null)
            {
                float torsoPitch = Mathf.Clamp(swingAngle * 0.16f - chopAimPitchDeg * 0.22f, -18f, 20f) * chopBlendWeight;
                float torsoYaw = (chopVariantRoll * 0.6f) * chopBlendWeight;
                upperChestBone.rotation = Quaternion.AngleAxis(torsoPitch, charRight)
                    * Quaternion.AngleAxis(torsoYaw, charUp)
                    * upperChestBone.rotation;
            }
        }

        private void UpdateAimHighlight()
        {
            MineWorldGrid grid = MineWorldGrid.Instance;
            if (grid == null) return;

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            currentAimWorld = GetMouseWorldOnZ0();
            Vector3 toMouse = currentAimWorld - origin;
            toMouse.z = 0f;
            if (toMouse.sqrMagnitude < 0.001f) toMouse = Vector3.right;
            Vector3 dir = toMouse.normalized;
            float maxDist = Mathf.Min(mineReach, Mathf.Max(1.6f, toMouse.magnitude));

            hasAimCell = false;
            currentAimCell = new Vector2Int(-1, -1);

            // First check exact hovered cell if within reach
            Vector2Int directCell = grid.WorldToCell(currentAimWorld);
            if (grid.IsSolid(directCell.x, directCell.y) && Vector3.Distance(origin, grid.CellToWorldCenter(directCell.x, directCell.y)) <= mineReach + 0.65f)
            {
                currentAimCell = directCell;
                hasAimCell = true;
            }
            else
            {
                // Otherwise march cleanly along aim ray to snap onto the closest solid mine block!
                for (float d = 0.55f; d <= maxDist + 0.35f; d += 0.35f)
                {
                    Vector2Int c = grid.WorldToCell(origin + dir * d);
                    if (grid.IsSolid(c.x, c.y))
                    {
                        currentAimCell = c;
                        hasAimCell = true;
                        break;
                    }
                }
            }

            if (hasAimCell)
            {
                MineBlockType bt = grid.GetBlock(currentAimCell.x, currentAimCell.y);
                BlockDefinition def = MiningCatalog.GetBlock(bt);
                int tier = MiningProgressionManager.Instance != null ? MiningProgressionManager.Instance.PickaxeTier : 1;
                bool canMine = !def.indestructible && tier >= def.minPickaxeTier;
                grid.SetHighlightedCell(currentAimCell, true, canMine);
            }
            else
            {
                grid.SetHighlightedCell(default, false, true);
            }
        }

        private void StartPickaxeChop()
        {
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            int tier = prog != null ? prog.PickaxeTier : 1;
            float interval = prog != null ? prog.PickaxeSwingInterval : 0.29f;
            bool seismicUnlocked = prog != null && prog.HasSeismicCombo;

            swingCooldown = interval;
            swingAlternateFlip = !swingAlternateFlip;

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            Vector3 aimPos = hasAimCell && MineWorldGrid.Instance != null
                ? MineWorldGrid.Instance.CellToWorldCenter(currentAimCell.x, currentAimCell.y)
                : currentAimWorld;

            Vector3 dir = aimPos - origin;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
            else dir.Normalize();

            if (controller != null && Mathf.Abs(dir.x) > 0.12f)
                controller.SetFacingDirection(dir.x);

            // Every 4th swing triggers a Seismic Shockwave Blast once Swing Speed Lv 2+ is unlocked!
            seismicSwingCounter++;
            bool isSeismicFinisher = seismicUnlocked && (seismicSwingCounter % 4 == 0);

            // Start smooth 3-phase chop animation synchronized to exact swing interval!
            chopAnimElapsed = 0f;
            chopAnimDuration = Mathf.Max(0.14f, interval * 0.96f);
            chopAimPitchDeg = Mathf.Clamp(Mathf.Atan2(dir.y, Mathf.Max(0.25f, Mathf.Abs(dir.x))) * Mathf.Rad2Deg, -62f, 62f);
            chopVariantRoll = (swingAlternateFlip ? 1f : -1f) * Random.Range(5f, 13f);
            chopIsHeavy = isSeismicFinisher;

            pendingImpactTriggered = false;
            pendingAimDir = dir;
            pendingAimCell = currentAimCell;
            pendingHasAimCell = hasAimCell;
            pendingIsSeismic = isSeismicFinisher;

            if (tipTrail != null)
                StartCoroutine(FlashTipTrailRoutine(Mathf.Min(swingArcFlashDuration, interval * 0.72f)));

            AnimeAudioManager.PlayPickaxeSwing(isSeismicFinisher ? 0.85f : 1.0f + (tier - 1) * 0.05f);
        }

        private void ExecutePickaxeImpact()
        {
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            int tier = prog != null ? prog.PickaxeTier : 1;
            float baseDmg = prog != null ? prog.PickaxeDamage : 16f;
            float splashRad = prog != null ? prog.PickaxeSplashRadius : 0f;
            bool isSeismicFinisher = pendingIsSeismic;

            Vector3 origin = transform.position + Vector3.up * 0.95f;
            Vector3 dir = pendingAimDir.sqrMagnitude > 0.01f ? pendingAimDir : Vector3.right;
            Color accent = MiningProgressionManager.GetPickaxeAccentColor(tier);

            bool hitAnything = false;

            // 1. Check Cave Vault Guardians (Pickaxe doubles seamlessly as melee defense!)
            if (HitNearbyGuardians(origin, dir, Mathf.Max(1, Mathf.RoundToInt(1 + (tier - 1) * 0.7f)), isSeismicFinisher))
                hitAnything = true;

            // 2. Check Giant Crystal Geodes along swing arc!
            if (HitNearbyGeodes(origin, dir, baseDmg * (isSeismicFinisher ? 1.65f : 1.0f)))
                hitAnything = true;

            // 3. Damage targeted block in MineWorldGrid (ZERO camera shake on normal mining!)
            MineWorldGrid grid = MineWorldGrid.Instance;
            Vector2Int targetCell = hasAimCell ? currentAimCell : pendingAimCell;
            bool hasTarget = hasAimCell || pendingHasAimCell;

            if (grid != null && hasTarget)
            {
                Vector3 blockPos = grid.CellToWorldCenter(targetCell.x, targetCell.y);
                MineBlockType bt = grid.GetBlock(targetCell.x, targetCell.y);
                bool wasOre = MiningCatalog.IsOreBlock(bt);

                float dmg = baseDmg * (isSeismicFinisher ? 1.85f : 1.0f);
                MineWorldGrid.MineHitResult res = grid.DamageBlock(targetCell.x, targetCell.y, dmg, tier, dir);

                if (res == MineWorldGrid.MineHitResult.Broken || res == MineWorldGrid.MineHitResult.Damaged)
                {
                    hitAnything = true;
                    bool broke = res == MineWorldGrid.MineHitResult.Broken;

                    if (broke)
                        AnimeAudioManager.PlayBlockBreak(wasOre);
                    else
                        AnimeAudioManager.PlayRockHit(wasOre ? 0.85f : 0.4f);

                    // High-tier Pickaxe AoE splash OR Seismic 4th-hit Blast!
                    float aoeRadius = isSeismicFinisher ? (prog != null ? prog.SeismicRadius : 2.1f) : splashRad;
                    if (aoeRadius > 0.2f)
                    {
                        int extraBroken = grid.DamageBlocksInRadius(blockPos, aoeRadius, dmg * (isSeismicFinisher ? 0.85f : 0.55f), tier);
                        if (isSeismicFinisher)
                        {
                            TriggerSeismicShockwaveFX(blockPos, dir, aoeRadius, accent);
                            if (extraBroken > 0) AnimeAudioManager.PlayBlockBreak(true);
                        }
                    }
                }
                else if (res == MineWorldGrid.MineHitResult.TierTooLow)
                {
                    AnimeAudioManager.PlayShieldClang();
                }
            }
            else if (isSeismicFinisher && !hitAnything)
            {
                TriggerSeismicShockwaveFX(origin + dir * 2.0f, dir, 2.2f, accent);
            }
        }

        private bool HitNearbyGuardians(Vector3 origin, Vector3 dir, int damage, bool isSeismic)
        {
            Collider[] cols = Physics.OverlapSphere(origin + dir * 1.45f, guardianHitRange * 0.65f, ~0, QueryTriggerInteraction.Ignore);
            bool hit = false;
            var struck = new System.Collections.Generic.HashSet<EnemyBaseAI>();

            for (int i = 0; i < cols.Length; i++)
            {
                EnemyBaseAI enemy = cols[i].GetComponentInParent<EnemyBaseAI>();
                if (enemy == null || enemy.IsDead || struck.Contains(enemy)) continue;
                struck.Add(enemy);

                enemy.TakeMeleeHit(damage, dir, isSeismic ? 14f : 8.5f, isSeismic ? 6.5f : 3.2f, canBreakShield: isSeismic, isHeavyFinisher: isSeismic, isGreatsword: isSeismic);
                AnimeAudioManager.PlayRockHit(0.95f);
                if (smoothCam != null) smoothCam.TriggerSlashImpact(dir, isSeismic ? 0.36f : 0.20f);
                hit = true;
            }
            return hit;
        }

        private bool HitNearbyGeodes(Vector3 origin, Vector3 dir, float damage)
        {
            Collider[] cols = Physics.OverlapSphere(origin + dir * 1.8f, 1.55f, ~0, QueryTriggerInteraction.Ignore);
            bool hit = false;
            var struck = new System.Collections.Generic.HashSet<GiantCrystalGeode>();

            for (int i = 0; i < cols.Length; i++)
            {
                GiantCrystalGeode geode = cols[i].GetComponentInParent<GiantCrystalGeode>();
                if (geode == null || geode.IsBroken || struck.Contains(geode)) continue;
                struck.Add(geode);

                bool shattered = geode.ApplyPickaxeDamage(damage, cols[i].ClosestPoint(origin));
                if (!shattered) AnimeAudioManager.PlayRockHit(1.0f);
                hit = true;
            }
            return hit;
        }

        private void TriggerSeismicShockwaveFX(Vector3 pos, Vector3 dir, float radius, Color accent)
        {
            AnimeVFXLibrary.SpawnImpactFlare(pos + Vector3.back * 0.4f, new Color(5.5f, 3.8f, 1.0f, 1f), accent * 3.2f, radius * 1.35f, 0.28f, withDistortionRing: true);
            AnimeVFXLibrary.SpawnFlashLight(pos + Vector3.back * 0.6f, accent, 10f, radius * 4f, 0.22f);

            // If near the sunny surface, shake meadow grass, trees, AND ripple the sky clouds!
            if (pos.y > -5f)
            {
                AnimeVFXLibrary.TriggerGrassWave(pos, 0.5f, radius * 4.5f, 0.45f, 1.85f, 3.6f, Mathf.Sign(dir.x));
                AnimeBloodFX.SpawnTreeLeafBurst(pos, dir, radius * 3.5f, 0.95f);
            }
        }

        private void TrySurfaceRecallWarp()
        {
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            if (prog == null || !prog.RecallUnlocked)
            {
                MiningHUDAndShopUI.SpawnFloatingText(transform.position + Vector3.up * 1.8f, "UNLOCK RECALL AT FORGE!", new Color(0.6f, 0.9f, 1f));
                return;
            }
            if (recallCooldownTimer > 0f)
            {
                MiningHUDAndShopUI.SpawnFloatingText(transform.position + Vector3.up * 1.8f, $"RECALL {recallCooldownTimer:0.0}s", new Color(0.6f, 0.9f, 1f));
                return;
            }

            recallCooldownTimer = prog.RecallCooldown;
            Vector3 oldPos = transform.position;
            Vector3 targetSurface = SurfaceMiningHub.Instance != null
                ? SurfaceMiningHub.Instance.SellPadWorldPos + Vector3.up * 0.35f
                : new Vector3(-2.8f, 0.35f, 0f);

            AnimeVFXLibrary.SpawnImpactFlare(oldPos + Vector3.up * 1f, new Color(1.5f, 4.8f, 6.0f, 1f), new Color(1f, 0.85f, 0.3f, 1f), 2.8f, 0.32f, true);
            transform.position = targetSurface;

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null) rb.linearVelocity = Vector3.zero;
            if (controller != null) controller.RefillFlightMana(1f);

            AnimeVFXLibrary.SpawnImpactFlare(targetSurface + Vector3.up * 1f, new Color(4.5f, 5.5f, 2.0f, 1f), new Color(0.3f, 3.8f, 6.0f, 1f), 3.2f, 0.38f, true);
            AnimeAudioManager.PlayUpgradePurchase();
            MiningHUDAndShopUI.SpawnFloatingText(targetSurface + Vector3.up * 2.1f, "RECALLED TO SURFACE!", new Color(0.45f, 1f, 0.88f));
        }

        private IEnumerator FlashTipTrailRoutine(float duration)
        {
            if (tipTrail == null) yield break;
            tipTrail.Clear();
            tipTrail.emitting = true;
            yield return new WaitForSecondsRealtime(duration);
            if (tipTrail != null) tipTrail.emitting = false;
        }

        private Vector3 GetMouseWorldOnZ0()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null || Mouse.current == null)
                return transform.position + Vector3.right * 2f;

            Ray ray = mainCam.ScreenPointToRay(Mouse.current.position.ReadValue());
            Plane plane = new Plane(Vector3.forward, Vector3.zero);
            if (plane.Raycast(ray, out float enter))
                return ray.GetPoint(enter);
            return transform.position + Vector3.right * 2f;
        }
    }
}
