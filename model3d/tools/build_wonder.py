"""Original Vietnamese-inspired ceremonial wonder, staging assets only.

Retains all existing Blender scenes; one opaque mesh/material per LOD.
HousePalette RGB = linear albedo, alpha = ownership mask, never transparency.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'model3d/wonder/runtime-prepared'
SCENE = 'Wonder_Ceremonial_v1'
STONE=(.32,.305,.26,0)
LIGHT=(.50,.46,.36,0)
WALL=(.61,.51,.34,0)
WOOD=(.25,.065,.027,0)
DOOR=(.105,.038,.017,0)
ROOF=(.34,.095,.035,0)
ROOF_LIGHT=(.40,.14,.052,0)
GOLD=(.65,.38,.075,0)
DARK=(.035,.027,.019,0)
TEAM=(.035,.20,.48,1)


def enum_id(owner,prop,wanted):
    return next(e.identifier for e in owner.bl_rna.properties[prop].enum_items
                if e.identifier.casefold()==wanted.casefold())


def roof(b,cx,cy,width,depth,z,height,lod):
    """Closed eight-corner hip roof, upswept eaves, no subdivision modifier."""
    outline=[(-1,-1),(0,-1),(1,-1),(1,0),(1,1),(0,1),(-1,1),(-1,0)]
    rings=[(1,z),(.73,z+.18),( .17,z+height)] if lod<2 else [(1,z),(.17,z+height)]
    coords=[]
    for ring,(scale,zz) in enumerate(rings):
        for x,y in outline:
            uplift=.22 if ring==0 and x and y else 0
            coords.append((cx+x*width*.5*scale,cy+y*depth*.5*scale,zz+uplift))
    faces=[tuple(reversed(range(8))),tuple(range((len(rings)-1)*8,len(rings)*8))]
    for ring in range(len(rings)-1):
        for i in range(8):faces.append((ring*8+i,ring*8+(i+1)%8,(ring+1)*8+(i+1)%8,(ring+1)*8+i))
    b.poly(coords,faces,ROOF)
    b.box((cx,cy,z+height+.055),(width*.36,.16,.13),GOLD)
    if lod<2:
        # Eight eave sections make the silhouette legible from every direction.
        for i in range(8):
            a=coords[i];c=coords[(i+1)%8]
            b.beam(a,c,.105,GOLD)
        for sx in (-1,1):
            for sy in (-1,1):
                b.beam((cx+sx*width*.5,cy+sy*depth*.5,z+.22),
                       (cx+sx*width*.54,cy+sy*depth*.54,z+.48),.075,GOLD)


def geometry(b,lod):
    # Architectural plinth, not a terrain tile; all coordinates fit a 10x10 cell.
    b.box((0,0,.15),(9.35,8.50,.30),STONE)
    b.box((0,.18,.43),(8.75,7.70,.26),LIGHT)
    b.box((0,.36,.70),(8.10,6.95,.28),STONE)
    b.box((0,.36,.88),(8.30,7.12,.10),LIGHT)
    # Broad central ceremonial steps; no collider per step.
    steps=6 if lod==0 else (4 if lod==1 else 2)
    for i in range(steps):
        h=.88*(i+1)/steps
        y=-4.72+(i+.5)*1.50/steps
        b.box((0,y,h*.5),(3.10,1.50/steps+.025,h),LIGHT)
    # Central hall: three recessed doors and a deep colonnade.
    b.box((0,.50,2.47),(6.20,4.68,3.10),WALL)
    b.box((0,.50,1.02),(6.42,4.86,.20),WOOD)
    b.box((0,.50,3.97),(6.54,4.92,.20),WOOD)
    for x in (-1.85,0,1.85):
        b.box((x,-1.86,2.17),(1.30,.075,2.44),DOOR)
        if lod<2:
            b.box((x,-1.91,3.35),(1.43,.09,.13),GOLD)
            for dx in (-.48,.48):b.box((x+dx,-1.92,2.17),(.065,.04,2.24),GOLD)
        if lod==0:
            for dx in (-.26,0,.26):b.box((x+dx,-1.92,2.18),(.035,.04,2.19),WOOD)
            b.rings((x,-1.98),[(2.20,.045),(2.31,.045)],6,GOLD)
    # Timber posts outside the hall preserve the shaded veranda silhouette.
    for x in (-3.56,-1.78,0,1.78,3.56):
        for y in (-2.55,2.75):
            b.box((x,y,2.44),(.19,.19,3.08),WOOD)
            if lod<2:
                b.box((x,y,1.03),(.37,.37,.23),LIGHT)
                b.box((x,y,3.82),(.40,.33,.19),GOLD)
                if lod==0:
                    b.beam((x,y,3.50),(x+.43 if x<0 else x-.43,y,3.98),.09,WOOD)
    for y in (-2.55,2.75):b.box((0,y,4.04),(7.35,.20,.22),WOOD)
    for x in (-3.56,3.56):b.box((x,.10,4.04),(.20,5.50,.22),WOOD)
    roof(b,0,.20,8.42,6.95,4.16,1.15,lod)
    # Two raised upper storeys; increasing slenderness makes this a landmark.
    for cx,cy,w,d,bottom,top,roof_w,roof_d,roof_h in [
        (0,.45,3.85,3.45,5.12,6.52,5.78,5.20,.98),
        (0,.45,2.22,2.10,7.32,8.35,3.78,3.56,.84),
    ]:
        b.box((cx,cy,(bottom+top)*.5),(w,d,top-bottom),WALL)
        b.box((cx,cy,bottom+.08),(w+.20,d+.20,.16),WOOD)
        for x in (-w*.42,w*.42):
            for y in (cy-d*.5-.025,cy+d*.5+.025):
                b.box((x,y,(bottom+top)*.5),(.15,.14,top-bottom),WOOD)
        for y in (cy-d*.5-.025,cy+d*.5+.025):
            b.box((0,y,(bottom+top)*.5),(w*.37,.05,(top-bottom)*.63),DARK)
            if lod<2:
                for x in (-w*.12,0,w*.12):b.box((x,y-.03,(bottom+top)*.5),(.045,.04,(top-bottom)*.62),GOLD)
        roof(b,cx,cy,roof_w,roof_d,top,roof_h,lod)
    # Gold finial: lotus-inspired stacked rings, no emissive texture.
    b.rings((0,.45),[(9.18,.27),(9.32,.37),(9.52,.20),(9.72,.12),(9.98,.02)],
            8 if lod<2 else 4,GOLD)
    # Large ownership banners on the veranda, visible at every LOD.
    for x in (-2.72,2.72):
        b.prism([(x-.31,3.72),(x+.31,3.72),(x+.31,2.40),(x,2.16),(x-.31,2.40)],-2.71,.035,TEAM)
        if lod<2:
            b.box((x,-2.75,3.67),(.76,.07,.08),GOLD)
            b.box((x,-2.75,2.97),(.09,.04,.66),GOLD)
    b.box((0,-2.70,3.75),(1.64,.07,.32),GOLD)
    b.box((0,-2.75,3.75),(1.42,.035,.20),TEAM)
    # Low terrace balustrades leave the central approach open.
    for side in (-1,1):
        x=side*4.16
        b.box((x,.15,1.16),(.13,6.90,.41),LIGHT)
        b.box((x,.15,1.42),(.24,7.04,.12),GOLD)
        if lod<2:
            for y in (-3.20,-1.55,.10,1.75,3.45):b.box((x,y,1.20),(.23,.23,.68),LIGHT)
        for xx in (side*2.31,):
            b.box((xx,-3.17,1.15),(1.50,.15,.43),LIGHT)
            b.box((xx,-3.17,1.42),(1.62,.24,.12),GOLD)
    if lod<2:
        # Paired ceremonial braziers, opaque metal; VFX belongs in the engine.
        for x in (-3.25,3.25):
            b.box((x,-3.28,1.03),(.54,.54,.28),STONE)
            b.rings((x,-3.28),[(1.17,.17),(1.72,.11),(1.83,.32),(2.02,.40),(2.10,.34)],6,GOLD)
    if lod==0:
        # Front stone relief panels and four roof-corner ornaments.
        for x in (-2.20,2.20):
            b.box((x,-3.51,.61),(1.20,.035,.25),LIGHT)
            for dx in (-.33,0,.33):b.box((x+dx,-3.54,.61),(.12,.025,.14),GOLD)
        for x in (-4.05,4.05):
            for y in (-3.12,3.52):
                b.rings((x,y),[(4.39,.10),(4.60,.15),(4.78,.04)],5,GOLD)


def select_only(obj):
    for other in bpy.context.selected_objects:other.select_set(False)
    obj.hide_set(False);obj.hide_render=False;obj.select_set(True)
    bpy.context.view_layer.objects.active=obj


def glb_info(path):
    data=path.read_bytes();count=struct.unpack_from('<I',data,12)[0]
    g=json.loads(data[20:20+count]);p=g['meshes'][0]['primitives'][0]
    assert len(g['meshes'])==len(g['nodes'])==len(g['materials'])==1
    assert len(g['meshes'][0]['primitives'])==1 and not g.get('textures') and not g.get('images')
    assert 'COLOR_0' in p['attributes'] and 'TEXCOORD_0' not in p['attributes']
    assert g['materials'][0].get('alphaMode','OPAQUE')=='OPAQUE'
    assert not g['materials'][0].get('doubleSided',False)
    return {'file':path.name,'triangles':g['accessors'][p['indices']]['count']//3,
            'render_vertices':g['accessors'][p['attributes']['POSITION']]['count'],'bytes':len(data)}


def setup_preview(scene):
    data=bpy.data.cameras.new('Wonder_PreviewCamera');data.type=enum_id(data,'type','ortho');data.ortho_scale=16
    camera=bpy.data.objects.new(data.name,data);scene.collection.objects.link(camera)
    camera.location=(13,-19,13);camera.rotation_euler=(Vector((0,0,4.1))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=camera
    for name,pos,energy,size in [('Key',(-6,-9,15),2100,8),('Fill',(8,3,12),1600,9)]:
        kind=next(e.identifier for e in bpy.types.Light.bl_rna.properties['type'].enum_items if e.identifier.casefold()=='area')
        light=bpy.data.lights.new('Wonder_'+name,type=kind);light.energy=energy;light.size=size
        obj=bpy.data.objects.new(light.name,light);scene.collection.objects.link(obj);obj.location=pos
        obj.rotation_euler=(Vector((0,0,4))-obj.location).to_track_quat('-Z','Y').to_euler()
    world=bpy.data.worlds.new('Wonder_PreviewWorld');world.use_nodes=True
    bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
    bg.inputs['Color'].default_value=(.12,.14,.17,1);bg.inputs['Strength'].default_value=.6
    scene.world=world;scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
    scene.render.image_settings.file_format=enum_id(scene.render.image_settings,'file_format','png')


def roundtrip(scene,reports):
    qa=bpy.data.scenes.new('Wonder_Roundtrip_Temporary');qa.render.engine=scene.render.engine;qa.world=scene.world
    qa.render.resolution_x=1000;qa.render.resolution_y=1000;qa.render.resolution_percentage=100
    qa.render.image_settings.file_format=enum_id(qa.render.image_settings,'file_format','png')
    checked=[]
    try:
        bpy.context.window.scene=qa
        for obj in scene.objects:
            if obj.type in ('CAMERA','LIGHT'):
                copy=obj.copy();qa.collection.objects.link(copy)
                if obj==scene.camera:qa.camera=copy
        for info in reports:
            before=set(qa.objects);bpy.ops.import_scene.gltf(filepath=str(OUT/info['file']))
            created=set(qa.objects)-before;assert len(created)==1
            obj=next(iter(created));assert obj.type=='MESH'
            assert len(obj.data.vertices)==info['render_vertices']
            assert sum(len(p.vertices)-2 for p in obj.data.polygons)==info['triangles']
            colors=obj.data.color_attributes.active_color
            assert colors and {round(c.color[3]) for c in colors.data}=={0,1}
            qa.render.filepath=str(OUT/f'wonder_lod{info["lod"]}_preview.png')
            bpy.ops.render.render(write_still=True)
            checked.append({'lod':info['lod'],'passed':True,'team_mask_preserved':True})
            obj.hide_render=True
    finally:
        bpy.context.window.scene=scene
        for obj in list(qa.objects):bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.scenes.remove(qa)
    return checked


def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'wonder_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    helper={'__name__':'wonder_geometry'}
    p=ROOT/'model3d/tools/build_tower_market.py'
    exec(compile(p.read_text(encoding='utf8'),str(p),'exec'),helper)
    previous=bpy.context.scene
    # Preserve the currently open unsaved scene without changing its filename.
    if not bpy.data.filepath:
        bpy.data.libraries.write(str(OUT/'previous_scene_snapshot.blend'),{previous},fake_user=True,compress=True)
    scene=bpy.data.scenes.new(SCENE);scene.render.engine=previous.render.engine;bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Wonder_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.88
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette'
    mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    import io_scene_gltf2
    props=bpy.ops.export_scene.gltf.get_rna_type().properties
    fmt=next(item[0] for item in io_scene_gltf2.get_format_items(None,bpy.context) if '.glb' in item[1].lower())
    report=[]
    for lod in range(3):
        b=helper['Builder']();geometry(b,lod)
        bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
        health={'boundary_edges':sum(e.is_boundary for e in b.bm.edges),'non_manifold_edges':sum(not e.is_manifold for e in b.bm.edges),
                'inconsistent_edges':sum(e.is_manifold and not e.is_contiguous for e in b.bm.edges),
                'zero_area_faces':sum(f.calc_area()<1e-10 for f in b.bm.faces),'loose_vertices':sum(not v.link_edges for v in b.bm.verts)}
        assert not any(health.values()),health
        mesh=bpy.data.meshes.new(f'Wonder_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'Wonder_LOD{lod}',mesh);scene.collection.objects.link(obj);select_only(obj)
        bpy.context.view_layer.update()
        assert min(v.co.z for v in mesh.vertices)>=-1e-6
        assert all(abs(v.co.x)<=5 and abs(v.co.y)<=5 for v in mesh.vertices)
        obj['building_type']='wonder';obj['footprint']='10x10';obj['palette']='HousePalette RGB albedo; A team mask'
        path=OUT/f'wonder_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),export_format=fmt,use_selection=True,use_active_scene=True,
            export_animations=False,export_texcoords=False,export_normals=True,
            export_vertex_color=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name'),
            export_vertex_color_name='HousePalette',export_extras=True)
        info=glb_info(path);info.update(lod=lod,size_metres=list(obj.dimensions),mesh_health=health)
        report.append(info);obj.hide_set(True);obj.hide_render=True
    setup_preview(scene)
    checks=roundtrip(scene,report)
    select_only(bpy.data.objects['Wonder_LOD0'])
    # A non-rendered footprint proxy; engine movement remains based on gameplay data.
    guide=bpy.data.objects.new('Wonder_Footprint_10x10',None);scene.collection.objects.link(guide)
    guide.empty_display_type=enum_id(guide,'empty_display_type','cube');guide.empty_display_size=1
    guide.scale=(5,5,5);guide.location=(0,0,5);guide.hide_set(True);guide.hide_render=True
    bpy.data.libraries.write(str(OUT/'wonder_scene_library.blend'),{scene},fake_user=True,compress=True)
    manifest={'asset':'Wonder, original Vietnamese-inspired ceremonial hall',
        'historical_replica':False,'footprint':[10,10],'coordinate_system':'metres; Blender Z up; glTF Y up',
        'pivot':'ground center','materials':1,'mesh_primitives':1,'textures':0,
        'team_mask':'HousePalette alpha / COLOR_0.a, not transparency',
        'lods':report,'blender_roundtrip':checks,'integration':'staging only; DeChe assets and gameplay unchanged'}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    print(json.dumps(manifest,indent=2))


if __name__=='__main__':build()
