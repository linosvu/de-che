"""Run only in a fresh Blender --background --factory-startup process."""
import bpy
import sys
from pathlib import Path

out = Path(__file__).resolve().parents[1] / 'relic/runtime-prepared'
target = out / 'relic_prepared.blend'
assert not target.exists() or '--refresh-generated-relic' in sys.argv, 'Do not overwrite an existing relic source'
with bpy.data.libraries.load(str(out / 'relic_scene_library.blend'), link=False) as (src, dst):
    assert src.scenes == ['Relic_GildedCasket_v1']
    dst.scenes = src.scenes
scene = dst.scenes[0]
bpy.context.window.scene = scene
for other in list(bpy.data.scenes):
    if other == scene:
        continue
    for obj in list(other.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.scenes.remove(other)
base = scene.objects['Relic_LOD0']
base.hide_set(False)
base.hide_render = False
for obj in scene.objects:
    obj.select_set(False)
base.select_set(True)
bpy.context.view_layer.objects.active = base
bpy.ops.wm.save_as_mainfile(filepath=str(target))
print('RELIC_SOURCE_SAVED', target, 'scene', scene.name)
