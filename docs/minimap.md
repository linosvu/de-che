# Minimap rendering and targeting

The reported enemy disappearance was caused by draw order: buildings were drawn after units, so a dense friendly base could cover enemy markers. Building colors also treated every owner except player 1 as red.

## Layer policy

Both the HUD minimap and expanded map share `MinimapDisplay` and `MinimapLayers`:

1. Terrain and resource texture, baked in world coordinates and rotated with camera yaw.
2. Buildings, using their actual owner palette for all eight players.
3. Camera footprint, intersected with playable bounds.
4. Neutral units and local units.
5. Other players' units with contrasting dark/light outlines.

Unit positions use the renderer's interpolated buffers, including yaw/resize changes. No marker positions are displaced to resolve crowding. The current game has no alliance classification in this view: other positive player IDs are treated as opponents, matching existing gameplay ownership rules. This change retains the renderer's existing entity visibility policy; it does not implement a new fog-of-war presentation system.

Dead units, destroyed buildings, invalid positions and units outside map bounds are excluded. Clicking a black corner outside the rotated map no longer issues a move order clamped to the map edge. Valid left-click/drag camera navigation and right-click movement use the same inverse projection.

## Work avoided

- Unit projection/batching remains in C#. Per-player pixel occupancy drops duplicate same-pixel primitives; separate player buckets preserve invaders inside friendly crowds.
- Building marker metadata is cached by layout/owner/alive-state revision. Health/queue-only updates do not rescan or reproject buildings. Ownership changes, destruction, removal and a new match invalidate the cache.
- Terrain/resource textures remain cached independently of camera and unit motion. Rectangular cells use native `Image.fill_rect` instead of per-pixel GDScript projection. An isolated resource smaller than a texel still paints one pixel on large maps.
- Hidden expanded maps do not sample motion. Idle visible maps retain their batches.

## Validation

Project build passed with zero warnings/errors. Real Godot rendering checks:

- `MinimapDensityChecks`: **168 checks passed**. Tests 2,000 coincident friendly units, 400 coincident buildings, invaders and camera outline overlap; 148/300/650 px maps and five yaw angles; eight-player building palettes, ownership changes, destruction/removal, caching, coordinate round trips, input bounds and subpixel resources on a 4096-wide map. Pixel assertions confirm invader color at the correct position.
- `MinimapGameplayChecks`: **9 checks passed** in Playground, with 100 extra friendly villagers, 16 houses and three invading militia at the starting base. Pixel checks cover the HUD and expanded maps.
- `MinimapMotionChecks` and `PresentationChecks`: passed interpolation, idle cache, hidden map and presentation regressions.
- Simulation suite excluding long scale/soak tests: **799 passed** on the tested workspace snapshot.

Screenshots: `docs/minimap-gameplay-redesign.png`, `docs/minimap-expanded-redesign.png`, `docs/minimap-density-redesign.png`. Logs use the corresponding names. Resource baking measured about 11–12 ms on the skirmish fixture while other Godot checks ran concurrently; this is a cold/rebuild operation, not a frame-time guarantee. Long multi-hour match/scale benchmarks were not run.
