# Unity water sample textures

These are selected textures from Unity's **Shader Graph 17.7 Production Ready
Shaders** sample, obtained from Unity's public `Unity-Technologies/Graphics`
repository at commit `09e812d2cbd497aa507fe67c07319cd9e384388c`.

- `puddle_norm.png` — surface ripple data (the sample documents this as data,
  not a conventional normal-map import).
- `foam_detail_tiling.png` — animated foam detail.
- `water_caustics.png` — water caustic detail.
- `foam_mask.png` — foam mask.
- `ocean_foam_blend_ramp.png` — PNG conversion of the sample's TGA foam ramp.

Source package: `com.unity.shadergraph` version **17.7.0**, sample
`Samples~/ProductionReady`.

License: Unity Companion License for Unity-dependent projects.
The copyright notice and full license text are included in `LICENSE.md`.
Canonical license: https://unity.com/legal/licenses/unity-companion-license
The sample's documentation is at
https://docs.unity3d.com/Packages/com.unity.shadergraph@17.7/manual/Shader-Graph-Sample-Production-Ready-Water.html

Only these textures are included; the sample's scenes, models, and unrelated
shaders are not imported. The game's voxel water shader uses them without
changing block IDs, voxel collision, or gameplay rules.
