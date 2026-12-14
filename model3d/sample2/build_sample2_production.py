"""Build the approved sample2 body for the existing militia GPU crowd pipeline.

Editable modular source is read-only. Runtime uses the previously checked LODs,
one palette surface, no per-instance skeleton, and the existing simulation API.
Run prepare(), inspect, then bake() through live Blender MCP.
"""
import bpy, json, math, struct, hashlib
from pathlib import Path
from mathutils import Vector, Quaternion, Matrix
from mathutils.bvhtree import BVHTree

ROOT = Path('D:/APP/GAME1')
OUT = ROOT / 'model3d/sample2/production-v1'
SCENE = 'Sample2_Production'
SCALE = 1.77 / .99951171875


def assign(rig, action):
    rig.animation_data_create()
    rig.animation_data.action = action
    if len(action.slots): rig.animation_data.action_slot = action.slots[0]


def linear(value):
    return tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
                 for c in [int(value[i:i+2], 16) / 255 for i in (0, 2, 4)]) + (1.,)


def prepare():
    assert not bpy.data.scenes.get(SCENE), 'Production scene already exists'
    OUT.mkdir(exist_ok=True)
    modules = bpy.data.scenes['Sample2_Modules_V2_Assembled']
    lodsource = bpy.data.scenes['Sample2_LOD_Trial']
    donor_scene = next(s for s in bpy.data.scenes if s.name.startswith('Farmer_v3_Prepared'))
    donor = next(o for o in donor_scene.objects if o.type == 'ARMATURE')
    srcrig = next(o for o in modules.objects if o.type == 'ARMATURE')
    scene = bpy.data.scenes.new(SCENE)
    scene.render.fps = 24
    scene.world = modules.world
    rig = srcrig.copy(); rig.data = srcrig.data.copy()
    rig.name = 'Sample2_Production_Rig'; scene.collection.objects.link(rig)
    rig.animation_data_clear(); rig.data.pose_position = 'POSE'
    bpy.context.window.scene = scene
    for b in rig.pose.bones:
        b.rotation_mode = 'QUATERNION'
        b.matrix_basis = Matrix.Identity(4)
    # Transfer semantic colors from the approved 14 modules to the checked LODs.
    coords, faces, labels = [], [], []
    for o in modules.objects:
        if o.type != 'MESH': continue
        start = len(coords); coords.extend(v.co.copy() for v in o.data.vertices)
        faces.extend([start+i for i in p.vertices] for p in o.data.polygons)
        labels.extend([o['module_slot']] * len(o.data.polygons))
    bvh = BVHTree.FromPolygons(coords, faces)
    palette = {'Hair':'493321', 'HeadNeck':'D8AE83', 'Pants':'625C4F',
               'Belt':'63442A', 'ShirtSleeves':'C6BFA9', 'Skirt':'C6BFA9'}
    material = bpy.data.materials.new('Sample2_Runtime_Palette'); material.use_nodes = True
    bs = next(n for n in material.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Roughness'].default_value = .88
    vc = material.node_tree.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'
    material.node_tree.links.new(vc.outputs['Color'], bs.inputs['Base Color'])
    for level in range(3):
        src = next(o for o in lodsource.objects if o.name == f'Sample2_LOD{level}')
        obj = src.copy(); obj.data = src.data.copy(); obj.name = f'Sample2_Runtime_LOD{level}'
        scene.collection.objects.link(obj); obj.parent = rig; obj.hide_set(False); obj.hide_render = False
        for mod in obj.modifiers:
            if mod.type == 'ARMATURE': mod.object = rig
        mesh = obj.data
        col = mesh.color_attributes.new(name='Col', type='FLOAT_COLOR', domain='CORNER')
        mesh.color_attributes.active_color = col
        mesh.color_attributes.render_color_index = list(mesh.color_attributes).index(col)
        while len(mesh.uv_layers) > 1: mesh.uv_layers.remove(mesh.uv_layers[-1])
        tags = mesh.uv_layers.new(name='AnimationVertex')
        for p in mesh.polygons:
            center = sum((mesh.vertices[i].co for i in p.vertices), Vector()) / len(p.vertices)
            slot = labels[bvh.find_nearest(center)[2]]
            hexcode = palette.get(slot, 'D8AE83' if slot.startswith(('UpperArm','Hand')) else '765237')
            for li in p.loop_indices:
                col.data[li].color = linear(hexcode)
                # glTF reverses V on export; Godot must receive 1 for team cloth.
                tags.data[li].uv = ((mesh.loops[li].vertex_index+.5)/len(mesh.vertices),
                                    0 if slot in ['ShirtSleeves','Skirt'] else 1)
        mesh.materials.clear(); mesh.materials.append(material)
    # Retarget absolute anatomical directions, accounting for the donor's A pose
    # versus the sample T pose and different bone rolls. Preserve target lengths.
    rest = {b.name:b.matrix_local.copy() for b in rig.data.bones}
    correction = {}
    for b in rig.data.bones:
        db = donor.data.bones[b.name]
        alignment = (b.tail_local-b.head_local).normalized().rotation_difference(
            (db.tail_local-db.head_local).normalized())
        correction[b.name] = db.matrix_local.to_quaternion().inverted() @ alignment @ b.matrix_local.to_quaternion()
    actions = {}
    hip_ratio = rig.data.bones['mixamorig:Hips'].head_local.z / donor.data.bones['mixamorig:Hips'].head_local.z
    for clip in ['idle','run']:
        source = bpy.data.actions['Chop10s_'+clip]
        action = bpy.data.actions.new('Sample2_Production_'+clip); action.use_fake_user = True
        assign(rig, action)
        start, end = map(int, source.frame_range)
        for fr in range(start, end+1):
            bpy.context.window.scene = donor_scene; donor.data.pose_position = 'POSE'; assign(donor,source)
            donor_scene.frame_set(fr); bpy.context.view_layer.update()
            desired = {b.name:donor.pose.bones[b.name].matrix.to_quaternion() @ correction[b.name] for b in rig.data.bones}
            root_delta = donor.pose.bones['mixamorig:Hips'].head.z-donor.data.bones['mixamorig:Hips'].head_local.z
            bpy.context.window.scene = scene; scene.frame_set(fr)
            for b in rig.pose.bones:
                parent = b.parent.name if b.parent else None
                local_rest = rest[parent].inverted() @ rest[b.name] if parent else rest[b.name]
                local_pose = desired[parent].inverted() @ desired[b.name] if parent else desired[b.name]
                b.rotation_quaternion = local_rest.to_quaternion().inverted() @ local_pose
                b.location = rest[b.name].to_3x3().inverted() @ Vector((0,0,root_delta*hip_ratio)) if parent is None else Vector()
                b.scale = (1,1,1)
                b.keyframe_insert('rotation_quaternion',frame=fr)
                if parent is None: b.keyframe_insert('location',frame=fr)
        actions[clip] = action
    walk = srcrig.animation_data.action.copy(); walk.name = 'Sample2_Production_walk'; walk.use_fake_user=True
    actions['walk'] = walk
    # One-handed melee gesture, ready for a later weapon attachment; no new weapon
    # is silently added to the approved base body.
    assign(rig, actions['idle']); scene.frame_set(1); bpy.context.view_layer.update()
    base = {b.name:b.rotation_quaternion.copy() for b in rig.pose.bones}
    base_location = rig.pose.bones['mixamorig:Hips'].location.copy()
    attack = bpy.data.actions.new('Sample2_Production_attack'); attack.use_fake_user=True
    assign(rig,attack)
    for fr,upper,fore,twist in [
        (1,None,None,0), (9,(-.65,.12,.75),(-.15,-.45,.88),-.18),
        (17,(-.40,.10,.91),(-.10,-.72,.68),-.24),
        (25,(-.18,-.88,-.25),(-.10,-.95,-.30),.20),
        (34,(-.40,-.35,-.85),(-.05,-.70,-.71),.12), (49,None,None,0)]:
        scene.frame_set(fr)
        for b in rig.pose.bones: b.rotation_quaternion=base[b.name]; b.location=(0,0,0); b.scale=(1,1,1)
        rig.pose.bones['mixamorig:Hips'].location=base_location
        chest=rig.pose.bones['mixamorig:Spine2']
        chest.rotation_quaternion = base[chest.name] @ Quaternion((0,1,0),twist)
        bpy.context.view_layer.update()
        if upper:
            for name,direction in [('mixamorig:RightArm',upper),('mixamorig:RightForeArm',fore)]:
                b=rig.pose.bones[name]; rb=rig.data.bones[name]
                world=(rb.tail_local-rb.head_local).normalized().rotation_difference(Vector(direction).normalized()) @ rest[name].to_quaternion()
                relative=rest[b.parent.name].inverted() @ rest[name]
                b.rotation_quaternion=relative.to_quaternion().inverted() @ b.parent.matrix.to_quaternion().inverted() @ world
                bpy.context.view_layer.update()
        for b in rig.pose.bones:
            b.keyframe_insert('rotation_quaternion',frame=fr)
            if b.parent is None: b.keyframe_insert('location',frame=fr)
    actions['attack']=attack
    for action in actions.values():
        for layer in action.layers:
            for strip in layer.strips:
                for slot in action.slots:
                    bag=strip.channelbag(slot)
                    if bag:
                        for fc in bag.fcurves:
                            for key in fc.keyframe_points: key.interpolation='LINEAR'
    assign(rig,actions['idle']); scene.frame_start=1;scene.frame_end=369;scene.frame_set(1)
    for o in scene.objects:
        if o.type=='MESH':o.hide_set(not o.name.endswith('LOD0'));o.hide_render=not o.name.endswith('LOD0')
    bpy.data.libraries.write(str(OUT/'sample2-production-animated.blend'),{scene,*actions.values()},fake_user=True)
    print('PREPARED',[(k,a.name,list(a.frame_range)) for k,a in actions.items()])


def bake():
    scene=bpy.data.scenes[SCENE];bpy.context.window.scene=scene
    rig=next(o for o in scene.objects if o.type=='ARMATURE')
    actions={k:bpy.data.actions['Sample2_Production_'+k] for k in ['idle','walk','run','attack']}
    spec=[('rest',1,None),('idle',184,actions['idle']),('walk',48,actions['walk']),('run',30,actions['run']),('attack',48,actions['attack'])]
    manifest={'version':'sample2-modular-v2-production-v1','height':1.77,'source':'model3d/sample2/modules-v2/sample2-modular-library.blend',
              'lod_source':'model3d/sample2/lod-trial/sample2-three-lods.blend','animation':'GPU VAT RGBAH; native corrected walk; farmer idle/run direction retarget; authored unarmed melee',
              'forward_gltf':'+Z','clips':{},'lods':[],'godot_runtime_verified':False}
    offset=0
    for name,count,action in spec:
        manifest['clips'][name]={'offset':offset,'frames':count,'duration':(action.frame_range[1]-action.frame_range[0])/24 if action else 1.}
        offset+=count
    manifest['clips']['attack']['impact_frame']=25
    validations=[]
    for level in range(3):
        obj=scene.objects[f'Sample2_Runtime_LOD{level}'];obj.hide_set(False);obj.hide_render=False
        mesh=obj.data;width=len(mesh.vertices);feet=[v.index for v in mesh.vertices if v.co.z<.22]
        footedges=[(e.vertices[0],e.vertices[1],(mesh.vertices[e.vertices[0]].co-mesh.vertices[e.vertices[1]].co).length)
                   for e in mesh.edges if all(mesh.vertices[i].co.z<.22 for i in e.vertices) and (mesh.vertices[e.vertices[0]].co-mesh.vertices[e.vertices[1]].co).length>.005]
        rest_min=min(v.co.z for v in mesh.vertices);positions=[];normals=[];bounds=[];clip_stats={}
        for name,count,action in spec:
            rig.data.pose_position='POSE' if action else 'REST'
            if action:assign(rig,action)
            all_poses=[];maxstretch=1.;lifts=[]
            for sample in range(count):
                if action:
                    frame=action.frame_range[0]+(action.frame_range[1]-action.frame_range[0])*sample/count
                    scene.frame_set(int(frame),subframe=frame-int(frame))
                bpy.context.view_layer.update();ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
                assert len(em.vertices)==width
                # Each level retains its own foot contact, including the coarsest shoes.
                lift=(.0005-min(em.vertices[i].co.z for i in feet)) if action else -rest_min
                lifts.append(lift*SCALE)
                ps=[]
                for v in em.vertices:
                    p=v.co; n=v.normal
                    point=(p.x*SCALE,(p.z+lift)*SCALE,-p.y*SCALE)
                    positions.extend((*point,1));normals.extend((n.x,n.z,-n.y,1));bounds.append(point);ps.append(point)
                for a,b,length in footedges:maxstretch=max(maxstretch,(em.vertices[a].co-em.vertices[b].co).length/length)
                all_poses.append(ps);ev.to_mesh_clear()
            maxstep=max((Vector(all_poses[(i+1)%count][v])-Vector(all_poses[i][v])).length for i in range(count) for v in range(width)) if count>1 else 0
            clip_stats[name]={'samples':count,'max_foot_edge_stretch':maxstretch,'max_adjacent_sample_motion_m':maxstep,'ground_lift_min_m':min(lifts),'ground_lift_max_m':max(lifts)}
            assert maxstretch<2, (level,name,'foot deformation',maxstretch)
        assert all(math.isfinite(v) and abs(v)<8 for v in positions+normals)
        raw=struct.pack('<'+'e'*(len(positions)+len(normals)),*(positions+normals));(OUT/f'lod{level}.vat.bin').write_bytes(raw)
        rig.data.pose_position='REST';bpy.context.view_layer.update()
        runtime=obj.copy();runtime.data=mesh.copy();scene.collection.objects.link(runtime)
        runtime.parent=None;runtime.matrix_world=Matrix.Identity(4)
        for mod in list(runtime.modifiers):runtime.modifiers.remove(mod)
        for group in list(runtime.vertex_groups):runtime.vertex_groups.remove(group)
        for v in runtime.data.vertices:v.co=Vector((v.co.x*SCALE,v.co.y*SCALE,(v.co.z-rest_min)*SCALE))
        bpy.ops.object.select_all(action='DESELECT');runtime.select_set(True);bpy.context.view_layer.objects.active=runtime
        path=OUT/f'militiaman_lod{level}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_normals=True,export_texcoords=True,export_materials='EXPORT',export_animations=False,export_skins=False)
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('skins')
        prim=g['meshes'][0]['primitives'][0];assert 'COLOR_0' in prim['attributes'] and 'TEXCOORD_1' in prim['attributes']
        manifest['lods'].append({'level':level,'triangles':g['accessors'][prim['indices']]['count']//3,'vertices_exported':g['accessors'][prim['attributes']['POSITION']]['count'],
                                 'vat_width':width,'vat_height':offset*2,'normal_offset':offset,'vat_bytes':len(raw),'bounds_min':list(map(min,zip(*bounds))),'bounds_max':list(map(max,zip(*bounds)))})
        validations.append({'lod':level,'clips':clip_stats})
        bpy.data.objects.remove(runtime,do_unlink=True);obj.hide_set(level>0);obj.hide_render=level>0
    rig.data.pose_position='POSE';assign(rig,actions['idle']);scene.frame_set(1)
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    (OUT/'blender-validation.json').write_text(json.dumps(validations,indent=2),encoding='utf8')
    print(json.dumps(manifest));print('VALIDATION',json.dumps(validations))
