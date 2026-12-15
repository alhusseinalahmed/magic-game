# Magic Game — 2.5D Anime Spell-Slicer

> **Playable WebGL Demo:** Built into [`docs/`](./docs/) and ready for GitHub Pages at **`https://alhusseinalahmed.github.io/magic-game/`**!

A fast-paced **2.5D anime action-platformer and spell-slicer** built in **Unity 6 (URP)**. All characters, ruins, and landscapes are rendered in 3D while gameplay physics and combat stay locked to the **2D XY plane (`Z = 0`)**.

Inspired by *Karlson 2D* (high-momentum movement & slow-mo), *Small Magic* on Patch.gg (360° time-stop Cleave slicing & sunny storybook meadow aesthetic), *The Witcher 3* (telekinetic Aard blast), *Black Clover* (Spade Kingdom & Clover wizard architecture), and *Elden Ring* (open-sky ruined church colonnades).

---

## Features

### Momentum Movement & Parkour (`Karlson2DController.cs`)
- **High-speed Rigidbody movement** with crisp ground counter-movement, coyote time, jump buffering, and variable jump height.
- **Double Jump & Wall-Slide / Wall-Jump:** Mid-air jumps with horizontal air-redirect, wall-slide speed clamping, wall-coyote time, and brief wall-jump control lock for clean chimney climbs.
- **Crouch & Momentum Slide:** Dynamic capsule resizing with headroom clearance checks and high-speed crouch-slides under low stone archways.
- **Rocket Ground-Slam (`S` / `DownArrow` in mid-air):** Accelerating meteor dive straight down with radial shockwave knockback on nearby debris.
- **Idle Slow-Mo:** Subtle *Superhot*-style time dilation when standing still on the ground.

### Modular Spell System (`SpellManager.cs`, Slots `1`–`9`)
- **Slot `1` — Cleave (`CleaveSpell.cs` & `MeshSlicer.cs`):**
  - Hold **Right-Click** to freeze time (`Time.timeScale = 0.01f`), desaturate/focus the camera, and draw a 360° crackling plasma cut line.
  - Release to slice any `Sliceable` static mesh or animated Mixamo `SkinnedMeshRenderer` along that exact plane, sealing the interior cross-section with a procedural Voronoi **molten cooling seam** (`AnimeMoltenSeam.shader`), lifting & hanging the upper severed half (`CleaveHangEffect`), and enabling recursive mid-air re-slicing.
- **Slot `2` — Aard (`AardSpell.cs`):**
  - Hold **Right-Click** to charge an aimed telekinetic cone; release to launch sliced debris and physics props with dual expanding **URP screen-space air-warp crescent shockwaves** (`AnimeShockwaveDistort.shader`) and arcane debris disintegration pops (`AardDebrisDissolver`).

### Hybrid Anime Animation, VFX & Procedural Audio
- **Mixamo + Procedural IK Hybrid (`AnimeCharacterJuice.cs`):**
  - Velocity-synced run cycle (`RunSpeedMult`), spring squash & stretch, turnaround skid dust, weighty landing knee-dip IK, procedural crouch knee-bend IK, clean low-slide pose hold, hip-centered 360° double-jump front-flip, 2-hand wall-brace IK, 3-point superhero ground-slam landing pose, 360° procedural Cleave hand swipe & Aard aim IK, and Fresnel anime afterimage ghosts.
- **Custom URP HLSL Shaders (`Assets/_Shaders/`):**
  - `AnimeEnergySlash`, `AnimeShockwaveDistort`, `AnimeSoftParticle`, `AnimeMoltenSeam`, `AnimeAfterimage`, `GothicCastleBrick`, `StylizedLowPolyToon`, `WindSwayMeadowGrass` (real-time GPU grass reaction to player boots, Aard, Cleave, and Ground-Slam!), `SunlitFoliageToon`, `SunnyMeadowSkybox`, `GoldenHourMagicSkybox`, and `CozySunbeam`.
- **Procedural Anime SFX (`AnimeAudioManager.cs`):**
  - Auto-bootstrapped 44.1 kHz DSP sound synthesizer with 14 pooled voices + 3 loop channels covering every spell, slice impact, ground-slam, footstep, skid, and slide (with optional Inspector `AudioClip` overrides).

---

## Controls

| Action | Input |
|---|---|
| Move Left / Right | `A` / `D` or `Left` / `Right` |
| Jump / Double Jump / Wall-Jump | `Space`, `W`, or `Up` |
| Super Charge Jump (grounded) | Hold `S` / `C` / `Ctrl` + `Space` |
| Crouch / Momentum Slide (grounded) | `Left Ctrl`, `C`, `S`, or `Down` |
| Rocket Ground-Slam (airborne) | `S` or `Down` |
| Equip Spell Slot | `1`–`9` (`1` = Cleave, `2` = Aard) |
| Aim & Cast Active Spell | Hold & Release **Right-Click** |
| Summon Next Wave | `G` (or `F` at Ruined Church Altar) |
| Instant Respawn & Reset | `R` |
| Pause Menu & Controls | `Esc` or `P` |

---

## Scenes (`Assets/Scenes/`)
- **`SmallMagicMeadow.unity`** — 100m sunlit Ghibli/fairytale wildflower meadow with ~18,000 GPU-reactive slender grass blades, Tudor cottage, spinning hillside windmill, sunlit leafy trees, pale limestone ruins, and an *Elden Ring*-inspired open-sky **Ruined Church** with a Golden Grace shrine & Belltower wall-jump chimney.
- **`SpadeKingdomRamparts.unity`** — *Black Clover* Spade Kingdom-inspired gothic castle-brick viaduct ramparts at crimson-amber dusk with pointed arches, roaring iron fire braziers, frost & crimson crystals, drifting snow, and a needle-spired dark citadel skyline.
- **`WizardCourtyard.unity`** — Cozy low-poly golden-hour wizard training courtyard with floating crystal sky islands and Clover-style citadel towers.
- **`Main.unity`** — Original minimal test sandbox.

---

## Technical Requirements & Architecture
- **Engine:** Unity 6 (`6000.7.0f1`) — Universal Render Pipeline (URP) with HDR, Depth Texture, Opaque Texture, and ACES Post-Processing enabled.
- **Input:** Unity New Input System (`UnityEngine.InputSystem`) only.
- **Physics:** 3D PhysX locked to `Z = 0` (`RigidbodyConstraints.FreezePositionZ`), using `rb.linearVelocity` and `FindAnyObjectByType` / `FindFirstObjectByType`.
- **Layers:** `Ground` (terrain, ruins, walls) and `Sliceable` (destructible props, columns, crates, enemies).

---

## Getting Started
1. Open this folder in **Unity Hub** using **Unity 6 (`6000.7.0f1` or newer)**.
2. Open `Assets/Scenes/SmallMagicMeadow.unity` (or any scene under `Assets/Scenes/`).
3. Press **Play** — `AnimeVFXLibrary` and `AnimeAudioManager` bootstrap automatically at runtime.
4. *(Optional)* Regenerate procedural environments anytime from the top menu:
   - **Magic Game → Build Small Magic Sunny Meadow Scene**
   - **Magic Game → Build Spade Kingdom Gothic Ramparts Scene**
   - **Magic Game → Build Golden-Hour Wizard Courtyard Scene**
