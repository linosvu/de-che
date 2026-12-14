# Wonder runtime

Nguồn: `model3d/wonder/runtime-prepared/wonder_prepared.blend`.
LOD0/1/2: 2664/2152/812 triangles; one opaque surface; vertex palette,
alpha = team mask, no texture/UV. Ground pivot, footprint10×10.

StaticVisualCatalog loads these into `extra_meshes.wonder`; WorldRenderer
uses the shared `house_material` team/progress/damage shader and occlusion
pass. LODs use the same projected-height/hysteresis path as other palette
buildings. Do not add duplicate material/mesh instances per owner building.

Verified in `WonderAssetChecks.tscn`; see `docs/art/wonder-game/report.md`.
