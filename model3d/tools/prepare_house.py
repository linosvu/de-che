"""Prepare the user's cottage in a separate scene; preserve source mesh/file.
Run in live Blender. Vertex RGB is palette, alpha is an opaque team mask.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path

ROOT = Path('D:/APP/GAME1')
OUT = ROOT / 'model3d/house/runtime-prepared'
SCENE = 'House_Runtime_v1'


def parts(bm):
    bm.verts.ensure_lookup_table()
    seen = set()
    result = []
    for v in bm.verts:
        if v in seen:
            continue
        stack = [v]
        seen.add(v)
        verts = []
        while stack:
            cur = stack.pop()
            verts.append(cur)
            for edge in cur.link_edges:
                other = edge.other_vert(cur)
                if other not in seen:
                    seen.add(other)
                    stack.append(other)
        result.append(set(f for v in verts for f in v.link_faces))
    return result


def health(mesh):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    result = dict(boundary_edges=sum(e.is_boundary for e in bm.edges),
                  nonmanifold_edges=sum(not e.is_manifold and not e.is_boundary for e in bm.edges),
                  inconsistent_edges=sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
                  zero_area_faces=sum(f.calc_area() < 1e-12 for f in bm.faces))
    bm.free()
    return result


def clean_export_mesh(mesh):
    mesh.validate(verbose=False, clean_customdata=False)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bad = [f for f in bm.faces if f.calc_area() < 1e-12]
    if bad:
        bmesh.ops.delete(bm, geom=bad, context='FACES_ONLY')
    wire = [e for e in bm.edges if not e.link_faces]
    if wire:
        bmesh.ops.delete(bm, geom=wire, context='EDGES')
    bad = [e for e in bm.edges if len(e.link_faces) > 2]
    if bad:
        bmesh.ops.split_edges(bm, edges=bad)
    loose = [v for v in bm.verts if not v.link_edges]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.validate(verbose=False, clean_customdata=True)


def build():
    assert bpy.context.mode == 'OBJECT'
    assert not bpy.data.scenes.get(SCENE), 'Prepared scene already exists'
    assert not (OUT / 'house_prepared.blend').exists(), 'Preserve existing prepared version'
    source = bpy.data.objects['wooden cottage 3d model']
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'before_house.blend'), copy=True)
    scene = bpy.data.scenes.new(SCENE)
    bpy.context.window.scene = scene
    mesh = source.data.copy()
    mesh.name = 'House_Clean_Palette'
    bm = bmesh.new()
    bm.from_mesh(mesh)
    color = bm.loops.layers.float_color.new('HousePalette')
    # Classify original connected pieces before any topology repair.
    wood_parts = {1,2,7,8,9,10,11,12,13,14,15,16,17,18,19,21,22,23,25,26,27,28,30,31,32,33,34}
    for index, faces in enumerate(parts(bm)):
        for face in faces:
            c = face.calc_center_median()
            roof = index in {3,29} or (index == 0 and c.z > .34 and abs(face.normal.z) > .25)
            rgb, mask = (.66,.49,.29), 0.0
            if index in wood_parts:
                rgb = (.22,.105,.042)
            elif index == 20 or (index == 0 and c.z < .055):
                rgb = (.32,.29,.25)
            elif roof:
                rgb, mask = (.47,.16,.065), 1.0
            elif index in {4,24,6}:
                rgb = (.34,.19,.085)
            # Small deterministic face variation avoids a completely flat palette.
            shade = .94 + .09 * ((face.index * 37 % 13) / 12)
            for loop in face.loops:
                loop[color] = (*[v * shade for v in rgb], mask)
    bad_faces = [f for f in bm.faces if f.calc_area() < 1e-12]
    bmesh.ops.delete(bm, geom=bad_faces, context='FACES_ONLY')
    # Split overlapping junction edges rather than fill architectural openings.
    bad_edges = [e for e in bm.edges if len(e.link_faces) > 2]
    if bad_edges:
        bmesh.ops.split_edges(bm, edges=bad_edges)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    # Preserve intentional sheet geometry/open undersides; use authored exterior normals.
    for v in bm.verts:
        v.co *= 3.8 / .99951171875
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.materials.clear()
    mat = bpy.data.materials.new('House_VertexPalette_Opaque')
    mat.use_nodes = True
    mat.use_backface_culling = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = .88
    vc = nodes.new('ShaderNodeVertexColor')
    vc.layer_name = 'HousePalette'
    mat.node_tree.links.new(vc.outputs['Color'], bsdf.inputs['Base Color'])
    # Alpha is DATA; never link it to transparency.
    mesh.materials.append(mat)
    clean_export_mesh(mesh)
    objects = []
    report = []
    for lod, ratio in enumerate([1.0, .58, .28]):
        obj = bpy.data.objects.new(f'House_LOD{lod}', mesh.copy())
        scene.collection.objects.link(obj)
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        if lod:
            dec = obj.modifiers.new('Offline_LOD', 'DECIMATE')
            dec.ratio = ratio
            bpy.ops.object.modifier_apply(modifier=dec.name)
        clean_export_mesh(obj.data)
        obj.data.calc_loop_triangles()
        path = OUT / f'house_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True,
                                 export_animations=False, export_texcoords=False,
                                 export_normals=True, export_materials='EXPORT',
                                 export_vertex_color=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name == 'Name'),
                                 export_vertex_color_name='HousePalette')
        data = path.read_bytes()
        size = struct.unpack_from('<I', data, 12)[0]
        gltf = json.loads(data[20:20+size])
        prim = gltf['meshes'][0]['primitives'][0]
        assert 'COLOR_0' in prim['attributes']
        triangles = gltf['accessors'][prim['indices']]['count'] // 3
        info = dict(lod=lod, file=path.name, triangles=triangles,
                    render_vertices=gltf['accessors'][prim['attributes']['POSITION']]['count'],
                    bytes=len(data), size=list(obj.dimensions), **health(obj.data))
        report.append(info)
        objects.append(obj)
        obj.select_set(False)
        obj.hide_set(lod != 0)
        obj.hide_render = lod != 0
    bpy.context.view_layer.objects.active = objects[0]
    objects[0].select_set(True)
    bpy.data.libraries.write(str(OUT / 'house_prepared.blend'), {scene}, path_remap='RELATIVE', fake_user=True, compress=True)
    (OUT / 'manifest.json').write_text(json.dumps(dict(source=str(ROOT/'model3d/house/house.blend'),
        footprint=[4,4], mask='COLOR_0.a is team mask; opaque', lods=report), indent=2), encoding='utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    build()
