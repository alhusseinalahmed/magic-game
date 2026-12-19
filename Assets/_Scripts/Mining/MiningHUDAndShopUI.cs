using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MagicGame.Mining
{
    /// <summary>
    /// Crisp, uncluttered Steam-grade Casual Mining HUD + Interactive Upgrade Forge Shop Overlay +
    /// Floating World-Space Popups (+$42, BAG FULL!, NEED TIER 2 PICK!).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class MiningHUDAndShopUI : MonoBehaviour
    {
        public static MiningHUDAndShopUI Instance { get; private set; }
        public static bool IsShopOpen { get; private set; }

        private struct FloatingPopup
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float elapsed;
            public float duration;
        }

        private readonly List<FloatingPopup> popups = new List<FloatingPopup>(32);

        private Karlson2DController playerController;
        private PlayerCombatHealth playerHealth;
        private SpellManager spellManager;
        private MiningToolController pickaxeController;
        private Camera mainCam;

        private Texture2D whiteTex;
        private GUIStyle bigGoldStyle;
        private GUIStyle labelBoldStyle;
        private GUIStyle subLabelStyle;
        private GUIStyle centerBoldStyle;
        private GUIStyle popupStyle;
        private GUIStyle shopHeaderStyle;
        private GUIStyle shopCardTitleStyle;
        private GUIStyle shopCardDescStyle;
        private GUIStyle buyButtonStyle;
        private GUIStyle hintStyle;

        private void Awake()
        {
            Instance = this;
            IsShopOpen = false;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsShopOpen = false;
            }
            if (whiteTex != null) Destroy(whiteTex);
        }

        public static void ToggleShop()
        {
            SetShopOpen(!IsShopOpen);
        }

        public static void SetShopOpen(bool open)
        {
            if (IsShopOpen == open) return;
            IsShopOpen = open;
            if (open)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                AnimeAudioManager.PlaySpellEquip(0);
            }
        }

        public static void SpawnFloatingText(Vector3 worldPos, string text, Color color, float duration = 0.95f)
        {
            if (Instance == null) return;
            Instance.popups.Add(new FloatingPopup
            {
                worldPos = worldPos,
                text = text,
                color = color,
                elapsed = 0f,
                duration = duration
            });
        }

        private void RefreshRefs()
        {
            if (playerController == null) playerController = FindAnyObjectByType<Karlson2DController>();
            if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerCombatHealth>();
            if (spellManager == null) spellManager = FindAnyObjectByType<SpellManager>();
            if (pickaxeController == null) pickaxeController = FindAnyObjectByType<MiningToolController>();
            if (mainCam == null) mainCam = Camera.main;
        }

        private void Update()
        {
            if (IsShopOpen && Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
            {
                SetShopOpen(false);
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = popups[i];
                p.elapsed += dt;
                p.worldPos.y += dt * 1.45f;
                if (p.elapsed >= p.duration)
                    popups.RemoveAt(i);
                else
                    popups[i] = p;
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
            if (bigGoldStyle != null) return;

            bigGoldStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            bigGoldStyle.normal.textColor = new Color(1.0f, 0.88f, 0.30f, 1f);

            labelBoldStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            labelBoldStyle.normal.textColor = new Color(0.95f, 0.96f, 0.98f, 0.96f);

            subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            subLabelStyle.normal.textColor = new Color(0.76f, 0.86f, 0.96f, 0.92f);

            centerBoldStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            centerBoldStyle.normal.textColor = Color.white;

            popupStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            shopHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            shopHeaderStyle.normal.textColor = new Color(1f, 0.92f, 0.65f, 1f);

            shopCardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };

            shopCardDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
            shopCardDescStyle.normal.textColor = new Color(0.84f, 0.88f, 0.94f, 0.95f);

            buyButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerLeft
            };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.80f);
        }

        private void OnGUI()
        {
            if (GamePauseMenu.IsPaused) return;
            EnsureStyles();
            RefreshRefs();

            DrawFloatingPopups();
            DrawSurfaceWorldPrompts();
            DrawTopLeftMiningCard();
            DrawTopRightDepthAndBiomeCard();
            DrawBottomCompactAbilityBar();

            if (IsShopOpen)
                DrawUpgradeShopModal();
        }

        private void DrawFloatingPopups()
        {
            if (mainCam == null || popups.Count == 0) return;

            for (int i = 0; i < popups.Count; i++)
            {
                FloatingPopup p = popups[i];
                Vector3 sp = mainCam.WorldToScreenPoint(p.worldPos);
                if (sp.z <= 0f) continue;

                float alpha = 1f - Mathf.Clamp01((p.elapsed - p.duration * 0.45f) / (p.duration * 0.55f));
                float gx = sp.x - 110f;
                float gy = (Screen.height - sp.y) - 14f;

                popupStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.78f);
                GUI.Label(new Rect(gx + 1.5f, gy + 1.5f, 220f, 26f), p.text, popupStyle);

                popupStyle.normal.textColor = new Color(p.color.r, p.color.g, p.color.b, alpha);
                GUI.Label(new Rect(gx, gy, 220f, 26f), p.text, popupStyle);
            }
        }

        private void DrawSurfaceWorldPrompts()
        {
            if (IsShopOpen || mainCam == null || SurfaceMiningHub.Instance == null) return;
            SurfaceMiningHub hub = SurfaceMiningHub.Instance;
            MiningProgressionManager prog = MiningProgressionManager.Instance;

            DrawWorldSign(hub.forgePos + new Vector3(0f, 4.45f, 1.2f),
                hub.IsPlayerNearForge ? "[E] OPEN UPGRADE FORGE!" : "UPGRADE FORGE [E]",
                hub.IsPlayerNearForge ? new Color(1f, 0.88f, 0.30f) : new Color(0.95f, 0.85f, 0.65f));

            string sellText = (prog != null && prog.HasOreInBackpack)
                ? $"SELL PAD (+${prog.BackpackEstimatedValue})"
                : "AUTO-SELL PAD";
            DrawWorldSign(hub.sellPadPos + new Vector3(0f, 2.55f, 0.5f),
                sellText,
                (prog != null && prog.HasOreInBackpack) ? new Color(1f, 0.92f, 0.28f) : new Color(0.85f, 0.94f, 0.98f));

            DrawWorldSign(hub.shaftCenterPos + new Vector3(0f, 5.25f, 1.0f),
                "▼ MINE SHAFT ▼",
                new Color(0.45f, 0.96f, 1.0f));

            // Draw crisp Waystone Fast-Travel prompts (SteamWorld Dig 2 Pneumatube signs!)
            for (int i = 0; i < ArcaneWaystone.AllWaystones.Count; i++)
            {
                ArcaneWaystone ws = ArcaneWaystone.AllWaystones[i];
                if (ws == null) continue;
                if (ws.isSurfaceReturnPad)
                {
                    ArcaneWaystone deep = ArcaneWaystone.GetDeepestUnlockedUnderground();
                    string txt = deep != null
                        ? (ws.IsPlayerNearby ? $"[E] WARP TO -{deep.depthMeters}m {deep.stationName.ToUpper()}!" : $"WAYSTONE (-{deep.depthMeters}m)")
                        : "WAYSTONE (FIND ONE BELOW)";
                    DrawWorldSign(ws.transform.position + new Vector3(0f, 3.2f, 0.6f), txt,
                        deep != null ? new Color(0.32f, 0.96f, 1f) : new Color(0.70f, 0.76f, 0.85f));
                }
                else if (ws.IsPlayerNearby || ws.isUnlocked)
                {
                    string txt = ws.IsPlayerNearby
                        ? "[E] WARP TO SURFACE SELL PAD!"
                        : $"WAYSTONE: {ws.stationName.ToUpper()}";
                    DrawWorldSign(ws.transform.position + new Vector3(0f, 3.1f, 0.6f), txt, new Color(0.32f, 0.96f, 1f));
                }
            }
        }

        private void DrawWorldSign(Vector3 worldPos, string text, Color col)
        {
            Vector3 sp = mainCam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f || sp.x < -120f || sp.x > Screen.width + 120f || sp.y < -40f || sp.y > Screen.height + 40f) return;

            float w = Mathf.Max(148f, text.Length * 8.2f + 22f);
            float h = 24f;
            float gx = sp.x - w * 0.5f;
            float gy = (Screen.height - sp.y) - h * 0.5f;

            GUI.color = new Color(0.06f, 0.08f, 0.14f, 0.72f);
            GUI.DrawTexture(new Rect(gx, gy, w, h), whiteTex);
            GUI.color = col;
            GUI.DrawTexture(new Rect(gx, gy + h - 2f, w, 2f), whiteTex);
            GUI.color = Color.white;

            centerBoldStyle.normal.textColor = col;
            GUI.Label(new Rect(gx, gy, w, h), text, centerBoldStyle);
        }

        private void DrawTopLeftMiningCard()
        {
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            if (prog == null) return;

            float x = 18f;
            float y = 16f;
            float w = 264f;
            float h = 104f;

            // Card backdrop
            GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.74f);
            GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);
            GUI.color = new Color(1f, 0.84f, 0.30f, 0.85f);
            GUI.DrawTexture(new Rect(x, y, w, 2.5f), whiteTex);
            GUI.color = Color.white;

            // Row 1: Gold Counter + Surface Shop Shortcut button
            GUI.Label(new Rect(x + 12f, y + 6f, 155f, 28f), $"$ {prog.Gold:N0}", bigGoldStyle);

            if (playerController != null && playerController.transform.position.y >= -1.8f && !IsShopOpen)
            {
                GUI.backgroundColor = new Color(1f, 0.76f, 0.22f);
                if (GUI.Button(new Rect(x + w - 94f, y + 9f, 84f, 24f), "FORGE [B]", buyButtonStyle))
                    SetShopOpen(true);
                GUI.backgroundColor = Color.white;
            }

            // Row 2: Backpack Fill Bar
            float fill01 = prog.BackpackCapacity > 0 ? Mathf.Clamp01(prog.BackpackCount / (float)prog.BackpackCapacity) : 0f;
            bool full = prog.IsBackpackFull;
            float pulse = full ? (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 8f)) : 1f;

            string bagText = full
                ? $"BAG FULL! ({prog.BackpackCount}/{prog.BackpackCapacity}) — SELL AT SURFACE!"
                : $"BACKPACK  {prog.BackpackCount} / {prog.BackpackCapacity}   (+${prog.BackpackEstimatedValue})";
            subLabelStyle.normal.textColor = full ? new Color(1f, 0.56f, 0.22f, pulse) : new Color(0.84f, 0.92f, 1f, 0.95f);
            GUI.Label(new Rect(x + 12f, y + 36f, w - 24f, 18f), bagText, subLabelStyle);

            Rect barBg = new Rect(x + 12f, y + 55f, w - 24f, 10f);
            GUI.color = new Color(1f, 1f, 1f, 0.14f);
            GUI.DrawTexture(barBg, whiteTex);
            GUI.color = full ? new Color(1f, 0.42f, 0.16f, pulse) : Color.Lerp(new Color(0.28f, 0.88f, 0.98f), new Color(1f, 0.84f, 0.24f), fill01);
            GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * fill01, barBg.height), whiteTex);
            GUI.color = Color.white;

            // Row 3: Pickaxe Tier + Compact Health Pips
            Color pickCol = MiningProgressionManager.GetPickaxeAccentColor(prog.PickaxeTier);
            subLabelStyle.normal.textColor = pickCol;
            GUI.Label(new Rect(x + 12f, y + 72f, 150f, 20f), $"T{prog.PickaxeTier} {MiningProgressionManager.GetPickaxeNameForTier(prog.PickaxeTier)}", subLabelStyle);

            if (playerHealth != null)
            {
                int hpMax = playerHealth.maxHealth;
                float pipW = 11f;
                float pipGap = 3.5f;
                float startX = x + w - 12f - hpMax * (pipW + pipGap);
                for (int i = 0; i < hpMax; i++)
                {
                    Rect pr = new Rect(startX + i * (pipW + pipGap), y + 77f, pipW, 9f);
                    GUI.color = i < playerHealth.CurrentHealth ? new Color(0.32f, 0.95f, 0.58f, 0.96f) : new Color(0.30f, 0.22f, 0.26f, 0.5f);
                    GUI.DrawTexture(pr, whiteTex);
                }
                GUI.color = Color.white;
            }
        }

        private void DrawTopRightDepthAndBiomeCard()
        {
            if (playerController == null) return;
            MiningProgressionManager prog = MiningProgressionManager.Instance;

            float depthMeters = Mathf.Max(0f, -playerController.transform.position.y);
            bool underground = depthMeters >= 1.2f;
            MineBiome biome = MiningCatalog.GetBiomeForDepthMeters(depthMeters);
            Color accent = underground ? MiningCatalog.GetBiomeAccentColor(biome) : new Color(0.55f, 0.94f, 0.45f);

            float w = 224f;
            float h = 68f;
            float x = Screen.width - w - 18f;
            float y = 16f;

            GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.72f);
            GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(x, y, w, 2.5f), whiteTex);
            GUI.color = Color.white;

            string depthTitle = underground ? $"DEPTH   -{Mathf.FloorToInt(depthMeters)}m" : "SURFACE MEADOW";
            labelBoldStyle.alignment = TextAnchor.MiddleRight;
            labelBoldStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(x + 10f, y + 6f, w - 20f, 22f), depthTitle, labelBoldStyle);

            subLabelStyle.alignment = TextAnchor.MiddleRight;
            subLabelStyle.normal.textColor = accent;
            string biomeTxt = underground ? MiningCatalog.GetBiomeDisplayName(biome) : "Safe Hub • Auto-Sell & Forge";
            GUI.Label(new Rect(x + 10f, y + 26f, w - 20f, 18f), biomeTxt, subLabelStyle);

            if (prog != null)
            {
                subLabelStyle.normal.textColor = new Color(0.75f, 0.80f, 0.88f, 0.86f);
                GUI.Label(new Rect(x + 10f, y + 44f, w - 20f, 20f), $"BEST DEPTH: {prog.MaxDepthMeters}m  •  GEODES: {prog.GeodesCleaved}", subLabelStyle);
            }

            labelBoldStyle.alignment = TextAnchor.MiddleLeft;
            subLabelStyle.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawBottomCompactAbilityBar()
        {
            if (IsShopOpen) return;

            // 1. Flight Fuel / Super Jump live bar above the compact 2-spell slots
            if (playerController != null)
            {
                if (playerController.SuperJumpCharge > 0.05f)
                {
                    DrawBottomGauge(playerController.SuperJumpCharge,
                        playerController.SuperJumpCharge >= 0.99f ? "SUPER JUMP MAX! RELEASE [SPACE]" : "HOLD [SPACE] TO CHARGE SUPER JUMP...",
                        new Color(0.32f, 0.88f, 1f), new Color(1f, 0.88f, 0.28f));
                }
                else if (playerController.IsFlying || playerController.FlightManaNormalized < 0.99f)
                {
                    string lbl = playerController.IsFlying ? "ARCANE FLIGHT [Q EXIT]  •  [SHIFT] BOOST" : "FLIGHT FUEL (RECHARGES ON SURFACE)";
                    DrawBottomGauge(playerController.FlightManaNormalized, lbl,
                        new Color(0.60f, 0.18f, 0.88f), new Color(0.98f, 0.32f, 0.68f));
                }
            }

            // 2. Compact Bottom Center Ability Bar: [LMB] Pickaxe | [1] Cleave | [2] Shock-Vac (+ [T] Recall if unlocked)
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            bool showRecall = prog != null && prog.RecallUnlocked;
            int cardCount = showRecall ? 4 : 3;
            float cardW = 132f;
            float cardH = 48f;
            float gap = 10f;
            float totalW = cardCount * cardW + (cardCount - 1) * gap;
            float startX = (Screen.width - totalW) * 0.5f;
            float startY = Screen.height - cardH - 28f;

            // Slot 0: Pickaxe
            Color pickCol = prog != null ? MiningProgressionManager.GetPickaxeAccentColor(prog.PickaxeTier) : Color.white;
            string pickSub = (prog != null && prog.HasSeismicCombo) ? $"Seismic {((pickaxeController != null ? pickaxeController.SeismicComboCounter % 4 : 0) + 1)}/4" : $"Tier {(prog != null ? prog.PickaxeTier : 1)}";
            DrawAbilityCard(new Rect(startX, startY, cardW, cardH), "LMB", "Pickaxe", pickSub, pickCol, true, 0f);

            // Slot 1: Geode Cleave
            SpellBase cleave = (spellManager != null && spellManager.spellSlots.Length > 0) ? spellManager.spellSlots[0] : null;
            bool cleaveActive = spellManager != null && spellManager.ActiveSpell == cleave && cleave != null;
            DrawAbilityCard(new Rect(startX + (cardW + gap), startY, cardW, cardH), "1", "Cleave (RMB)",
                cleave != null && cleave.IsOnCooldown ? $"CD {cleave.CooldownRemaining:0.0}s" : $"x{(prog != null ? prog.CleaveJackpotMultiplier : 2f):0.0} Geode",
                new Color(1f, 0.52f, 0.16f), cleaveActive, cleave != null ? cleave.CooldownNormalized : 0f);

            // Slot 2: Shock Vacuum (Aard)
            SpellBase aard = (spellManager != null && spellManager.spellSlots.Length > 1) ? spellManager.spellSlots[1] : null;
            bool aardActive = spellManager != null && spellManager.ActiveSpell == aard && aard != null;
            DrawAbilityCard(new Rect(startX + 2 * (cardW + gap), startY, cardW, cardH), "2", "Vacuum (RMB)",
                aard != null && aard.IsOnCooldown ? $"CD {aard.CooldownRemaining:0.0}s" : "Pull & Blast",
                new Color(0.32f, 0.88f, 1f), aardActive, aard != null ? aard.CooldownNormalized : 0f);

            if (showRecall)
            {
                float cd = pickaxeController != null ? pickaxeController.RecallCooldownRemaining : 0f;
                float cd01 = prog.RecallCooldown > 0.01f ? Mathf.Clamp01(cd / prog.RecallCooldown) : 0f;
                DrawAbilityCard(new Rect(startX + 3 * (cardW + gap), startY, cardW, cardH), "T", "Recall",
                    cd > 0.05f ? $"CD {cd:0.0}s" : "To Surface",
                    new Color(0.38f, 0.98f, 0.68f), cd <= 0.05f, cd01);
            }

            // Crisp single-line bottom-left reminder
            string hint = "[LMB] Mine  |  [RMB] Geode Cleave / Shock-Vac  |  [Q + Shift] Fly & Boost  |  [S in Air] Meteor Drill  |  [E/B] Upgrade Forge";
            GUI.Label(new Rect(18f, Screen.height - 24f, Screen.width - 190f, 20f), hint, hintStyle);
        }

        private void DrawBottomGauge(float normalized, string label, Color lowCol, Color highCol)
        {
            float barW = 240f;
            float barH = 10f;
            float bx = (Screen.width - barW) * 0.5f;
            float by = Screen.height - 106f;

            GUI.color = new Color(0.05f, 0.06f, 0.12f, 0.78f);
            GUI.DrawTexture(new Rect(bx - 3f, by - 3f, barW + 6f, barH + 6f), whiteTex);
            GUI.color = Color.Lerp(lowCol, highCol, normalized);
            GUI.DrawTexture(new Rect(bx, by, barW * Mathf.Clamp01(normalized), barH), whiteTex);
            GUI.color = Color.white;

            centerBoldStyle.normal.textColor = Color.Lerp(highCol, Color.white, 0.35f);
            GUI.Label(new Rect(bx - 60f, by - 21f, barW + 120f, 18f), label, centerBoldStyle);
        }

        private void DrawAbilityCard(Rect r, string key, string title, string sub, Color accent, bool selected, float cd01)
        {
            GUI.color = selected ? new Color(0.11f, 0.13f, 0.20f, 0.88f) : new Color(0.05f, 0.07f, 0.11f, 0.68f);
            GUI.DrawTexture(r, whiteTex);

            if (cd01 > 0.01f)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.58f);
                GUI.DrawTexture(new Rect(r.x, r.yMax - r.height * cd01, r.width, r.height * cd01), whiteTex);
            }

            GUI.color = selected ? accent : new Color(accent.r, accent.g, accent.b, 0.35f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, selected ? 3f : 1.5f), whiteTex);
            GUI.color = Color.white;

            subLabelStyle.normal.textColor = selected ? accent : new Color(0.72f, 0.78f, 0.86f, 0.85f);
            GUI.Label(new Rect(r.x + 8f, r.y + 6f, r.width - 14f, 18f), $"[{key}] {title}", subLabelStyle);

            subLabelStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f, 0.88f);
            GUI.Label(new Rect(r.x + 8f, r.y + 24f, r.width - 14f, 18f), sub, subLabelStyle);
        }

        private void DrawUpgradeShopModal()
        {
            MiningProgressionManager prog = MiningProgressionManager.Instance;
            if (prog == null) return;

            // Dimmed backdrop
            GUI.color = new Color(0.03f, 0.05f, 0.10f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), whiteTex);
            GUI.color = Color.white;

            float panelW = Mathf.Min(820f, Screen.width - 48f);
            float panelH = Mathf.Min(560f, Screen.height - 48f);
            float px = (Screen.width - panelW) * 0.5f;
            float py = (Screen.height - panelH) * 0.5f;

            // Main forge modal frame
            GUI.color = new Color(0.08f, 0.10f, 0.16f, 0.97f);
            GUI.DrawTexture(new Rect(px, py, panelW, panelH), whiteTex);
            GUI.color = new Color(1.0f, 0.78f, 0.24f, 0.95f);
            GUI.DrawTexture(new Rect(px, py, panelW, 3.5f), whiteTex);
            GUI.DrawTexture(new Rect(px, py + panelH - 2.5f, panelW, 2.5f), whiteTex);
            GUI.color = Color.white;

            // Header
            GUI.Label(new Rect(px + 22f, py + 14f, 340f, 34f), "THE ARCANE MINING FORGE", shopHeaderStyle);

            bigGoldStyle.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(px + panelW - 310f, py + 15f, 200f, 32f), $"$ {prog.Gold:N0}", bigGoldStyle);
            bigGoldStyle.alignment = TextAnchor.MiddleLeft;

            GUI.backgroundColor = new Color(0.95f, 0.35f, 0.30f);
            if (GUI.Button(new Rect(px + panelW - 96f, py + 16f, 76f, 30f), "CLOSE", buyButtonStyle))
                SetShopOpen(false);
            GUI.backgroundColor = Color.white;

            // 2-Column Grid of all 8 juicy upgrades
            float gridTop = py + 60f;
            float pad = 18f;
            float colGap = 14f;
            float rowGap = 10f;
            float cardW = (panelW - pad * 2f - colGap) * 0.5f;
            float cardH = (panelH - 122f - rowGap * 3f) * 0.25f;

            for (int i = 0; i < 8; i++)
            {
                UpgradeKind kind = (UpgradeKind)i;
                UpgradeInfo info = prog.GetUpgradeInfo(kind);
                int col = i % 2;
                int row = i / 2;

                Rect cr = new Rect(px + pad + col * (cardW + colGap), gridTop + row * (cardH + rowGap), cardW, cardH);

                GUI.color = new Color(0.12f, 0.15f, 0.23f, 0.95f);
                GUI.DrawTexture(cr, whiteTex);
                GUI.color = info.accentColor;
                GUI.DrawTexture(new Rect(cr.x, cr.y, 4f, cr.height), whiteTex);
                GUI.color = Color.white;

                shopCardTitleStyle.normal.textColor = info.accentColor;
                GUI.Label(new Rect(cr.x + 12f, cr.y + 6f, cr.width - 134f, 22f), $"{info.title}  (Lv {info.level}/{info.maxLevel})", shopCardTitleStyle);

                GUI.Label(new Rect(cr.x + 12f, cr.y + 26f, cr.width - 134f, 32f), info.subtitle, shopCardDescStyle);

                subLabelStyle.normal.textColor = new Color(0.75f, 0.95f, 0.82f, 0.96f);
                GUI.Label(new Rect(cr.x + 12f, cr.y + cr.height - 24f, cr.width - 134f, 20f), $"Now: {info.currentStatText}  →  {info.nextStatText}", subLabelStyle);

                // Buy button
                Rect btnRect = new Rect(cr.xMax - 114f, cr.y + (cr.height - 38f) * 0.5f, 102f, 38f);
                bool isMax = info.level >= info.maxLevel;
                bool canAfford = !isMax && prog.Gold >= info.nextCost;

                GUI.enabled = canAfford;
                GUI.backgroundColor = isMax
                    ? new Color(0.28f, 0.65f, 0.42f)
                    : (canAfford ? new Color(1.0f, 0.78f, 0.22f) : new Color(0.35f, 0.38f, 0.46f));

                string btnText = isMax ? "MAXED ★" : $"BUY\n${info.nextCost:N0}";
                if (GUI.Button(btnRect, btnText, buyButtonStyle))
                {
                    prog.TryBuyUpgrade(kind);
                }
                GUI.enabled = true;
                GUI.backgroundColor = Color.white;
            }

            // Bottom Footer: Stats + "Generate Fresh Mine" button
            float footY = py + panelH - 46f;
            subLabelStyle.normal.textColor = new Color(0.80f, 0.86f, 0.94f, 0.92f);
            GUI.Label(new Rect(px + 20f, footY + 6f, 430f, 24f),
                $"Blocks Mined: {prog.BlocksMined:N0}   •   Geodes Cleaved: {prog.GeodesCleaved}   •   Lifetime Gold: ${prog.TotalGoldEarned:N0}", subLabelStyle);

            GUI.backgroundColor = new Color(0.32f, 0.75f, 1.0f);
            if (GUI.Button(new Rect(px + panelW - 210f, footY + 2f, 190f, 32f), "GENERATE FRESH MINE", buyButtonStyle))
            {
                if (MineWorldGrid.Instance != null)
                {
                    MineWorldGrid.Instance.GenerateMine(Random.Range(100, 999999));
                    if (CombatArenaManager.Instance != null)
                        CombatArenaManager.Instance.ShowBanner("FRESH CAVERNS & GEODES GENERATED!", new Color(0.38f, 0.92f, 1f), 1.8f);
                    SetShopOpen(false);
                }
            }
            GUI.backgroundColor = Color.white;
        }
    }
}
