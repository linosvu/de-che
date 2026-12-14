"""Build a separate, texture-free berry asset in the live Blender.

Run with the previous prepared/source scene loaded. Existing scenes and files
are retained. Outputs are staging assets, never written into the Godot project.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parents[1] / 'food' / 'faceted-v2'
PREFIX = 'PrimaryBerry_FacetedV2'


def enum_id(owner, property_name, identifier):
    return next(e.identifier for e in owner.bl_rna.properties[property_name].enum_items
                if e.identifier.casefold() == identifier.casefold())


def components(mesh):
    adj = [set() for _ in mesh.vertices]
    for e in mesh.edges:
        a, b = e.vertices
        adj[a].add(b)
        adj[b].add(a)
    seen, groups = set(), []
    for v in mesh.vertices:
        if v.index in seen:
            continue
        stack, group = [v.index], set()
        seen.add(v.index)
        while stack:
            i = stack.pop()
            group.add(i)
            for j in adj[i] - seen:
                seen.add(j)
                stack.append(j)
        groups.append(group)
    return groups


def linear(rgb):
    return tuple(c / 12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in rgb)


GREEN = linear((.49, .65, .19))
RED = linear((.92, .19, .12))


def canopy_mesh(name, distant=False):
    """One closed outer shell: five faceted crowns; no buried lobe shells."""
    verts, faces = [], []
    n = 8 if distant else 10
    for i in range(n):
        a = 2*math.pi*i/n + .17
        radius = .47 + .035*math.cos(a*3+.5)
        if not distant and i % 2:
            radius *= .87
        verts.append((math.cos(a)*radius, math.sin(a)*radius, .21))
    if distant:
        peak = len(verts)
        verts.append((.025, -.01, .59))
        faces.extend((i, (i+1) % n, peak) for i in range(n))
    else:
        heights = (.57, .555, .60, .545, .565)
        # Five peaks with lower saddles between them: they share the same skin.
        for i in range(5):
            a = 2*math.pi*i/5+.17
            radius = (.27, .29, .25, .28, .30)[i]
            verts.append((math.cos(a)*radius, math.sin(a)*radius, heights[i]))
        for i in range(5):
            a = 2*math.pi*(i+.5)/5+.17
            verts.append((math.cos(a)*.145, math.sin(a)*.145, .52+.008*math.sin(a*2)))
        verts.extend(((-.045, -.04, .555), (.055, .045, .56)))
        _, _, triangles, original_ids, _, _ = delaunay_2d_cdt(
            [Vector(v[:2]) for v in verts], [], [list(range(n))], 1, 1e-7, True)
        faces.extend(tuple(original_ids[i][0] for i in tri) for tri in triangles)
    lower = len(verts)
    for i in range(n):
        x, y, _ = verts[i]
        verts.append((x*.73, y*.73, 0))
    for i in range(n):
        j = (i+1) % n
        faces.append((i, lower+i, lower+j, j))
    faces.append(tuple(lower+i for i in reversed(range(n))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if not distant:
        # Clip the five crowns into broad facets instead of pointed pyramids.
        # The bevel operator defaults to affecting vertices, as documented by
        # the installed Blender API. One segment introduces no curved surfaces.
        bm.verts.ensure_lookup_table()
        bmesh.ops.bevel(bm,geom=[bm.verts[i] for i in range(10,15)],
                        offset=.065,segments=1,clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    return mesh


def source_fruit(source):
    groups = components(source.data)
    leaf = min(groups, key=len)
    result = []
    for group in groups:
        if group == leaf:
            continue
        pts = [source.matrix_world @ source.data.vertices[i].co for i in group]
        lo = Vector(tuple(min(p[k] for p in pts) for k in range(3)))
        hi = Vector(tuple(max(p[k] for p in pts) for k in range(3)))
        result.append(((lo+hi)*.5, (hi-lo)*.5))
    assert len(result) == 11
    return result


def make_material():
    mat = bpy.data.materials.new(PREFIX+'_Material')
    mat.use_nodes = True
    mat.use_backface_culling = True
    shader = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value = .88
    shader.inputs['Metallic'].default_value = 0
    shader.inputs['Specular IOR Level'].default_value = .22
    color = mat.node_tree.nodes.new('ShaderNodeVertexColor')
    color.layer_name = 'BerryColor'
    mat.node_tree.links.new(color.outputs['Color'], shader.inputs['Base Color'])
    return mat


def make_asset(scene, canopy, fruit, mat, name, fruit_style='icosa'):
    verts = [v.co.copy() for v in canopy.vertices]
    faces = [tuple(p.vertices) for p in canopy.polygons]
    smooth = [False]*len(faces)
    fruit_face_start = len(faces)
    colors = [GREEN]*len(verts)
    bvh = BVHTree.FromPolygons(verts, faces)
    placements = []
    origin = Vector((0, 0, .24))
    for index, (old_center, radii) in enumerate(fruit):
        direction = (old_center-origin).normalized()
        hit, normal, _, _ = bvh.ray_cast(origin+direction*3, -direction, 4)
        assert hit is not None
        center = hit+direction*.020
        placements.append(list(center))
        if fruit_style == 'icosa':
            bm = bmesh.new()
            bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1)
            temp = bpy.data.meshes.new(PREFIX+'_FruitTemplate_work')
            bm.to_mesh(temp)
            bm.free()
            rotation = Matrix.Rotation(index*.71+.11, 3, 'Z')
            unit_verts = [rotation @ v.co for v in temp.vertices]
            unit_faces = [tuple(p.vertices) for p in temp.polygons]
            # Remove only this script's unlinked temporary template.
            bpy.data.meshes.remove(temp)
        else:
            unit_verts = [Vector(p) for p in ((1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1))]
            unit_faces = [(4,0,2),(4,2,1),(4,1,3),(4,3,0),
                          (5,2,0),(5,1,2),(5,3,1),(5,0,3)]
        extents = [max(abs(v[k]) for v in unit_verts) for k in range(3)]
        offset = len(verts)
        for j, v in enumerate(unit_verts):
            verts.append(center+Vector(tuple(v[k]*radii[k]/extents[k] for k in range(3))))
            shade = .96+.035*math.sin(j*1.7+index*.8)
            colors.append(tuple(c*shade for c in RED))
        ranked = sorted(range(len(unit_faces)), key=lambda j: (
            (unit_verts[unit_faces[j][1]]-unit_verts[unit_faces[j][0]]).cross(
             unit_verts[unit_faces[j][2]]-unit_verts[unit_faces[j][0]]).normalized().dot(direction)), reverse=True)
        # Three sharp front facets retain the reference's cut appearance without
        # splitting every fruit vertex at every triangle in the exported mesh.
        sharp = set(ranked[:3]) if fruit_style == 'icosa' else set()
        for j, face in enumerate(unit_faces):
            faces.append(tuple(offset+i for i in face))
            smooth.append(j not in sharp)
    mesh = bpy.data.meshes.new(name+'_mesh')
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    mesh.materials.append(mat)
    attr = mesh.color_attributes.new(name='BerryColor', type='FLOAT_COLOR', domain='CORNER')
    for polygon in mesh.polygons:
        polygon.use_smooth = smooth[polygon.index]
        # Mild per-facet tint, no fixed sun direction baked into the colors.
        factor = .96+.035*math.sin(polygon.index*2.31) if polygon.index < fruit_face_start else 1
        for li in polygon.loop_indices:
            c = colors[mesh.loops[li].vertex_index]
            attr.data[li].color = (*[x*factor for x in c], 1)
    mesh.color_attributes.active_color = attr
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    obj['asset_role'] = 'full berry bush' if fruit else 'harvested bush'
    obj['berry_count'] = len(fruit)
    obj['texture_required'] = False
    obj['pivot'] = 'ground center, metres, Blender Z up'
    obj['canopy_lobes'] = 5 if not name.endswith('LOD2') else 1
    obj['fruit_centers'] = json.dumps(placements)
    return obj


def select_only(obj):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    obj.hide_set(False)
    obj.hide_render = False
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def fit_previous_size(objects, reference):
    bpy.context.view_layer.update()
    full = objects[0]
    factor = Vector(tuple(reference.dimensions[k]/full.dimensions[k] for k in range(3)))
    for obj in objects:
        for v in obj.data.vertices:
            v.co = Vector(tuple(v.co[k]*factor[k] for k in range(3)))
        obj.data.update()
        centers = json.loads(obj['fruit_centers'])
        obj['fruit_centers'] = json.dumps([[c[k]*factor[k] for k in range(3)] for c in centers])
    bpy.context.view_layer.update()
    return list(factor)


def mesh_stats(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    report = {
        'triangles': sum(len(f.verts)-2 for f in bm.faces),
        'blender_vertices': len(bm.verts),
        'components': len(components(obj.data)),
        'boundary_edges': sum(e.is_boundary for e in bm.edges),
        'non_manifold_edges': sum(not e.is_manifold for e in bm.edges),
        'inconsistent_edges': sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
        'loose_vertices': sum(not v.link_edges for v in bm.verts),
        'zero_area_faces': sum(f.calc_area() < 1e-10 for f in bm.faces),
        'bottom_z': min(v.co.z for v in bm.verts),
        'scale': list(obj.scale),
        'size_metres': list(obj.dimensions),
    }
    bm.free()
    assert all(report[k] == 0 for k in ('boundary_edges','non_manifold_edges',
               'inconsistent_edges','loose_vertices','zero_area_faces')), report
    assert abs(report['bottom_z']) < 1e-7
    assert len(obj.data.materials) == 1 and not obj.data.uv_layers
    return report


def glb_stats(path):
    data = path.read_bytes()
    magic, version, length = struct.unpack_from('<III', data)
    count, chunk_type = struct.unpack_from('<II', data, 12)
    assert magic == 0x46546C67 and version == 2 and length == len(data)
    assert chunk_type == 0x4E4F534A
    g = json.loads(data[20:20+count])
    assert len(g['meshes']) == len(g['materials']) == len(g['nodes']) == 1
    assert not any(g.get(k) for k in ('images','textures','cameras','skins','animations'))
    assert len(g['meshes'][0]['primitives']) == 1
    p = g['meshes'][0]['primitives'][0]
    assert 'COLOR_0' in p['attributes'] and 'TEXCOORD_0' not in p['attributes']
    assert 'COLOR_1' not in p['attributes']
    assert not g['materials'][0].get('doubleSided', False)
    return {'triangles':g['accessors'][p['indices']]['count']//3,
            'render_vertices':g['accessors'][p['attributes']['POSITION']]['count'],
            'bytes':len(data),'textures':0,'materials':1,'primitives':1}


def export_assets(objects):
    import io_scene_gltf2
    props = bpy.ops.export_scene.gltf.get_rna_type().properties
    fmt = next(item[0] for item in io_scene_gltf2.get_format_items(None,bpy.context) if '.glb' in item[1].lower())
    reports = {}
    for obj in objects:
        select_only(obj)
        bpy.context.view_layer.update()
        info = mesh_stats(obj)
        expected = obj['berry_count']+1
        assert info['components'] == expected
        path = OUT/(obj.name.lower()+'.glb')
        bpy.ops.export_scene.gltf(filepath=str(path),export_format=fmt,use_selection=True,
            export_materials=next(e.identifier for e in props['export_materials'].enum_items if e.name=='Export'),
            export_all_vertex_colors=False,
            export_vertex_color=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name'),
            export_vertex_color_name='BerryColor',export_extras=True)
        exported = glb_stats(path)
        assert exported['triangles'] == info['triangles']
        info.update(exported)
        info['file'] = path.name
        info['berries'] = obj['berry_count']
        reports[obj.name] = info
        obj.hide_set(True)
        obj.hide_render = True
    assert reports[PREFIX+'_LOD0']['render_vertices'] < 496
    return reports


def setup_preview(scene):
    camera_data = bpy.data.cameras.new(PREFIX+'_PreviewCamera')
    camera_data.type = enum_id(camera_data,'type','ortho')
    camera_data.ortho_scale = 1.80
    camera = bpy.data.objects.new(camera_data.name,camera_data)
    scene.collection.objects.link(camera)
    camera.location = (1.6,-2.4,2.0)
    camera.rotation_euler = (Vector((0,0,.35))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.camera = camera
    for name,position,energy,size in (('Key',(-2,-3,4),350,3),('Fill',(2,0,2),110,3)):
        kind = next(e.identifier for e in bpy.types.Light.bl_rna.properties['type'].enum_items
                    if e.identifier.casefold() == 'area')
        data = bpy.data.lights.new(PREFIX+'_Preview'+name,type=kind)
        data.energy, data.size = energy,size
        light = bpy.data.objects.new(data.name,data)
        scene.collection.objects.link(light)
        light.location = position
        light.rotation_euler = (Vector((0,0,.3))-light.location).to_track_quat('-Z','Y').to_euler()
    world = bpy.data.worlds.new(PREFIX+'_PreviewWorld')
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
    background.inputs['Color'].default_value = (.08,.08,.08,1)
    background.inputs['Strength'].default_value = .5
    scene.world = world
    scene.render.resolution_x,scene.render.resolution_y = 960,720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = enum_id(scene.render.image_settings,'file_format','png')


def validate_roundtrip_and_preview(scene,reports):
    qa = bpy.data.scenes.new(PREFIX+'_Roundtrip_Temporary')
    qa.render.engine = scene.render.engine
    qa.world = scene.world
    qa.render.resolution_x,qa.render.resolution_y = 960,720
    qa.render.resolution_percentage = 100
    qa.render.image_settings.file_format = enum_id(qa.render.image_settings,'file_format','png')
    checks, imported = {}, {}
    try:
        bpy.context.window.scene = qa
        for obj in scene.objects:
            if obj.type in ('CAMERA','LIGHT'):
                copy = obj.copy()
                qa.collection.objects.link(copy)
                if obj == scene.camera:
                    qa.camera = copy
        for name,info in reports.items():
            before = set(qa.objects)
            bpy.ops.import_scene.gltf(filepath=str(OUT/info['file']))
            created = set(qa.objects)-before
            meshes = [o for o in created if o.type=='MESH']
            assert len(created) == len(meshes) == 1
            obj = meshes[0]
            assert len(obj.data.vertices) == info['render_vertices']
            assert sum(len(p.vertices)-2 for p in obj.data.polygons) == info['triangles']
            assert len(obj.data.materials) == 1 and obj.data.color_attributes
            assert not obj.data.uv_layers
            assert not any(n.type=='TEX_IMAGE' for n in obj.data.materials[0].node_tree.nodes)
            imported[name] = obj
            checks[name] = {'passed':True,'render_vertices':len(obj.data.vertices),'textures':0}
            obj.hide_render = True
        for suffix in ('LOD0','LOD1','LOD2','Depleted'):
            obj = imported[PREFIX+'_'+suffix]
            obj.hide_render = False
            qa.render.filepath = str(OUT/('primary_berry_faceted_v2_'+suffix.lower()+'_preview.png'))
            bpy.ops.render.render(write_still=True)
            obj.hide_render = True
        # Same camera and pixel coverage for all LODs: a small RTS-sized bush,
        # rather than judging distant geometry from a full-screen close-up.
        qa.camera.data = qa.camera.data.copy()
        qa.camera.data.ortho_scale = 3.0
        qa.camera.location = (2,-3,4.3)
        qa.camera.rotation_euler = (Vector((0,0,.3))-qa.camera.location).to_track_quat('-Z','Y').to_euler()
        qa.render.resolution_x,qa.render.resolution_y = 256,256
        for suffix in ('LOD0','LOD1','LOD2'):
            obj = imported[PREFIX+'_'+suffix]
            obj.hide_render = False
            qa.render.filepath = str(OUT/('primary_berry_faceted_v2_'+suffix.lower()+'_rts.png'))
            bpy.ops.render.render(write_still=True)
            obj.hide_render = True
        (OUT/'roundtrip_validation.json').write_text(json.dumps(checks,indent=2),encoding='utf-8')
    finally:
        bpy.context.window.scene = scene
        # Only objects created inside this temporary QA scene are removed.
        for obj in list(qa.objects):
            bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.scenes.remove(qa)
    return checks


def build():
    assert bpy.context.mode == 'OBJECT'
    source = bpy.data.objects['PrimaryBerry_Source_REFERENCE']
    assert not bpy.data.scenes.get(PREFIX), 'V2 scene exists; use its saved source snapshot to rebuild'
    OUT.mkdir(parents=True, exist_ok=True)
    snapshot = OUT/'primary_berry_before_v2.blend'
    assert not snapshot.exists(), 'Keep existing snapshot; use a different version folder for a fresh build'
    bpy.ops.wm.save_as_mainfile(filepath=str(snapshot),copy=True)
    fruit = source_fruit(source)
    scene = bpy.data.scenes.new(PREFIX)
    scene.render.engine = bpy.context.scene.render.engine
    scene.unit_settings.system = bpy.context.scene.unit_settings.system
    bpy.context.window.scene = scene
    mat = make_material()
    canopy = canopy_mesh(PREFIX+'_Canopy_LOD0')
    base = make_asset(scene,canopy,fruit,mat,PREFIX+'_LOD0')
    depleted = make_asset(scene,canopy,[],mat,PREFIX+'_Depleted')
    # A modest canopy reduction preserves all five peaks at the middle LOD.
    middle = bpy.data.objects.new(PREFIX+'_Canopy_work',canopy.copy())
    scene.collection.objects.link(middle)
    select_only(middle)
    mod = middle.modifiers.new('Canopy LOD1','DECIMATE')
    mod.ratio = .60
    bpy.ops.object.modifier_apply(modifier=mod.name)
    low = min(v.co.z for v in middle.data.vertices)
    for v in middle.data.vertices:
        v.co.z -= low
    lod1 = make_asset(scene,middle.data,fruit,mat,PREFIX+'_LOD1','octa')
    dep1 = make_asset(scene,middle.data,[],mat,PREFIX+'_Depleted_LOD1')
    # Remove only the generated working object; keep all user/reference data.
    bpy.data.objects.remove(middle,do_unlink=True)
    distant = canopy_mesh(PREFIX+'_Canopy_LOD2',distant=True)
    angular = sorted(range(len(fruit)),key=lambda i:math.atan2(fruit[i][0].y,fruit[i][0].x))
    chosen = [angular[round(i*(len(angular)-1)/5)] for i in range(6)]
    lod2 = make_asset(scene,distant,[fruit[i] for i in chosen],mat,PREFIX+'_LOD2','octa')
    dep2 = make_asset(scene,distant,[],mat,PREFIX+'_Depleted_LOD2')
    objects = [base,lod1,lod2,depleted,dep1,dep2]
    previous = bpy.data.objects.get('PrimaryBerry_LOD0') or source
    fit_factor = fit_previous_size(objects,previous)
    guide_source = bpy.data.objects.get('PrimaryBerry_CollisionGuide')
    if guide_source:
        guide = guide_source.copy()
        guide.data = guide_source.data.copy()
        guide.name = PREFIX+'_CollisionGuide'
        scene.collection.objects.link(guide)
        guide.hide_set(True)
        guide.hide_render = True
    reports = export_assets(objects)
    setup_preview(scene)
    roundtrip = validate_roundtrip_and_preview(scene,reports)
    base.hide_set(False)
    base.hide_render = False
    select_only(base)
    manifest = {'version':2,'source_snapshot':snapshot.name,'reference_scene_preserved':True,
        'canopy':'one closed outer shell, five faceted lobes, no buried cluster shells',
        'coordinates':'metres; Blender Z up; glTF Y up; ground-center pivot',
        'material':'one opaque material; COLOR_0; no texture or UV; backface culling',
        'lod0_berries':11,'lod1_berries':11,'lod2_berries':6,
        'fit_factor':fit_factor,
        'integration':'staging only; Godot assets unchanged; no FPS claim or LOD distances assigned',
        'comparison_v1':{'triangles':924,'render_vertices':496,'lod0_bytes':304228,'texture':[512,512]},
        'collision_guide':{'radius_m':.32,'height_m':.36,'exported_in_visual_glb':False},
        'objects':reports,'roundtrip_validation':roundtrip}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'primary_berry_faceted_v2.blend'))
    print(json.dumps(manifest,indent=2))


if __name__ == '__main__':
    build()
