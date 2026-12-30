# LestingCraft — CI/CD

## Overview

Every push to `main` triggers `.github/workflows/build.yml`, which:

1. Builds **StandaloneWindows64** via `game-ci/unity-builder@v4` on the
   `unityci/editor:windows-6000.7.1f1-windows-il2cpp-4` image.
2. Caches the `Library` directory to speed up subsequent builds.
3. Launches the built exe in **screenshot mode** (`--lc-screenshot`) and
   captures a **real in-game screenshot** (a frame read from the running game
   via `Texture2D.ReadPixels`, NOT an AI-generated image).
4. Uploads two artifacts:
   - `LestingCraft-Screenshot` — the in-game screenshot PNG + status files.
   - `LestingCraft-Windows` — the downloadable standalone exe build.

## Workflow file: `.github/workflows/build.yml`

Key settings:

| Setting | Value |
|---|---|
| `targetPlatform` | `StandaloneWindows64` |
| `containerRegistryImageVersion` | `4` |
| `versioning` | `None` |
| `buildMethod` | (default, IL2CPP) |

## Required GitHub secrets

The build needs a Unity license activated in CI:

| Secret | Description |
|---|---|
| `UNITY_EMAIL` | Unity account email |
| `UNITY_PASSWORD` | Unity account password |
| `UNITY_LICENSE` | Contents of the `Unity_lic.ulf` license file |

> The license file is a local secret — never commit it.

## Screenshot capture process

The screenshot step in the workflow:

1. Locates the exe at `build\StandaloneWindows64\StandaloneWindows64.exe`.
2. Starts the process with `-WorkingDirectory $exeDir` and
   `--lc-screenshot` argument, redirecting stdout/stderr to files.
3. `WaitForExit(120000)` with a `Stop-Process` fallback.
4. Dumps diagnostics to the CI log:
   - stdout / stderr
   - `screenshot_status.txt` — status line + diagnostics
   - `chunkmanager_error.txt` — error type + message + stack (if `ChunkManager.Awake` threw)
   - `texture_error.txt` — texture state (if `SetPixels32` failed)
5. Checks that `screenshot.png` exists; fails the step if missing.

### Screenshot runner contract

`ScreenshotRunner.ScreenshotRoutine()` in `RuntimeBootstrap.cs`:

1. Waits one frame, starts the game with `gm.DefaultSeed`.
2. Polls center chunk + 3×3 ring for `IsLoaded` + `Meshed` (0.5s interval,
   40s timeout, break after 5s no progress).
3. Pauses the player (`gm.Player.Paused = true`) to freeze the camera.
4. Positions the camera, waits for render frames.
5. Reads the framebuffer via `Texture2D.ReadPixels` and encodes to PNG via
   `PngEncoder`.
6. Writes `screenshot.png` and `screenshot_status.txt`
   (`OK <w>x<h> <bytes> | <diag>`).
7. Quits the application.

### Diagnostics fields

The `screenshot_status.txt` diagnostic string includes:

| Field | Meaning |
|---|---|
| `camPos` | Camera position |
| `camFwd` | Camera forward direction |
| `spawnSurfY` | Surface Y at spawn (`-1` = no terrain found) |
| `surfBlock` | Block type at spawn surface |
| `chunkCount` | Number of chunks generated/loaded |
| `updateFrames` | Number of `ChunkManager.Update` frames run |
| `chunkGoActive` | Whether the chunk GameObject is active |
| `playerPos` | Player position |
| `res` | Screen resolution |

## Known issue: shader stripping

IL2CPP builds strip shaders that are not statically referenced by assets. The
voxel shaders are only referenced at runtime via `Shader.Find`, which Unity
cannot statically trace. To prevent stripping, `PipelineBootstrap` creates
Material assets (`Assets/Resources/LC/Mat_Voxel*.mat`) referencing the shaders.
These are included in the build, forcing Unity to keep the shaders.

`MaterialFactory` also has a `Resources.Load<Material>` fallback: if
`Shader.Find` returns null at runtime (shaders were stripped), it loads the
pre-built material asset so the runtime keeps working regardless.

## Diagnostics files

| File | Written by | Contents |
|---|---|---|
| `screenshot_status.txt` | `ScreenshotRunner` | `OK <w>x<h> <bytes> \| <diag>` or `FAIL ...` |
| `chunkmanager_error.txt` | `ChunkManager.Awake` catch block | Exception type + message + stack trace |
| `texture_error.txt` | `BlockTextureFactory.FillSlice` catch block | Texture state (id, dimensions, mip, readable, format) + exception |

These files are written to the exe working directory (`build/StandaloneWindows64/`)
and dumped to the CI log by the workflow so runtime failures are visible.

## Build time notes

CI runs can take a long time in practice — the user reports runs of around
**3 hours** each. This is due to Unity asset import, IL2CPP compilation, and
the screenshot capture step. The `Library` cache helps with subsequent builds
but does not eliminate the fundamental build cost.

## Artifact list

| Artifact | Contents |
|---|---|
| `LestingCraft-Screenshot` | `screenshot.png` (real in-game capture) + `screenshot_status.txt` |
| `LestingCraft-Windows` | Full StandaloneWindows64 build directory (downloadable exe) |
