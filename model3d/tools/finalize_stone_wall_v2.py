import bpy
from pathlib import Path
out=Path(__file__).resolve().parents[1]/'stone-wall/v2'
target=out/'stone_wall_v2.blend'
assert not target.exists()
with bpy.data.libraries.load(str(out/'wall_modules_v2.blend'),link=False) as (src,dst):dst.scenes=src.scenes
scene=dst.scenes[0];bpy.context.window.scene=scene
for other in list(bpy.data.scenes):
 if other!=scene:
  for obj in list(other.objects):bpy.data.objects.remove(obj,do_unlink=True)
  bpy.data.scenes.remove(other)
bpy.ops.wm.save_as_mainfile(filepath=str(target))
print('STONE_WALL_SOURCE_V2_SAVED',target)
