# Project EAS — Dark Fantasy Mounted Action-RPG (Unity 6 URP)

An open-world 3D Action-RPG built in **Unity 6 (`6000.3.27f1`)** with **Universal Render Pipeline (URP)**, combining horseback riding and mounted combat, Baldur's Gate 3-inspired dark fantasy ornate UI, photorealistic Poly Haven CC0 HDRI/PBR environments, Dynamic Difficulty Adjustment (**DDA**), Procedural Content Generation (**PCG**), and tactical NavMesh **Game AI**.

---

## Gameplay Preview

| On-Foot Village & Dark Fantasy HUD | Mounted Gallop & Cavalry Combat |
| :---: | :---: |
| ![On-Foot Village & HUD](Docs/screenshots/01_onfoot_hud_and_horse.png) | ![Mounted Gallop & Combat](Docs/screenshots/02_mounted_horse_gallop.png) |

| Elemental Heavy Slash & World Healthbars | Grimoire Pause & Settings Menu |
| :---: | :---: |
| ![Sword Combat & VFX](Docs/screenshots/03_sword_combat_and_healthbars.png) | ![Pause & Settings UI](Docs/screenshots/04_pause_and_telemetry_ui.png) |

---

## Key Features

### 1. Horse Riding & Mounted Combat (RDR2-Inspired Feel)
- **Correct Forward Orientation & Rig Alignment:** Horse prefabs (`Horse_Mount_01..04.prefab`) wrap the FBX rig inside a calibrated `ModelPivot` (`+Z` forward) with runtime alignment validation (`EnsureModelForwardOrientation`) and natural saddle seating (`RiderSeat`).
- **Dynamic Riding Physics & Feedback:** Slope pitch tilting (`maxSlopePitchDeg = 22°`), turn banking roll (`maxTurnBankDeg = 9°`), gallop camera FOV expansion (`60° → 67°`), smooth pivot damping, micro camera shake, and hoof dust particles (`HoofDustFX`).
- **Upper-Body Mounted Combat Layer:** Dedicated Animator Layer (`UpperBodyCombat` + `Player_UpperBody_Mask.mask`) keeps the rider seated in `Mounted_Ride` while executing:
  - **Cavalry Slash (`LMB`)** — elemental melee sweeps from horseback.
  - **Mounted Charge (`Q`)** — forward cavalry shockwave cleave without forcing a dismount.
  - **Elemental Shot (`RMB` / `C`)** — crosshair-aimed ranged elemental projectiles (`ProjectileBolt`).

### 2. Dark Fantasy Ornate RPG UI (Procedural uGUI)
- Built procedurally in [`RuntimeUI.cs`](Assets/Scripts/Gameplay/RuntimeUI.cs), [`GameUIManager.cs`](Assets/Scripts/Gameplay/GameUIManager.cs), and [`WorldHealthBar.cs`](Assets/Scripts/Gameplay/WorldHealthBar.cs) with cached 9-sliced obsidian & antique-gold frames, corner filigree flourishes, fading gold dividers, recessed keycap badges, circular crest medallions, and anti-aliased procedural RPG skill icons.
- **Top-Left:** Circular elemental Hero Crest Medallion, shaded HP/Stamina/Energy bars with delayed damage trail, Mount status bar, `[1]`/`[2]` Party Swap tabs (Pyro / Hydro Ranger), and Ally Companions squad HUD.
- **Top-Center:** Tapered Day/Night Clock Ribbon (`[T]`) and Target Enemy frame crowned with a horned fiend crest medallion.
- **Top-Right:** Dynamic 5-Town **Village Conquest** journal tracker and collapsible **EAS Live Telemetry** panel (`[F2]`).
- **Bottom-Center (`LMB` → `ESC`):** Tapered context prompt banner, BG3-style Resource Pips, 6-slot icon hotbar with cooldown veils and interactive hover tooltip cards, plus Grimoire Pause & Audio Settings modal (`ESC`).

### 3. Photorealistic Environment, Shadows & Lighting-Responsive VFX
- **Poly Haven CC0 2K HDRI Skybox & IBL:** `kloofendal_48d_partly_cloudy_puresky_2k.hdr` wired as `Skybox/Panoramic` with a scene-wide `ReflectionProbe` for realistic reflections across metallic weapons, armor, and world surfaces.
- **2K Photoscanned PBR Terrain Layers:** `leafy_grass`, `brown_mud_leaves_01`, and `rock_face_03` with Normal Maps, generated URP MaskMaps (AO + Smoothness), and automatic cliff-rock blending on steep slopes (> 22°) across all 9 terrain tiles.
- **URP Rendering & Post-Processing:** High-quality **SSAO** (`PC_Renderer.asset`), 4096px 4-cascade soft shadows, raking daylight sun angle (`36°, -38°`), `ExponentialSquared` atmospheric fog, Filmic **ACES Tonemapping**, **Split Toning**, **Shadows/Midtones/Highlights**, **Bloom**, subtle **Film Grain**, and sunlit drifting dust motes.
- **Custom Lighting-Responsive VFX Shader:** [`EAS_RealisticVFX.shader`](Assets/Shaders/EAS_RealisticVFX.shader) samples `_MainLightColor` and sky spherical harmonics (`SampleSH`) so slash arcs, shockwave rings, and sparks adapt naturally to daylight and shadows.

### 4. Expanded World (5 Fortified Towns) & Adaptive EAS Systems
- **5 Conquest Strongholds:**
  1. `Orchard Hold (South)`
  2. `Hilltop Keep (North)`
  3. `Eastwood Bastion (East)`
  4. `Westmoor Citadel (West)` *(with extra frontier charger horse)*
  5. `Ironcrest Keep (Northeast)`
- **Challenging Boss Archetypes:**
  - **`DreadWarlord`** (240 HP, 26 DMG) — refuses to flee, executes AoE *Shockwave Ground Slams*, mid-range furious charges, and enters an **`ENRAGED`** phase below 45% HP.
  - **`AbyssalArchmage`** (165 HP, 19 DMG) — fires 3-bolt elemental spread volleys and uses **`BLINK`** tactical teleport retreats when pressured at close range.
- **DDA ↔ PCG ↔ Game AI Loop:** [`DDAManager.cs`](Assets/Scripts/Gameplay/DDAManager.cs) adapts forest pack density, monster mix, boss elite ratio, pickup spawns, AI sight/cooldowns, and tactical flanking/cover behavior in real time.

---

## Controls

| Input | On-Foot | Mounted (Horseback) |
| :--- | :--- | :--- |
| **`W A S D`** | Walk (`3.8 m/s`) | Trot (`9.5 m/s`) |
| **`Left Shift`** | Sprint (`6.2 m/s`) | Gallop (`14.5 m/s`) |
| **`Space`** | Jump | Horse Jump |
| **`LMB`** | 4-Hit Elemental Sword Combo | Cavalry Slash (Upper-Body) |
| **`Q`** | Heavy Slash (AoE Shockwave) | Mounted Charge Cleave |
| **`RMB`** | Dodge Dash | Aimed Elemental Shot |
| **`C`** | Elemental Bolt | Elemental Bolt |
| **`F`** | Mount / Call Nearest Steed | Dismount |
| **`E` / `R`** | Recruit / Dismiss Ally NPC / Recall Squad | Recall Squad (`R`) |
| **`1` / `2`** | Switch Pyro Ranger / Hydro Ranger | Switch Pyro / Hydro Ranger |
| **`T`** | Cycle Time of Day (Morning–Night) | Cycle Time of Day |
| **`F1` / `F2`** | Toggle AI Labels / Toggle EAS Telemetry | Toggle AI Labels / Telemetry |
| **`F3`–`F5`** | Demo Easy / Hard DDA & Regenerate PCG | Demo DDA & PCG |
| **`ESC` / `P`** | Pause & Audio Settings Menu | Pause & Audio Settings Menu |

---

## Project Structure

```text
Assets/
├── Animations/Controllers/   # Player (Base + UpperBodyCombat), Horse, Monster & NPC Animators
├── Audio/                    # Procedural/curated combat, horse & UI SFX clips
├── Editor/                   # Batch setup, realistic PBR/town builder & PlayMode verification runners
├── Free_Horses/              # Horse FBX rigs, textures & URP materials
├── Generated/                # Unity 6 terrain data (9 tiles) & asset reports
├── Prefabs/                  # Characters, Monsters, Mounts & Medieval Village buildings
├── RealisticPBR/             # Poly Haven CC0 2K HDRI skybox & PBR terrain textures/layers
├── Scenes/                   # Main scene: PolytopeGameEnvironment.unity
├── Scripts/Gameplay/         # Player, Horse, Camera, Combat, Enemy AI, DDA, PCG & BG3-style UI
├── Settings/                 # URP PC/Mobile Render Pipeline & Renderer assets (SSAO, 4K shadows)
└── Shaders/                  # Custom URP HLSL shader (EAS_RealisticVFX.shader)
```

---

## Getting Started

1. Install **Unity `6000.3.27f1`** (Unity 6.3) via Unity Hub.
2. Clone this repository and open the root folder in Unity Hub (*Add project from disk*).
3. Open the main scene:
   `Assets/Scenes/PolytopeGameEnvironment.unity`
4. Press **Play** in the Unity Editor.
5. *(Optional)* Editor automation menus are available under **`Tools > Project EAS`**:
   - `Tools/Project EAS/8. Apply Realistic HDRI Sky, PBR Terrain & Expanded Towns`
   - `Tools/Project EAS/6. Run Automated PlayMode Showcase & Capture Screenshots`

---

## Asset Credits & Licenses

- **HDRI Sky & Photoscanned PBR Terrain Textures:** [Poly Haven](https://polyhaven.com) — Licensed under **CC0 1.0 (Public Domain)** (`kloofendal_48d_partly_cloudy_puresky`, `leafy_grass`, `brown_mud_leaves_01`, `rock_face_03`).
- **Base Environment & Character Packs:** Polytope Studio Lowpoly Environments / Free Horses / Project EAS starter assets included in this repository.
