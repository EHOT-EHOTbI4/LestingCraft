# LestingCraft — Architecture

## Overview

LestingCraft is a voxel sandbox game built on Unity 6 (6000.7.1f1) with URP 17.7.
The world is a streaming grid of 16 × 256 × 16 voxel chunks, generated
deterministically from a seed, meshed with greedy meshing via the Unity Job
System / Burst, and rendered with URP Deferred shading.

## Core constants

`Assets/Scripts/Core/Constants.cs`

| Constant | Value | Meaning |
|---|---|---|
| `ChunkWidth` | 16 | chunk X size |
| `ChunkHeight` | 256 | chunk Y size |
| `ChunkDepth` | 16 | chunk Z size |
| `SeaLevel` | 66 | water surface height |
| `ViewDistance` | 6 | chunks loaded in each direction |

## World pipeline

### Terrain generation (`TerrainGenerator.cs`)

Each chunk's voxel data is computed from value/fBm noise driven by
Temperature / Humidity / Continentality / Erosion parameters. The height field:

```
h = biome.heightBase + hNoise * biome.heightVariation   (clamped to [2, 224])
```

- y = 0 → Bedrock
- y < h → solid block (biome surface)
- y >= h → Air
- h < SeaLevel → water fills down to SeaLevel

### Blocks (`Block.cs`)

`BlockType` enum + `BlockDef` / `BlockDatabase` hold 37 block definitions with
metadata (leaf flag, emissive, tint, texture id, etc.).

### Biomes (`BiomeDef.cs`)

20 biomes with climate coordinates and tree archetypes, blended via Voronoi-style
noise for smooth transitions.

### Chunk (`Chunk.cs`)

A 16 × 256 × 16 voxel chunk with a 1-block halo (`HaloWidth = W + 2`) for
seamless neighbouring. Stores `NativeArray<byte> Voxels`, supports `GetBlock` /
`SetBlock`, and has a `Meshed` flag.

### ChunkManager (`ChunkManager.cs`)

Streams chunks around the player at `ViewDistance = 6`. On `Awake` it
initialises block flags and biomes (NativeArrays) and creates materials
(`EnsureMaterials`). The `Update` method enqueues, generates, and meshes chunks.
`UpdateFrameCount` is a diagnostic field used by the screenshot runner.

`Awake` wraps `InitInternal` in a try/catch that writes `chunkmanager_error.txt`
(type + message + stack) to the working directory if something throws, then
rethrows. This makes runtime crashes visible in CI logs.

## Meshing

### GreedyMesher (`Assets/Scripts/Meshing/`)

Burst job that builds three mesh categories per chunk: opaque, leaf, and
liquid. Proper face culling against neighbours.

## Rendering

### BlockTextureFactory (`Assets/Scripts/Rendering/BlockTextureFactory.cs`)

Builds `Texture2DArray`s (16 × 16, 64 slices, RGBA32) for albedo and normal at
runtime — no binary texture assets in the repo.

Each block id maps to a texture slice. Slices 0..36 hold real block textures;
slices 37..63 are fill slices (reuse the Stone definition). The `FillSlice`
method looks up the block definition **by block type** (not by slice id) so
fill slices don't index out of bounds.

Pixel data is written with `SetPixels32(Color32[], arrayElement, miplevel)`
using `Color32[]` (exact 4-byte match for RGBA32), followed by `Apply()` to
upload to the GPU.

### MaterialFactory (`Assets/Scripts/Rendering/MaterialFactory.cs`)

Creates materials from the procedural Texture2DArrays. Uses `Shader.Find` to
get the voxel shader, with a `Resources.Load<Material>` fallback if the shader
was stripped from the IL2CPP build.

### Shaders (`Assets/Shaders/`)

- `VoxelTerrain.shader` — opaque voxel terrain, samples albedo/normal arrays,
  URP ForwardLit with fog, main light + additional lights.
- `VoxelLeaves.shader` — leaf blocks with wind animation.
- `VoxelWater.shader` — water/lava with shallow/deep color blending.

All shaders target `RenderPipeline=UniversalPipeline`.

## Shader stripping prevention

IL2CPP builds strip shaders that are not statically referenced by assets. Since
the voxel shaders are only referenced at runtime via `Shader.Find`, the editor
bootstrap creates Material assets (`Assets/Resources/LC/Mat_Voxel*.mat`) that
reference the shaders. These material assets are included in the build, forcing
Unity to keep the shaders.

## Player & UI

- `PlayerController.cs` — first-person walk/fly controller. `Update` overrides
  the camera every frame (the screenshot runner sets `gm.Player.Paused = true`
  first to freeze the view).
- `BlockInteraction.cs` — raycast block break/place.
- `GameManager.cs` — state machine (Menu / Playing / Paused).
- `UIManager.cs` — glassmorphism UI (hotbar, health/stamina, debug overlay).

## Bootstrap

### PipelineBootstrap (`Assets/Editor/PipelineBootstrap.cs`)

An `[InitializeOnLoad]` editor script that auto-configures the project on open
(including batch-mode CI startup):

1. Creates directories.
2. Creates the URP pipeline asset (Deferred, soft cascaded shadows).
3. Writes a minimal empty `Main.unity` scene to disk (bypassing
   `EditorSceneManager.NewScene` which aborts in batch mode).
4. Registers the scene in Build Settings.
5. Creates Material assets referencing the three voxel shaders (prevents shader
   stripping; materials placed under `Assets/Resources/LC/` so they're included
   in the build and loadable at runtime via `Resources.Load`).

### RuntimeBootstrap (`Assets/Scripts/RuntimeBootstrap.cs`)

`[RuntimeInitializeOnLoadMethod]` creates all scene content at runtime when the
scene loads: ChunkManager, Player + Camera, UI, GameManager, Sun light, Global
Volume (Bloom / Tonemapping / ColorAdjustments / Vignette / Chromatic
Aberration), gradient skybox.

Also contains the `ScreenshotRunner` MonoBehaviour (see `docs/CI.md`).

## Screenshot runner (`ScreenshotRunner`)

Triggered by the `--lc-screenshot` command-line argument. The routine:

1. `yield return null` (wait one frame).
2. `gm.StartGame(gm.DefaultSeed)` — start the game.
3. Poll the center chunk + 3×3 ring for `IsLoaded` + `Meshed` (0.5s interval,
   40s timeout, break after 5s of no progress).
4. `gm.Player.Paused = true` — freeze the camera.
5. Position the camera at `(sx, 120, sz + 26)` looking at `(sx, 52, sz - 16)`.
6. `WaitForSeconds(2.5f)` + `WaitForEndOfFrame` ×3 — let frames render.
7. Write diagnostics to a string (camPos, camFwd, spawnSurfY, surfBlock,
   chunkCount, updateFrames, chunkGoActive, playerPos, res).
8. `Texture2D.ReadPixels` + `PngEncoder` — encode the framebuffer to PNG.
9. Write `screenshot.png` + `screenshot_status.txt` (`OK <w>x<h> <bytes> | <diag>`).
10. `Application.Quit()`.

## PngEncoder

Static class in `RuntimeBootstrap.cs`. `EncodePNG(int width, int height,
Color32[] pixels)` — Color32[] one element per pixel, filter byte 0,
`ZlibCompress` via `DeflateStream(..., leaveOpen: true)` + Adler32, `WriteChunk`
with CRC32. Used because `ScreenCapture` / `EncodeToPNG` module assemblies are
not referenced in the build.
