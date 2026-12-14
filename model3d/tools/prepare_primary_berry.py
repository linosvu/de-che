"""Run build() in Blender with the original berry selected; finalize() writes staging files.

The source snapshot lives next to the outputs. Never writes into the Godot project.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parents[1] / 'food' / 'runtime-prepared'
LOBES = [
    ((.02, .01, .405), (.31, .31, .255)),
    ((-.22, -.17, .255), (.28, .275, .25)),
    ((.22, -.18, .245), (.275, .27, .24)),
    ((-.20, .21, .29), (.29, .28, .28)),
    ((.24, .20, .28), (.255, .29, .27)),
    ((.02, -.34, .18), (.25, .20, .18)),
]


def enum_id(owner, prop, wanted):
    return next(e.identifier for e in owner.bl_rna.properties[prop].enum_items
                if e.identifier.casefold() == wanted.casefold())


def select_only(obj):
    for item in bpy.context.selected_objects:
        item.select_set(False)
    obj.hide_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def components(mesh):
    adj = [set() for _ in mesh.vertices]
    for edge in mesh.edges:
        a, b = edge.vertices
        adj[a].add(b)
        adj[b].add(a)
    seen, result = set(), []
    for vert in mesh.vertices:
        if vert.index in seen:
            continue
        stack, group = [vert.index], set()
        seen.add(vert.index)
        while stack:
            i = stack.pop()
            group.add(i)
            for j in adj[i] - seen:
                seen.add(j)
                stack.append(j)
        result.append(group)
    return result


def berry_surface(center):
    origin = Vector((0, 0, .24))
    direction = (center - origin).normalized()
    hits = []
    for xyz, radii in LOBES:
        q = origin - Vector(xyz)
        a = sum((direction[k] / radii[k]) ** 2 for k in range(3))
        b = 2 * sum(q[k] * direction[k] / radii[k] ** 2 for k in range(3))
        c = sum((q[k] / radii[k]) ** 2 for k in range(3)) - 1
        disc = b * b - 4 * a * c
        if disc >= 0:
            hits.append((-b + math.sqrt(disc)) / (2 * a))
    return origin + direction * (max(hits) + .018)


def build():
    OUT.mkdir(parents=True, exist_ok=True)
    source = bpy.context.active_object
    assert source and source.type == 'MESH'
    assert not bpy.data.objects.get('PrimaryBerry_LOD0'), 'Prepared assets already exist'
    if not (OUT / 'primary_berry_source.blend').exists():
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'primary_berry_source.blend'), copy=True)
    source['berry_source'] = True
    source.name = 'PrimaryBerry_Source_REFERENCE'
    original_image = next(n.image for n in source.data.materials[0].node_tree.nodes
                          if n.type == 'TEX_IMAGE')
    image = bpy.data.images.get('PrimaryBerry_Albedo_512') or original_image.copy()
    image.name = 'PrimaryBerry_Albedo_512'
    image.scale(512, 512)
    image.file_format = enum_id(image, 'file_format', 'png')
    image.filepath_raw = str(OUT / 'primary_berry_albedo_512.png')
    image.save()
    # Image.copy() inherits the packed 4K byte stream. Reload the new PNG to
    # ensure later packing/export cannot silently restore that original stream.
    image.name = 'PrimaryBerry_DownsampleWorking'
    image = bpy.data.images.load(str(OUT / 'primary_berry_albedo_512.png'), check_existing=False)
    image.name = 'PrimaryBerry_Albedo_512'
    image.pack()
    mat = source.data.materials[0].copy()
    mat.name = 'PrimaryBerry_Material'
    mat.use_backface_culling = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    tex = next(n for n in nodes if n.type == 'TEX_IMAGE')
    tex.image = image
    for n in list(nodes):
        if n.type == 'NORMAL_MAP':
            nodes.remove(n)
    color = nodes.new('ShaderNodeVertexColor')
    color.layer_name = 'BerryTint'
    mix = nodes.new('ShaderNodeMixRGB')
    mix.blend_type = enum_id(mix, 'blend_type', 'multiply')
    mix.inputs[0].default_value = 1
    links.new(tex.outputs['Color'], mix.inputs[1])
    links.new(color.outputs['Color'], mix.inputs[2])
    links.new(mix.outputs[0], shader.inputs['Base Color'])
    shader.inputs['Roughness'].default_value = .88
    shader.inputs['Metallic'].default_value = 0
    shader.inputs['Specular IOR Level'].default_value = .22

    collection = bpy.data.collections.new('PrimaryBerry_Prepared')
    bpy.context.scene.collection.children.link(collection)
    canopy_group = min(components(source.data), key=len)
    fruit_groups = [g for g in components(source.data) if g != canopy_group]
    assert len(fruit_groups) == 11
    berries = bpy.data.objects.new('PrimaryBerry_Fruit_work', source.data.copy())
    collection.objects.link(berries)
    bm = bmesh.new()
    bm.from_mesh(berries.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in canopy_group], context='VERTS')
    bm.to_mesh(berries.data)
    bm.free()
    # Keep the original UVs and irregular shapes, simplify only the fruit.
    select_only(berries)
    modifier = berries.modifiers.new('Fruit simplification', 'DECIMATE')
    modifier.ratio = .48
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    for group in components(berries.data):
        center = sum((berries.data.vertices[i].co for i in group), Vector()) / len(group)
        shift = berry_surface(center) - center
        for i in group:
            berries.data.vertices[i].co += shift
    berries.data.materials.clear()
    berries.data.materials.append(mat)
    berries.data.uv_layers.active.name = 'UVMap'
    # The source atlas has green spill around some fruit islands. Use a clean
    # red texel neighbourhood so mips cannot turn berry caps green.
    pixels = list(image.pixels)
    candidates = []
    for y in range(12, 500, 12):
        for x in range(12, 500, 12):
            patch = [pixels[4*((y+dy)*512+x+dx):4*((y+dy)*512+x+dx)+3]
                     for dy in (-4, 0, 4) for dx in (-4, 0, 4)]
            candidates.append((min(c[0]-c[1]-c[2]*.25 for c in patch), x, y))
    _, red_x, red_y = max(candidates)
    for loop in berries.data.uv_layers.active.data:
        loop.uv = ((red_x+.5)/512, (red_y+.5)/512)
    attr = berries.data.color_attributes.new(name='BerryTint', type='FLOAT_COLOR', domain='CORNER')
    for c in attr.data:
        c.color = (.92, .78, .78, 1)
    for p in berries.data.polygons:
        p.use_smooth = True

    bm = bmesh.new()
    for index, (xyz, radii) in enumerate(LOBES):
        created = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)['verts']
        for v in created:
            v.co = Vector(xyz) + Vector(tuple(v.co[k] * radii[k] for k in range(3)))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new('PrimaryBerry_Canopy_mesh')
    bm.to_mesh(mesh)
    bm.free()
    canopy = bpy.data.objects.new('PrimaryBerry_Depleted', mesh)
    collection.objects.link(canopy)
    mesh.materials.append(mat)
    uv = mesh.uv_layers.new(name='UVMap')
    attr = mesh.color_attributes.new(name='BerryTint', type='FLOAT_COLOR', domain='CORNER')
    for face in mesh.polygons:
        face.use_smooth = True
        for li in face.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            uv.data[li].uv = (.5 + co.x * .012, .5 + co.y * .012)
            shade = .90 + .10 * math.sin(co.x*37+co.y*19) * math.cos(co.z*31)
            light = (.66 + .35 * co.z / .67) * shade
            attr.data[li].color = (.78 * light, .83 * light, .66 * light, 1)
    full = bpy.data.objects.new('PrimaryBerry_LOD0', mesh.copy())
    collection.objects.link(full)
    select_only(full)
    berries.select_set(True)
    bpy.ops.object.join()
    full.data.name = 'PrimaryBerry_LOD0_mesh'
    full['asset_role'] = 'berry bush, full fruit'
    full['source_triangle_count'] = 970
    full['texture_resolution'] = 512
    full['berry_count'] = 11
    full['pivot'] = 'ground center; Blender Z up; metres'
    canopy['asset_role'] = 'harvested bush; no berries'
    canopy.hide_set(True)
    canopy.hide_render = True
    source.hide_set(True)
    source.hide_render = True
    select_only(full)
    print(json.dumps({'built': full.name, 'triangles': sum(len(p.vertices)-2 for p in full.data.polygons),
                      'vertices': len(full.data.vertices), 'berries': len(fruit_groups), 'texture': list(image.size)}))


def stats(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    result = {
        'vertices': len(bm.verts),
        'triangles': sum(len(f.verts)-2 for f in bm.faces),
        'boundary_edges': sum(e.is_boundary for e in bm.edges),
        'non_manifold_edges': sum(not e.is_manifold for e in bm.edges),
        'loose_vertices': sum(not v.link_edges for v in bm.verts),
        'zero_area_faces': sum(f.calc_area() < 1e-10 for f in bm.faces),
        'inconsistent_edges': sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
        'components': len(components(obj.data)),
        'materials': len(obj.data.materials),
        'size_metres': list(obj.dimensions),
        'scale': list(obj.scale),
        'bottom_z': min((obj.matrix_world @ v.co).z for v in obj.data.vertices),
    }
    bm.free()
    return result


def validate_exports():
    report = {}
    for path in sorted(OUT.glob('*.glb')):
        data = path.read_bytes()
        magic, version, length = struct.unpack_from('<III', data)
        count, chunk_type = struct.unpack_from('<II', data, 12)
        gltf = json.loads(data[20:20+count])
        assert magic == 0x46546C67 and version == 2 and length == len(data)
        assert chunk_type == 0x4E4F534A
        assert all(len(gltf[k]) == 1 for k in ('meshes', 'materials', 'images', 'nodes'))
        assert len(gltf['meshes'][0]['primitives']) == 1
        primitive = gltf['meshes'][0]['primitives'][0]
        assert 'COLOR_0' in primitive['attributes'] and 'COLOR_1' not in primitive['attributes']
        view = gltf['bufferViews'][gltf['images'][0]['bufferView']]
        png_start = 28 + count + view.get('byteOffset', 0)
        size = struct.unpack_from('>II', data, png_start+16)
        assert size == (512, 512), size
        assert not gltf['materials'][0].get('doubleSided', False)
        report[path.name] = {
            'triangles': gltf['accessors'][primitive['indices']]['count']//3,
            'render_vertices': gltf['accessors'][primitive['attributes']['POSITION']]['count'],
            'texture': list(size), 'primitives': 1, 'materials': 1, 'bytes': len(data),
        }
    assert len(report) == 6
    (OUT/'export_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    return report


def finalize():
    full = bpy.data.objects['PrimaryBerry_LOD0']
    collection = full.users_collection[0]
    objects = [full]
    for role in ('LOD', 'Depleted_LOD'):
        base = full if role == 'LOD' else bpy.data.objects['PrimaryBerry_Depleted']
        if role != 'LOD':
            objects.append(base)
        for level, ratio in ((1, .45), (2, .20)):
            name = f'PrimaryBerry_{role}{level}'
            existing = bpy.data.objects.get(name)
            if existing:
                objects.append(existing)
                continue
            obj = bpy.data.objects.new(name, base.data.copy())
            collection.objects.link(obj)
            select_only(obj)
            mod = obj.modifiers.new('Distance simplification', 'DECIMATE')
            mod.ratio = ratio
            bpy.ops.object.modifier_apply(modifier=mod.name)
            obj['asset_role'] = base.get('asset_role', '')
            obj['lod'] = level
            objects.append(obj)
    # Closed eight-sided cylinder; a guide only, not part of the visual export.
    collider = bpy.data.objects.get('PrimaryBerry_CollisionGuide')
    if not collider:
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=8,
                             radius1=.32, radius2=.32, depth=.36)
        for v in bm.verts:
            v.co.z += .18
        mesh = bpy.data.meshes.new('PrimaryBerry_CollisionGuide_mesh')
        bm.to_mesh(mesh)
        bm.free()
        collider = bpy.data.objects.new('PrimaryBerry_CollisionGuide', mesh)
        collection.objects.link(collider)
    collider.display_type = enum_id(collider, 'display_type', 'wire')
    collider['guide_only'] = True
    collider['radius_m'] = .32
    collider['height_m'] = .36
    collider.hide_set(True)
    collider.hide_render = True

    manifest = {'source': 'primary_berry_source.blend', 'original_triangles': 970,
                'original_texture': [4096, 4096], 'texture': [512, 512],
                'texture_256': 'optional comparison; not the default',
                'coordinate_system': 'Blender Z up; glTF Y up; metres; pivot at ground',
                'collision_guide': {'radius': .32, 'height': .36},
                'integration': 'staging only; no Godot files changed; LOD distances require engine validation',
                'objects': {}}
    for obj in objects:
        select_only(obj)
        bottom = min(v.co.z for v in obj.data.vertices)
        if abs(bottom) > 1e-8:
            for v in obj.data.vertices:
                v.co.z -= bottom
        obj.data.materials[0].use_backface_culling = True
        info = stats(obj)
        assert all(info[k] == 0 for k in ('boundary_edges', 'non_manifold_edges',
                   'loose_vertices', 'zero_area_faces', 'inconsistent_edges')), info
        assert info['materials'] == 1
        expected_components = 17 if obj.name.startswith('PrimaryBerry_LOD') else 6
        assert info['components'] == expected_components, info
        filename = obj.name.lower() + '.glb'
        # This property uses a dynamic enum callback in current Blender versions.
        import io_scene_gltf2
        props = bpy.ops.export_scene.gltf.get_rna_type().properties
        fmt = next(item[0] for item in io_scene_gltf2.get_format_items(None, bpy.context)
                   if '.glb' in item[1].lower())
        bpy.ops.export_scene.gltf(filepath=str(OUT / filename), export_format=fmt,
                                  use_selection=True, export_materials=next(
                                      e.identifier for e in props['export_materials'].enum_items
                                      if e.name == 'Export'), export_all_vertex_colors=False,
                                  export_vertex_color=next(e.identifier for e in props['export_vertex_color'].enum_items
                                                           if e.name == 'Name'),
                                  export_vertex_color_name='BerryTint',
                                  export_extras=True)
        info['file'] = filename
        info['bytes'] = (OUT / filename).stat().st_size
        manifest['objects'][obj.name] = info
        obj.hide_set(True)
        obj.hide_render = True
    image = bpy.data.images['PrimaryBerry_Albedo_512']
    small = bpy.data.images.load(str(OUT / 'primary_berry_albedo_512.png'), check_existing=False)
    small.name = 'PrimaryBerry_Albedo_256_Comparison'
    small.scale(256, 256)
    small.filepath_raw = str(OUT / 'primary_berry_albedo_256.png')
    small.save()
    bpy.data.images.remove(small)
    # Preserve the original and all unrelated Blender data. Export selection
    # alone determines the runtime dependency graph.
    source = next(o for o in bpy.data.objects if o.get('berry_source'))
    source.hide_set(True)
    source.hide_render = True
    image.filepath = '//primary_berry_albedo_512.png'
    image.pack()
    full.hide_render = False
    select_only(full)
    manifest['export_validation'] = validate_exports()
    (OUT / 'manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / 'primary_berry_prepared.blend'))
    print(json.dumps(manifest, indent=2))


if __name__ == '__main__':
    build()
