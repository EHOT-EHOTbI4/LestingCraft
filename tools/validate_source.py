#!/usr/bin/env python3
"""Fast source invariants for LestingCraft CI (no Unity installation needed)."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
errors = []


def check(condition, message):
    if not condition:
        errors.append(message)


def text(relative):
    return (ROOT / relative).read_text(encoding="utf-8")


block_source = text("Assets/Scripts/Voxel/Block.cs")
biome_source = text("Assets/Scripts/Biomes/BiomeDef.cs")
terrain_source = text("Assets/Scripts/World/TerrainGenerator.cs")
chunk_source = text("Assets/Scripts/World/Chunk.cs")
manager_source = text("Assets/Scripts/World/ChunkManager.cs")
workflow_source = text(".github/workflows/build.yml")
ui_factory_source = text("Assets/Scripts/UI/UIFactory.cs")
runtime_bootstrap_source = text("Assets/Scripts/RuntimeBootstrap.cs")
preview_source = text("Assets/Scripts/UI/InventoryVoxelPreview.cs")

# Every enum ID must have exactly one database entry and the database count
# must cover the complete contiguous range used by the texture array/mesher.
block_enum = re.search(r"public enum BlockType\s*:\s*byte\s*\{(.*?)\}", block_source, re.S)
check(block_enum is not None, "BlockType enum was not found")
if block_enum:
    block_ids = {name: int(value) for name, value in re.findall(r"(\w+)\s*=\s*(\d+)", block_enum.group(1))}
    block_count = int(re.search(r"BlockDatabase[\s\S]*?Count\s*=\s*(\d+)", block_source).group(1))
    set_ids = {int(value) for value in re.findall(r"Set\((\d+),", block_source)}
    check(len(block_ids) == block_count, f"BlockType has {len(block_ids)} IDs, database count is {block_count}")
    check(set(block_ids.values()) == set(range(block_count)), "BlockType IDs are not contiguous")
    check(set_ids == set(range(block_count)), "BlockDatabase does not define every BlockType exactly once")

biome_enum = re.search(r"public enum BiomeId\s*:\s*byte\s*\{(.*?)\}", biome_source, re.S)
check(biome_enum is not None, "BiomeId enum was not found")
if biome_enum:
    biome_names = [name for name, _ in re.findall(r"(\w+)\s*=\s*(\d+)", biome_enum.group(1))]
    biome_count = int(re.search(r"BiomeDatabase[\s\S]*?Count\s*=\s*(\d+)", biome_source).group(1))
    added_names = re.findall(r"Add\(BiomeId\.(\w+)", biome_source)
    check(len(biome_names) == biome_count, f"BiomeId has {len(biome_names)} entries, count is {biome_count}")
    check(added_names == biome_names, "BiomeDatabase entries do not match BiomeId order")

# Water's top plane is SeaLevel, so the last water voxel is SeaLevel-1.
check("Constants.SeaLevel - 1 : h - 1" in terrain_source, "Water fill does not use the SeaLevel top-plane convention")
check("y <= Constants.SeaLevel" not in terrain_source, "Old inclusive water fill is still present")
check("biomeIds[(lx + 1)" in terrain_source, "GenerateChunkJob does not store biome IDs")
check("BiomeIds = new NativeArray<byte>" in chunk_source, "Chunk does not allocate biome IDs")
check("biomeIds = c.BiomeIds" in manager_source, "ChunkManager does not pass biome IDs to the generation job")
check("float3 tint = float3(" not in manager_source, "ChunkManager uses an unsupported shorthand float3 constructor")

# All voxel materials use continuous greedy UVs for hardware mipmap selection.
# Face-specific U/V orientation belongs in the mesher, not in a fragment-shader
# frac() operation that creates derivative discontinuities.
for shader in ("VoxelTerrain.shader", "VoxelLeaves.shader", "VoxelWater.shader"):
    source = text("Assets/Shaders/" + shader)
    check("frac(IN.uv)" not in source, f"{shader} still applies frac() to continuous greedy UVs")
    check("fract(" not in source, f"{shader} uses non-HLSL fract() instead of frac()")

check("screenshot_overview.png" in workflow_source, "CI does not upload the overview screenshot")
check("screenshot_water.png" in workflow_source, "CI does not upload the water screenshot")
check("WaitForExit(180000)" in workflow_source, "CI screenshot timeout was not updated")
check("CaptureInventoryGeometryViews" in runtime_bootstrap_source,
      "CI does not capture the inventory model from multiple sides")
check("GeometryAudit" in runtime_bootstrap_source and "GeometryAudit" in preview_source,
      "Voxel mesh geometry audit is missing")
check("voxel_geometry_audit.txt" in workflow_source,
      "CI does not upload the voxel geometry audit")
for view in ("front", "back", "left", "right", "perspective"):
    check('Name = "' + view + '"' in runtime_bootstrap_source,
          "Inventory geometry view is missing: " + view)

# The player loads the editor-baked static TMP asset. It must not silently
# fall back to TMP Settings or create a font through FontEngine at runtime.
check("Resources.Load<TMP_FontAsset>" in ui_factory_source and "Fonts/DejaVuSansSDF" in ui_factory_source,
      "Runtime does not load the baked DejaVuSansSDF asset")
check("TMP_Settings.defaultFontAsset" not in ui_factory_source,
      "Runtime UI font still depends on TMP_Settings.defaultFontAsset")
check("TMP_FontAsset.CreateFontAsset" not in ui_factory_source,
      "Runtime UI font still creates a TMP font asset")
check("FontEngine.InitializeFontEngine" not in runtime_bootstrap_source,
      "Runtime bootstrap initializes FontEngine")

if errors:
    print("Source invariant checks failed:", file=sys.stderr)
    for error in errors:
        print(" - " + error, file=sys.stderr)
    sys.exit(1)
print("Source invariant checks passed")
