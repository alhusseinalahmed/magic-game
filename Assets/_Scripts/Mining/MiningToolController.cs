using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Levitating Enchanted Magic Pickaxe controlled telekinetically by the player!
    /// - Floats smoothly beside the player's shoulder with a glowing magical sparkle aura when idle.
    /// - When holding LMB, glides directly to the targeted block/geode/zombie in full 360 degrees
    ///   and performs a crisp, weighty 3-phase enchanted chop (cock back -> snap strike -> bounce!)
    ///   completely independent of human arm bone constraints!
    /// - Zero camera shake while mining; evolves visually across Tiers 1 -> 6.
    /// </summary>
    public class MiningToolController : MonoBehaviour
    {
        [Header("Magic Pickaxe Reach & Feel")]
        public float mineReach = 4.6f;
        public float guardianHitRange = 3.2f;
        public float swingArcFlashDuration = 0.16f;

        public float RecallCooldownRemaining => recallCooldownTimer;
        public bool IsSwinging => chopAnimElapsed < chopAnimDuration;
        public int SeismicComboCounter => seismicSwingCounter;

        private Karlson2DController controller;
        private Camera mainCam;

        private Transform pickaxeRoot;
        private Transform pickaxeVisualPivot;
        private MeshRenderer handleRend;
        private MeshRenderer headRend;
        private MeshRenderer crystalCoreRend;
        private TrailRenderer tipTrail;
        private ParticleSystem arcaneMotes;
        private Material handleMat;
        private Material headMat;
        private Material coreMat;
        private int currentVisualTier = 1;

        private Vector3 currentWorldPos;
        private Quaternion currentWorldRot = Quaternion.identity;
        private float facingSign = 1f;

        private float swingCooldown;
        private int seismicSwingCounter;
        private float recallCooldownTimer;
        private bool swingAlternateFlip;

        private float chopAnimElapsed = 99f;
        private float chopAnimDuration = 0.28f;
        private bool chopIsHeavy;
        private bool pendingImpactTriggered;
        private Vector3 chopTargetWorld;
        private Vector3 chopAimDir = Vector3.right;
        private Vector2Int pendingAimCell;
        private bool pendingHasAimCell;
        private bool pendingIsSeismic;

        private Vector2Int currentAimCell = new Vector2Int(-1, -1);
        private bool hasAimCell;
        private Vector3 currentAimWorld;

        private void Awake()
        {
            controller = GetComponent<Karlson2DController>();
            mainCam = Camera.main;
        }

        private void Start()
        {
            BuildFloatingPickaxeVisual();
            int tier = MiningProgressionManager.Instance != null ? MiningProgressionManager.Instance.PickaxeTier : 1;
            RefreshPickaxeVisualTier(tier);
            currentWorldPos = GetIdleHoverPosition();
            if (pickaxeRoot != null)
                pickaxeRoot.position = currentWorldPos;
        }

        private void OnDestroy()
        {
            if (handleMat != null) Destroy(handleMat);
            if (headMat != null) Destroy(headMat);
            if (coreMat != null) Destroy(coreMat);
            if (pickaxeRoot != null) Destroy(pickaxeRoot.gameObject);
        }

        private void BuildFloatingPickaxeVisual()
        {
            // World-space floating enchanted pickaxe (detached from character skeleton for silky 360-degree telekinetic motion!)
            GameObject root = new GameObject("LevitatingMagicPickaxe");
            pickaxeRoot = root.transform;

            GameObject pivot = new GameObject("PickaxePivot");
            pivot.transform.SetParent(pickaxeRoot, false);
            pickaxeVisualPivot = pivot.transform;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            handleMat = new Material(lit);
            headMat = new Material(lit);
            coreMat = new Material(lit);

            // Built cleanly in the XY side-view plane:
            //   Handle runs along +Y (-0.38 .. +0.46)
            //   Curved twin pick spikes extend along +X (front biting spike) & -X (rear chisel)
            //   so rotating around Z swings the curved spike cleanly in the exact 2.5D XY gameplay plane!

            // 1. Turned Oak/Arcane Handle
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "PickaxeHandle";
            handle.transform.SetParent(pickaxeVisualPivot, false);
            handle.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            handle.transform.localScale = new Vector3(0.085f, 0.48f, 0.085f);
            Destroy(handle.GetComponent<Collider>());
            handleRend = handle.GetComponent<MeshRenderer>();
            handleRend.sharedMaterial = handleMat;
            handleRend.shadowCastingMode = ShadowCastingMode.Off;

            // Pommel cap at handle base
            CreatePickPart(pickaxeVisualPivot, new Vector3(0f, -0.44f, 0f), Quaternion.identity, new Vector3(0.125f, 0.09f, 0.125f), headMat);

            // 2. Heavy Curved Fantasy Pickaxe Head at top of handle (+Y = 0.44)
            GameObject headPivot = new GameObject("PickaxeHeadPivot");
            headPivot.transform.SetParent(pickaxeVisualPivot, false);
            headPivot.transform.localPosition = new Vector3(0f, 0.44f, 0f);

            // Central forged collar
            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            collar.name = "PickCollar";
            collar.transform.SetParent(headPivot.transform, false);
            collar.transform.localScale = new Vector3(0.28f, 0.18f, 0.15f);
            Destroy(collar.GetComponent<Collider>());
            headRend = collar.GetComponent<MeshRenderer>();
            headRend.sharedMaterial = headMat;
            headRend.shadowCastingMode = ShadowCastingMode.Off;

            // Front curved main chopping spike (+X, arching slightly downward for classic pickaxe bite!)
            CreatePickPart(headPivot.transform, new Vector3(0.28f, -0.04f, 0f), Quaternion.Euler(0f, 0f, -16f), new Vector3(0.34f, 0.115f, 0.095f), headMat);
            CreatePickPart(headPivot.transform, new Vector3(0.52f, -0.15f, 0f), Quaternion.Euler(0f, 0f, -34f), new Vector3(0.26f, 0.068f, 0.065f), headMat);

            // Rear balanced chisel spike (-X)
            CreatePickPart(headPivot.transform, new Vector3(-0.26f, -0.03f, 0f), Quaternion.Euler(0f, 0f, 15f), new Vector3(0.30f, 0.105f, 0.105f), headMat);
            CreatePickPart(headPivot.transform, new Vector3(-0.46f, -0.12f, 0f), Quaternion.Euler(0f, 0f, 30f), new Vector3(0.20f, 0.055f, 0.115f), headMat);

            // 3. Glowing Enchanted Core Gem embedded in collar
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "PickArcaneCore";
            core.transform.SetParent(headPivot.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.03f, -0.02f);
            core.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            core.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
            Destroy(core.GetComponent<Collider>());
            crystalCoreRend = core.GetComponent<MeshRenderer>();
            crystalCoreRend.sharedMaterial = coreMat;
            crystalCoreRend.shadowCastingMode = ShadowCastingMode.Off;

            // 4. Luminous Tip Trail on the front chopping point (+X tip!)
            GameObject tipObj = new GameObject("PickTipTrail");
            tipObj.transform.SetParent(headPivot.transform, false);
            tipObj.transform.localPosition = new Vector3(0.64f, -0.22f, -0.05f);
            tipTrail = tipObj.AddComponent<TrailRenderer>();
            tipTrail.time = 0.13f;
            tipTrail.startWidth = 0.24f;
            tipTrail.endWidth = 0.01f;
            tipTrail.emitting = false;
            tipTrail.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
            tipTrail.shadowCastingMode = ShadowCastingMode.Off;
            tipTrail.receiveShadows = false;
            tipTrail.sortingOrder = 22;

            // 5. Gentle Enchanted Levitation Sparkle Motes orbiting the pickaxe!
            GameObject moteObj = new GameObject("PickMagicMotes");
            moteObj.transform.SetParent(headPivot.transform, false);
            arcaneMotes = moteObj.AddComponent<ParticleSystem>();
            arcaneMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = arcaneMotes.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 28;

            var em = arcaneMotes.emission;
            em.rateOverTime = 14f;

            var sh = arcaneMotes.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.42f;

            var colLife = arcaneMotes.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = g;

            var ren = arcaneMotes.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = AnimeVFXLibrary.StarFlareMat;
            ren.sortingOrder = 21;
            arcaneMotes.Play();
        }

        private static GameObject CreatePickPart(Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "PickPart";
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = localRot;
            part.transform.localScale = scale;
            Destroy(part.GetComponent<Collider>());
            MeshRenderer r = part.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        public void RefreshPickaxeVisualTier(int tier)
        {
            currentVisualTier = Mathf.Clamp(tier, 1, 6);
            if (pickaxeVisualPivot == null) return;

            Color accent = MiningProgressionManager.GetPickaxeAccentColor(currentVisualTier);
            Color woodColor = currentVisualTier <= 2 ? new Color(0.48f, 0.30f, 0.16f)
                : (currentVisualTier <= 4 ? new Color(0.24f, 0.26f, 0.38f) : new Color(0.18f, 0.11f, 0.28f));
            Color metalColor = currentVisualTier == 1 ? new Color(0.60f, 0.48f, 0.40f)
                : (currentVisualTier == 2 ? new Color(0.80f, 0.88f, 0.96f) : Color.Lerp(new Color(0.86f, 0.92f, 1f), accent, 0.55f));

            ApplyLitColor(handleMat, woodColor, Color.black, 0.38f, 0.12f);
            ApplyLitColor(headMat, metalColor, currentVisualTier >= 3 ? accent * (0.48f * (currentVisualTier - 2)) : accent * 0.18f, 0.85f, 0.68f);
            ApplyLitColor(coreMat, accent, accent * (0.9f + currentVisualTier * 0.55f), 0.95f, 0.2f);

            float scaleBoost = 1.0f + (currentVisualTier - 1) * 0.08f;
            pickaxeVisualPivot.localScale = Vector3.one * scaleBoost;

            if (tipTrail != null)
            {
                tipTrail.startColor = accent;
                tipTrail.endColor = new Color(accent.r, accent.g, accent.b, 0f);
                tipTrail.startWidth = 0.20f + (currentVisualTier - 1) * 0.05f;
            }

            if (arcaneMotes != null)
            {
                var main = arcaneMotes.main;
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, accent);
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

            if (controller != null && Mathf.Abs(controller.MoveInput) > 0.1f)
                facingSign = controller.MoveInput > 0f ? 1f : -1f;

            UpdateAimHighlight();

            // [T] Surface Recall Warp (unlocked at Vitality & Recall Lv 2+)
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                TrySurfaceRecallWarp();

            // Hold or Tap LMB to command the Enchanted Magic Pickaxe!
            Mouse mouse = Mouse.current;
            bool lmbHeld = mouse != null && mouse.leftButton.isPressed;
            bool canSwing = controller == null || !controller.isCleaveTimeStopped;

            if (lmbHeld && canSwing && swingCooldown <= 0f)
            {
                StartFloatingPickaxeChop();
            }

            // Advance 3-phase telekinetic chop & trigger exact block impact at bite peak (u = 0.44)!
            if (chopAnimElapsed < chopAnimDuration)
            {
                chopAnimElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(chopAnimElapsed / Mathf.Max(0.08f, chopAnimDuration));
                if (!pendingImpactTriggered && u >= 0.44f)
                {
                    pendingImpactTriggered = true;
                    ExecutePickaxeImpact();
                }
            }

            UpdateFloatingPickaxeTransform(Time.deltaTime);
        }

        private Vector3 GetIdleHoverPosition()
        {
            float bob = Mathf.Sin(Time.time * 3.2f) * 0.14f;
            float sway = Mathf.Cos(Time.time * 2.1f) * 0.08f;
            return transform.position + new Vector3(-facingSign * 0.95f + sway, 1.85f + bob, -0.35f);
        }

        private void UpdateFloatingPickaxeTransform(float dt)
        {
            if (pickaxeRoot == null) return;

            bool swinging = chopAnimElapsed < chopAnimDuration;
            if (!swinging)
            {
                // Graceful enchanted hover beside player's shoulder!
                Vector3 desiredPos = GetIdleHoverPosition();
                float gentleTilt = -facingSign * (20f + Mathf.Sin(Time.time * 2.4f) * 8f);
                Quaternion desiredRot = Quaternion.Euler(0f, facingSign >= 0f ? 0f : 180f, facingSign >= 0f ? gentleTilt : -gentleTilt);

                currentWorldPos = Vector3.Lerp(currentWorldPos, desiredPos, 1f - Mathf.Exp(-11f * dt));
                currentWorldRot = Quaternion.Slerp(currentWorldRot, desiredRot, 1f - Mathf.Exp(-10f * dt));

                pickaxeRoot.position = currentWorldPos;
                pickaxeRoot.rotation = currentWorldRot;
                return;
            }

            // Silky 3-Phase Telekinetic Chop right at the targeted rock block!
            float u = Mathf.Clamp01(chopAnimElapsed / Mathf.Max(0.08f, chopAnimDuration));
            bool aimRight = chopAimDir.x >= -0.05f;
            float baseAngleDeg = Mathf.Atan2(chopAimDir.y, chopAimDir.x) * Mathf.Rad2Deg;

            // Anchor slightly back from the block face so the pickaxe head bites right into the surface!
            Vector3 strikeAnchor = chopTargetWorld - chopAimDir * 0.72f;
            strikeAnchor.z = -0.65f;

            float pullBack;
            float swingOffsetDeg;
            float windSign = aimRight ? 1f : -1f; // Overhead wind-up on whichever side you're aiming!

            if (u < 0.30f)
            {
                // Phase 1: Crisp wind-up raise back!
                float t = u / 0.30f;
                float ease = 1f - (1f - t) * (1f - t);
                pullBack = Mathf.Lerp(0.15f, chopIsHeavy ? 0.62f : 0.46f, ease);
                swingOffsetDeg = Mathf.Lerp(10f, chopIsHeavy ? 88f : 72f, ease) * windSign;
            }
            else if (u < 0.54f)
            {
                // Phase 2: Fast decisive strike straight into the block!
                float t = (u - 0.30f) / 0.24f;
                float ease = t * t * (3f - 2f * t);
                pullBack = Mathf.Lerp(chopIsHeavy ? 0.62f : 0.46f, -0.18f, ease);
                swingOffsetDeg = Mathf.Lerp(chopIsHeavy ? 88f : 72f, chopIsHeavy ? -42f : -32f, ease) * windSign;
            }
            else
            {
                // Phase 3: Elastic cushioned bounce off the rock!
                float t = (u - 0.54f) / 0.46f;
                float bounce = Mathf.Sin(t * Mathf.PI) * 0.22f;
                pullBack = Mathf.Lerp(-0.18f, 0.22f, t) + bounce;
                swingOffsetDeg = Mathf.Lerp(chopIsHeavy ? -42f : -32f, 16f, t) * windSign;
            }

            Vector3 targetPos = strikeAnchor - chopAimDir * pullBack;
            targetPos.z = -0.65f;

            // Orient the Pickaxe so its front spike (+X in local space) aims along baseAngleDeg,
            // flipped cleanly on Y when aiming left so the curved pick tip ALWAYS arches downward into the strike!
            Quaternion targetRot;
            if (aimRight)
                targetRot = Quaternion.Euler(0f, 0f, baseAngleDeg + swingOffsetDeg);
            else
                targetRot = Quaternion.Euler(0f, 0f, baseAngleDeg + swingOffsetDeg + 180f) * Quaternion.Euler(0f, 180f, 0f);

            currentWorldPos = Vector3.Lerp(currentWorldPos, targetPos, 1f - Mathf.Exp(-34f * dt));
            currentWorldRot = Quaternion.Slerp(currentWorldRot, targetRot, 1f - Mathf.Exp(-36f * dt));

            pickaxeRoot.position = currentWorldPos;
            pickaxeRoot.rotation = currentWorldRot;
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

            Vector2Int directCell = grid.WorldToCell(currentAimWorld);
            if (grid.IsSolid(directCell.x, directCell.y) && Vector3.Distance(origin, grid.CellToWorldCenter(directCell.x, directCell.y)) <= mineReach + 0.7f)
            {
                currentAimCell = directCell;
                hasAimCell = true;
            }
            else
            {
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

        private void StartFloatingPickaxeChop()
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
                : origin + Vector3.ClampMagnitude(currentAimWorld - origin, 2.8f);

            Vector3 dir = aimPos - origin;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.right * facingSign;
            else dir.Normalize();

            if (Mathf.Abs(dir.x) > 0.14f)
            {
                facingSign = dir.x > 0f ? 1f : -1f;
                if (controller != null) controller.SetFacingDirection(dir.x);
            }

            seismicSwingCounter++;
            bool isSeismicFinisher = seismicUnlocked && (seismicSwingCounter % 4 == 0);

            chopAnimElapsed = 0f;
            chopAnimDuration = Mathf.Max(0.14f, interval * 0.96f);
            chopIsHeavy = isSeismicFinisher;
            chopTargetWorld = aimPos;
            chopAimDir = dir;

            pendingImpactTriggered = false;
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
            Vector3 dir = chopAimDir.sqrMagnitude > 0.01f ? chopAimDir : Vector3.right;
            Color accent = MiningProgressionManager.GetPickaxeAccentColor(tier);

            bool hitAnything = false;

            // 1. Check Cave Vault Guardians
            if (HitNearbyGuardians(chopTargetWorld, dir, Mathf.Max(1, Mathf.RoundToInt(1 + (tier - 1) * 0.7f)), isSeismicFinisher))
                hitAnything = true;

            // 2. Check Giant Crystal Geodes
            if (HitNearbyGeodes(chopTargetWorld, dir, baseDmg * (isSeismicFinisher ? 1.65f : 1.0f)))
                hitAnything = true;

            // 3. Damage targeted block in MineWorldGrid (ZERO camera shake!)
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
                TriggerSeismicShockwaveFX(chopTargetWorld, dir, 2.2f, accent);
            }
        }

        private bool HitNearbyGuardians(Vector3 strikeCenter, Vector3 dir, int damage, bool isSeismic)
        {
            Collider[] cols = Physics.OverlapSphere(strikeCenter, guardianHitRange * 0.58f, ~0, QueryTriggerInteraction.Ignore);
            bool hit = false;
            var struck = new System.Collections.Generic.HashSet<EnemyBaseAI>();

            for (int i = 0; i < cols.Length; i++)
            {
                EnemyBaseAI enemy = cols[i].GetComponentInParent<EnemyBaseAI>();
                if (enemy == null || enemy.IsDead || struck.Contains(enemy)) continue;
                struck.Add(enemy);

                enemy.TakeMeleeHit(damage, dir, isSeismic ? 12f : 7.5f, isSeismic ? 5.5f : 2.8f, canBreakShield: isSeismic, isHeavyFinisher: isSeismic, isGreatsword: isSeismic);
                AnimeAudioManager.PlayRockHit(0.95f);
                hit = true;
            }
            return hit;
        }

        private bool HitNearbyGeodes(Vector3 strikeCenter, Vector3 dir, float damage)
        {
            Collider[] cols = Physics.OverlapSphere(strikeCenter, 1.55f, ~0, QueryTriggerInteraction.Ignore);
            bool hit = false;
            var struck = new System.Collections.Generic.HashSet<GiantCrystalGeode>();

            for (int i = 0; i < cols.Length; i++)
            {
                GiantCrystalGeode geode = cols[i].GetComponentInParent<GiantCrystalGeode>();
                if (geode == null || geode.IsBroken || struck.Contains(geode)) continue;
                struck.Add(geode);

                bool shattered = geode.ApplyPickaxeDamage(damage, cols[i].ClosestPoint(strikeCenter));
                if (!shattered) AnimeAudioManager.PlayRockHit(1.0f);
                hit = true;
            }
            return hit;
        }

        private void TriggerSeismicShockwaveFX(Vector3 pos, Vector3 dir, float radius, Color accent)
        {
            AnimeVFXLibrary.SpawnImpactFlare(pos + Vector3.back * 0.4f, new Color(5.5f, 3.8f, 1.0f, 1f), accent * 3.2f, radius * 1.35f, 0.28f, withDistortionRing: true);
            AnimeVFXLibrary.SpawnFlashLight(pos + Vector3.back * 0.6f, accent, 10f, radius * 4f, 0.22f);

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
