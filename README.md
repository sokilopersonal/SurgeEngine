# Surge Engine

### Sonic Boost Framework for Unity 6 (HDRP)

**Surge Engine** is a scalable, modular, and fast Sonic Boost framework built with **Unity 6** (`6000.4.5f1`) on the **High Definition Render Pipeline (HDRP)**, aiming for high visual fidelity and authentic Hedgehog Engine-inspired gameplay feel.

<img width="1920" height="967" alt="Surge Engine Preview" src="https://github.com/user-attachments/assets/010aec57-938a-4019-b89d-f1cc6d1398ae" />

> [!NOTE]
> **AI Content:** This project contains **AI Assisted Code**. Parts of the codebase, tooling, and refactoring were developed with the assistance of AI tools. I also generated an icon for this project (don't blame me)

---

## Features

### Core & Character System
- **Modular State Machine:** Clean, extensible character state machine (`Assets/Source/Code/Core/StateMachine`) powering Sonic's movement and abilities.
- **Boost-Era Moveset:** Ground & Air Boost, Homing Attack, Light Speed Dash, Quickstep, Drift, Stomp, Slide, Crawl, Sweep Kick, Wall Jump, and Trick/QTE actions.
- **2D / 3D Mode Switching:** Seamless transitions between 3D and 2D/spline-guided gameplay sections (`ChangeModes`).
- **Camera System:** Configurable gameplay camera volumes and smooth state transitions (`CameraSystem`, `CameraObjects`).

### Gameplay Objects & Enemies
- **Mobility & Gimmicks:** Springs (standard, wide, pole, thorn), Dash Panels, Dash Rings, Rainbow Rings, Grind Rails (with procedural `RailMeshGenerator` and rail switching), Jump Panels, Jump Selectors, Reaction Plates, Trick Jumpers, Swing Poles, Pulleys, Upreels, Balloons, Skydive Volumes, and QTE sequences.
- **Enemies:** Egg Fighter, Spinner, and Aero Cannon with ragdoll physics support.
- **Collectables & Stage Flow:** Rings, Goal Ring, checkpoints/pointmarkers, and stage progression systems.

### Graphics, Shaders & Audio
- **HE1-Inspired Shaders:** Custom HDRP Shader Graphs (`Assets/Source/Shaders/HE1`), water shader, boost & distortion effects, and custom environment/particle shaders.
- **Ported Particles:** Visual effects and particles ported from *Sonic Unleashed* and *Sonic Generations*.
- **Rendering Utilities:** `GrassRenderer`, `CascadeDemandRendering`, and `CollisionRender` for performance and debugging.
- **FMOD Audio Integration:** Dedicated FMOD Studio project (`FMOD/SurgeEngine.fspro`) for dynamic music and sound effects.

---

## Tech Stack & Dependencies

- **Engine:** Unity `6000.4.5f1` (Unity 6)
- **Render Pipeline:** High Definition Render Pipeline (HDRP)
- **Dependency Injection:** [Extenject (Zenject)](https://github.com/Mathijs-Bakker/Extenject)
- **Async / Coroutines:** [UniTask](https://github.com/Cysharp/UniTask)
- **Inspector & Editor Tooling:** [Alchemy](https://github.com/annulusgames/Alchemy), [HierarchyDecorator](https://github.com/WooshiiDev/HierarchyDecorator), [HotReload](https://gitlab.hotreload.net/root/hot-reload-releases), [uImGui](https://github.com/psydack/uimgui)
- **Unity Packages:** Input System, Splines, Addressables, Animation Rigging, Timeline, ProBuilder, Recorder, UI / SoftMaskForUGUI / ParticleEffectForUGUI
- **Audio:** FMOD Studio (`FMOD/SurgeEngine.fspro`)

---

## Project Structure

```text
SurgeEngine/
├── Assets/
│   └── Source/
│       ├── Animations/        # Character & object animations
│       ├── Code/
│       │   ├── Core/          # Character controller, CameraSystem, HUD, StateMachine, States
│       │   ├── Gameplay/      # CommonObjects (Mobility, Collectables, ChangeModes), Enemies, Effects, UI
│       │   ├── Infrastructure/# Configs, Zenject DI installers, Managers, Services, Extensions
│       │   ├── Input/         # Input handling
│       │   ├── Music/         # Music & audio management
│       │   ├── Rendering/     # Custom renderers (Grass, CascadeDemand, Collision)
│       │   ├── Scenes/        # Scene management code
│       │   ├── Shaders/       # Shader-related scripts
│       │   ├── Tests/         # Unit/integration tests
│       │   ├── Tools/         # Developer & editor tools
│       │   └── UI/            # MainMenu, OptionBars, Pages, Navigation
│       ├── Config/            # ScriptableObject configs
│       ├── Editor/            # Custom Unity editor scripts
│       ├── InputActions/      # Unity Input System action maps
│       ├── Lighting/          # Lighting presets & data
│       ├── Prefabs/           # Reusable character, object, and enemy prefabs
│       ├── Scenes/            # MainMenu, WindmillIsle_Act1, WindmillIsle_Act4, DeveloperPlace, test scenes
│       └── Shaders/           # Custom HDRP Shader Graphs (HE1, Boost, Water, UI, etc.)
├── FMOD/                      # FMOD Studio project (SurgeEngine.fspro)
├── Packages/                  # Unity Package Manager manifest
└── ProjectSettings/           # Unity project settings (Unity 6000.4.5f1)
```

---

## Installation Guide

1. **Clone or download the repository:**
   ```bash
   git clone https://github.com/sokilopersonal/SurgeEngine.git
   ```
2. **Add the project to Unity Hub:**
   - Open Unity Hub, click **Add** -> **Add project from disk**, and select the cloned `SurgeEngine` folder.
3. **Open with the required Unity version:**
   - Install **Unity 6 (`6000.4.5f1`)** if you haven't already, then open the project.
   - Wait for Unity to import assets and resolve packages.
4. **Build the FMOD banks (required for audio):**
   - The `.bank` files are generated artifacts and are not stored in the repository (they are covered by `.gitignore`), so a fresh clone plays no music or sound effects until they are built.
   - Install FMOD Studio (a version matching the FMOD Unity integration in `Assets/Plugins/FMOD`), open the project `FMOD/SurgeEngine.fspro`, and press **Build**. The banks are exported to `FMOD/SurgeEngine/Build` (the `sourceBankPath` configured in `Assets/Plugins/FMOD/Resources/FMODStudioSettings.asset`).
   - Switch back to Unity and let it import the assets — the FMOD integration copies the banks to `Assets/StreamingAssets`, after which audio works in the Editor and in builds. Rebuild the banks the same way whenever events change in FMOD Studio.

> [!NOTE]
> **Keeping Up to Date:**  
> To receive the latest updates from the framework without losing your own work, fork the repository first, make your changes in your fork, and periodically merge or rebase updates from the upstream repository, resolving any merge conflicts as needed.

---

## Wiki

We have a project **Wiki** that documents systems, setup instructions, and development workflows—check it out if you have questions or want to learn how to extend the framework.

---

## Contributing

Contributions are welcome! You can help improve Surge Engine by:
- Reporting bugs and reproduction steps via Issues.
- Fixing bugs or implementing new features and submitting a **Pull Request**.
- Improving documentation and test scenes.

---

## Known Issues

- Transparent particles do not render underwater if **"Use Scene Color"** is enabled in the water material.

---

## License

- **Code:** Licensed under the [GNU General Public License v3.0](LICENSE).
- **Assets Disclaimer:** This project uses assets from SEGA games—specifically from the *Sonic the Hedgehog* series. All such assets remain the property of **SEGA**, and this project will **never** be sold or used commercially.
