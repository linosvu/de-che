"""Build staging GLB + VAT from the prepared .blend. Never edits source/game files.

Run with Blender Python. Promotion to game is an explicit filesystem step.
"""
import bpy,bmesh,json,math,struct,hashlib,shutil
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'model3d/farmer/building-v2/farmer_building_v2.blend'
BUILD=ROOT/'model3d/farmer/building-v2/runtime-build'
ACTION_PREFIX='BuildingV2_'
CLIP_NAMES=['idle','walk','run','chop','carry_wood_walk','carry_wood_idle','berry_pick','carry_berry_walk','carry_berry_idle','mine']
CLIP_NAMES.append('farm')
CLIP_NAMES.append('build')
BUILD.mkdir(exist_ok=True)
previous_scene=bpy.context.window.scene
load_path=SOURCE
if Path(bpy.data.filepath).resolve()==SOURCE.resolve():
 load_path=BUILD/'source_snapshot.blend'
 shutil.copy2(SOURCE,load_path)
with bpy.data.libraries.load(str(load_path),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n in [ACTION_PREFIX+k for k in CLIP_NAMES]]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
sources=sorted([o for o in scene.objects if o.type=='MESH' and 'LOD' in o.name],key=lambda o:o.name)
props=[o for o in scene.objects if o.type=='MESH' and 'LOD' not in o.name]
clips={k:next(a for a in dst.actions if a.name.startswith(ACTION_PREFIX+k)) for k in CLIP_NAMES}
texture=next(n.image for n in sources[0].data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
assert texture.packed_file
(BUILD/'farmer_albedo.jpg').write_bytes(bytes(texture.packed_file.data))
runtime_mat=bpy.data.materials.new('Farmer_Prepared_Runtime_Palette');runtime_mat.use_nodes=True
bs=next(n for n in runtime_mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.88
cn=runtime_mat.node_tree.nodes.new('ShaderNodeVertexColor');cn.layer_name='Col';runtime_mat.node_tree.links.new(cn.outputs['Color'],bs.inputs['Base Color'])
def linear(hex):
 return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in [int(hex[i:i+2],16)/255 for i in (0,2,4)])
def tools(obj):
 bm=bmesh.new();bm.from_mesh(obj.data)
 uv=bm.loops.layers.uv.active;col=bm.loops.layers.float_color.get('Col');mask=bm.loops.layers.float_color.get('TeamMask');deform=bm.verts.layers.deform.verify()
 hand=rig.data.bones['mixamorig:RightHand'];group=obj.vertex_groups.find(hand.name)
 assert group>=0
 def box(center,half,color,tool):
  transform=rig.matrix_world@hand.matrix_local@Matrix.Translation(Vector(center)*1.75)@Matrix.Diagonal(Vector((*[h*1.75 for h in half],1)))
  created=bmesh.ops.create_cube(bm,size=2,matrix=transform)['verts']
  faces={f for v in created for f in v.link_faces}
  for v in created:v[deform][group]=1
  for f in faces:
   for loop in f.loops:
    loop[uv].uv=(-tool,.5);loop[col]=(*linear(color),1);loop[mask]=(0,0,0,1)
 for tool in [1,2]:
  box((0,.025,-.06),(.010,.010,.19),'986536',tool)
  box((.035,.025,.12),(.065,.015,.035) if tool==2 else (.065,.05,.015),'737876',tool)
 bm.to_mesh(obj.data);bm.free();obj.data.update()
spec=[('rest',1,None),('idle',184,clips['idle']),('walk',48,clips['walk']),('run',24,clips['run']),('chop',96,clips['chop']),('carry_wood_walk',24,clips['carry_wood_walk']),('carry_wood_idle',8,clips['carry_wood_idle']),('berry_pick',48,clips['berry_pick']),('carry_berry_walk',24,clips['carry_berry_walk']),('carry_berry_idle',8,clips['carry_berry_idle'])]
spec.append(('mine',24,clips['mine']))
spec.append(('farm',36,clips['farm']))
spec.append(('build',24,clips['build']))
manifest={'version':'berry-v1','source':str(SOURCE.relative_to(ROOT)),'sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'height':1.75,'origin':'feet','forward_gltf':'+Z','animation':'GPU VAT; approved wood plus berry picking and basket carry','vat_space':'Godot local Y-up, +Z forward','albedo':'farmer_albedo.jpg','vertex_contract':{'COLOR_0.rgb':'linear fallback palette','UV0.xy':'albedo UV; negative U attachment ID: 1 hoe, 2 axe, 3 logs, 4 basket, 5 berries','UV2.x':'VAT vertex column normalized','UV2.y':'team mask'},'clips':{},'lods':[]}
manifest.update(version='building-v2',animation='GPU VAT; approved wood/berry plus two-handed mining; shared carry poses')
manifest['animation']='GPU VAT; approved wood/berry/mining plus two-handed hoe farming and grain carry'
manifest['animation']='GPU VAT; approved resource/farm clips plus construction and repair hammer'
manifest['vertex_contract']['UV0.xy']+='; 12 construction hammer'
manifest['vertex_contract']['UV0.xy']+='; 10 farming hoe, 11 grain stalks'
manifest['vertex_contract']['UV0.xy']+='; 7 pickaxe, 8 ore sack, 9 ore chunks'
offset=0
for name,count,a in spec:
 manifest['clips'][name]={'offset':offset,'frames':count,'duration':(a.frame_range[1]-a.frame_range[0])/scene.render.fps if a else 1.}
 offset+=count
frame_count=offset
exported_objects=[]
for level,source in enumerate(sources):
 rig.data.pose_position='REST';bpy.context.view_layer.update()
 obj=source.copy();obj.data=source.data.copy();scene.collection.objects.link(obj);obj.hide_set(False);obj.hide_render=False;obj.name=f'Farmer_Prepared_Runtime_LOD{level}'
 for authored in props:
  prop=authored.copy();prop.data=authored.data.copy();scene.collection.objects.link(prop);prop.hide_set(False);prop.hide_render=False
  prop.data.uv_layers[0].name=obj.data.uv_layers[0].name
  if level>0:
   bpy.ops.object.select_all(action='DESELECT');prop.select_set(True);bpy.context.view_layer.objects.active=prop
   dec=prop.modifiers.new('PropLOD','DECIMATE');dec.ratio=(.8 if level==1 else .6) if 'CarryWood' in authored.name else .65
   if 'MiningV2_Pick' in authored.name:dec.ratio=.85 if level==1 else .7
   if 'MiningV2_OreSack' in authored.name:dec.ratio=.85 if level==1 else .75
   if 'FarmingV1_Hoe' in authored.name:dec.ratio=.85 if level==1 else .7
   if 'FarmingV1_Grain' in authored.name:dec.ratio=.8 if level==1 else .65
   if 'BuildingV2_Hammer' in authored.name:dec.ratio=.85 if level==1 else .7
   bpy.ops.object.modifier_apply(modifier=dec.name)
  bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);prop.select_set(True);bpy.context.view_layer.objects.active=obj
  bpy.ops.object.join()
 if level==0:tools(obj)
 mesh=obj.data;mesh.color_attributes.active_color=mesh.color_attributes['Col'];mesh.color_attributes.render_color_index=list(mesh.color_attributes).index(mesh.color_attributes['Col'])
 uv0=mesh.uv_layers[0];mesh.uv_layers.active_index=0
 assert len(mesh.uv_layers)==1, 'UV0 albedo/attachment must precede UV2 animation IDs'
 uv2=mesh.uv_layers.new(name='AnimationVertex')
 mask=mesh.color_attributes['TeamMask'];width=len(mesh.vertices)
 body_indices={mesh.loops[i].vertex_index for p in mesh.polygons for i in p.loop_indices if uv0.data[i].uv.x>=0}
 for p in mesh.polygons:
  for li in p.loop_indices:
   uv2.data[li].uv=((mesh.loops[li].vertex_index+.5)/width,1-float(mask.data[li].color[0]>.5))
 mesh.color_attributes.remove(mask)
 mesh.materials.clear();mesh.materials.append(runtime_mat)
 positions=[];normals=[];bounds=[]
 for name,count,action in spec:
  rig.data.pose_position='POSE' if action else 'REST'
  if action:
   rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
  for sample in range(count):
   if action:
    # Endpoints are duplicate poses; sample [start,end) for a periodic VAT.
    frame=action.frame_range[0]+(action.frame_range[1]-action.frame_range[0])*sample/count
    scene.frame_set(int(frame),subframe=frame-int(frame))
   bpy.context.view_layer.update()
   ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
   assert len(em.vertices)==width
   ps=[ev.matrix_world@v.co for v in em.vertices]
   lift=max(0.,-min(ps[i].z for i in body_indices))
   for v in em.vertices:
    p=ps[v.index].copy();p.z+=lift;n=(ev.matrix_world.to_3x3()@v.normal).normalized()
    positions.extend((p.x,p.z,-p.y,1.));normals.extend((n.x,n.z,-n.y,1.));bounds.append((p.x,p.z,-p.y))
   ev.to_mesh_clear()
 assert all(math.isfinite(v) and abs(v)<8 for v in positions+normals)
 raw=struct.pack('<'+'e'*(len(positions)+len(normals)),*(positions+normals))
 (BUILD/f'lod{level}.vat.bin').write_bytes(raw)
 rig.data.pose_position='REST';bpy.context.view_layer.update()
 world=obj.matrix_world.copy();obj.parent=None;obj.matrix_world=Matrix.Identity(4)
 for v in mesh.vertices:v.co=world@v.co
 for mod in list(obj.modifiers):obj.modifiers.remove(mod)
 for group in list(obj.vertex_groups):obj.vertex_groups.remove(group)
 mesh.update();mesh.calc_loop_triangles()
 bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
 path=BUILD/f'villager_lod{level}.glb'
 bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_materials='EXPORT',export_animations=False,export_normals=True,export_texcoords=True)
 data=path.read_bytes();size=struct.unpack_from('<I',data,12)[0];g=json.loads(data[20:20+size]);p=g['meshes'][0]['primitives'][0]
 assert len(g['meshes'])==len(g['materials'])==1 and not g.get('skins')
 assert all(k in p['attributes'] for k in ['POSITION','NORMAL','TEXCOORD_0','TEXCOORD_1','COLOR_0'])
 manifest['lods'].append({'level':level,'triangles':len(mesh.loop_triangles),'vertices_authoring':width,'vertices_exported':g['accessors'][p['attributes']['POSITION']]['count'],'bytes':len(data),'vat_width':width,'vat_height':frame_count*2,'normal_offset':frame_count,'vat_bytes':len(raw),'uses_albedo':level==0,'bounds_min':list(map(min,zip(*bounds))),'bounds_max':list(map(max,zip(*bounds)))})
 exported_objects.append(obj)
(BUILD/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
bpy.context.window.scene=previous_scene
for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
bpy.data.scenes.remove(scene)
if load_path!=SOURCE:load_path.unlink(missing_ok=True)
print('PREPARED_V3_BUILD',json.dumps(manifest))




