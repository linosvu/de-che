"""Second pass on prepared cottage, staged separately; preserve v1 and source."""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path

ROOT = Path('D:/APP/GAME1')
OUT = ROOT / 'model3d/house/runtime-optimized'
SCENE = 'House_Runtime_v2'
PALETTE = [( .66,.49,.29),(.22,.105,.042),(.32,.29,.25),(.47,.16,.065),(.34,.19,.085)]


def architectural_normals(mesh):
    # Collapse can leave interpolated custom normals that make a flat roof bulge.
    # Keep planar roof faces crisp; preserve authored shading on wood/walls.
    normals = [tuple(n.vector) for n in mesh.corner_normals]
    colors = mesh.color_attributes['HousePalette']
    for face in mesh.polygons:
        if all(colors.data[i].color[3] > .5 for i in face.loop_indices):
            for i in face.loop_indices:
                normals[i] = tuple(face.normal)
    mesh.normals_split_custom_set(normals)


def export(obj, lod):
    for other in bpy.context.scene.objects:
        other.select_set(False)
    obj.hide_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    props = bpy.ops.export_scene.gltf.get_rna_type().properties
    option = lambda prop, label: next(e.identifier for e in props[prop].enum_items if e.name == label)
    path = OUT / f'house_lod{lod}.glb'
    bpy.ops.export_scene.gltf(filepath=str(path),
        use_selection=True, use_active_scene=True, export_animations=False, export_texcoords=False, export_normals=True,
        export_vertex_color=option('export_vertex_color','Name'), export_vertex_color_name='HousePalette')
    data = path.read_bytes()
    gltf = json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
    primitive = gltf['meshes'][0]['primitives'][0]
    assert len(gltf['meshes']) == 1 and len(gltf['meshes'][0]['primitives']) == 1
    assert 'COLOR_0' in primitive['attributes'] and not gltf.get('textures')
    return dict(lod=lod, file=path.name,
        triangles=gltf['accessors'][primitive['indices']]['count']//3,
        render_vertices=gltf['accessors'][primitive['attributes']['POSITION']]['count'],
        bytes=len(data), size=list(obj.dimensions))


def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'house_optimized.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    source = bpy.data.objects['House_LOD0']
    baseline = json.loads((ROOT/'model3d/house/runtime-prepared/manifest.json').read_text())
    ns = {'__name__':'house_helpers'}
    exec(compile((ROOT/'model3d/tools/prepare_house.py').read_text(encoding='utf8'),'prepare_house.py','exec'),ns,ns)
    scene = bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    base = source.data.copy()
    # Face color noise caused vertex splits. Keep five coherent architectural colors.
    attr = base.color_attributes['HousePalette']
    for item in attr.data:
        rgb = item.color[:3]
        nearest = min(PALETTE,key=lambda p:sum((p[i]-rgb[i])**2 for i in range(3)))
        item.color = (*nearest,1.0 if item.color[3]>.5 else 0.0)
    report=[]
    objects=[]
    for lod, ratio in enumerate([.78,.40,.16]):
        obj = bpy.data.objects.new(f'House_Optimized_LOD{lod}',base.copy())
        scene.collection.objects.link(obj)
        bpy.context.view_layer.objects.active=obj
        obj.select_set(True)
        modifier=obj.modifiers.new('Offline_Simplify','DECIMATE')
        modifier.ratio=ratio
        bpy.ops.object.modifier_apply(modifier=modifier.name)
        ns['clean_export_mesh'](obj.data)
        # Resnap interpolated palette to avoid reintroducing color-only split vertices.
        attr=obj.data.color_attributes['HousePalette']
        for face in obj.data.polygons:
            colors=[tuple(attr.data[i].color) for i in face.loop_indices]
            rgb=[sum(c[i] for c in colors)/len(colors) for i in range(3)]
            nearest=min(PALETTE,key=lambda p:sum((p[i]-rgb[i])**2 for i in range(3)))
            mask=1.0 if sum(c[3] for c in colors)/len(colors)>.5 else 0.0
            for i in face.loop_indices:attr.data[i].color=(*nearest,mask)
        architectural_normals(obj.data)
        info=export(obj,lod)
        info.update(ns['health'](obj.data))
        assert info['nonmanifold_edges']==info['inconsistent_edges']==info['zero_area_faces']==0
        report.append(info)
        objects.append(obj)
        obj.select_set(False)
        obj.hide_set(lod!=0)
        obj.hide_render=lod!=0
    bpy.context.view_layer.objects.active=objects[0]
    objects[0].select_set(True)
    bpy.data.libraries.write(str(OUT/'house_optimized.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(source='runtime-prepared/house_prepared.blend',
        footprint=[4,4],baseline=baseline['lods'],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))


if __name__=='__main__':
    build()
