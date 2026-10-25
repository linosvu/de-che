# Implementation Plan: art-pipeline

## Overview

Implement the full 3D asset pipeline for the RTS game: an automated Python validator (`validate_assets.py`), an icon atlas builder (`build_atlas.py`), stub data configs, Godot 4 scene templates with GDScript, stub GLB/texture assets, and Godot import settings. All tooling is written in Python 3.10+; scene scripts are GDScript 4. The pipeline enforces naming, polygon budget, texture size, animation presence/FPS, scale, topology, and JSON schema rules automatically before any asset enters the repository.

---

## Tasks

- [ ] 1. Set up Python tooling dependencies
  - Create `tools/requirements.txt` listing exact pinned versions: `pygltflib`, `Pillow`, `trimesh`, `hypothesis`, `pytest`
  - Verify the file is importable via `pip install -r tools/requirements.txt` in a clean environment
  - _Requirements: 14.1_

- [ ] 2. Implement core validation data structures
  - [ ] 2.1 Implement `ValidationIssue` and `ValidationResult` dataclasses
    - `ValidationIssue`: fields `level` (`"ERROR"|"WARN"`), `filename`, `message`, `rule`
    - `ValidationResult`: list of issues, `has_errors()`, `has_warnings()`, `merge()`
    - `format_stderr()` produces `[LEVEL] filename: message (rule: Req X.Y)`
    - _Requirements: 14.3, 14.4_
  - [ ] 2.2 Implement `ValidationRule` ABC
    - Abstract methods `applies_to(path: Path) -> bool` and `validate(path, context) -> ValidationResult`
    - _Requirements: 14.2_

- [ ] 3. Implement `AssetValidator` orchestrator
  - [ ] 3.1 Implement `_build_context(path)` helper
    - Parses `.glb` via `pygltflib`, `.png` via `Pillow`, `.json` via stdlib; stores results in a shared dict
    - Gracefully sets `gltf_error`, `image_error`, or `json_error` keys on parse failure
    - _Requirements: 14.2, 14.5_
  - [ ] 3.2 Implement `AssetValidator` class
    - Constructor accepts `list[ValidationRule]` and `strict: bool`
    - `validate_directory(root)` recurses via `rglob` for `*.glb`, `*.png`, `*.json`; runs rules in `ThreadPoolExecutor`; collects all issues
    - Prints `[ERROR]` to stderr, `[WARN]` to stdout; in `--strict` mode promotes WARN → ERROR
    - Returns `(total_files, error_count, warn_count)` tuple
    - _Requirements: 14.2, 14.5, 14.6_

- [ ] 4. Implement `NamingRule`
  - [ ] 4.1 Implement GLB, texture, and icon pattern matching
    - GLB regex: `^(unit|building|resource|terrain|vfx|ui_icon)_[a-z0-9_]+_[a-z0-9_]+_(lod[012])\.glb$` (with optional LOD-less variant)
    - Texture regex: `^[a-z0-9_]+_(albedo|normal|orm|emissive)\.png$`
    - Icon regex (path contains `icons/`): `^ui_icon_[a-z0-9_]+\.png$`
    - _Requirements: 1.1, 1.2, 1.3_
  - [ ] 4.2 Implement uppercase detection
    - IF `path.name != path.name.lower()` → emit `ERROR` with rule `Req 1.5` and return early
    - _Requirements: 1.5_
  - [ ]* 4.3 Write unit tests for NamingRule
    - Test valid GLB names accepted; invalid patterns rejected; uppercase names rejected
    - Test texture and icon patterns independently
    - _Requirements: 1.1, 1.2, 1.3, 1.5_

- [ ] 5. Implement `PolygonBudgetRule`
  - [ ] 5.1 Implement triangle counting and LOD threshold enforcement
    - `_count_tris(gltf)`: sum `accessor.count // 3` for all mesh primitives
    - LOD budgets: `lod0=2500`, `lod1=800`, `lod2=200`; extract LOD from filename suffix
    - Resource budget: 500 tris for files starting with `resource_`
    - _Requirements: 3.1, 3.2, 3.3, 4.3_
  - [ ] 5.2 Implement building size_class lookup
    - `_get_building_size_class(name, config_dir)`: reads `data/buildings/[name].json`, returns `size_class`; falls back to `"medium"` with WARN if config not found
    - Building budgets: `small=1500`, `medium=3000`, `large=6000`
    - _Requirements: 4.1, 4.2_
  - [ ]* 5.3 Write unit tests for PolygonBudgetRule
    - Test each LOD threshold (exactly at limit, one over, one under)
    - Test building size_class fallback to medium
    - Test resource 500-tris limit
    - _Requirements: 3.1–3.4, 4.1, 4.3_

- [ ] 6. Implement `TextureSizeRule`
  - [ ] 6.1 Implement power-of-two check and per-asset-type size limits
    - `is_pow2(n)`: `n > 0 and (n & (n-1)) == 0`; emit ERROR if either dimension fails
    - Detect asset type from path parts: `units→512`, `buildings→1024`, `terrain→2048`
    - Emit ERROR if `w > limit or h > limit` with actual and maximum dimensions
    - _Requirements: 5.4, 5.5, 5.6, 5.8_
  - [ ]* 6.2 Write unit tests for TextureSizeRule
    - Test non-power-of-two sizes always produce error
    - Test unit/building/terrain limits independently
    - _Requirements: 5.4, 5.5, 5.6, 5.8_

- [ ] 7. Implement `AnimationPresenceRule`
  - [ ] 7.1 Implement required animation checks
    - Extract animation names from `gltf.animations`; applies only to `.glb` files with `"unit"` in name
    - Check `{anim_idle, anim_walk, anim_die}` all present; emit ERROR per missing clip referencing `Req 7.1`
    - _Requirements: 7.1_
  - [ ] 7.2 Implement conditional animation checks via data config
    - `_load_unit_config(stem, unit_config_dir)`: reads `data/units/[name].json`
    - IF `can_attack=true` → require `anim_attack` (Req 7.2)
    - IF `is_gatherer=true` → require both `anim_gather` and `anim_carry` (Req 7.3)
    - _Requirements: 7.2, 7.3_
  - [ ]* 7.3 Write unit tests for AnimationPresenceRule
    - Test all three required clips; test partial set; test can_attack and is_gatherer flags
    - _Requirements: 7.1, 7.2, 7.3_

- [ ] 8. Implement `AnimationFpsRule`
  - [ ] 8.1 Implement per-clip FPS validation
    - `_compute_animation_fps(gltf, anim)`: determine sample rate from animation sampler timestamps
    - Expected FPS: `anim_idle=30`; `anim_walk|attack|die|gather|carry=24`
    - Emit ERROR if `abs(actual - expected) > 1.0` per clip; applies to all `.glb` files
    - _Requirements: 8.1_
  - [ ]* 8.2 Write unit tests for AnimationFpsRule
    - Test correct FPS accepted, off-by-more-than-1 rejected, unknown animation names skipped
    - _Requirements: 8.1_

- [ ] 9. Implement `ScaleRule`
  - [ ] 9.1 Implement root node scale check
    - Read `gltf.nodes[0].scale`; default to `[1,1,1]` if None
    - Emit ERROR if any component deviates from 1.0 by more than 0.001; reference `Req 9.6`
    - _Requirements: 9.6, 11.3_
  - [ ]* 9.2 Write property test for ScaleRule (Property 8)
    - **Property 8: Scale Invariant** — for any `(sx, sy, sz)`, rule errors iff any component deviates from 1.0 by > 0.001
    - **Validates: Requirements 9.6**
    - _Requirements: 9.6_

- [ ] 10. Implement `TopologyRule`
  - [ ] 10.1 Implement loose vertex and duplicate vertex detection via trimesh
    - `_count_loose_vertices(mesh)`: count unreferenced vertices
    - `_count_duplicate_vertices(mesh)`: count vertices within 0.0001 world units of each other
    - Emit ERROR for any loose or duplicate vertices; gracefully skip if `trimesh` not installed (emit WARN)
    - _Requirements: 11.4_
  - [ ]* 10.2 Write unit tests for TopologyRule
    - Test clean mesh produces no errors; test mesh with known duplicates produces errors
    - Test graceful skip when trimesh is unavailable
    - _Requirements: 11.4_

- [ ] 11. Implement `JsonSchemaRule`
  - [ ] 11.1 Implement Unit and Building schema validation
    - Required fields are the union in `interface-contract.md` mục 6, not a separate art-only schema
    - Emit ERROR per missing or wrong-typed field; emit ERROR if `size_class` or `armor_class` is outside its enum
    - _Requirements: 15.1, 15.2, 15.4_
  - [ ]* 11.2 Write property test for JsonSchemaRule (Property 7)
    - **Property 7: JsonSchemaRule rejects any config missing at least one required field**
    - **Validates: Requirements 15.1, 15.2**
    - _Requirements: 15.1, 15.2_
  - [ ]* 11.3 Write property test for JSON round-trip (Property 6)
    - **Property 6: JSON config round-trip** — `json.loads(json.dumps(config)) == config` for any valid config dict
    - **Validates: Requirements 15.3**
    - _Requirements: 15.3_

- [ ] 12. Implement `main()` entry point
  - [ ] 12.1 Implement argparse CLI and summary output
    - `argparse`: positional `directory` argument, optional `--strict` flag
    - Instantiate all 8 rules and pass to `AssetValidator`
    - After `validate_directory()`, print summary: total files, errors, warnings
    - Exit with code `0` (all pass) or `1` (errors, or strict+warnings)
    - _Requirements: 14.1, 14.5, 14.6_
  - [ ]* 12.2 Write integration tests for main entry point
    - Test exit code 0 on clean fixture directory; exit code 1 with one invalid file
    - Test `--strict` promotes WARN to ERROR and returns exit code 1
    - Verify `[ERROR]` lines appear on stderr, `[WARN]` on stdout
    - _Requirements: 14.1, 14.3, 14.4, 14.6_

- [ ] 13. Checkpoint — Validator complete
  - Ensure all non-optional subtasks in phases 1–12 are implemented
  - Run `pytest tests/` and confirm all tests pass
  - Run `python tools/validate_assets.py . --strict` on an empty directory and verify exit code 0
  - Ask the user if any questions arise before continuing

- [ ] 14. Implement `build_atlas.py` — core stitching logic
  - [ ] 14.1 Implement 2048×2048 atlas stitching from 64×64 source icons
    - `build_atlas(src_dir, out_dir)`: glob `ui_icon_*.png` from `src_dir`, sorted alphabetically
    - Paste each 64×64 icon at `(col * 64, row * 64)` on a 2048×2048 RGBA canvas; 32 icons per row, 32 rows = 1024 max per atlas
    - Resize non-64×64 icons with `Image.LANCZOS` and emit `[WARN]`
    - _Requirements: 6.1, 6.2_
  - [ ] 14.2 Generate `icon_atlas.json` UV metadata
    - For each icon placed, write `{ "x": x, "y": y, "width": 64, "height": 64 }` keyed by `icon_path.stem`
    - Metadata schema: `atlas_file`, `atlas_size`, `icon_size`, `icons` dict
    - Save atlas PNG and JSON to `out_dir`
    - _Requirements: 6.2, 6.3_
  - [ ] 14.3 Implement multi-atlas overflow handling
    - Chunk icon list into groups of 1024; name overflow atlases `icon_atlas_2.png`, `icon_atlas_3.png`, etc.
    - Emit separate JSON file per atlas chunk with corresponding icon entries
    - _Requirements: 6.4_
  - [ ] 14.4 Implement atlas JSON sync validation in `Asset_Validator`
    - After `build_atlas.py` runs, `AssetValidator` cross-checks that every icon name in `icon_atlas.json` corresponds to an existing source PNG
    - IF an icon listed in JSON has no matching source file, emit ERROR `Req 6.5`
    - _Requirements: 6.5_
  - [ ]* 14.5 Write unit tests for build_atlas.py
    - Test 32×32 grid layout is correct for exactly 1024 icons
    - Test overflow creates second atlas with correct naming
    - Test JSON metadata x/y coords match actual pixel positions
    - Test non-64×64 source is resized and WARN is emitted
    - _Requirements: 6.1, 6.2, 6.4_

- [ ] 15. Create stub data config JSON files
  - [ ] 15.1 Create unit data configs
    - Create `res://data/units/villager.json`, `militiaman.json`, `archer.json` with all required fields
    - `villager`: `is_gatherer=true`, `can_attack=false`; `militiaman`/`archer`: `can_attack=true`, `is_gatherer=false`
    - Each includes `animations` object with correct FPS values, `glb_paths` for lod0/1/2, `scene_path`
    - _Requirements: 15.1, 3.5_
  - [ ] 15.2 Create building data configs
    - Create `res://data/buildings/town_center.json` (`large`), `barracks.json` (`medium`), `house.json` (`small`), `lumber_camp.json` (`small`), `mining_camp.json` (`small`), `mill.json` (`small`)
    - Each includes `collision_size`, `size_class`, `interaction_radius=2.0`, `icon`, `scene_path`
    - _Requirements: 15.2, 4.2_
  - [ ]* 15.3 Write unit tests to validate all stub JSON configs against schema
    - Run `JsonSchemaRule` on every stub config; assert zero errors
    - _Requirements: 15.1, 15.2, 15.4_

- [ ] 16. Create stub UI icon placeholder PNGs
  - Create `res://assets/ui/icons/src/ui_icon_villager.png`, `ui_icon_militiaman.png`, `ui_icon_archer.png`, `ui_icon_town_center.png`, `ui_icon_barracks.png`, `ui_icon_house.png`, `ui_icon_lumber_camp.png`, `ui_icon_mining_camp.png`, `ui_icon_mill.png` — each exactly 64×64 RGBA (solid color placeholder)
  - Run `build_atlas.py` and verify `icon_atlas.png` (2048×2048) and `icon_atlas.json` are created with correct entries for all 9 icons
  - Run validator; confirm all icons pass `NamingRule` (Req 1.2) and atlas JSON is in sync (Req 6.5)
  - _Requirements: 1.2, 6.1, 6.2, 6.3, 6.5_

- [ ] 17. Create `UnitNode3D.tscn` scene template
  - [ ] 17.1 Create `res://scenes/units/UnitNode3D.tscn` with required node hierarchy
    - Root: `Node3D` named `UnitNode3D`
    - Children: `MeshInstance3D`, `AnimationPlayer`, `PickArea` (`Area3D` + `CollisionShape3D` using CapsuleShape3D), `SelectionIndicator` (MeshInstance3D)
    - Do not add NavigationAgent3D, DetectionRange, or AttackRange
    - Attach script `res://scripts/units/UnitNode3D.gd`
    - _Requirements: 12.1, 12.2_
  - [ ] 17.2 Implement `UnitNode3D.gd` — config loading and collision setup
    - `_load_unit_config()`: open `res://data/units/%s.json`, parse JSON, store in `_unit_config`; `push_error` if path not found
    - `_setup_collision()`: read `collision_radius`/`collision_height` from config, construct `CapsuleShape3D`
    - Export var `unit_type: String`; `@onready` references for all child nodes
    - _Requirements: 12.2, 12.5, 15.1_
  - [ ] 17.3 Implement `UnitNode3D.gd` — LOD switching logic
    - `update_lod(camera_pos)`: compute `distance_to(camera_pos)`; thresholds `LOD0_DISTANCE=20.0`, `LOD1_DISTANCE=60.0`
    - `_apply_lod(lod)`: load `glb_paths["lod{n}"]` as `PackedScene`, extract first `MeshInstance3D.mesh`, assign to `$MeshInstance3D.mesh`
    - Only switch when LOD index changes to avoid redundant loads
    - _Requirements: 3.1–3.3, 9.4_
  - [ ] 17.4 Implement `UnitNode3D.gd` — AnimationPlayer state machine
    - `play_animation(anim_name)`: guard duplicate calls; check `anim_player.has_animation()`, `push_error` if not found
    - `_ready()` calls `play_animation("anim_idle")`; `selection_indicator.visible = false`
    - `set_selected(selected)`: toggles `selection_indicator.visible`
    - _Requirements: 7.5, 12.2_
  - [ ] 17.5 Implement `UnitNode3D.gd` — animation only
    - `play_animation` switches Idle/Walk/Attack/Die from the behavior field on the simulation diff
    - Do not read root motion and do not call `move_and_slide()`
    - Impact frame may emit a visual-only signal. It does not apply damage
    - _Requirements: 8.2, 8.3, 8.4_

- [ ] 18. Create `BuildingNode3D.tscn` scene template and script
  - [ ] 18.1 Create `res://scenes/buildings/BuildingNode3D.tscn` with required node hierarchy
    - Root: `StaticBody3D` named `BuildingNode3D`
    - Children: `MeshInstance3D`, `AnimationPlayer`, `CollisionShape3D` (BoxShape3D), `NavigationObstacle3D`
    - No ProductionRange Area3D
    - Attach script `res://scripts/buildings/BuildingNode3D.gd`
    - _Requirements: 13.1, 13.2_
  - [ ] 18.2 Implement `BuildingNode3D.gd`
    - `_load_building_config()`: open `res://data/buildings/%s.json`, parse JSON
    - `_setup_collision()`: read `collision_size` dict, construct `BoxShape3D` with correct `Vector3`
    - Do not build a sphere for interaction range. `interaction_radius` is read by the C# simulation
    - `set_construction_status(is_complete)`: play `anim_complete` or `anim_under_construction`
    - _Requirements: 13.2, 13.4, 13.5_

- [ ] 19. Create `ResourceNode3D.tscn` scene template
  - Root: `StaticBody3D` named `ResourceNode3D`
  - Children: `MeshInstance3D`, `CollisionShape3D` (BoxShape3D), `DepletionArea` (Area3D with SphereShape3D)
  - No script required for stub — placeholder only
  - _Requirements: 4.3, 4.5_

- [ ] 20. Create stub GLB assets for units
  - Create minimal valid `.glb` files (primitive capsule meshes exported from Blender with Apply Scale) for: `unit_villager_base_lod0.glb`, `unit_villager_base_lod1.glb`, `unit_villager_base_lod2.glb`, `unit_militiaman_base_lod0.glb`, `unit_militiaman_base_lod1.glb`, `unit_militiaman_base_lod2.glb`, `unit_archer_base_lod0.glb`, `unit_archer_base_lod1.glb`, `unit_archer_base_lod2.glb`
  - Each GLB must include: correct bone naming (`bone_root`, `bone_spine`, etc.), animation clips `anim_idle` (30 FPS) and `anim_walk`/`anim_die` (24 FPS), root node scale (1,1,1)
  - Tris count must be within budget: lod0 ≤ 2500, lod1 ≤ 800, lod2 ≤ 200
  - Place in `res://assets/units/[unit_name]/`
  - Run validator; confirm exit code 0 for all unit GLBs
  - _Requirements: 1.1, 2.1, 2.2, 3.1–3.5, 8.1, 9.1–9.3, 9.6_

- [ ] 21. Create stub GLB assets for buildings
  - Create minimal valid `.glb` files (primitive box meshes) for: `building_town_center_base.glb`, `building_barracks_base.glb`, `building_house_base.glb`
  - Tris within budget: town_center (large) ≤ 6000, barracks (medium) ≤ 3000, house (small) ≤ 1500
  - Root node scale (1,1,1); no LOD suffix required
  - Place in `res://assets/buildings/[building_name]/`
  - Run validator; confirm exit code 0 for all building GLBs
  - _Requirements: 1.1, 4.1, 4.5, 9.6_

- [ ] 22. Create stub placeholder textures for units
  - Create 512×512 PNG placeholders (solid color, power-of-two) for each unit: `unit_villager_base_albedo.png`, `unit_villager_base_normal.png`, `unit_villager_base_orm.png`, and equivalents for militiaman and archer
  - Place in `res://assets/units/[unit_name]/`
  - Run validator; confirm exit code 0 for all unit textures
  - _Requirements: 1.3, 5.1, 5.2, 5.4, 5.8_

- [ ] 23. Create stub placeholder textures for buildings
  - Create 1024×1024 PNG placeholders (solid color, power-of-two) for each building: `building_town_center_base_albedo.png`, `building_town_center_base_normal.png`, `building_town_center_base_orm.png`, and equivalents for barracks and house
  - Place in `res://assets/buildings/[building_name]/`
  - Run validator; confirm exit code 0 for all building textures
  - _Requirements: 1.3, 5.1, 5.2, 5.5, 5.8_

- [ ] 24. Checkpoint — All stubs validated
  - Run `python tools/validate_assets.py res://` and confirm exit code 0 with zero errors
  - Verify stub configs, GLBs, textures, and icons all pass; review WARN output and document known acceptable warnings
  - Ask the user if any questions arise before continuing

- [ ] 25. Configure Godot `.import` files for unit GLBs
  - Write `.import` files for all unit lod0 GLBs: `generate_lods=false`, `create_shadow_meshes=true`, `import_as_skeleton_bones_only=false`
  - Write `.import` files for unit lod1 and lod2 GLBs: `generate_lods=false`, `create_shadow_meshes=false`, `import_as_skeleton_bones_only=false`
  - _Requirements: 9.4_

- [ ] 26. Configure Godot `.import` files for building GLBs
  - Write `.import` files for all building GLBs: `generate_lods=false`, `create_shadow_meshes=true`
  - _Requirements: 9.5_

- [ ] 27. Configure Godot `.import` files for textures
  - [ ] 27.1 Albedo map import settings
    - `compress/mode=0` (VRAM), `mipmaps/generate=true`, `srgb=true`, `process/fix_alpha_border=true`, `process/premult_alpha=false`
    - Apply to all `*_albedo.png` files for units and buildings
    - _Requirements: 5.1, 5.2_
  - [ ] 27.2 Normal map import settings
    - `compress/normal_map=1` (BC5), `mipmaps/generate=true`, `srgb=false`, `process/normal_map_invert_y=false`
    - Apply to all `*_normal.png` files
    - _Requirements: 5.2, 10.5_
  - [ ] 27.3 ORM map import settings
    - `compress/mode=0`, `mipmaps/generate=true`, `srgb=false`, `process/fix_alpha_border=false`
    - Apply to all `*_orm.png` files
    - _Requirements: 5.2_

- [ ] 28. Write Hypothesis property tests
  - [ ]* 28.1 Property test: NamingRule naming invariant (Property 1)
    - **Property 1: Naming validator accepts all valid names and rejects all invalid names**
    - Generate valid `[category]_[name]_[variant]_[lod].glb` strings → assert no errors
    - Generate names with uppercase chars → assert has_errors
    - **Validates: Requirements 1.1, 1.5**
  - [ ]* 28.2 Property test: PolygonBudgetRule Unit LOD invariant (Property 2)
    - **Property 2: Polygon budget accepted iff tris ≤ budget(lod)**
    - Generate `(tris: int, lod: {lod0,lod1,lod2})` → assert error iff `tris > budget[lod]`
    - **Validates: Requirements 3.1, 3.2, 3.3**
  - [ ]* 28.3 Property test: PolygonBudgetRule Building size_class invariant (Property 9)
    - **Property 9: Building budget enforced per size_class**
    - Generate `(tris: int, size_class: {small,medium,large})` → assert error iff `tris > threshold[size_class]`
    - **Validates: Requirements 4.1**
  - [ ]* 28.4 Property test: TextureSizeRule power-of-two invariant (Property 3)
    - **Property 3: TextureSizeRule errors for any non-power-of-two dimension**
    - Generate `(w: int, h: int)` → if not both pow2, assert has_errors
    - **Validates: Requirements 5.8**
  - [ ]* 28.5 Property test: JSON round-trip (Property 6)
    - **Property 6: json.loads(json.dumps(config)) == config for any valid config dict**
    - Generate valid unit config dicts with Hypothesis strategies → assert round-trip equality
    - **Validates: Requirements 15.3**
  - [ ]* 28.6 Property test: JsonSchemaRule rejects missing fields (Property 7)
    - **Property 7: Any config missing at least one required field produces an error**
    - Generate valid config, delete one random required field → assert has_errors, message names the field
    - **Validates: Requirements 15.1, 15.2**
  - [ ]* 28.7 Property test: ScaleRule invariant (Property 8)
    - **Property 8: ScaleRule errors iff any component deviates from 1.0 by > 0.001**
    - Generate `(sx, sy, sz: float)` → assert error iff deviation > 0.001 on any axis
    - **Validates: Requirements 9.6**

- [ ] 29. Final checkpoint — Full pipeline green
  - Run `pytest tests/ -v` and confirm all tests (unit + property) pass with no failures
  - Run `python tools/validate_assets.py res//` and confirm exit code 0
  - Run `python tools/build_atlas.py res://assets/ui/icons/src/ res://assets/ui/icons/` and confirm atlas PNG and JSON are generated correctly
  - Ask the user if any questions arise

---

## Notes

- Tasks marked with `*` are optional and can be skipped for a faster MVP; they include all unit tests, property tests, and integration tests
- Each task references specific requirements for full traceability back to requirements.md
- Stub assets (GLBs, textures, icons) are minimal placeholders — real art deliverables replace them later without changing the pipeline
- All Python tooling targets Python 3.10+; all GDScript targets Godot 4.x
- The validator is designed to run in CI/CD: `--strict` flag ensures zero-warning policy in automated pipelines
- Property tests use the `hypothesis` library (minimum 100 examples per property)

---

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1", "2.1", "2.2"] },
    { "id": 1, "tasks": ["3.1", "3.2"] },
    { "id": 2, "tasks": ["4.1", "4.2", "5.1", "5.2", "6.1", "7.1", "7.2", "8.1", "9.1", "10.1", "11.1"] },
    { "id": 3, "tasks": ["4.3", "5.3", "6.2", "7.3", "8.2", "9.2", "10.2", "11.2", "11.3", "12.1"] },
    { "id": 4, "tasks": ["12.2", "14.1", "14.2", "14.3", "14.4"] },
    { "id": 5, "tasks": ["14.5", "15.1", "15.2"] },
    { "id": 6, "tasks": ["15.3", "16"] },
    { "id": 7, "tasks": ["17.1", "18.1", "19"] },
    { "id": 8, "tasks": ["17.2", "17.3", "17.4", "17.5", "18.2"] },
    { "id": 9, "tasks": ["20", "21", "22", "23"] },
    { "id": 10, "tasks": ["25", "26", "27.1", "27.2", "27.3"] },
    { "id": 11, "tasks": ["28.1", "28.2", "28.3", "28.4", "28.5", "28.6", "28.7"] }
  ]
}
```
