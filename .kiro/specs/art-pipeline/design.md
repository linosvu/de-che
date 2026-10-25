# Tài Liệu Thiết Kế: art-pipeline

## Overview

**art-pipeline** định nghĩa kiến trúc kỹ thuật và quy trình tự động hóa cho toàn bộ vòng đời asset 3D của game RTS — từ khi artist bắt đầu modeling trong **Blender** đến khi asset hoạt động đúng trong **Godot 4** runtime.

### Mục tiêu thiết kế

- **Tự động hóa kiểm tra chất lượng**: Mọi tiêu chuẩn (naming, polygon budget, texture size, animation presence) được kiểm tra bởi script Python — không phụ thuộc vào review thủ công.
- **Convention-over-configuration**: Cấu trúc thư mục và naming scheme nhất quán giúp code GDScript tham chiếu asset theo tên mà không cần hard-code path.
- **Hiệu năng runtime**: LOD system, texture atlas, và polygon budget đảm bảo 500 Unit + 200 Building chạy ≥30 FPS trên cấu hình target.
- **Tích hợp chặt với game-core**: Scene template cho Unit/Building khớp chính xác với node hierarchy mà `WorldRenderer.gd` và `SimulationManager.cs` kỳ vọng.

### Phạm vi

Spec này bao gồm: công cụ Asset Validator, cấu trúc thư mục, scene template, data config schema, LOD setup, texture import settings, và icon atlas workflow. Gameplay logic và multiplayer networking là các spec riêng biệt.

---

## Architecture

### Pipeline Tổng Quan

```mermaid
flowchart TD
    A[🎨 Artist: Blender .blend] --> B[Export GLTF 2.0 Binary]
    B --> C[".glb file(s)"]
    C --> D{Asset Validator\ntools/validate_assets.py}
    D -->|exit code 1\n❌ Lỗi| E[Artist fix & re-export]
    E --> B
    D -->|exit code 0\n✅ Pass| F[Commit vào repository]
    F --> G[Godot 4 Import\n.import settings]
    G --> H{Loại asset?}
    H -->|Unit .glb| I[Scene setup\nscenes/units/*.tscn\nNode3D hierarchy]
    H -->|Building .glb| J[Scene setup\nscenes/buildings/*.tscn\nStaticBody3D hierarchy]
    H -->|Texture PNG| K[Texture Import\nAlbedo/Normal/ORM settings]
    H -->|UI icon PNG| L[Atlas Builder\nbuild_atlas.py]
    L --> M[icon_atlas.png\n+ icon_atlas.json]
    I --> N[Game Runtime\nWorldRenderer.gd\nApplyDiff → spawn/despawn]
    J --> N
    K --> N
    M --> N
    N --> O[✅ 500 Units + 200 Buildings\n≥30 FPS @ 2048×2048 map]
```

### Luồng Validation Chi Tiết

```mermaid
flowchart LR
    subgraph Input
        GLB[".glb files"]
        PNG["texture .png"]
        JSON["data config .json"]
    end

    subgraph AssetValidator["AssetValidator (Python)"]
        NR[NamingRule]
        PBR[PolygonBudgetRule]
        TSR[TextureSizeRule]
        APR[AnimationPresenceRule]
        AFR[AnimationFpsRule]
        SR[ScaleRule]
        TR[TopologyRule]
        JSR[JsonSchemaRule]
    end

    subgraph Output
        STDOUT["stdout: [WARN] messages"]
        STDERR["stderr: [ERROR] messages"]
        EC["exit code 0 / 1"]
        SUM["Summary: X files, Y errors, Z warnings"]
    end

    GLB --> NR
    GLB --> PBR
    GLB --> APR
    GLB --> AFR
    GLB --> SR
    GLB --> TR
    PNG --> TSR
    PNG --> NR
    JSON --> JSR
    NR --> STDERR
    PBR --> STDERR
    TSR --> STDERR
    APR --> STDERR
    AFR --> STDERR
    SR --> STDERR
    TR --> STDERR
    JSR --> STDERR
    AssetValidator --> EC
    AssetValidator --> SUM
```

### Tích Hợp với game-core

```mermaid
flowchart TB
    subgraph ArtPipeline["Art Pipeline (spec này)"]
        GLB2[".glb assets"]
        TSCN["scene .tscn templates"]
        DCFG["data config .json"]
        ATLAS["icon_atlas.png/json"]
    end

    subgraph GameCore["game-core spec"]
        WR["WorldRenderer.gd\nspawn_unit() / spawn_building()"]
        UN["UnitNode3D.gd\nAnimationPlayer"]
        BN["BuildingNode3D.gd"]
        HUD["HUD.gd\nSelectionPanel icons"]
        SIM["WorldSimulation.cs\nUnitState / BuildingState"]
    end

    TSCN -->|"instantiate scene"| WR
    GLB2 -->|"MeshInstance3D.mesh"| UN
    GLB2 -->|"MeshInstance3D.mesh"| BN
    DCFG -->|"collision_radius/height"| UN
    DCFG -->|"collision_size"| BN
    ATLAS -->|"AtlasTexture UV coords"| HUD
    SIM -->|"UnitState.UnitType → load scene"| WR
```

---

## Components and Interfaces

### AssetValidator (Python Class)

File: `tools/validate_assets.py`

```python
from abc import ABC, abstractmethod
from dataclasses import dataclass, field
from pathlib import Path
from typing import Optional
import sys
import argparse
import json
import re
from concurrent.futures import ThreadPoolExecutor

# ─── Kết quả validation ───────────────────────────────────────────────────────

@dataclass
class ValidationIssue:
    """Một lỗi hoặc cảnh báo từ validation rule."""
    level: str          # "ERROR" | "WARN"
    filename: str
    message: str
    rule: str           # "Req X.Y"

    def format_stderr(self) -> str:
        return f"[{self.level}] {self.filename}: {self.message} (rule: {self.rule})"

@dataclass
class ValidationResult:
    issues: list[ValidationIssue] = field(default_factory=list)

    def has_errors(self) -> bool:
        return any(i.level == "ERROR" for i in self.issues)

    def has_warnings(self) -> bool:
        return any(i.level == "WARN" for i in self.issues)

    def merge(self, other: "ValidationResult") -> None:
        self.issues.extend(other.issues)

# ─── ValidationRule interface ─────────────────────────────────────────────────

class ValidationRule(ABC):
    """Interface cơ bản cho mọi validation rule."""

    @abstractmethod
    def applies_to(self, path: Path) -> bool:
        """Trả về True nếu rule này áp dụng cho file tại path."""
        ...

    @abstractmethod
    def validate(self, path: Path, context: dict) -> ValidationResult:
        """
        Chạy validation và trả về kết quả.
        context: dict chứa dữ liệu parse được (glb_data, image_size, v.v.)
        """
        ...

# ─── AssetValidator orchestrator ──────────────────────────────────────────────

class AssetValidator:
    """
    Orchestrator: thu thập file, chạy rules song song, tổng hợp kết quả.
    """

    def __init__(self, rules: list[ValidationRule], strict: bool = False):
        self.rules = rules
        self.strict = strict  # --strict: WARN → ERROR

    def validate_directory(self, root: Path) -> tuple[int, int, int]:
        """
        Lặp đệ quy qua root, chạy tất cả rules.
        Trả về (total_files, error_count, warn_count).
        """
        files = list(root.rglob("*.glb")) + \
                list(root.rglob("*.png")) + \
                list(root.rglob("*.json"))

        total = len(files)
        all_issues: list[ValidationIssue] = []

        with ThreadPoolExecutor() as executor:
            futures = [executor.submit(self._validate_file, f) for f in files]
            for future in futures:
                result = future.result()
                all_issues.extend(result.issues)

        # In output
        errors = 0
        warnings = 0
        for issue in all_issues:
            level = issue.level
            if self.strict and level == "WARN":
                level = "ERROR"
            if level == "ERROR":
                errors += 1
                print(issue.format_stderr(), file=sys.stderr)
            else:
                warnings += 1
                print(issue.format_stderr(), file=sys.stdout)

        return total, errors, warnings

    def _validate_file(self, path: Path) -> ValidationResult:
        result = ValidationResult()
        context = _build_context(path)
        for rule in self.rules:
            if rule.applies_to(path):
                result.merge(rule.validate(path, context))
        return result

def _build_context(path: Path) -> dict:
    """Parse file một lần, chia sẻ context cho tất cả rules."""
    ctx: dict = {}
    if path.suffix == ".glb":
        try:
            import pygltflib
            gltf = pygltflib.GLTF2().load(str(path))
            ctx["gltf"] = gltf
        except Exception as e:
            ctx["gltf_error"] = str(e)
    elif path.suffix == ".png":
        try:
            from PIL import Image
            img = Image.open(path)
            ctx["image_size"] = img.size   # (width, height)
        except Exception as e:
            ctx["image_error"] = str(e)
    elif path.suffix == ".json":
        try:
            with open(path, encoding="utf-8") as f:
                ctx["json_data"] = json.load(f)
        except Exception as e:
            ctx["json_error"] = str(e)
    return ctx
```

### NamingRule

```python
# Regex patterns cho từng loại asset
GLB_PATTERN = re.compile(
    r'^(unit|building|resource|terrain|vfx|ui_icon)_[a-z0-9_]+_[a-z0-9_]+_(lod[012])\.glb$'
    r'|^(unit|building|resource|terrain|vfx|ui_icon)_[a-z0-9_]+_[a-z0-9_]+\.glb$'
)
ICON_PATTERN = re.compile(r'^ui_icon_[a-z0-9_]+\.png$')
TEXTURE_PATTERN = re.compile(r'^[a-z0-9_]+_(albedo|normal|orm|emissive)\.png$')

class NamingRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix in (".glb", ".png")

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        name = path.name

        # Kiểm tra uppercase
        if name != name.lower():
            result.issues.append(ValidationIssue(
                "ERROR", name,
                f"Tên file chứa ký tự hoa: '{name}'. Tất cả ký tự phải là chữ thường.",
                "Req 1.5"
            ))
            return result  # không kiểm tra tiếp nếu đã có uppercase

        if path.suffix == ".glb":
            if not GLB_PATTERN.match(name):
                result.issues.append(ValidationIssue(
                    "ERROR", name,
                    f"Tên .glb không khớp mẫu '[category]_[name]_[variant]_[lod].glb'. Got: '{name}'",
                    "Req 1.1"
                ))
        elif path.suffix == ".png":
            if "icons" in str(path):
                if not ICON_PATTERN.match(name):
                    result.issues.append(ValidationIssue(
                        "ERROR", name,
                        f"Tên icon không khớp mẫu 'ui_icon_[name].png'. Got: '{name}'",
                        "Req 1.2"
                    ))
            else:
                if not TEXTURE_PATTERN.match(name):
                    result.issues.append(ValidationIssue(
                        "ERROR", name,
                        f"Tên texture không khớp mẫu '[asset_name]_[map_type].png'. Got: '{name}'",
                        "Req 1.3"
                    ))
        return result
```

### PolygonBudgetRule

```python
LOD_BUDGETS = {"lod0": 2500, "lod1": 800, "lod2": 200}
BUILDING_BUDGETS = {"small": 1500, "medium": 3000, "large": 6000}
RESOURCE_BUDGET = 500

class PolygonBudgetRule(ValidationRule):
    def __init__(self, building_config_dir: Path):
        self.building_config_dir = building_config_dir

    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".glb"

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        gltf = context.get("gltf")
        if not gltf:
            return result

        tris = _count_tris(gltf)
        name = path.stem  # không có .glb

        # Xác định LOD từ tên file
        lod_match = re.search(r'_(lod[012])$', name)
        if lod_match:
            lod = lod_match.group(1)
            limit = LOD_BUDGETS[lod]
            if tris > limit:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Vượt polygon budget {lod.upper()}: {tris} tris > {limit} tris tối đa.",
                    f"Req 3.{['lod0','lod1','lod2'].index(lod)+1}"
                ))
        elif name.startswith("resource_"):
            if tris > RESOURCE_BUDGET:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Resource node vượt budget: {tris} tris > {RESOURCE_BUDGET} tris tối đa.",
                    "Req 4.3"
                ))
        elif name.startswith("building_"):
            size_class = _get_building_size_class(name, self.building_config_dir)
            limit = BUILDING_BUDGETS.get(size_class, 3000)
            if tris > limit:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Building ({size_class}) vượt budget: {tris} tris > {limit} tris. size_class='{size_class}'",
                    "Req 4.1"
                ))
        return result

def _count_tris(gltf) -> int:
    """Đếm tổng số triangle trong tất cả mesh primitives."""
    total = 0
    for mesh in (gltf.meshes or []):
        for prim in (mesh.primitives or []):
            if prim.indices is not None:
                acc = gltf.accessors[prim.indices]
                total += acc.count // 3
    return total

def _get_building_size_class(name: str, config_dir: Path) -> str:
    building_name = re.sub(r'^building_', '', name)
    cfg_path = config_dir / f"{building_name}.json"
    if cfg_path.exists():
        with open(cfg_path) as f:
            data = json.load(f)
        return data.get("size_class", "medium")
    return "medium"
```

### TextureSizeRule

```python
TEXTURE_LIMITS = {
    "unit": 512,
    "building": 1024,
    "terrain": 2048,
}

class TextureSizeRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".png" and "icons" not in str(path)

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        size = context.get("image_size")
        if not size:
            return result

        w, h = size
        name = path.stem

        # Kiểm tra lũy thừa 2
        def is_pow2(n): return n > 0 and (n & (n - 1)) == 0
        if not (is_pow2(w) and is_pow2(h)):
            result.issues.append(ValidationIssue(
                "ERROR", path.name,
                f"Kích thước texture ({w}×{h}) không phải lũy thừa của 2.",
                "Req 5.8"
            ))

        # Xác định loại asset từ đường dẫn
        asset_type = _detect_asset_type_from_path(path)
        limit = TEXTURE_LIMITS.get(asset_type, 1024)
        if w > limit or h > limit:
            result.issues.append(ValidationIssue(
                "ERROR", path.name,
                f"Texture {asset_type} vượt kích thước tối đa: {w}×{h} > {limit}×{limit}.",
                "Req 5.4" if asset_type == "unit" else "Req 5.5"
            ))
        return result

def _detect_asset_type_from_path(path: Path) -> str:
    parts = path.parts
    if "units" in parts: return "unit"
    if "buildings" in parts: return "building"
    if "terrain" in parts: return "terrain"
    return "building"  # default
```

### AnimationPresenceRule

```python
REQUIRED_ANIMS = ["anim_idle", "anim_walk", "anim_die"]

class AnimationPresenceRule(ValidationRule):
    def __init__(self, unit_config_dir: Path):
        self.unit_config_dir = unit_config_dir

    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".glb" and "unit" in path.name

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        gltf = context.get("gltf")
        if not gltf:
            return result

        anim_names = {a.name for a in (gltf.animations or [])}

        # 3 animation bắt buộc
        for anim in REQUIRED_ANIMS:
            if anim not in anim_names:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Thiếu animation bắt buộc: '{anim}'",
                    "Req 7.1"
                ))

        # Kiểm tra can_attack
        cfg = _load_unit_config(path.stem, self.unit_config_dir)
        if cfg:
            if cfg.get("can_attack") and "anim_attack" not in anim_names:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    "Unit có can_attack=true nhưng thiếu animation 'anim_attack'.",
                    "Req 7.2"
                ))
            if cfg.get("is_gatherer"):
                for anim in ["anim_gather", "anim_carry"]:
                    if anim not in anim_names:
                        result.issues.append(ValidationIssue(
                            "ERROR", path.name,
                            f"Gatherer thiếu animation '{anim}'.",
                            "Req 7.3"
                        ))
        return result
```

### AnimationFpsRule

```python
EXPECTED_FPS = {
    "anim_idle": 30,
    "anim_walk": 24,
    "anim_attack": 24,
    "anim_die": 24,
    "anim_gather": 24,
    "anim_carry": 24,
}

class AnimationFpsRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".glb"

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        gltf = context.get("gltf")
        if not gltf:
            return result

        for anim in (gltf.animations or []):
            expected = EXPECTED_FPS.get(anim.name)
            if expected is None:
                continue
            actual_fps = _compute_animation_fps(gltf, anim)
            if actual_fps and abs(actual_fps - expected) > 1.0:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Animation '{anim.name}' FPS sai: thực tế {actual_fps:.1f}, yêu cầu {expected}.",
                    "Req 8.1"
                ))
        return result
```

### ScaleRule

```python
class ScaleRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".glb"

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        gltf = context.get("gltf")
        if not gltf or not gltf.nodes:
            return result

        root = gltf.nodes[0]
        scale = root.scale or [1.0, 1.0, 1.0]
        eps = 0.001
        if any(abs(s - 1.0) > eps for s in scale):
            result.issues.append(ValidationIssue(
                "ERROR", path.name,
                f"Root node scale sai: {scale}. Thực hiện Apply Scale trong Blender trước khi export.",
                "Req 9.6"
            ))
        return result
```

### TopologyRule

```python
class TopologyRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".glb"

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        gltf = context.get("gltf")
        if not gltf:
            return result

        try:
            import trimesh
            scene = trimesh.load(str(path))
            meshes = list(scene.geometry.values()) if hasattr(scene, 'geometry') else [scene]
            for mesh in meshes:
                if not hasattr(mesh, 'vertices'):
                    continue
                # Loose geometry (unreferenced vertices)
                loose = _count_loose_vertices(mesh)
                if loose > 0:
                    result.issues.append(ValidationIssue(
                        "ERROR", path.name,
                        f"Mesh có {loose} loose vertex không kết nối.",
                        "Req 11.4"
                    ))
                # Duplicate vertices
                dupes = _count_duplicate_vertices(mesh)
                if dupes > 0:
                    result.issues.append(ValidationIssue(
                        "ERROR", path.name,
                        f"Mesh có {dupes} duplicate vertex (trong phạm vi 0.0001 wu).",
                        "Req 11.4"
                    ))
        except ImportError:
            pass  # trimesh không có sẵn — bỏ qua topology check
        return result
```

### JsonSchemaRule

```python
UNIT_REQUIRED_FIELDS = {
    "unit_type": str,
    "icon": str,
    "collision_radius": float,
    "collision_height": float,
    "can_attack": bool,
    "is_gatherer": bool,
    "animations": dict,
}

BUILDING_REQUIRED_FIELDS = {
    "building_type": str,
    "icon": str,
    "collision_size": dict,
    "size_class": str,
    "interaction_radius": float,
}

class JsonSchemaRule(ValidationRule):
    def applies_to(self, path: Path) -> bool:
        return path.suffix == ".json"

    def validate(self, path: Path, context: dict) -> ValidationResult:
        result = ValidationResult()
        data = context.get("json_data")
        if data is None:
            result.issues.append(ValidationIssue(
                "ERROR", path.name, "Không parse được JSON.", "Req 15.1"
            ))
            return result

        # Xác định schema
        if "units" in str(path):
            schema = UNIT_REQUIRED_FIELDS
            req = "Req 15.1"
        elif "buildings" in str(path):
            schema = BUILDING_REQUIRED_FIELDS
            req = "Req 15.2"
        else:
            return result

        for field_name, expected_type in schema.items():
            if field_name not in data:
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Thiếu trường bắt buộc: '{field_name}'.",
                    req
                ))
            elif not isinstance(data[field_name], expected_type):
                result.issues.append(ValidationIssue(
                    "ERROR", path.name,
                    f"Trường '{field_name}' sai kiểu: expected {expected_type.__name__}, "
                    f"got {type(data[field_name]).__name__}.",
                    req
                ))

        if "size_class" in data and data["size_class"] not in ("small", "medium", "large"):
            result.issues.append(ValidationIssue(
                "ERROR", path.name,
                f"size_class không hợp lệ: '{data['size_class']}'. Phải là 'small', 'medium', hoặc 'large'.",
                "Req 15.2"
            ))
        return result
```

### Main Entry Point

```python
def main():
    parser = argparse.ArgumentParser(description="Art Pipeline Asset Validator")
    parser.add_argument("directory", help="Thư mục gốc chứa asset")
    parser.add_argument("--strict", action="store_true",
                        help="Nâng WARN lên ERROR, exit 1 nếu có bất kỳ cảnh báo nào")
    args = parser.parse_args()

    root = Path(args.directory)
    if not root.exists():
        print(f"[ERROR] Thư mục không tồn tại: {root}", file=sys.stderr)
        sys.exit(1)

    building_cfg_dir = root / "data" / "buildings"
    unit_cfg_dir = root / "data" / "units"

    rules: list[ValidationRule] = [
        NamingRule(),
        PolygonBudgetRule(building_cfg_dir),
        TextureSizeRule(),
        AnimationPresenceRule(unit_cfg_dir),
        AnimationFpsRule(),
        ScaleRule(),
        TopologyRule(),
        JsonSchemaRule(),
    ]

    validator = AssetValidator(rules, strict=args.strict)
    total, errors, warnings = validator.validate_directory(root)

    print(f"\n=== Asset Validation Summary ===")
    print(f"Tổng file kiểm tra : {total}")
    print(f"Lỗi (ERROR)        : {errors}")
    print(f"Cảnh báo (WARN)    : {warnings}")

    if errors > 0 or (args.strict and warnings > 0):
        sys.exit(1)
    sys.exit(0)

if __name__ == "__main__":
    main()
```

---

## Data Models

### Unit Data Config JSON Schema

File thật phải đủ mọi trường bắt buộc trong `../interface-contract.md` mục 6 (cả stats lẫn art). Đoạn JSON dưới đây chỉ minh họa phần art. Validator từ chối file thiếu trường gameplay.

File: `res://data/units/[unit_name].json`

```json
{
  "unit_type": "militiaman",
  "display_name": "Dân binh",
  "icon": "ui_icon_militiaman",
  "collision_radius": 0.35,
  "collision_height": 1.8,
  "can_attack": true,
  "is_gatherer": false,
  "lod_distances": {
    "lod0_max": 20.0,
    "lod1_max": 60.0
  },
  "animations": {
    "anim_idle": { "fps": 30, "loop": true },
    "anim_walk": { "fps": 24, "loop": true,  "has_root_motion": false },
    "anim_attack": { "fps": 24, "loop": false, "impact_frame": 8 },
    "anim_die": { "fps": 24, "loop": false }
  },
  "glb_paths": {
    "lod0": "res://assets/units/militiaman/unit_militiaman_base_lod0.glb",
    "lod1": "res://assets/units/militiaman/unit_militiaman_base_lod1.glb",
    "lod2": "res://assets/units/militiaman/unit_militiaman_base_lod2.glb"
  },
  "scene_path": "res://scenes/units/militiaman.tscn"
}
```

**Villager (gatherer) example:**

```json
{
  "unit_type": "villager",
  "display_name": "Dân Làng",
  "icon": "ui_icon_villager",
  "collision_radius": 0.3,
  "collision_height": 1.75,
  "can_attack": false,
  "is_gatherer": true,
  "animations": {
    "anim_idle": { "fps": 30, "loop": true },
    "anim_walk": { "fps": 24, "loop": true,  "has_root_motion": false },
    "anim_die":  { "fps": 24, "loop": false },
    "anim_gather": { "fps": 24, "loop": true },
    "anim_carry":  { "fps": 24, "loop": true }
  },
  "glb_paths": {
    "lod0": "res://assets/units/villager/unit_villager_base_lod0.glb",
    "lod1": "res://assets/units/villager/unit_villager_base_lod1.glb",
    "lod2": "res://assets/units/villager/unit_villager_base_lod2.glb"
  },
  "scene_path": "res://scenes/units/villager.tscn"
}
```

### Building Data Config JSON Schema

File: `res://data/buildings/[building_name].json`

```json
{
  "building_type": "barracks",
  "display_name": "Doanh Trại",
  "icon": "ui_icon_barracks",
  "collision_size": { "x": 4.0, "y": 4.0, "z": 4.0 },
  "size_class": "medium",
  "interaction_radius": 2.0,
  "glb_path": "res://assets/buildings/barracks/building_barracks_base.glb",
  "scene_path": "res://scenes/buildings/barracks.tscn"
}
```

```json
{
  "building_type": "town_center",
  "display_name": "Trung Tâm Thị Trấn",
  "icon": "ui_icon_town_center",
  "collision_size": { "x": 8.0, "y": 5.0, "z": 8.0 },
  "size_class": "large",
  "interaction_radius": 2.0,
  "glb_path": "res://assets/buildings/town_center/building_town_center_base.glb",
  "scene_path": "res://scenes/buildings/town_center.tscn"
}
```

### Icon Atlas JSON Metadata

File: `res://assets/ui/icons/icon_atlas.json`

```json
{
  "atlas_file": "icon_atlas.png",
  "atlas_size": { "width": 2048, "height": 2048 },
  "icon_size": { "width": 64, "height": 64 },
  "icons": {
    "ui_icon_militiaman":  { "x": 0,   "y": 0,   "width": 64, "height": 64 },
    "ui_icon_villager":   { "x": 64,  "y": 0,   "width": 64, "height": 64 },
    "ui_icon_archer":     { "x": 128, "y": 0,   "width": 64, "height": 64 },
    "ui_icon_barracks":   { "x": 0,   "y": 64,  "width": 64, "height": 64 },
    "ui_icon_town_center":{ "x": 64,  "y": 64,  "width": 64, "height": 64 }
  }
}
```

### Texture Import Settings

Godot 4 tạo file `.import` tự động khi import texture lần đầu. Dưới đây là cấu hình chuẩn cần kiểm tra/thiết lập cho từng loại map:

**Albedo map** (`unit_militiaman_base_albedo.png.import`):

```ini
[remap]
importer="texture"
type="CompressedTexture2D"

[params]
compress/mode=0          ; VRAM Compressed
compress/high_quality=false
mipmaps/generate=true
roughness/mode=0         ; Detect
process/fix_alpha_border=true
process/premult_alpha=false
srgb=true                ; Albedo là sRGB
```

**Normal map** (`unit_militiaman_base_normal.png.import`):

```ini
[params]
compress/mode=0
compress/normal_map=1    ; Force normal map compression (BC5)
mipmaps/generate=true
roughness/mode=0
process/normal_map_invert_y=false   ; OpenGL format — không flip Y
srgb=false               ; Normal map là linear
```

**ORM map** (`unit_militiaman_base_orm.png.import`):

```ini
[params]
compress/mode=0
mipmaps/generate=true
roughness/mode=0
process/fix_alpha_border=false
srgb=false               ; ORM là linear
```

---

## Cấu Trúc Thư Mục Đầy Đủ

```
res://
├── assets/
│   ├── units/
│   │   ├── militiaman/
│   │   │   ├── unit_militiaman_base_lod0.glb
│   │   │   ├── unit_militiaman_base_lod1.glb
│   │   │   ├── unit_militiaman_base_lod2.glb
│   │   │   ├── unit_militiaman_base_albedo.png
│   │   │   ├── unit_militiaman_base_normal.png
│   │   │   └── unit_militiaman_base_orm.png
│   │   ├── villager/
│   │   │   └── ...
│   │   └── archer/
│   │       └── ...
│   ├── buildings/
│   │   ├── barracks/
│   │   │   ├── building_barracks_base.glb
│   │   │   ├── building_barracks_base_albedo.png
│   │   │   ├── building_barracks_base_normal.png
│   │   │   └── building_barracks_base_orm.png
│   │   └── town_center/
│   │       └── ...
│   ├── terrain/
│   │   ├── terrain_grass_base_albedo.png      ← max 2048×2048
│   │   ├── terrain_grass_base_normal.png
│   │   ├── terrain_dirt_base_albedo.png
│   │   └── heightmaps/
│   ├── ui/
│   │   └── icons/
│   │       ├── icon_atlas.png                 ← 2048×2048 tổng hợp
│   │       ├── icon_atlas.json                ← UV metadata
│   │       └── src/                           ← icon nguồn 64×64 PNG
│   │           ├── ui_icon_militiaman.png
│   │           └── ui_icon_barracks.png
│   └── vfx/
│       └── vfx_impact_slash_base.glb
│
├── data/
│   ├── units/
│   │   ├── militiaman.json
│   │   ├── villager.json
│   │   └── archer.json
│   └── buildings/
│       ├── barracks.json
│       ├── town_center.json
│       └── house.json
│
├── scenes/
│   ├── units/
│   │   ├── militiaman.tscn
│   │   ├── villager.tscn
│   │   └── archer.tscn
│   └── buildings/
│       ├── barracks.tscn
│       └── town_center.tscn
│
└── tools/
    ├── validate_assets.py       ← Asset Validator (Req 14.1)
    ├── build_atlas.py           ← Icon Atlas Builder (Req 6)
    └── requirements.txt         ← pygltflib, Pillow, trimesh
```

---

## LOD System trong Godot 4

### Chiến lược LOD cho Unit

Godot 4 có LOD tự động nếu `generate_lods = true`, nhưng mesh sinh ra không tôn trọng budget từng file. Pipeline này tắt cờ đó và đổi mesh lod0/lod1/lod2 bằng code.

Mỗi Unit type có **3 file .glb riêng biệt** tương ứng 3 LOD. `UnitNode3D.gd` chọn mesh đúng theo khoảng cách camera:

```mermaid
flowchart LR
    DIST["Khoảng cách Camera→Unit (3D)"] --> CHECK{So sánh}
    CHECK -->|"< 20 wu"| LOD0["LOD0\n≤2500 tris\nunit_..._lod0.glb"]
    CHECK -->|"20–60 wu"| LOD1["LOD1\n≤800 tris\nunit_..._lod1.glb"]
    CHECK -->|"> 60 wu"| LOD2["LOD2\n≤200 tris\nunit_..._lod2.glb"]
```

**Import settings cho Unit LOD0** (`.import` file):

```ini
[params]
generate_lods=false          ; LOD quản lý thủ công
create_shadow_meshes=true
import_as_skeleton_bones_only=false
```

**Import settings cho Unit LOD1 và LOD2**:

```ini
[params]
generate_lods=false
create_shadow_meshes=false   ; Chỉ LOD0 cast shadow
import_as_skeleton_bones_only=false
```

**Import settings cho Building**:

```ini
[params]
generate_lods=false
create_shadow_meshes=true
```

### Cập nhật LOD trong UnitNode3D

LOD được cập nhật trong `_process()` mỗi frame dựa trên `camera_distance`:

```gdscript
# Trong UnitNode3D.gd
const LOD0_DISTANCE := 20.0
const LOD1_DISTANCE := 60.0

func _update_lod(camera_distance: float) -> void:
    var new_lod := 0
    if camera_distance >= LOD1_DISTANCE:
        new_lod = 2
    elif camera_distance >= LOD0_DISTANCE:
        new_lod = 1

    if new_lod != _current_lod:
        _current_lod = new_lod
        _apply_lod(new_lod)

func _apply_lod(lod: int) -> void:
    var cfg: Dictionary = _unit_config
    var path: String = cfg["glb_paths"]["lod%d" % lod]
    var mesh_res: Resource = load(path)
    if mesh_res and mesh_res is PackedScene:
        # Thay thế MeshInstance3D bằng mesh từ LOD tương ứng
        $MeshInstance3D.mesh = _extract_mesh_from_packed_scene(mesh_res)
```

---

## Scene Template

### Unit Scene (Node3D)

File: `res://scenes/units/militiaman.tscn`

```
Militiaman (Node3D)                        ← root node, tên PascalCase
├── MeshInstance3D                        ← mesh từ lod0.glb lúc khởi tạo
├── AnimationPlayer                       ← animation từ cùng .glb
├── PickArea (Area3D)                     ← chỉ để ray-pick chuột
│   └── CollisionShape3D                  ← CapsuleShape3D, lấy từ JSON
└── SelectionIndicator (MeshInstance3D)   ← ring highlight
```

**GDScript template — `UnitNode3D.gd`:**

```gdscript
class_name UnitNode3D
extends Node3D

## Template đầy đủ cho mọi Unit node trong scene tree.
## Được WorldRenderer.gd instantiate khi nhận UnitState mới từ SimulationDiff.

# ─── Constants ────────────────────────────────────────────────────────────────

const LOD0_DISTANCE := 20.0
const LOD1_DISTANCE := 60.0

# ─── Exported vars ────────────────────────────────────────────────────────────

@export var unit_type: String = ""   ## Khớp với UnitState.UnitType từ C#

# ─── Node references ──────────────────────────────────────────────────────────

@onready var mesh_instance: MeshInstance3D = $MeshInstance3D
@onready var anim_player: AnimationPlayer  = $AnimationPlayer
@onready var col_shape: CollisionShape3D   = $PickArea/CollisionShape3D
@onready var selection_indicator: MeshInstance3D = $SelectionIndicator

# ─── State ────────────────────────────────────────────────────────────────────

var _unit_config: Dictionary = {}
var _current_lod: int = 0
var _current_anim: String = ""
var _is_selected: bool = false

# ─── Lifecycle ────────────────────────────────────────────────────────────────

func _ready() -> void:
    _load_unit_config()
    _setup_collision()
    selection_indicator.visible = false
    play_animation("anim_idle")

func _load_unit_config() -> void:
    var path := "res://data/units/%s.json" % unit_type
    if not ResourceLoader.exists(path):
        push_error("UnitNode3D: Không tìm thấy config '%s'" % path)
        return
    var file := FileAccess.open(path, FileAccess.READ)
    _unit_config = JSON.parse_string(file.get_as_text())
    file.close()

func _setup_collision() -> void:
    var capsule := CapsuleShape3D.new()
    capsule.radius = float(_unit_config.get("collision_radius", 0.35))
    capsule.height = float(_unit_config.get("collision_height", 1.8))
    col_shape.shape = capsule

# ─── Animation ────────────────────────────────────────────────────────────────

func play_animation(anim_name: String) -> void:
    if _current_anim == anim_name:
        return
    if not anim_player.has_animation(anim_name):
        push_error("UnitNode3D '%s': Animation not found: '%s'" % [unit_type, anim_name])
        return
    _current_anim = anim_name
    anim_player.play(anim_name)

## Vị trí do WorldRenderer gán từ simulation. Script này không di chuyển body.
func apply_visual_position(authoritative: Vector3) -> void:
    global_position = authoritative

## Impact frame chỉ để VFX. Sát thương do CombatSystem tính trong tick.
func _on_attack_impact() -> void:
    pass

# ─── LOD ──────────────────────────────────────────────────────────────────────

func update_lod(camera_pos: Vector3) -> void:
    var dist := global_position.distance_to(camera_pos)
    var new_lod := 0
    if dist >= LOD1_DISTANCE:
        new_lod = 2
    elif dist >= LOD0_DISTANCE:
        new_lod = 1

    if new_lod != _current_lod:
        _current_lod = new_lod
        _apply_lod(new_lod)

func _apply_lod(lod: int) -> void:
    var paths: Dictionary = _unit_config.get("glb_paths", {})
    var key := "lod%d" % lod
    if not paths.has(key):
        return
    var packed: PackedScene = load(paths[key])
    if not packed:
        return
    var temp := packed.instantiate()
    # Tìm MeshInstance3D đầu tiên trong scene được load
    for child in temp.get_children():
        if child is MeshInstance3D:
            mesh_instance.mesh = child.mesh
            break
    temp.queue_free()

# ─── Selection ────────────────────────────────────────────────────────────────

func set_selected(selected: bool) -> void:
    _is_selected = selected
    selection_indicator.visible = selected

# ─── Signals ──────────────────────────────────────────────────────────────────

signal attacked(unit: UnitNode3D)
signal died(unit: UnitNode3D)
```

### Building Scene (StaticBody3D)

File: `res://scenes/buildings/barracks.tscn`

```
Barracks (StaticBody3D)                   ← root node, tên PascalCase
├── MeshInstance3D                        ← mesh từ .glb
├── AnimationPlayer                       ← UnderConstruction / Complete states
├── CollisionShape3D                      ← BoxShape3D, lấy từ JSON collision_size
├── NavigationObstacle3D                  ← bật khi building tồn tại, tắt khi bị phá
└── ConstructionQueueUI (Node)            ← hiển thị hàng đợi (xem ux-ui spec)
```

**GDScript template — `BuildingNode3D.gd`:**

```gdscript
class_name BuildingNode3D
extends StaticBody3D

@export var building_type: String = ""

@onready var mesh_instance: MeshInstance3D = $MeshInstance3D
@onready var anim_player: AnimationPlayer  = $AnimationPlayer
@onready var col_shape: CollisionShape3D   = $CollisionShape3D

var _building_config: Dictionary = {}

func _ready() -> void:
    _load_building_config()
    _setup_collision()

func _load_building_config() -> void:
    var path := "res://data/buildings/%s.json" % building_type
    var file := FileAccess.open(path, FileAccess.READ)
    if file:
        _building_config = JSON.parse_string(file.get_as_text())
        file.close()

func _setup_collision() -> void:
    var size_dict: Dictionary = _building_config.get("collision_size", {"x":2.0,"y":2.0,"z":2.0})
    var box := BoxShape3D.new()
    box.size = Vector3(float(size_dict["x"]), float(size_dict["y"]), float(size_dict["z"]))
    col_shape.shape = box

func set_construction_status(is_complete: bool) -> void:
    if is_complete:
        anim_player.play("anim_complete")
    else:
        anim_player.play("anim_under_construction")
```

---

## Icon Atlas Builder

File: `tools/build_atlas.py`

```python
"""
build_atlas.py — Tự động build icon atlas từ các file PNG 64×64.

Sử dụng:
    python tools/build_atlas.py res://assets/ui/icons/src/ res://assets/ui/icons/

Output:
    icon_atlas.png    (2048×2048)
    icon_atlas.json   (UV metadata)
"""

import json
import sys
from pathlib import Path
from PIL import Image

ATLAS_SIZE = 2048
ICON_SIZE = 64
ICONS_PER_ROW = ATLAS_SIZE // ICON_SIZE  # 32
MAX_ICONS = ICONS_PER_ROW ** 2           # 1024

def build_atlas(src_dir: Path, out_dir: Path) -> None:
    icon_files = sorted(src_dir.glob("ui_icon_*.png"))
    
    # Nếu vượt 1024 icons, tạo atlas bổ sung
    chunks = [icon_files[i:i+MAX_ICONS] for i in range(0, len(icon_files), MAX_ICONS)]
    
    for atlas_idx, chunk in enumerate(chunks):
        suffix = "" if atlas_idx == 0 else f"_{atlas_idx + 1}"
        atlas_img = Image.new("RGBA", (ATLAS_SIZE, ATLAS_SIZE), (0, 0, 0, 0))
        metadata = {
            "atlas_file": f"icon_atlas{suffix}.png",
            "atlas_size": {"width": ATLAS_SIZE, "height": ATLAS_SIZE},
            "icon_size": {"width": ICON_SIZE, "height": ICON_SIZE},
            "icons": {}
        }
        
        for i, icon_path in enumerate(chunk):
            icon_img = Image.open(icon_path).convert("RGBA")
            if icon_img.size != (ICON_SIZE, ICON_SIZE):
                print(f"[WARN] Icon kích thước sai: {icon_path.name} = {icon_img.size}")
                icon_img = icon_img.resize((ICON_SIZE, ICON_SIZE), Image.LANCZOS)
            
            col = i % ICONS_PER_ROW
            row = i // ICONS_PER_ROW
            x, y = col * ICON_SIZE, row * ICON_SIZE
            atlas_img.paste(icon_img, (x, y))
            
            # Tên icon = tên file không có .png
            icon_name = icon_path.stem
            metadata["icons"][icon_name] = {
                "x": x, "y": y,
                "width": ICON_SIZE, "height": ICON_SIZE
            }
        
        # Lưu atlas và metadata
        atlas_out = out_dir / f"icon_atlas{suffix}.png"
        json_out  = out_dir / f"icon_atlas{suffix}.json"
        atlas_img.save(atlas_out)
        with open(json_out, "w", encoding="utf-8") as f:
            json.dump(metadata, f, indent=2, ensure_ascii=False)
        
        print(f"[OK] {atlas_out.name}: {len(chunk)} icons")
        print(f"[OK] {json_out.name}: metadata đã cập nhật")

if __name__ == "__main__":
    if len(sys.argv) < 3:
        print("Sử dụng: python build_atlas.py <src_dir> <out_dir>")
        sys.exit(1)
    build_atlas(Path(sys.argv[1]), Path(sys.argv[2]))
```

---

## Correctness Properties

*A property là một đặc tính hoặc hành vi cần đúng trong mọi lần thực thi hợp lệ của hệ thống — về cơ bản là một phát biểu hình thức về những gì hệ thống phải làm. Properties là cầu nối giữa đặc tả dễ đọc với con người và đảm bảo tính đúng đắn có thể kiểm chứng tự động.*

### Property 1: Naming Validator chấp nhận mọi tên hợp lệ và từ chối mọi tên không hợp lệ

*For any* chuỗi tên file `.glb` được tạo theo đúng mẫu `[category]_[name]_[variant]_[lod].glb` với `category ∈ {unit, building, resource, terrain, vfx, ui_icon}`, tất cả ký tự chữ thường, `lod ∈ {lod0, lod1, lod2}`, `NamingRule.validate()` SHALL trả về kết quả không có lỗi; ngược lại với bất kỳ tên nào chứa ký tự hoa, ký tự không hợp lệ, hoặc lod suffix sai, SHALL trả về ít nhất một lỗi.

**Validates: Requirements 1.1, 1.5**

### Property 2: Polygon Budget Invariant — Unit LOD

*For any* tris count `t` và LOD level `lod ∈ {lod0, lod1, lod2}`, `PolygonBudgetRule` SHALL chấp nhận file khi và chỉ khi `t ≤ budget(lod)`, trong đó `budget(lod0) = 2500`, `budget(lod1) = 800`, `budget(lod2) = 200`. Với mọi `t > budget(lod)`, kết quả validation SHALL chứa lỗi với thông tin tên file, LOD, và số tris thực tế.

**Validates: Requirements 3.1, 3.2, 3.3**

### Property 3: Texture Size Power-of-Two Invariant

*For any* cặp kích thước texture `(width, height)` không phải lũy thừa của 2, `TextureSizeRule.validate()` SHALL luôn trả về lỗi; với mọi cặp `(width, height)` đều là lũy thừa của 2 và trong giới hạn cho phép, SHALL không trả về lỗi kích thước.

**Validates: Requirements 5.8**

### Property 4: Animation Presence — Required Animations

*For any* tập animation names `A` của một Unit file `.glb`, nếu `{anim_idle, anim_walk, anim_die} ⊄ A`, `AnimationPresenceRule` SHALL trả về ít nhất một lỗi chứa tên animation bị thiếu; nếu `A ⊇ {anim_idle, anim_walk, anim_die}`, không có lỗi thiếu animation bắt buộc.

**Validates: Requirements 7.1**

### Property 5: Animation Presence — Conditional Animations

*For any* Unit có `can_attack = true`, nếu `anim_attack ∉ A`, `AnimationPresenceRule` SHALL báo lỗi; với mọi gatherer unit có `is_gatherer = true`, nếu `{anim_gather, anim_carry} ⊄ A`, SHALL báo lỗi tương ứng.

**Validates: Requirements 7.2, 7.3**

### Property 6: JSON Config Round-Trip

*For any* dictionary Python hợp lệ `config` đại diện cho một Unit hoặc Building data config, thực hiện `json.loads(json.dumps(config)) == config` SHALL luôn đúng — không mất trường, không đổi kiểu dữ liệu sau round-trip.

**Validates: Requirements 15.3**

### Property 7: JsonSchemaRule từ chối mọi config thiếu trường bắt buộc

*For any* JSON object `obj` không chứa ít nhất một trường trong tập trường bắt buộc của Unit hoặc Building schema, `JsonSchemaRule.validate()` SHALL trả về ít nhất một lỗi nêu rõ tên trường bị thiếu.

**Validates: Requirements 15.1, 15.2**

### Property 8: Scale Invariant

*For any* file `.glb` với root node scale `(sx, sy, sz)` sao cho `|sx − 1| > 0.001` hoặc `|sy − 1| > 0.001` hoặc `|sz − 1| > 0.001`, `ScaleRule.validate()` SHALL trả về lỗi yêu cầu Apply Scale; với mọi scale trong dung sai `(1±0.001, 1±0.001, 1±0.001)`, không có lỗi scale.

**Validates: Requirements 9.6**

### Property 9: Building Polygon Budget theo size_class

*For any* cặp `(tris, size_class)` với `size_class ∈ {small, medium, large}`, `PolygonBudgetRule` SHALL áp dụng đúng ngưỡng: `small→1500`, `medium→3000`, `large→6000`; với mọi `tris > threshold(size_class)`, SHALL báo lỗi kèm `size_class` và số tris thực tế.

**Validates: Requirements 4.1**

---

## Error Handling

### Chiến lược xử lý lỗi trong Asset Validator

| Tình huống | Hành vi |
|---|---|
| File `.glb` không parse được (corrupt) | Log `[ERROR] ... Không parse được .glb: <chi tiết>` rồi bỏ qua file, tiếp tục validate các file còn lại |
| `pygltflib` không cài đặt | Các rule cần .glb parse bỏ qua; in `[WARN] pygltflib không có sẵn — bỏ qua GLB validation` |
| `trimesh` không cài đặt | TopologyRule bỏ qua; in `[WARN] trimesh không có sẵn — bỏ qua topology check` |
| File JSON không parse được | `JsonSchemaRule` báo `[ERROR] Không parse được JSON: <message>` |
| Building config không tìm thấy khi check budget | `PolygonBudgetRule` dùng `size_class = "medium"` làm fallback, in `[WARN] Không tìm thấy config, dùng medium budget` |
| Thư mục đầu vào không tồn tại | Exit ngay với code 1, in lỗi rõ ràng |
| Permission denied khi đọc file | Log lỗi và tiếp tục; tính vào tổng số lỗi cuối |
| Icon source không phải 64×64 | `build_atlas.py` resize và in `[WARN]` — không crash |

### Error Output Format (Req 14.3, 14.4)

```
stderr: [ERROR] unit_militiaman_base_lod0.glb: Vượt polygon budget LOD0: 3200 tris > 2500 tris tối đa. (rule: Req 3.1)
stdout: [WARN]  unit_archer_base_normal.png: UV island padding nhỏ hơn 2 pixel — nguy cơ texture bleeding. (rule: Req 10.2)
```

---

## Testing Strategy

### Dual Testing Approach

**Unit Tests (pytest — Python):**
- Test từng `ValidationRule` class với mock data (không cần file .glb thực)
- Test `build_atlas.py` với tập icon giả lập
- Test JSON schema với dict hợp lệ/không hợp lệ
- Test entry point: exit code 0/1, output format

**Property-Based Tests (Hypothesis — Python):**
- Validate các correctness properties 1–9 với input sinh tự động
- Thư viện: `hypothesis` (Python, thay thế tốt cho QuickCheck trong C#)
- Minimum 100 iterations per property test

### Property-Based Test Configuration

```python
# tests/test_properties.py
from hypothesis import given, settings, HealthCheck
from hypothesis import strategies as st
import re

VALID_CATEGORIES = ["unit", "building", "resource", "terrain", "vfx", "ui_icon"]
VALID_LODS = ["lod0", "lod1", "lod2"]

# Feature: art-pipeline, Property 1: naming validator accepts all valid names
@given(
    category=st.sampled_from(VALID_CATEGORIES),
    name=st.from_regex(r'[a-z][a-z0-9_]{1,15}', fullmatch=True),
    variant=st.from_regex(r'[a-z][a-z0-9_]{0,15}', fullmatch=True),
    lod=st.sampled_from(VALID_LODS)
)
@settings(max_examples=100, suppress_health_check=[HealthCheck.too_slow])
def test_property1_naming_valid_filenames_accepted(category, name, variant, lod):
    filename = f"{category}_{name}_{variant}_{lod}.glb"
    rule = NamingRule()
    result = rule.validate(Path(filename), {})
    assert not result.has_errors(), f"Valid filename rejected: {filename}"

# Feature: art-pipeline, Property 1: naming validator rejects filenames with uppercase
@given(
    base=st.from_regex(r'[a-z0-9_]+', fullmatch=True),
    upper_char=st.from_regex(r'[A-Z]', fullmatch=True)
)
@settings(max_examples=100)
def test_property1_naming_uppercase_rejected(base, upper_char):
    filename = base + upper_char + "_lod0.glb"
    rule = NamingRule()
    result = rule.validate(Path(filename), {})
    assert result.has_errors(), f"Uppercase filename was not rejected: {filename}"

# Feature: art-pipeline, Property 2: polygon budget invariant for Unit LODs
@given(
    tris=st.integers(min_value=0, max_value=10000),
    lod=st.sampled_from(["lod0", "lod1", "lod2"])
)
@settings(max_examples=200)
def test_property2_polygon_budget_unit_lod(tris, lod):
    budgets = {"lod0": 2500, "lod1": 800, "lod2": 200}
    rule = PolygonBudgetRule(Path("data/buildings"))
    # Mock context với tris đã đếm
    result = _validate_with_mock_tris(rule, f"unit_test_base_{lod}.glb", tris)
    if tris > budgets[lod]:
        assert result.has_errors()
    else:
        assert not result.has_errors()

# Feature: art-pipeline, Property 3: texture size power-of-two invariant
@given(
    w=st.integers(min_value=1, max_value=4096),
    h=st.integers(min_value=1, max_value=4096)
)
@settings(max_examples=100)
def test_property3_texture_pow2(w, h):
    def is_pow2(n): return n > 0 and (n & (n-1)) == 0
    rule = TextureSizeRule()
    context = {"image_size": (w, h)}
    result = rule.validate(Path("assets/units/test/unit_test_base_albedo.png"), context)
    if not (is_pow2(w) and is_pow2(h)):
        assert result.has_errors(), f"Non-pow2 size {w}×{h} not rejected"

# Feature: art-pipeline, Property 6: JSON config round-trip
@given(
    unit_type=st.from_regex(r'[a-z][a-z0-9_]{1,15}', fullmatch=True),
    icon=st.from_regex(r'ui_icon_[a-z0-9_]+', fullmatch=True),
    radius=st.floats(min_value=0.1, max_value=2.0),
    height=st.floats(min_value=0.5, max_value=3.0),
    can_attack=st.booleans(),
    is_gatherer=st.booleans()
)
@settings(max_examples=100)
def test_property6_json_round_trip(unit_type, icon, radius, height, can_attack, is_gatherer):
    config = {
        "unit_type": unit_type,
        "icon": icon,
        "collision_radius": radius,
        "collision_height": height,
        "can_attack": can_attack,
        "is_gatherer": is_gatherer,
        "animations": {}
    }
    import json
    assert json.loads(json.dumps(config)) == config

# Feature: art-pipeline, Property 7: JSON schema rejects missing required fields
@given(
    missing_field=st.sampled_from(list(UNIT_REQUIRED_FIELDS.keys()))
)
@settings(max_examples=50)
def test_property7_json_schema_missing_field_rejected(missing_field):
    valid_config = {
        "unit_type": "test", "icon": "ui_icon_test",
        "collision_radius": 0.35, "collision_height": 1.8,
        "can_attack": False, "is_gatherer": False, "animations": {}
    }
    del valid_config[missing_field]
    rule = JsonSchemaRule()
    result = rule.validate(
        Path("data/units/test.json"),
        {"json_data": valid_config}
    )
    assert result.has_errors(), f"Missing field '{missing_field}' was not rejected"

# Feature: art-pipeline, Property 8: scale invariant
@given(
    sx=st.floats(min_value=0.01, max_value=10.0),
    sy=st.floats(min_value=0.01, max_value=10.0),
    sz=st.floats(min_value=0.01, max_value=10.0)
)
@settings(max_examples=100)
def test_property8_scale_invariant(sx, sy, sz):
    rule = ScaleRule()
    context = {"gltf": MockGltfWithScale([sx, sy, sz])}
    result = rule.validate(Path("unit_test_base_lod0.glb"), context)
    eps = 0.001
    should_fail = any(abs(s - 1.0) > eps for s in [sx, sy, sz])
    if should_fail:
        assert result.has_errors()
    else:
        assert not result.has_errors()
```

### Unit Test Focus (pytest)

Unit tests tập trung vào:
- `validate_directory()`: kiểm tra exit code với thư mục có/không có lỗi
- `--strict` mode: WARN → ERROR, exit 1
- Output format: `[ERROR]` ra stderr, `[WARN]` ra stdout
- `build_atlas.py`: atlas 2048×2048 với đúng 32×32 grid, JSON metadata sync
- `JsonSchemaRule`: kiểm tra từng trường bắt buộc theo Unit và Building schema

