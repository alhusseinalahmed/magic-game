# Project Context: 2.5D Anime Spell-Slicer ("Magic Game")

## 1. High-Level Vision & Gameplay Feel
- **Genre & Perspective:** Fast-paced **2.5D Action-Platformer / Spell-Slicer**. All characters, enemies, and level geometry are 3D (URP), but gameplay physics and movement are strictly constrained to the **2D XY plane (`Z = 0`)**.
- **Movement Inspiration (*Karlson 2D* by Dani):** High-speed Rigidbody momentum, crisp counter-movement stopping friction, coyote time, jump buffering, variable jump height, wall-jumping, momentum crouch-sliding under obstacles, and *Superhot*-style slow-motion (`Time.timeScale` slowdown) when idling on the ground.
- **Spell #1 — Cleave (Inspired by *Small Magic* on Patch.gg):** Holding Right-Click freezes time (`Time.timeScale = 0.01f`), zooms/desaturates the camera, and lets the player draw a 360° glowing HDR cut line across the screen. Releasing slices any `Sliceable` prop or animated Mixamo enemy along that exact plane, caps the interior cross-section with a white-hot emissive seam that cools into a glowing orange ember, and applies *Small Magic*'s **lift-and-hang physics** (`CleaveHangEffect`) to the upper severed piece. Sliced chunks remain `Sliceable` so they can be re-sliced mid-air.
- **Spell #2 — Aard (Inspired by *The Witcher 3*):** A directional cone telekinetic force blast that launches sliced debris, physics props, and enemies across the arena with expanding HDR shockwave arcs, then dissolves sliced debris chunks into cyan sparks (`AardDebrisDissolver`) so rubble never clogs the player's path.
- **Spell Hotbar (`1`–`9`):** Modular loadout system where keys `1`–`9` equip spells and **Right-Click** casts the active spell (`1` = Cleave, `2` = Aard, `3`–`9` open for future spells).
- **Aesthetic & Animation Philosophy:** Snappy, kinetic, **anime-style** motion rather than realism—spring-driven squash & stretch on jumps/landings, velocity lean, glowing HDR hand trails, dynamic FOV/tilt/shake camera, and reactive URP post-processing.

---

## 2. Technical Environment & Hard Constraints
- **Unity Version & Pipeline:** **Unity 6** using **Universal Render Pipeline (URP)** with Post-Processing enabled.
  - *API Rule:* Always use **`rb.linearVelocity`** (never deprecated `rb.velocity`) and **`FindFirstObjectByType`** (never `FindObjectOfType`).
- **Input System:** **New Input System ONLY** (`UnityEngine.InputSystem` — `Keyboard.current` and `Mouse.current`). Legacy `UnityEngine.Input` is disabled in Player Settings and throws `InvalidOperationException`.
- **2.5D Plane & Physics:**
  - Gameplay plane is `Z = 0`.
  - Player and sliced rigidbodies use `RigidbodyConstraints.FreezePositionZ`.
  - Player uses a runtime zero-friction `PhysicsMaterial` on its `CapsuleCollider` so slides never snag.
- **Layers:**
  - `Ground`: Floors, platforms, and walls.
  - `Sliceable`: Destructible props, pillars, and enemies.
- **Materials (`Assets/`):**
  - `CleaveSlashMat`: `Universal Render Pipeline/Particles/Unlit` (Transparent, **Additive**) used by all HDR slash lines, shockwave arcs, particles, and hand trails.
  - `CleaveCapMat`: HDR emissive orange material applied to sliced cross-section caps.

---

## 3. Existing Codebase (`Assets/_Scripts/`)

### Core Movement & Juice
- **`Karlson2DController.cs`** *(on `Player` root)*:
  - Rigidbody-driven horizontal acceleration, air control, ground counter-movement, extra gravity, coyote time, jump buffer, wall-jump, crouch headroom check, momentum slide, and idle slow-mo (`enableIdleSlowMo`).
  - Exposes `public bool isCleaveTimeStopped` (pauses idle slow-mo while Cleave freezes time) and `public void SetFacingDirection(float directionX)` (rotates `visualRoot` to `Y = +90` or `-90`).
  - Calls `AnimeCharacterJuice.OnJumpStretch()` and `OnLandSquash(float impactSpeed)`.
- **`AnimeCharacterJuice.cs`** *(on Mixamo character child object alongside `Animator`)*:
  - Spring-based local scale squash & stretch + velocity-driven Z-tilt lean.
  - Toggles `anim.updateMode = AnimatorUpdateMode.UnscaledTime` while aiming Cleave so animations don't freeze during `Time.timeScale = 0.01f`, then restores `AnimatorUpdateMode.Normal` on cast/cancel.
  - Uses `OnAnimatorIK` on layer `1` (`UpperBody`) solely for subtle head/upper-chest look-at tracking (clamped above chest height so the spine never bends downward).
  - Emits an HDR `TrailRenderer` attached to `HumanBodyBones.RightHand` on Cleave (orange) and Aard (cyan).

### Modular Spell System
- **`SpellBase.cs`**: Abstract base class defining `spellName`, `hudAccentColor`, `cooldown`, `IsOnCooldown`, `CooldownNormalized`, and virtual hooks `OnEquip()`, `OnUnequip()`, `OnSpellPressed()`, `OnSpellHeld()`, `OnSpellReleased()`, `OnSpellCancelled()`.
- **`SpellManager.cs`** *(on `Player` root)*: Holds `SpellBase[] spellSlots = new SpellBase[9]`, listens to keys `1`–`9` (and Numpad `1`–`9`), routes Right-Click (`wasPressed` / `isPressed` / `wasReleased`) and `Escape` to `ActiveSpell`, and renders a bottom-center `OnGUI` hotbar HUD with cooldown overlays.
- **`CleaveSpell.cs`** *(Slot `1`, on `Player` root)*:
  - Freezes time (`Time.timeScale = 0.01f`), projects cursor onto `Z = 0`, and draws dual-layer HDR tapered lines (`AimGlowLine`, `AimCoreLine`) + start/end diamond anchors projected onto `visualPlaneZ = -2.5f` so lines never clip inside 3D meshes.
  - On release, detects targets via `Physics.OverlapBox` across Z-depth, calls `MeshSlicer.Slice(target, midPoint, planeNormal)`, spawns persistent fading HDR slash streaks + directional spark bursts, triggers `0.045s` hit-stop, and notifies `SmoothCamera25D` and `PostFXJuiceController`.
- **`AardSpell.cs`** *(Slot `2`, on `Player` root)*:
  - Displays an aim cone on hold; on release, queries `Physics.OverlapSphere` filtered by cone angle, cancels any active `CleaveHangEffect`, applies directional impulse + spin torque, spawns 3 expanding HDR shockwave arcs + cone sparks, and attaches `AardDebrisDissolver` to `_Upper`/`_Lower` chunks so debris shrinks and pops into sparks after `0.55s`.

### Mesh Slicing & Physics
- **`Sliceable.cs`** *(on cuttable props & enemies)*:
  - Configures `canBeSliced`, `crossSectionMaterial`, `isEnemy`, and lift-hang parameters (`topHalfLiftSpeed`, `hangDuration`, `separationImpulse`).
  - `OnSliced(...)` sends `"OnEnemyCleaved"` if `isEnemy == true`, attaches `CleaveHangEffect` to `upperHalf`, and attaches `SeamEmberCooler` to both halves to cool `_EmissionColor` from white-gold HDR to orange ember.
- **`MeshSlicer.cs`** *(static utility)*:
  - Slices both static/rigidbody `MeshFilter` objects and animated Mixamo `SkinnedMeshRenderer` characters (via `BakeMesh`).
  - Splits triangles along the cut plane, generates an interior cap submesh using `crossSectionMaterial`, builds convex `MeshCollider` + `Rigidbody` (`FreezePositionZ`) pieces named `*_Upper` and `*_Lower`, attaches `Sliceable` for recursive slicing, and auto-destroys debris after `8s`.

### Camera & Post-Processing
- **`SmoothCamera25D.cs`** *(on `Main Camera`)*: Tracks `Player` using `Time.unscaledDeltaTime` `SmoothDamp` with velocity look-ahead, sprint Z-pullback + FOV boost, velocity Dutch tilt, Cleave time-stop focus zoom, directional slash kickback (`TriggerSlashImpact`), and Perlin trauma screen shake.
- **`PostFXJuiceController.cs`** *(on `Main Camera`)*: Drives URP `Volume` overrides (`TonemappingMode.ACES`, `Bloom`, `Vignette`, `ChromaticAberration`, `LensDistortion`, `ColorAdjustments`) for Cleave time-stop desaturation/vignette, impact exposure/chromatic flashes, and high-speed chromatic aberration.

---

## 4. Player Hierarchy & Animator Setup (`PlayerAnimator`)
- **Hierarchy:**
  - `Player` (Empty root: `Rigidbody`, `CapsuleCollider`, `Karlson2DController`, `SpellManager`, `CleaveSpell`, `AardSpell`)
    - `MixamoCharacter` (Child at local `(0,0,0)`, rotated `(0, 90, 0)`: `Animator` with `Apply Root Motion = false`, `AnimeCharacterJuice`)
- **Animator Parameters:** `Speed` (Float), `VerticalVel` (Float), `IsGrounded` (Bool), `IsSliding` (Bool), `TriggerCleave` (Trigger), `TriggerAard` (Trigger).
- **Base Layer (`IK Pass = true`):** Locomotion state machine (`Idle`, `Running`, `Mutant Jumping`, `Falling Idle`, `Running Slide`).
- **`UpperBody` Layer (`Weight = 1`, `Mask = UpperBodyMask` [head/torso/arms only], `Blending = Override`, `IK Pass = true`):**
  - `None` (default empty state)
  - `Slash`: Mixamo 1-handed `Spell Cast` clip (`Speed = 1.8`), entered from `Any State` via `TriggerCleave` (`0.03s` transition), exits to `None` (`Has Exit Time = 0.85`).
  - `MagicPush`: Mixamo `Standing 2H Magic Attack 01` clip (`Speed = 1.6`), entered from `Any State` via `TriggerAard` (`0.04s` transition), exits to `None` (`Has Exit Time = 0.85`).

---

## 5. Upcoming Goals & Roadmap
1. **Mixamo Enemy AI & Combat Loop:** Build enemy AI (patrolling, ledge/wall detection, chasing player on the `Z = 0` plane, melee/ranged attacks) that integrates cleanly with `Sliceable` (`OnEnemyCleaved`), `AardSpell` knockback/stun, and `SmoothCamera25D` / `PostFXJuiceController` impact feedback.
2. **Additional Spells (Slots `3`–`9`):** Expand the spellbook with *Small Magic* / *Karlson*-inspired abilities (e.g., Blink/Dash slash, Telekinetic Grab & Throw, Arcane Pillar/Shield summon) inheriting from `SpellBase`.
3. **Level & Encounter Polish:** Arena obstacles, multi-enemy wave encounters, audio SFX, and UI polish.