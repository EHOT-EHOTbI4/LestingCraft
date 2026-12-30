# LestingCraft: New Era

A photorealistic voxel sandbox (Minecraft-like) built from scratch on **Unity 6.0 (6000.7.1f1)** with **URP 17.7**.

## Features

- **Chunked voxel world** — 16 × 256 × 16 chunks with a 1-block halo for seamless neighbouring.
- **Greedy Meshing** via **Unity Job System / Burst** (`NativeArray`) — three mesh categories (opaque / leaf / liquid) with proper face culling.
- **Procedural PBR textures** — `Texture2DArray` (Albedo / Normal / Roughness / AO) generated per block at runtime; no binary texture assets in the repo.
- **Deterministic world generation** from value/fBm noise by **Seed**, driven by Temperature / Humidity / Continentality / Erosion parameters.
- **20 unique biomes** with smooth Voronoi-style blending: Snowy Taiga, Ice Peaks, Frozen Tundra, Alpine Meadow, Grand Canyon, Temperate Coniferous, Birch Grove, Autumn Forest, Jungle, Bamboo Forest, Hot Desert, Oasis, Savanna, Foggy Swamp, Volcanic Wastes, Mushroom Island, Rocky Coast, Tropical Beach, Deep Ocean, Sequoia Forest.
- **Rendering** — URP **Deferred** shading, **SSGI**, soft **4-cascade shadows**, depth/opaque textures, volumetric-friendly exponential fog, **Bloom + ACES Filmic tonemapping + Color Grading + Vignette + Chromatic Aberration** post-processing.
- **First-person controller** with `F` toggle between **Walk** (collision, jump, sprint, camera bob) and **Free-Fly** (mouse-wheel speed).
- **Block interaction** — left click break, right click place, hotbar keys 1–9.
- **Glassmorphism UI** (Canvas + TextMeshPro) — Main Menu with golden-hour fly-through, Pause Menu (Esc, background blur), in-game HUD (9-slot hotbar, health/stamina bars, F3 debug overlay).
- **CI/CD** — `.github/workflows/build.yml` builds **StandaloneWindows64** on push to `main` via `game-ci/unity-builder@v4` with a `Library` cache.

## Project structure

```
Assets/
  Scripts/
    Core/        Constants (chunk/world constants)
    Voxel/       BlockType + BlockDatabase (37 blocks, metadata)
    Noise/       MathUtil (deterministic value noise + fBm, Burst-friendly)
    Biomes/      BiomeDef (20 biomes with climate coords + tree archetypes)
    World/       TerrainGenerator (Burst job) + Chunk + ChunkManager (streaming)
    Meshing/     GreedyMesher (Burst job)
    Rendering/   BlockTextureFactory (Texture2DArray PBR) + MaterialFactory
    Player/      PlayerController (walk/fly) + BlockInteraction (raycast editing)
    UI/          GameManager (state machine) + UIManager (glassmorphism UI)
  Shaders/       VoxelTerrain / VoxelLeaves / VoxelWater (URP HLSL)
  Editor/        PipelineBootstrap (auto-configures pipeline + scene on open)
Packages/manifest.json   URP 17.7.0, Burst 1.8.31, Jobs, Mathematics, ugui 2.0.0
.github/workflows/build.yml
```

## Getting started (local)

1. Install **Unity 6000.7.1f1** (or later 6000.7 patch).
2. Open the project with the Unity Hub.
3. On first open, `PipelineBootstrap` (an `[InitializeOnLoad]` Editor script) automatically:
   - creates the URP pipeline asset (Deferred + SSGI + soft cascaded shadows + depth/opaque textures),
   - creates the `Main` scene with world, player, camera, sun light, global Volume (Bloom / ACES / Color Grading / Fog / Vignette / Chromatic Aberration) and gradient skybox,
   - registers the scene in Build Settings.
4. Press **Play** — the main menu appears with a golden-hour fly-through; click **PLAY** to spawn into the world.

You can also re-run the bootstrap from the menu: **LestingCraft → Bootstrap Project (Pipeline + Scene)**.

## Controls

| Key | Action |
|-----|--------|
| `W A S D` | Move / fly |
| `Space` | Jump (walk) / ascend (fly) |
| `Shift` | Sprint (walk) / descend (fly) |
| `Mouse` | Look around |
| `Mouse wheel` | Fly speed |
| `F` | Toggle Walk / Free-Fly |
| `Esc` | Pause / Resume |
| `F3` | Debug overlay |
| `1–9` | Select hotbar block |
| `LMB` / `RMB` | Break / place block |

## CI/CD

The build workflow (`.github/workflows/build.yml`) builds **StandaloneWindows64** on every push to `main` using `game-ci/unity-builder@v4`. It caches `Library` to speed up subsequent builds and uploads the build artifact.

On every build the CI also **launches the built exe** in screenshot mode (`--lc-screenshot`) and captures a **real in-game screenshot** — not an AI-generated image, but a frame read directly from the running game via `Texture2D.ReadPixels`. The screenshot is uploaded as the `LestingCraft-Screenshot` artifact.

The screenshot runner (`ScreenshotRunner` in `RuntimeBootstrap.cs`) waits for the world to load (polls chunk meshing with a timeout), then positions the camera, waits for a few frames, and encodes the framebuffer to PNG. Diagnostics are written to `screenshot_status.txt` (chunk count, update frames, surface block, etc.) and `chunkmanager_error.txt` (if `ChunkManager.Awake` threw) — both are dumped to the CI log so failures are visible.

### Required GitHub secrets

The build needs a Unity license activated in CI. Add these repository secrets:

| Secret | Value |
|--------|-------|
| `UNITY_EMAIL` | Your Unity account email |
| `UNITY_PASSWORD` | Your Unity account password |
| `UNITY_LICENSE` | Contents of your `Unity_lic.ulf` license file |

> The license file (`Unity_lic.ulf`) is a local secret — never commit it.

## Notes

- Local Unity compilation is not required to deliver the source; the Windows build is produced by GitHub Actions.
- TMP font assets are generated at runtime if TMP Essentials are not present.
- World generation, meshing and texturing are deterministic per Seed.
