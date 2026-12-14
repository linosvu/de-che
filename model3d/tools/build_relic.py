"""Original low-poly neutral relic. Add a separate scene; preserve live user scenes.

One opaque vertex-color mesh/material per LOD, no textures or modifiers.
Writes staging files only; finalize_relic_file.py makes the standalone source.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'model3d/relic/runtime-prepared'
SCENE = 'Relic_GildedCasket_v1'


def linear(rgb):
    return tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in rgb) + (1,)


GOLD = linear((.95, .68, .22))
LIGHT = linear((1, .84, .42))
BRONZE = linear((.49, .29, .12))
SHADE = linear((.30, .17, .07))
TEAL = linear((.12, .74, .65))
TEAL_LIGHT = linear((.31, .93, .80))
STONE = linear((.29, .34, .36))
STONE_LIGHT = linear((.43, .49, .49))


def enum_id(owner, prop, wanted):
    return next(e.identifier for e in owner.bl_rna.properties[prop].enum_items
                if e.identifier.casefold() == wanted.casefold())


def gem(b, x, y, z, width, height, depth, side=0):
    # A closed eight-triangle gemstone, oriented out from a chest face.
    coords = [(-width / 2, 0, 0), (0, 0, height / 2), (width / 2, 0, 0),
              (0, 0, -height / 2), (0, -depth, 0), (0, depth * .2, 0)]
    angle = side * math.pi / 2
    ca, sa = math.cos(angle), math.sin(angle)
    coords = [(x + a * ca - c * sa, y + a * sa + c * ca, z + d) for a, c, d in coords]
    b.poly(coords, [(i, (i + 1) % 4, 4) for i in range(4)]
           + [((i + 1) % 4, i, 5) for i in range(4)], TEAL)


def geometry(b, lod):
    # Small architectural base, not a terrain tile; centered ground pivot.
    b.box((0, 0, .13 if lod == 2 else .055), (.94, .72, .26 if lod == 2 else .11), STONE)
    if lod < 2:
        b.box((0, 0, .185 if lod == 1 else .15), (.82, .60, .15 if lod == 1 else .08), STONE_LIGHT)
    if lod == 0:
        for x in (-.30, .30):
            for y in (-.20, .20):
                b.box((x, y, .225), (.11, .11, .15), SHADE)
    b.box((0, 0, .31), (.80, .58, .10), GOLD)
    b.box((0, 0, .55), (.70, .50, .44), BRONZE)
    if lod < 2:
        for x in (-.34, .34):
            for y in (-.24, .24):
                b.box((x, y, .55), (.075, .075, .49), LIGHT)
    b.box((0, 0, .795), (.84, .62, .07), LIGHT)
    # Hip-roof lid: a broad silhouette that remains readable in the far LOD.
    b.poly([(-.44, -.33, .83), (.44, -.33, .83), (.44, .33, .83), (-.44, .33, .83),
            (-.18, -.12, 1.06), (.18, -.12, 1.06), (.18, .12, 1.06), (-.18, .12, 1.06)],
           [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], GOLD)
    b.box((0, 0, 1.085), (.39, .28, .05), LIGHT)
    if lod < 2:
        b.rings((0, 0), [(1.11, .10), (1.18, .065)], 6 if lod == 0 else 4, BRONZE)
    # Teal finial / treasure silhouette, without a point light or transparent glow.
    b.poly([(-.115, 0, 1.27), (0, -.115, 1.27), (.115, 0, 1.27), (0, .115, 1.27),
            (0, 0, 1.46), (0, 0, 1.085 if lod == 2 else 1.13)],
           [(i, (i + 1) % 4, 4) for i in range(4)] + [((i + 1) % 4, i, 5) for i in range(4)], TEAL_LIGHT)
    for side in (0, 2):
        y = -.26 if side == 0 else .26
        if lod < 2:
            b.box((0, y, .55), (.25, .035, .27), LIGHT)
        gem(b, 0, y + (-.025 if side == 0 else .025), .55, .18, .21, .045, side)
    if lod == 0:
        for side, x in ((1, .36), (3, -.36)):
            b.box((x, 0, .55), (.035, .23, .25), GOLD)
            gem(b, x, 0, .55, .16, .18, .04, side)
        # Large graphic bands, not tiny texture detail.
        for y in (-.265, .265):
            for x in (-.23, .23):
                b.box((x, y, .55), (.045, .02, .30), GOLD)
        for x in (-.375, .375):
            b.box((x, 0, .87), (.07, .56, .055), LIGHT)


def select_only(obj):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    obj.hide_set(False)
    obj.hide_render = False
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def glb_info(path):
    data = path.read_bytes()
    length = struct.unpack_from('<I', data, 12)[0]
    g = json.loads(data[20:20 + length])
    assert len(g['meshes']) == len(g['nodes']) == len(g['materials']) == 1
    assert len(g['meshes'][0]['primitives']) == 1
    assert not g.get('textures') and not g.get('images') and not g.get('animations')
    p = g['meshes'][0]['primitives'][0]
    assert 'COLOR_0' in p['attributes'] and 'TEXCOORD_0' not in p['attributes']
    assert g['materials'][0].get('alphaMode', 'OPAQUE') == 'OPAQUE'
    return {'file': path.name, 'triangles': g['accessors'][p['indices']]['count'] // 3,
            'render_vertices': g['accessors'][p['attributes']['POSITION']]['count'], 'bytes': len(data)}


def setup_preview(scene):
    data = bpy.data.cameras.new('Relic_PreviewCamera')
    data.type = enum_id(data, 'type', 'ortho')
    data.ortho_scale = 2.4
    camera = bpy.data.objects.new(data.name, data)
    scene.collection.objects.link(camera)
    camera.location = (2.4, -3.4, 2.35)
    camera.rotation_euler = (Vector((0, 0, .68)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = camera
    for name, pos, energy, size in [('Key', (-2, -3, 4), 240, 3), ('Fill', (3, 1, 2), 120, 2)]:
        light = bpy.data.lights.new('Relic_' + name, type=enum_id(bpy.types.Light, 'type', 'area'))
        light.energy = energy
        light.size = size
        obj = bpy.data.objects.new(light.name, light)
        scene.collection.objects.link(obj)
        obj.location = pos
        obj.rotation_euler = (Vector((0, 0, .65)) - obj.location).to_track_quat('-Z', 'Y').to_euler()
    world = bpy.data.worlds.new('Relic_PreviewWorld')
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (.075, .095, .11, 1)
    bg.inputs['Strength'].default_value = .65
    scene.world = world
    scene.render.resolution_x = scene.render.resolution_y = 900
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = enum_id(scene.render.image_settings, 'file_format', 'png')


def build():
    assert not bpy.data.scenes.get(SCENE), 'Do not replace a live relic scene'
    assert not (OUT / 'relic_prepared.blend').exists(), 'Do not overwrite an existing relic source'
    OUT.mkdir(parents=True, exist_ok=True)
    helper = {'__name__': 'relic_geometry_helpers'}
    script = ROOT / 'model3d/tools/build_tower_market.py'
    exec(compile(script.read_text(encoding='utf8'), str(script), 'exec'), helper)
    previous = bpy.context.scene
    scene = bpy.data.scenes.new(SCENE)
    scene.render.engine = previous.render.engine
    bpy.context.window.scene = scene
    mat = bpy.data.materials.new('Relic_Palette')
    mat.use_nodes = True
    mat.use_backface_culling = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = .67
    bsdf.inputs['Metallic'].default_value = .22
    color = mat.node_tree.nodes.new('ShaderNodeVertexColor')
    color.layer_name = 'RelicPalette'
    mat.node_tree.links.new(color.outputs['Color'], bsdf.inputs['Base Color'])
    import io_scene_gltf2
    props = bpy.ops.export_scene.gltf.get_rna_type().properties
    fmt = next(item[0] for item in io_scene_gltf2.get_format_items(None, bpy.context) if '.glb' in item[1].lower())
    report = []
    for lod in range(3):
        b = helper['Builder']()
        geometry(b, lod)
        bmesh.ops.recalc_face_normals(b.bm, faces=list(b.bm.faces))
        bmesh.ops.triangulate(b.bm, faces=list(b.bm.faces))
        health = {'boundary_edges': sum(e.is_boundary for e in b.bm.edges),
                  'non_manifold_edges': sum(not e.is_manifold for e in b.bm.edges),
                  'inconsistent_edges': sum(e.is_manifold and not e.is_contiguous for e in b.bm.edges),
                  'zero_area_faces': sum(f.calc_area() < 1e-10 for f in b.bm.faces),
                  'loose_vertices': sum(not v.link_edges for v in b.bm.verts)}
        assert not any(health.values()), health
        mesh = bpy.data.meshes.new(f'Relic_LOD{lod}_mesh')
        b.bm.to_mesh(mesh)
        b.bm.free()
        mesh.color_attributes['HousePalette'].name = 'RelicPalette'
        mesh.color_attributes.active_color = mesh.color_attributes['RelicPalette']
        mesh.materials.append(mat)
        obj = bpy.data.objects.new(f'Relic_LOD{lod}', mesh)
        scene.collection.objects.link(obj)
        obj['resource_type'] = 'relic'
        obj['lod'] = lod
        obj['pivot'] = 'ground center, metres, Blender Z up'
        select_only(obj)
        bpy.context.view_layer.update()
        assert min(v.co.z for v in mesh.vertices) == 0
        assert all(abs(v.co.x) <= .5 and abs(v.co.y) <= .5 for v in mesh.vertices)
        target = OUT / f'relic_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(target), export_format=fmt, use_selection=True, use_active_scene=True,
            export_animations=False, export_texcoords=False, export_normals=True,
            export_vertex_color=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name == 'Name'),
            export_vertex_color_name='RelicPalette', export_extras=True)
        info = glb_info(target)
        info.update(lod=lod, blender_vertices=len(mesh.vertices), size_metres=list(obj.dimensions), mesh_health=health)
        report.append(info)
        obj.hide_set(True)
        obj.hide_render = True
    setup_preview(scene)
    select_only(scene.objects['Relic_LOD0'])
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            area.spaces.active.region_3d.view_distance = 3.2
            area.spaces.active.region_3d.view_location = (0, 0, .7)
            area.spaces.active.shading.type = 'MATERIAL'
    bpy.data.libraries.write(str(OUT / 'relic_scene_library.blend'), {scene}, fake_user=True, compress=True)
    manifest = {'asset': 'Relic — original gilded bronze casket with teal gemstones',
        'resource_type': 'relic', 'footprint': [1, 1], 'pivot': 'ground center',
        'coordinates': 'metres; Blender Z up; glTF Y up', 'materials': 1, 'textures': 0,
        'alpha': 'opaque; all vertex alpha = 1', 'lods': report,
        'source_scene': SCENE, 'integration': 'staging; original live scenes retained'}
    (OUT / 'manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf8')
    print(json.dumps(manifest, indent=2))


if __name__ == '__main__':
    build()
