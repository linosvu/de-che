# Map Editor

The editor reserves separate layout regions for the document header, scrolling sidebar, map canvas, and status footer. Its 3D world lives in a `SubViewport`; pointer input is accepted only through the canvas. Resizing the window fits the map to the available canvas.

- **Công cụ**: place starting towns/resources, erase objects, draw rivers or shallow crossings. Only settings relevant to the active tool appear.
- **Bản đồ**: map dimensions, terrain preset, river generation seed/winding, and document totals.
- **Tác vụ**: validate the map, view shortcuts, clear objects, or return to Hub.
- **Mở / Lưu**: choose a JSON map or save under the name in the header. Unsaved changes are indicated and protected when opening another map or leaving the editor.

Shortcuts: 1–6 select objects; X/Delete select erase; Ctrl+S save; Ctrl+O open; Ctrl+Z undo river edits; F/Home fit; middle-drag pan; wheel zoom over the canvas; Esc cancel a stroke or release focus. River undo restores resources cleared by river edits; object edits and map resizing reset that history.

Terrain presets replace both terrain and channels: **Đồng bằng** removes hills/water, **Đồi thấp** keeps hills without water, and **Đồi và sông** generates editable channels using the current width, seed and winding. These operations can be undone. Drawing a river afterwards can combine water with either dry preset. Shrinking/removing water re-evaluates the resource pool retained in river history, without restoring resources deliberately deleted by object edits.

New channels route around towns and villager starts before creating water masks; base flattening affects hills, not channel continuity. Generated fords are placed on actual channel segments inside the map. Legacy river geometry remains readable for save compatibility; use **Sinh sông theo thiết lập** to replace an old clipped channel.

## Reusable UI

- `de-che/ui/editor/EditorTheme.gd`: palette and native control styling.
- `de-che/ui/editor/EditorWidgets.gd`: fields, actions, sections, and scrolling layout helpers.
- `de-che/ui/editor/MapEditorUI.gd`: workspace layout, contextual controls, and dialogs; emits actions without editing map data. River settings are the same control instances mounted in either tab.
- `de-che/scenes/tools/MapEditor.gd`: document operations, camera/input, and preview rendering. Terrain previews and per-resource MultiMeshes are retained until their data changes; cursor picking updates only when necessary.

## Verification

Run these scenes with the Godot Mono executable and `--path de-che`:

- `res://scenes/benchmark/MapEditorLayoutChecks.tscn`: layout at 800×600 through 2560×1440, contextual UI, control reuse, input isolation, document state, and incremental preview updates. Writes workspace/settings/compact screenshots to `docs/`.
- `res://scenes/benchmark/RiverEditorChecks.tscn`: river editing, width changes, undo, generation, valid export, and actual mouse drag dispatch.
- `res://scenes/benchmark/RiverGameplayChecks.tscn`: gameplay surface and editor map round trip.
- `res://scenes/benchmark/TerrainConflictChecks.tscn`: selecting the river preset on skirmish, editable paths/width, dry presets, resource restoration, undo, and preview/export agreement.
