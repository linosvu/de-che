# Terrain tiles

Original procedural textures for DeChe, deterministic seed83017. Grass/dirt/sand each have512×512 albedo and tangent-space normal. `blend_noise.png` is a periodic linear data texture. All PNGs tile in both axes; wrapped lattice sampling and wrapped height derivatives avoid seam discontinuities. Their boundary pixels are adjacent periodic samples, not duplicated borders.

Generator: `model3d/tools/build_terrain_tiles.py`, run with Blender's bundled Python/numpy. The generator writes these tiles, manifest and the grass3×3 preview under `docs/art/terrain`. It changes no model source. It asserts boundary gradients do not exceed1.6× the average interior gradient.

Godot: mipmaps enabled; albedo uses `source_color`, normal uses `hint_normal`, blend noise stays linear. Shader samplers explicitly enable repeat and anisotropic filtering. Base tile covers8world units; an additional rotated grass sample and broad noise reduce recognizable repetition. All UVs derive from worldXZ, independent of map size or mesh/chunk boundaries. Preserve mipmaps and repeat when replacing tiles.

`TerrainVisual.gd` provides the material and a dynamic building dirt mask. Mask updates only when building layout changes, not when HP or animation changes. Resolution follows map size and caps at2048; new matches clear it. Use `configure(Vector2(size_x,size_z),seed)` after map extent changes.

Grass/sand transition is inside the original map boundary. Water is a visual extension outside the original collider/navigation grid; input ignores that exterior. This version has no interior lakes, rivers or naval gameplay. Beach follows the existing rectangular map bounds. The minimap retains its existing strategic colors.

Visual parameters: `tile_size` (8), `beach_width` (7), `land_size`, `noise_offset`. Full checks and captures: `res://scenes/benchmark/TerrainChecks.tscn`. For rendering comparison the existing Benchmark scene accepts `--flat-terrain`; terrain is enabled by default.
