"""Create stone/gold deposits from procedural low-poly rocks in live Blender.

Writes only model3d/minerals/runtime-prepared. Older scenes/assets are retained.
Stone and gold share geometry; COLOR_0.a is an opaque ore-placement mask.
"""
import bpy
import bmesh
import hashlib
import json
import math
import shutil
import struct
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parents[1] / 'minerals' / 'runtime-prepared'
SCENE = 'MineralDeposits_v1'
# center XY, half-width/depth, height, lean XY, angular offset.
ROCKS = [
    ((-.12,.22),(.67,.57),3.0,(.20,-.08),.28),
    ((-1.02,-.12),(.66,.63),1.68,(-.10,.08),.11),
    ((.82,.37),(.62,.57),1.94,(-.08,-.10),.42),
    ((.71,-.63),(.59,.55),1.12,(-.06,.04),.23),
    ((-.35,-1.00),(.64,.43),.58,(-.03,.03),.72),
    ((-1.55,-.65),(.37,.39),.73,(.03,-.02),.48),
    ((1.36,.68),(.44,.40),.90,(-.08,.01),.15),
    ((1.40,-.48),(.43,.34),.53,(-.04,.04),.56),
    ((-1.02,-1.23),(.24,.20),.23,(.01,.02),.32),
    ((.90,1.03),(.30,.26),.36,(.02,-.01),.64),
]
LOD_CONFIG = [
    [(0,6,3),(1,5,3),(2,5,3),(3,5,3),(4,5,2),(5,4,3),(6,4,3),(7,4,2),(8,3,2),(9,3,2)],
    [(0,5,3),(1,4,2),(2,4,2),(3,4,2),(4,3,2),(5,3,2),(6,3,2)],
    [(0,4,2),(1,3,2),(2,3,2),(3,3,2),(4,3,2)],
]


def enum_id(owner, prop, wanted):
    return next(e.identifier for e in owner.bl_rna.properties[prop].enum_items
                if e.identifier.casefold() == wanted.casefold())


def linear(rgb):
    return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in rgb)


GRAY = linear((.66,.65,.63))
GOLD = linear((.97,.70,.13))


def rock_geometry(index, sides, rings, rubble=False):
    (cx,cy),(rx,ry),height,(lx,ly),rotation = ROCKS[index]
    if rubble:
        height *= .17
    verts,faces = [],[]
    levels = (0,.46,1) if rings==3 else (0,1)
    for layer,t in enumerate(levels):
        radius = (.88 if layer==0 else (1.0 if t<1 else .42))
        for i in range(sides):
            angle = 2*math.pi*i/sides+rotation
            jitter = 1+.065*math.sin(i*2.7+index*.91)
            x = math.cos(angle)*rx*radius*jitter
            y = math.sin(angle)*ry*radius*jitter
            z = 0 if layer==0 else height*t
            if 0<t<1:
                z += height*.055*math.sin(i*1.71+index*.87)
            if t==1:
                # All cap corners lie in the same tilted plane.
                z += height*(.13*x/rx-.07*y/ry)
            verts.append((cx+x+lx*t,cy+y+ly*t,z))
    for layer in range(rings-1):
        for i in range(sides):
            j = (i+1)%sides
            a,b,c,d = layer*sides+i,layer*sides+j,(layer+1)*sides+j,(layer+1)*sides+i
            # Alternate diagonals to avoid a repeated engineered appearance.
            if (i+index+layer)%2:
                faces.extend(((a,b,d),(b,c,d)))
            else:
                faces.extend(((a,b,c),(a,c,d)))
    faces.append(tuple(reversed(range(sides))))
    faces.append(tuple((rings-1)*sides+i for i in range(sides)))
    return verts,faces


def material(kind):
    mat = bpy.data.materials.new('Mineral_'+kind+'_VertexColor')
    mat.use_nodes = True
    mat.use_backface_culling = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    bsdf.inputs['Metallic'].default_value = 0
    bsdf.inputs['Roughness'].default_value = .90 if kind=='Stone' else .78
    bsdf.inputs['Specular IOR Level'].default_value = .22
    color = mat.node_tree.nodes.new('ShaderNodeVertexColor')
    color.layer_name = 'MineralColor'
    mat.node_tree.links.new(color.outputs['Color'],bsdf.inputs['Base Color'])
    # Vertex alpha stores data; shader Alpha remains 1 and material is opaque.
    bsdf.inputs['Alpha'].default_value = 1
    return mat


def make_cluster(scene,kind,lod,mat,rubble=False):
    config = [(4,3,2),(5,3,2),(7,3,2)] if rubble else LOD_CONFIG[lod]
    verts,faces,rock_ids = [],[],[]
    for index,sides,rings in config:
        rv,rf = rock_geometry(index,sides,rings,rubble)
        offset = len(verts)
        verts.extend(rv)
        faces.extend(tuple(offset+i for i in f) for f in rf)
        rock_ids.extend([index]*len(rf))
    name = f'Mineral_{kind}_'+('Depleted' if rubble else f'LOD{lod}')
    mesh = bpy.data.meshes.new(name+'_mesh')
    mesh.from_pydata(verts,[],faces)
    bm = bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh);bm.free();mesh.update()
    mesh.materials.append(mat)
    attr = mesh.color_attributes.new(name='MineralColor',type='FLOAT_COLOR',domain='CORNER')
    ore_faces = 0
    for poly in mesh.polygons:
        poly.use_smooth = False
        index = rock_ids[poly.index]
        center = poly.center
        (cx,cy),_,height,_,_ = ROCKS[index]
        angle = math.atan2(center.y-cy,center.x-cx)
        normalized_z = center.z/height
        # Broad connected patches, readable at RTS scale, not fine texture noise.
        ore = (not rubble and .16<normalized_z<1.02 and
               math.sin(angle*2.0+normalized_z*4.2+index*.73)>.38)
        ore_faces += int(ore)
        variation = .92+.075*math.sin(poly.index*1.83+index*.6)
        gray = tuple(c*variation for c in GRAY)
        shade = min(1.25,max(.65,gray[0]/.35))
        rgb = tuple(min(1.0,c*shade) for c in GOLD) if kind=='Gold' and ore else gray
        for li in poly.loop_indices:
            attr.data[li].color = (*rgb,float(ore))
    mesh.color_attributes.active_color = attr
    obj = bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    obj['resource_type'] = kind.lower()
    obj['lod'] = lod
    obj['rock_count'] = len(config)
    obj['ore_faces'] = ore_faces
    obj['color_semantics'] = 'COLOR_0.rgb=albedo, COLOR_0.a=ore mask DATA, material OPAQUE'
    obj['pivot'] = 'ground center, metres, Blender Z up'
    obj['gameplay_footprint'] = '4 x 4 world units; independent of visual rock surfaces'
    return obj


def select_only(obj):
    for old in bpy.context.selected_objects:old.select_set(False)
    obj.hide_set(False);obj.hide_render=False;obj.select_set(True)
    bpy.context.view_layer.objects.active=obj


def stats(obj):
    bm=bmesh.new();bm.from_mesh(obj.data)
    info={'triangles':sum(len(f.verts)-2 for f in bm.faces),'blender_vertices':len(bm.verts),
          'boundary_edges':sum(e.is_boundary for e in bm.edges),
          'non_manifold_edges':sum(not e.is_manifold for e in bm.edges),
          'inconsistent_edges':sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
          'loose_vertices':sum(not v.link_edges for v in bm.verts),
          'zero_area_faces':sum(f.calc_area()<1e-9 for f in bm.faces),
          'bottom_z':min(v.co.z for v in bm.verts),'scale':list(obj.scale),
          'size_metres':list(obj.dimensions),'rocks':obj['rock_count'],'ore_faces':obj['ore_faces']}
    bm.free()
    assert all(info[k]==0 for k in ('boundary_edges','non_manifold_edges','inconsistent_edges','loose_vertices','zero_area_faces')),info
    assert info['bottom_z']==0 and info['scale']==[1,1,1]
    assert len(obj.data.materials)==1 and not obj.data.uv_layers
    assert max(abs(v.co.x) for v in obj.data.vertices)<=2
    assert max(abs(v.co.y) for v in obj.data.vertices)<=2
    return info


def decode_glb(path):
    data=path.read_bytes()
    magic,version,length=struct.unpack_from('<III',data)
    count,kind=struct.unpack_from('<II',data,12)
    assert magic==0x46546C67 and version==2 and length==len(data) and kind==0x4E4F534A
    g=json.loads(data[20:20+count]);binary=data[28+count:]
    def accessor(index):
        a=g['accessors'][index];view=g['bufferViews'][a['bufferView']]
        width={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        letter,unit={5121:('B',1),5123:('H',2),5125:('I',4),5126:('f',4)}[a['componentType']]
        start=view.get('byteOffset',0)+a.get('byteOffset',0)
        stride=view.get('byteStride',width*unit)
        rows=[struct.unpack_from('<'+letter*width,binary,start+i*stride) for i in range(a['count'])]
        if a.get('normalized'):
            scale={5121:255,5123:65535}[a['componentType']]
            rows=[tuple(v/scale for v in row) for row in rows]
        return rows
    return g,accessor


def inspect_glb(path,mask_required=True):
    g,accessor=decode_glb(path)
    assert len(g['meshes'])==len(g['materials'])==len(g['nodes'])==1
    assert len(g['meshes'][0]['primitives'])==1
    assert not g.get('images') and not g.get('textures')
    material=g['materials'][0]
    assert material.get('alphaMode','OPAQUE')=='OPAQUE'
    assert not material.get('doubleSided',False)
    p=g['meshes'][0]['primitives'][0];attrs=p['attributes']
    assert 'COLOR_0' in attrs and 'TEXCOORD_0' not in attrs and 'COLOR_1' not in attrs
    rgba=accessor(attrs['COLOR_0'])
    assert all(len(c)==4 for c in rgba),'Ore mask needs a VEC4 color attribute'
    assert all(0<=value<=1 for c in rgba for value in c)
    masks={round(c[3],3) for c in rgba}
    assert masks <= {0.0,1.0}
    if mask_required:assert masks=={0.0,1.0}
    geometry=json.dumps([accessor(attrs['POSITION']),accessor(attrs['NORMAL']),accessor(p['indices'])])
    return {'triangles':len(accessor(p['indices']))//3,'render_vertices':len(accessor(attrs['POSITION'])),
            'bytes':path.stat().st_size,'textures':0,'materials':1,'primitives':1,
            'ore_mask_values':sorted(masks),'geometry_hash':hashlib.sha256(geometry.encode()).hexdigest()}


def export_objects(objects):
    import io_scene_gltf2
    props=bpy.ops.export_scene.gltf.get_rna_type().properties
    fmt=next(item[0] for item in io_scene_gltf2.get_format_items(None,bpy.context) if '.glb' in item[1].lower())
    report={}
    for obj in objects:
        select_only(obj);bpy.context.view_layer.update()
        info=stats(obj);path=OUT/(obj.name.lower()+'.glb')
        location=obj.location.copy()
        try:
            obj.location=(0,0,0)
            bpy.context.view_layer.update()
            bpy.ops.export_scene.gltf(filepath=str(path),export_format=fmt,use_selection=True,use_active_scene=True,
                export_materials=next(e.identifier for e in props['export_materials'].enum_items if e.name=='Export'),
                export_all_vertex_colors=False,
                export_vertex_color=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name'),
                export_vertex_color_name='MineralColor',export_extras=True)
        finally:
            obj.location=location
        exported=inspect_glb(path,'Depleted' not in obj.name)
        assert exported['triangles']==info['triangles']
        info.update(exported);info['file']=path.name
        report[obj.name]=info
        obj.hide_set(True);obj.hide_render=True
    for lod in range(3):
        assert report[f'Mineral_Stone_LOD{lod}']['geometry_hash']==report[f'Mineral_Gold_LOD{lod}']['geometry_hash']
    return report


def setup_preview(scene):
    data=bpy.data.cameras.new('Minerals_PreviewCamera')
    data.type=enum_id(data,'type','ortho');data.ortho_scale=6.4
    camera=bpy.data.objects.new(data.name,data);scene.collection.objects.link(camera)
    camera.location=(5.6,-8,5.0)
    camera.rotation_euler=(Vector((0,0,1.2))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=camera
    for name,position,energy,size in [('Key',(-3,-4,7),850,4),('Fill',(4,1,4),350,4)]:
        kind=next(e.identifier for e in bpy.types.Light.bl_rna.properties['type'].enum_items if e.identifier.casefold()=='area')
        data=bpy.data.lights.new('Minerals_'+name,type=kind);data.energy=energy;data.size=size
        obj=bpy.data.objects.new(data.name,data);scene.collection.objects.link(obj);obj.location=position
        obj.rotation_euler=(Vector((0,0,1))-obj.location).to_track_quat('-Z','Y').to_euler()
    world=bpy.data.worlds.new('Minerals_PreviewWorld');world.use_nodes=True
    bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
    bg.inputs['Color'].default_value=(.085,.085,.085,1);bg.inputs['Strength'].default_value=.65
    scene.world=world
    scene.render.resolution_x,scene.render.resolution_y=1000,800
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format=enum_id(scene.render.image_settings,'file_format','png')


def roundtrip_previews(scene,report):
    qa=bpy.data.scenes.new('Minerals_Roundtrip_Temporary')
    qa.render.engine=scene.render.engine;qa.world=scene.world
    qa.render.resolution_x,qa.render.resolution_y=1000,800;qa.render.resolution_percentage=100
    qa.render.image_settings.file_format=enum_id(qa.render.image_settings,'file_format','png')
    imported,checks={},{}
    try:
        bpy.context.window.scene=qa
        for obj in scene.objects:
            if obj.type in ('CAMERA','LIGHT'):
                copy=obj.copy();qa.collection.objects.link(copy)
                if obj==scene.camera:qa.camera=copy
        for name,info in report.items():
            before=set(qa.objects);bpy.ops.import_scene.gltf(filepath=str(OUT/info['file']))
            created=set(qa.objects)-before;assert len(created)==1
            obj=next(iter(created));assert obj.type=='MESH'
            assert len(obj.data.vertices)==info['render_vertices']
            assert sum(len(p.vertices)-2 for p in obj.data.polygons)==info['triangles']
            attr=obj.data.color_attributes.active_color
            assert attr and {round(c.color[3],3) for c in attr.data}==set(info['ore_mask_values'])
            checks[name]={'passed':True,'vertex_alpha_mask_preserved':True}
            imported[name]=obj;obj.hide_render=True
        for kind in ('Stone','Gold'):
            obj=imported[f'Mineral_{kind}_LOD0'];obj.hide_render=False
            qa.render.filepath=str(OUT/f'mineral_{kind.lower()}_preview.png')
            bpy.ops.render.render(write_still=True);obj.hide_render=True
        # A small RTS framing from the same imported assets and camera.
        qa.camera.data=qa.camera.data.copy();qa.camera.data.ortho_scale=8.0
        qa.camera.location=(5,-7,9)
        qa.camera.rotation_euler=(Vector((0,0,.9))-qa.camera.location).to_track_quat('-Z','Y').to_euler()
        qa.render.resolution_x,qa.render.resolution_y=256,256
        for kind in ('Stone','Gold'):
            for lod in range(3):
                obj=imported[f'Mineral_{kind}_LOD{lod}'];obj.hide_render=False
                qa.render.filepath=str(OUT/f'mineral_{kind.lower()}_lod{lod}_rts.png')
                bpy.ops.render.render(write_still=True);obj.hide_render=True
    finally:
        bpy.context.window.scene=scene
        for obj in list(qa.objects):bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.scenes.remove(qa)
    return checks


def build():
    assert bpy.context.mode=='OBJECT'
    assert not bpy.data.scenes.get(SCENE),'Scene already exists; preserve it and create a new version instead'
    OUT.mkdir(parents=True,exist_ok=True)
    assert not (OUT/'minerals_prepared.blend').exists(),'Do not overwrite an existing prepared asset'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'before_minerals.blend'),copy=True)
    scene=bpy.data.scenes.new(SCENE);scene.render.engine=bpy.context.scene.render.engine
    bpy.context.window.scene=scene
    stone_mat,gold_mat=material('Stone'),material('Gold')
    objects=[]
    for kind,mat in [('Stone',stone_mat),('Gold',gold_mat)]:
        for lod in range(3):objects.append(make_cluster(scene,kind,lod,mat))
    objects.append(make_cluster(scene,'Stone',0,stone_mat,True))
    # Footprint guide is excluded from visual exports. Navigation uses 4x4 data.
    bm=bmesh.new();bmesh.ops.create_cube(bm,size=1)
    for v in bm.verts:v.co.x*=4;v.co.y*=4;v.co.z=v.co.z*.5+.25
    mesh=bpy.data.meshes.new('Mineral_FootprintGuide_mesh');bm.to_mesh(mesh);bm.free()
    guide=bpy.data.objects.new('Mineral_FootprintGuide',mesh);scene.collection.objects.link(guide)
    guide.display_type=enum_id(guide,'display_type','wire')
    guide['guide_only']=True;guide['gameplay_footprint']='4x4';guide.hide_set(True);guide.hide_render=True
    report=export_objects(objects)
    finalize(scene,report)


def finalize(scene,report):
    """Finish an already-built scene without rebuilding or deleting user data."""
    if scene.camera is None:
        setup_preview(scene)
    else:
        scene.camera.data.ortho_scale=6.4
        scene.camera.location=(5.6,-8,5)
        scene.camera.rotation_euler=(Vector((0,0,1.2))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
    checks=roundtrip_previews(scene,report)
    # Side-by-side inspection in Blender; each asset's mesh pivot stays at its foot.
    stone=bpy.data.objects['Mineral_Stone_LOD0'];gold=bpy.data.objects['Mineral_Gold_LOD0']
    stone.location.x=-2.3;gold.location.x=2.3
    stone.hide_set(False);stone.hide_render=False;gold.hide_set(False);gold.hide_render=False
    scene.camera.data.ortho_scale=11
    scene.camera.location=(6,-12,7)
    scene.camera.rotation_euler=(Vector((0,0,1.1))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.resolution_x,scene.render.resolution_y=1400,800
    scene.render.filepath=str(OUT/'mineral_pair_preview.png');bpy.ops.render.render(write_still=True)
    select_only(stone)
    manifest={'asset':'Mineral deposits v1','unit':'metres; Blender Z up, glTF Y up',
        'footprint':[4,4],'pivot':'local ground center; side-by-side offset is preview only',
        'workflow':'shared stone geometry + alpha ore mask authored in Blender; palette chosen in Godot',
        'mask':'COLOR_0.a = ore mask, NOT transparency; RGB = base gray albedo',
        'gold_preview':'precolored fallback; same geometry hashes as stone; use stone meshes for the shared Godot shader',
        'reference_note':'28 triangles / 16 vertices text in image was not treated as verified whole-cluster topology',
        'integration':'staging only; active DeChe project unchanged; no FPS claim',
        'objects':report,'roundtrip_validation':checks}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    # A self-contained recommended mesh set; shaders/presets supplied beside it.
    kit=OUT/'godot-kit'/'assets'/'resources'/'minerals';kit.mkdir(parents=True,exist_ok=True)
    for lod in range(3):shutil.copy2(OUT/f'mineral_stone_lod{lod}.glb',kit/f'ore_cluster_lod{lod}.glb')
    shutil.copy2(OUT/'mineral_stone_depleted.glb',kit/'ore_cluster_depleted.glb')
    # Write only this scene and its dependencies; the live file may contain
    # unrelated imported assets/scenes. Their state remains untouched in Blender
    # and in the before_minerals snapshot.
    bpy.data.libraries.write(str(OUT/'minerals_prepared.blend'),{scene},
                             path_remap='RELATIVE',fake_user=True,compress=True)
    print(json.dumps({name:{k:info[k] for k in ('triangles','render_vertices','bytes','ore_mask_values')} for name,info in report.items()},indent=2))


if __name__=='__main__':build()
