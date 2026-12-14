"""Run in background Blender with minerals_prepared.blend loaded.

Creates one clean .blend per mineral without modifying the combined source.
"""
import bpy
from pathlib import Path
from mathutils import Vector

out = Path(__file__).resolve().parents[1] / 'minerals' / 'runtime-prepared'
combined = bpy.data.scenes['MineralDeposits_v1']

for kind in ('Stone', 'Gold'):
    path = out / ('stone_mine.blend' if kind == 'Stone' else 'gold_mine.blend')
    assert not path.exists(), f'Will not overwrite existing standalone file: {path}'
    scene = bpy.data.scenes.new('Mineral_' + kind + '_Standalone')
    scene.render.engine = combined.render.engine
    scene.world = combined.world
    for lod in range(3):
        source = bpy.data.objects[f'Mineral_{kind}_LOD{lod}']
        obj = source.copy()
        obj.data = source.data.copy()
        obj.name = f'{kind}_Mine_LOD{lod}'
        obj.location = (0, 0, 0)
        scene.collection.objects.link(obj)
        obj.hide_render = lod != 0
        obj.hide_viewport = lod != 0
    source = bpy.data.objects['Mineral_Stone_Depleted']
    obj = source.copy()
    obj.data = source.data.copy()
    obj.name = kind + '_Mine_Depleted'
    obj.location = (0, 0, 0)
    scene.collection.objects.link(obj)
    obj.hide_render = obj.hide_viewport = True
    source = bpy.data.objects['Mineral_FootprintGuide']
    obj = source.copy()
    obj.data = source.data.copy()
    obj.name = kind + '_Mine_FootprintGuide'
    scene.collection.objects.link(obj)
    obj.hide_render = obj.hide_viewport = True
    for source in combined.objects:
        if source.type not in ('CAMERA', 'LIGHT'):
            continue
        obj = source.copy()
        obj.data = source.data.copy()
        scene.collection.objects.link(obj)
        if source == combined.camera:
            scene.camera = obj
            obj.data.ortho_scale = 6.4
            obj.location = (5.6, -8, 5)
            obj.rotation_euler = (Vector((0, 0, 1.2)) - obj.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1000, 800
    scene.render.resolution_percentage = 100
    bpy.context.window.scene = scene
    bpy.context.view_layer.update()
    bpy.data.libraries.write(str(path), {scene}, path_remap='RELATIVE', fake_user=True, compress=True)
    assert path.stat().st_size > 10000
    print('SAVED_STANDALONE', kind, str(path), path.stat().st_size)
