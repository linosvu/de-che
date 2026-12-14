"""Construction/repair hammer loop added to approved Farming V1, separately saved."""
import bpy,math,json,ast
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/building-v2'
SOURCE=ROOT/'model3d/farmer/farming-v1/farmer_farming_v1.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('FarmingV1_')]
scene=dst.scenes[0];bpy.context.window.scene=scene;rig=next(o for o in scene.objects if o.type=='ARMATURE')
actions={a.name[len('FarmingV1_'):]:a for a in dst.actions}
for k,a in actions.items():a.name='BuildingV2_'+k;a.use_fake_user=True
tree=ast.parse((ROOT/'model3d/tools/prepare_mining_v1.py').read_text(encoding='utf-8'))
for node in tree.body:
 if isinstance(node,ast.FunctionDef) and node.name in ['sample','orient','arm','linear','prop']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<approved-helpers>','exec'),globals())
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
b=rig.data.edit_bones.new('ConstructionHammer');b.head=(-.24,-.35,1.08);b.tail=(-.24,-.35,1.18);b.parent=rig.data.edit_bones['mixamorig:Spine2']
bpy.ops.object.mode_set(mode='OBJECT')
body=next(o for o in scene.objects if o.type=='MESH' and 'LOD0' in o.name)
indices=[v.index for v in body.data.vertices if v.co.x<-.38 and .83<v.co.z<.96]
def palm():
 ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
 result=sum((ev.matrix_world@m.vertices[i].co for i in indices),Vector())/len(indices);ev.to_mesh_clear();return result
def strike(t):
 keys=[(0,(-.24,-.34,1.20),(-.06,-.35,.94),24),(.25,(-.24,-.30,1.34),(-.04,-.22,.98),18),(.46,(-.22,-.55,1.00),(-.04,-.97,-.20),50),(.56,(-.22,-.55,1.00),(-.04,-.97,-.20),50),(.80,(-.24,-.39,1.14),(-.06,-.65,.76),32),(1,(-.24,-.34,1.20),(-.06,-.35,.94),24)]
 for (a,p,d,lean),(b,q,e,end) in zip(keys,keys[1:]):
  if a<=t<=b:
   u=(t-a)/(b-a);u=u*u*(3-2*u)
   return Vector(p).lerp(Vector(q),u),Vector(d).lerp(Vector(e),u).normalized(),lean+(end-lean)*u
poses=[]
for i in range(33):
 sample(actions['idle'],1);target,direction,lean=strike((i%32)/32)
 spine=rig.pose.bones['mixamorig:Spine'];m=spine.matrix.copy()
 spine.matrix=Matrix.Translation(m.translation)@Matrix.Rotation(math.radians(lean),4,'X')@m.to_3x3().to_4x4();bpy.context.view_layer.update()
 chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
 arm('Right',skin@target)
 # Free hand stays by the work, on its own side, clear of the hammer arc.
 arm('Left',skin@Vector((.24,-.34,1.02)))
 tool=rig.pose.bones['ConstructionHammer'];world_direction=(skin.to_3x3()@direction).normalized()
 tool.matrix=Matrix.Translation(palm())@world_direction.to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
a=bpy.data.actions.new('BuildingV2_build');a.use_fake_user=True;rig.animation_data.action=a;prev={}
for i,pose in enumerate(poses):
 for b in rig.pose.bones:
  b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
  if b.name in prev and prev[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
  prev[b.name]=b.rotation_quaternion.copy()
  for channel in ['location','rotation_quaternion','scale']:b.keyframe_insert(channel,frame=1+i*24/32,group=b.name)
for layer in a.layers:
 for strip in layer.strips:
  for slot in a.slots:
   bag=strip.channelbag(slot)
   if bag:
    for f in bag.fcurves:
     for k in f.keyframe_points:k.interpolation='LINEAR'
actions['build']=a;rig.data.pose_position='REST';bpy.context.view_layer.update()
verts=[];faces=[];colors=[]
def box(center,half,color):
 base=len(verts)
 for y in [-1,1]:
  for x,z in [(-1,-1),(1,-1),(1,1),(-1,1)]:verts.append((center[0]+x*half[0],center[1]+y*half[1],center[2]+z*half[2]))
 for f in [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:faces.append(tuple(base+i for i in f));colors.append(color)
box((0,.10,0),(.022,.16,.022),'996437');box((0,.26,0),(.105,.045,.045),'78868D')
bind=rig.data.bones['ConstructionHammer'].matrix_local
prop('BuildingV2_Hammer_Source',[tuple(bind@Vector(v)) for v in verts],faces,colors,[12]*len(faces),'ConstructionHammer')
for o in scene.objects:
 if o.type=='MESH' and 'LOD' not in o.name:o.hide_set(not o.name.startswith('BuildingV2_Hammer'));o.hide_render=not o.name.startswith('BuildingV2_Hammer')
scene.name='Farmer_v3_Prepared_BuildingV1';scene.frame_start=1;scene.frame_end=25;scene.render.fps=24;sample(a,12)
report={'build':{'duration':1,'key_poses':32,'loop_closed':max(abs(poses[0][n][r][c]-poses[-1][n][r][c]) for n in poses[0] for r in range(4) for c in range(4))<.0001,'added_spine_lean_degrees':[18,50],'previous_added_spine_lean_degrees':[5,17]},'tool':'right-hand hammer attached to evaluated closed-fist center; free left hand clear of arc','shared_with':'repair','unchanged':'all resource clips and original meshes'}
bpy.data.libraries.write(str(OUT/'farmer_building_v2.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'authoring-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print('BUILDING_V2_SOURCE',json.dumps(report))

