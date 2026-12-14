"""Pack just the Wonder scene as a normal independently openable .blend."""
import bpy
import sys
from pathlib import Path

out=Path(__file__).resolve().parents[1]/'wonder/runtime-prepared'
target=out/'wonder_prepared.blend'
assert not target.exists() or '--refresh-generated-wonder' in sys.argv, 'Do not replace an existing Wonder source'
with bpy.data.libraries.load(str(out/'wonder_scene_library.blend'),link=False) as (src,dst):
    assert src.scenes==['Wonder_Ceremonial_v1']
    dst.scenes=src.scenes
scene=dst.scenes[0]
bpy.context.window.scene=scene
# This process starts with --factory-startup; only those factory scene objects
# are discarded. No user data is loaded except the isolated Wonder scene.
for other in list(bpy.data.scenes):
    if other==scene:continue
    for obj in list(other.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.scenes.remove(other)
base=scene.objects['Wonder_LOD0']
base.hide_set(False);base.hide_render=False
for obj in scene.objects:obj.select_set(False)
base.select_set(True);bpy.context.view_layer.objects.active=base
bpy.ops.wm.save_as_mainfile(filepath=str(target))
print('WONDER_SOURCE_SAVED',target,'images',len(bpy.data.images),'scene',scene.name)
