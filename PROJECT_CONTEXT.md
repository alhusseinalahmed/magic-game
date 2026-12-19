# Project Context: Casual Arcane Mining Game ("Magic Game")

## 1. High-Level Vision & Gameplay Feel
- **Genre & Perspective:** Addictive **2.5D Casual Arcane Mining Game** (*SteamWorld Dig 2* / *A Game About Digging A Hole* / *Motherload* inspired) built in **Unity 6 URP**. All characters, zombies, blocks, and structures are stylized 3D low-poly/anime, strictly locked to the **2D XY gameplay plane (`Z = 0`)**.
- **Core Loop:**
  1. Drop down the **Timber Mine Entrance Shaft** from the sunlit Ghibli meadow into a procedural 84m × 126m chunked 3D destructible block grid spanning **4 Depth Biomes** (*Sunlit Topsoil → Mossy Crystal Caverns → Obsidian Deeps → The Arcane Core*).
  2. Dig with an **Upgradeable 3D Pickaxe (`Hold LMB`)** featuring randomized Mixamo swings, tactile block cracks, and an automatic every-4th-swing **Seismic Shockwave Finisher**.
  3. Discover **Giant Sliceable Crystal Geodes**, hidden **Ancient Relic Caches**, **Arcane Waystones** (fast-travel checkpoints at `-24m`, `-54m`, `-86m`), and **4 Buried Treasure Vaults** guarded by Mixamo-rigged **Zombie Vault Guardians**.
  4. Use **Geode Cleave (`1 + RMB`)** to slice Giant Geodes cleanly in half (`MeshSlicer` + Voronoi molten seam) for **2×–5× Jackpot Gem Fountains**, **Shock-Vacuum (`2 + RMB`)** to pull scattered gems & break shields, **Meteor Drill (`S` in air)** to slam straight down through rock layers, and **Arcane Wings (`Q` + `Shift` Boost)** to rocket back up to the surface!
  5. Step onto the **Auto-Sell Ore Crusher Pad** for a rapid-fire gem-to-gold fountain, then open the **Upgrade Forge (`E` / `B`)** to buy 8 multi-tier upgrades (auto-saved to JSON).

---

## 2. Technical Environment & Hard Constraints
- **Unity Version & Pipeline:** **Unity 6 (`6000.7.0f1`)** with **URP**, `renderScale = 1.0`, `4× MSAA`, HDR + Bloom + SMAA High.
- **API Rules:** Use `rb.linearVelocity`, `FindAnyObjectByType`, `FindObjectsByType<T>()`, New Input System (`UnityEngine.InputSystem`) ONLY, `RigidbodyConstraints.FreezePositionZ`, and `[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]` + `partial class` for classes with static fields.
- **Active Scene:** `Assets/Scenes/SmallMagicMeadow.unity` (Surface Hub + Underground Mine).
- **Version Control:** Git + GitHub (`https://github.com/alhusseinalahmed/magic-game`, `main`).

---

## 3. Core Codebase (`Assets/_Scripts/`)
### Mining Systems (`Assets/_Scripts/Mining/`)
- **`MiningTypes.cs`**: Block types, 7 ore tiers (`Copper` → `CoreShard`), `AncientRelic`, and 4 depth biomes.
- **`MineWorldGrid.cs`**: Chunked (`6×6`) 3D destructible grid with beveled toon blocks, visual crack stages on damaged blocks, glowing protruding ore crystals, recessed biome cavern backwalls, cave crystal props, Waystones, Relic caches, Giant Geodes, and 4 Buried Treasure Vaults + Ancient Core Chamber.
- **`MiningToolController.cs`**: Procedurally constructed Tier 1–6 glowing 3D Pickaxe aligned to the player's `RightHand` palm grip basis, driving randomized Layer-1 Mixamo swings (`PickSwing 0..3`), 8-directional mouse mining, Guardian melee combat, Seismic finishers, and `[T]` Surface Recall Warp.
- **`MiningProgressionManager.cs`**: Gold economy, backpack inventory, 8 multi-tier upgrades, depth milestones, and JSON save/load (`magic_mining_save.json`).
- **`OrePickup.cs`**, **`GiantCrystalGeode.cs`**, **`ArcaneWaystone.cs`**, **`SurfaceMiningHub.cs`**, **`MiningHUDAndShopUI.cs`**.

### Movement, Spells, Enemies & Polish
- **`Karlson2DController.cs`**: Snappy 2.5D movement, double jump, wall-slide/wall-jump, crouch/slide, Super Charge Jump, Meteor Drill (`S` in air), Arcane Flight (`Q`) + Supersonic Boost (`Shift`), optional Idle Slow-Mo (off by default).
- **`CleaveSpell.cs`**, **`AardSpell.cs`**, **`SpellManager.cs`**, **`MeshSlicer.cs`**, **`Sliceable.cs`**: 3D mesh slicing (supports both `SkinnedMeshRenderer` zombies & `MeshFilter` geodes) with molten cooling seam & burn-away dissolve, plus Shock-Vacuum gem pull.
- **`EnemyBaseAI.cs`**, **`ArcaneProjectile.cs`**, **`ZombieEnemyBuilder.cs`**: Mixamo-rigged `Yaku J Ignite` Zombie Vault Guardians (*Cavern Stalker*, *Crystal-Cursed Husk*, *Armored Crypt Brute*) with randomized Idle (5), Attack (4), Hit (2), Walk/Run, and Wake transitions (`Assets/_Animations/Enemy/ZombieEnemy.controller`).
- **`AnimeCharacterJuice.cs`**, **`AnimeAudioManager.cs`**, **`AnimeVFXLibrary.cs`**, **`AnimeBloodFX.cs`** (crystal shard bursts + tree leaf bursts), **`SmoothCamera25D.cs`**, **`PostFXJuiceController.cs`**, **`GamePauseMenu.cs`**.
