"""FBX -> palette meshes + three LODs + half-float vertex animation textures.
Run in Blender. Source FBX and previously open scenes are never overwritten.
"""
import bpy, bmesh, json, math, struct, hashlib
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'model3d/farmer/tripo_convert_c2efe26b-8094-4e47-bfc5-3871190405b0.fbx'
BUILD=ROOT/'model3d/farmer/fbx-runtime-build'
OUT=ROOT/'de-che/assets/units/villager'
BUILD.mkdir(exist_ok=True)
scene=bpy.data.scenes.new('Farmer_FBX_Runtime_Source')
bpy.context.window.scene=scene
old_actions=set(bpy.data.actions)
bpy.ops.import_scene.fbx(filepath=str(SOURCE))
actions=[a for a in bpy.data.actions if a not in old_actions]
rig=next(o for o in scene.objects if o.type=='ARMATURE')
source=next(o for o in scene.objects if o.type=='MESH')
clips={key:next(a for a in actions if key in a.name.lower()) for key in ['walk','run','chop']}
rig.data.pose_position='REST';bpy.context.view_layer.update()
points=[source.matrix_world@v.co for v in source.data.vertices]
low=Vector(tuple(map(min,zip(*points))));high=Vector(tuple(map(max,zip(*points))))
scale=1.75/(high.z-low.z)
center=Vector(((low.x+high.x)/2,(low.y+high.y)/2,low.z))
root_rest=rig.matrix_world@rig.data.bones['mixamorig:Hips'].head_local

def linear(hex):
    rgb=[int(hex[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in rgb)
palette={k:linear(v) for k,v in dict(skin='C78E60',linen='E5D9BC',pants='594331',boot='805638',hair='60432F',belt='503A29',team='3869BE',eye='302D26',wood='986536',iron='737876').items()}
mat=bpy.data.materials.new('Farmer_FBX_VertexPalette');mat.use_nodes=True;mat.use_backface_culling=True
bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.88
col_node=mat.node_tree.nodes.new('ShaderNodeVertexColor');col_node.layer_name='Col';mat.node_tree.links.new(col_node.outputs['Color'],bsdf.inputs['Base Color'])

def palette_region(p):
    # Classification is in original normalized rest coordinates, before animation.
    x,y,z=p.x,p.y,p.z
    if z>.925 or (z>.825 and y>.026):return 'hair',False
    if z>.785:return 'skin',False
    if abs(x)>.205 and z<.68:return 'skin',False
    if z<.17:return 'boot',False
    if .485<z<.525 and abs(x)<.205:return 'belt',False
    if .345<z<.49 and abs(x)<.085 and abs(y)>.073:return 'team',True
    if .695<z<.765 and .125<abs(x)<.185 and abs(y)>.025:return 'team',True
    if z>.49 or (.345<z and abs(y)>.073 and abs(x)<.22):return 'linen',False
    return 'pants',False

def augment_mesh(obj):
    """Small eye patches and two switchable tools, all skinned into one surface."""
    group_names=[g.name for g in obj.vertex_groups]
    verts=[tuple(v.co) for v in obj.data.vertices];faces=[tuple(p.vertices) for p in obj.data.polygons]
    weights=[[(g.group,g.weight) for g in v.groups] for v in obj.data.vertices]
    extra_face_colors={};tool_faces={}
    inverse=obj.matrix_world.inverted()
    head_group=obj.vertex_groups.find('mixamorig:Head')
    bvh=BVHTree.FromPolygons(verts,faces,all_triangles=False)
    for x in (-.034,.034):
        hit,normal,face,dist=bvh.ray_cast(Vector((x,-1,.867)),Vector((0,1,0)))
        if hit is None:continue
        base=len(verts)
        for dx,dz in [(-.006,-.010),(.006,-.010),(.006,.010),(-.006,.010)]:
            verts.append((hit.x+dx,hit.y-.0015,hit.z+dz));weights.append([(head_group,1.)])
        extra_face_colors[len(faces)]='eye';faces.append(tuple(base+i for i in range(4)))
    hand=rig.data.bones['mixamorig:RightHand']
    hand_group=obj.vertex_groups.find(hand.name)
    def box(center,half,color,tool):
        base=len(verts)
        for z in (-1,1):
            for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]:
                local=Vector((center[0]+x*half[0],center[1]+y*half[1],center[2]+z*half[2]))
                p=inverse@rig.matrix_world@hand.matrix_local@local
                verts.append(tuple(p));weights.append([(hand_group,1.)])
        for f in [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
            extra_face_colors[len(faces)]=color;tool_faces[len(faces)]=tool
            faces.append(tuple(base+i for i in f))
    for tool in (1,2):
        box((0,.025,-.06),(.010,.010,.19),'wood',tool)
        box((.035,.025,.12),(.065,.015,.035) if tool==2 else (.065,.05,.015),'iron',tool)
    mesh=bpy.data.meshes.new('Farmer_FBX_Augmented');mesh.from_pydata(verts,[],faces);mesh.update()
    obj.data=mesh
    if len(obj.vertex_groups)==0:
        for name in group_names:obj.vertex_groups.new(name=name)
    for i,ws in enumerate(weights):
        for group,weight in ws:obj.vertex_groups[group].add([i],weight,'REPLACE')
    c=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER')
    uv=mesh.uv_layers.new(name='ToolSelector');uv2=mesh.uv_layers.new(name='AnimationVertex')
    for p in mesh.polygons:
        pos=(obj.matrix_world@p.center-center)*scale/1.75
        color,team=palette_region(pos)
        if p.index in extra_face_colors:color,team=extra_face_colors[p.index],False
        for li in p.loop_indices:
            c.data[li].color=(*palette[color],1)
            uv.data[li].uv=(tool_faces.get(p.index,0),.5)
            uv2.data[li].uv=(0,1-float(team))
    mesh.materials.append(mat)
    return mesh

augment_mesh(source)
source.name='Farmer_FBX_LOD0_Source'
manifest={'version':'fbx-v3','source':str(SOURCE.relative_to(ROOT)),'sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
 'height':1.75,'forward_gltf':'+Z','origin':'feet','animation':'GPU VAT RGBAH; source rig retained','vat_space':'Godot local Y-up, +Z forward',
 'vertex_contract':{'COLOR_0.rgb':'linear palette','UV0.x':'tool 0 none/1 hoe/2 axe','UV2.x':'VAT vertex column normalized','UV2.y':'team mask'},'clips':{},'lods':[]}
spec=[('idle',1,None),('walk',48,clips['walk']),('run',24,clips['run']),('chop',96,clips['chop'])]
offset=0
for name,count,action in spec:
    duration=(action.frame_range[1]-action.frame_range[0])/scene.render.fps if action else 1.
    manifest['clips'][name]={'offset':offset,'frames':count,'duration':duration}
    offset+=count
frame_count=offset
objects=[]
for lod,ratio in [(0,1.),(1,.32),(2,.19)]:
    rig.data.pose_position='REST';bpy.context.view_layer.update()
    obj=source.copy();obj.data=source.data.copy();scene.collection.objects.link(obj);obj.name=f'Farmer_FBX_LOD{lod}'
    for mod in list(obj.modifiers):obj.modifiers.remove(mod)
    if lod:
        # Remove tool geometry before reduction; keep palette/mask seams.
        bm=bmesh.new();bm.from_mesh(obj.data);uv=bm.loops.layers.uv.get('ToolSelector')
        bmesh.ops.delete(bm,geom=[f for f in bm.faces if any(l[uv].uv.x>.5 for l in f.loops)],context='FACES')
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(obj.data);bm.free()
        bpy.context.view_layer.objects.active=obj
        for sel in list(bpy.context.selected_objects):sel.select_set(False)
        obj.select_set(True)
        d=obj.modifiers.new('LOD_Reduction','DECIMATE');d.ratio=ratio
        bpy.ops.object.modifier_apply(modifier=d.name)
    arm=obj.modifiers.new('Bake_Source_Rig','ARMATURE');arm.object=rig
    width=len(obj.data.vertices)
    tool_layer=obj.data.uv_layers.get('ToolSelector')
    tool_indices={obj.data.loops[li].vertex_index for p in obj.data.polygons for li in p.loop_indices if tool_layer.data[li].uv.x>.5}
    body_indices=[i for i in range(width) if i not in tool_indices]
    rest_points=[(obj.matrix_world@v.co-center)*scale for v in obj.data.vertices]
    floor=min(rest_points[i].z for i in body_indices)
    height=max(rest_points[i].z for i in body_indices)-floor
    lod_scale=1.75/height
    def normalize_lod(p):return Vector((p.x*lod_scale,p.y*lod_scale,(p.z-floor)*lod_scale))
    uv2=obj.data.uv_layers.get('AnimationVertex')
    for p in obj.data.polygons:
        for li in p.loop_indices:
            uv2.data[li].uv.x=(obj.data.loops[li].vertex_index+.5)/width
            uv2.data[li].uv.y=float(uv2.data[li].uv.y>=.5)
    all_positions=[];all_normals=[];bounds=[]
    for name,count,action in spec:
        rig.data.pose_position='POSE' if action else 'REST'
        if action:
            rig.animation_data.action=action
            if hasattr(action,'slots') and action.slots:rig.animation_data.action_slot=action.slots[0]
        for sample in range(count):
            if action:
                frame=action.frame_range[0]+(action.frame_range[1]-action.frame_range[0])*sample/count
                scene.frame_set(int(frame),subframe=frame-int(frame))
            bpy.context.view_layer.update()
            root=rig.matrix_world@rig.pose.bones['mixamorig:Hips'].head if action else root_rest
            drift=Vector((root.x-root_rest.x,root.y-root_rest.y,0))
            evaluated=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=evaluated.to_mesh()
            ps=[normalize_lod((evaluated.matrix_world@v.co-center-drift)*scale) for v in em.vertices]
            lift=max(0.,-min(ps[i].z for i in body_indices))
            for p,v in zip(ps,em.vertices):
                all_positions.extend((p.x,p.z+lift,-p.y,1.))
                normal=(evaluated.matrix_world.to_3x3()@v.normal).normalized()
                all_normals.extend((normal.x,normal.z,-normal.y,1.))
            bounds.extend((p.x,p.z+lift,-p.y) for p in ps)
            evaluated.to_mesh_clear()
    assert all(math.isfinite(v) and abs(v)<8 for v in all_positions+all_normals)
    raw=struct.pack('<'+'e'*(len(all_positions)+len(all_normals)),*(all_positions+all_normals))
    (BUILD/f'lod{lod}.vat.bin').write_bytes(raw)
    # Export rest mesh with normalized coordinates, no live rig or animation nodes.
    rig.data.pose_position='REST';bpy.context.view_layer.update()
    for mod in list(obj.modifiers):obj.modifiers.remove(mod)
    matrix=obj.matrix_world.copy();obj.parent=None;obj.matrix_world=Matrix.Identity(4)
    for v in obj.data.vertices:v.co=normalize_lod((matrix@v.co-center)*scale)
    for group in list(obj.vertex_groups):obj.vertex_groups.remove(group)
    obj.data.update();obj.data.calc_loop_triangles()
    for sel in list(bpy.context.selected_objects):sel.select_set(False)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.gltf(filepath=str(OUT/f'villager_lod{lod}.glb'),export_format='GLB',use_selection=True,use_active_scene=True,
      export_yup=True,export_materials='EXPORT',export_animations=False,export_normals=True,export_texcoords=True)
    metadata={'level':lod,'triangles':len(obj.data.loop_triangles),'vertices_authoring':width,'vat_width':width,'vat_height':frame_count*2,'normal_offset':frame_count,'vat_bytes':len(raw),'bounds_min':list(map(min,zip(*bounds))),'bounds_max':list(map(max,zip(*bounds)))}
    exported=(OUT/f'villager_lod{lod}.glb').read_bytes();n=struct.unpack_from('<I',exported,12)[0];g=json.loads(exported[20:20+n]);q=g['meshes'][0]['primitives'][0]
    assert len(g['meshes'])==len(g['materials'])==1 and not g.get('skins')
    metadata['vertices_exported']=g['accessors'][q['attributes']['POSITION']]['count'];metadata['bytes']=len(exported)
    manifest['lods'].append(metadata);objects.append(obj);obj.hide_set(True)

rig.data.pose_position='REST';source.hide_set(True)
objects[0].hide_set(False)
bpy.data.libraries.write(str(ROOT/'model3d/farmer/farmer_fbx_ready.blend'),{scene,*actions},fake_user=True)
(BUILD/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('FARMER_FBX_BUILD',json.dumps(manifest))
