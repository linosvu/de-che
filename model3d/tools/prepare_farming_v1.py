"""Add farming hoe poses and grain to the approved Mining V2 source."""
import bpy,math,json,ast
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/farming-v1'
SOURCE=ROOT/'model3d/farmer/mining-v2/farmer_mining_v2.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('MiningV2_') and 'before_correction' not in n]
scene=dst.scenes[0];bpy.context.window.scene=scene;rig=next(o for o in scene.objects if o.type=='ARMATURE')
actions={a.name[len('MiningV2_'):]:a for a in dst.actions}
for k,a in actions.items():a.name='FarmingV1_'+k;a.use_fake_user=True
# Use the corrected two-hand IK and evaluate real fist centers before binding tools.
tree=ast.parse((ROOT/'model3d/tools/prepare_mining_v1.py').read_text(encoding='utf-8'))
for node in tree.body:
 if isinstance(node,ast.FunctionDef) and node.name in ['sample','orient','arm','linear','prop']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<mining-helpers>','exec'),globals())
body=next(o for o in scene.objects if o.type=='MESH' and 'LOD0' in o.name)
ids={side:[v.index for v in body.data.vertices if v.co.x*sign>.38 and .83<v.co.z<.96] for side,sign in [('Left',1),('Right',-1)]}
def palms():
 ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
 result={side:sum((ev.matrix_world@m.vertices[i].co for i in indices),Vector())/len(indices) for side,indices in ids.items()};ev.to_mesh_clear();return result
def stroke(t):
 keys=[(0,(.14,-.28,1.08),(-.08,-.48,1.25),10),(.20,(.14,-.30,1.11),(-.08,-.52,1.27),7),(.42,(.14,-.32,1.08),(-.08,-.62,.76),30),(.68,(.14,-.23,1.05),(-.08,-.45,.82),26),(.82,(.14,-.26,1.05),(-.08,-.46,1.15),18),(1,(.14,-.28,1.08),(-.08,-.48,1.25),10)]
 for (a,p,q,l),(b,r,s,end) in zip(keys,keys[1:]):
  if a<=t<=b:
   u=(t-a)/(b-a);u=u*u*(3-2*u)
   return Vector(p).lerp(Vector(r),u),Vector(q).lerp(Vector(s),u),l+(end-l)*u
poses=[]
for i in range(33):
 sample(actions['idle'],1);lower,upper,lean=stroke((i%32)/32)
 spine=rig.pose.bones['mixamorig:Spine'];m=spine.matrix.copy()
 spine.matrix=Matrix.Translation(m.translation)@Matrix.Rotation(math.radians(lean),4,'X')@m.to_3x3().to_4x4();bpy.context.view_layer.update()
 chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
 arm('Left',skin@lower);arm('Right',skin@upper)
 grip=palms();direction=(grip['Right']-grip['Left']).normalized()
 tool=rig.pose.bones['MiningPick'];tool.matrix=Matrix.Translation(grip['Left'])@direction.to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
a=bpy.data.actions.new('FarmingV1_farm');a.use_fake_user=True;rig.animation_data.action=a;previous={}
for i,pose in enumerate(poses):
 for b in rig.pose.bones:
  b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
  if b.name in previous and previous[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
  previous[b.name]=b.rotation_quaternion.copy()
  for channel in ['location','rotation_quaternion','scale']:b.keyframe_insert(channel,frame=1+i*36/32,group=b.name)
for layer in a.layers:
 for strip in layer.strips:
  for slot in a.slots:
   bag=strip.channelbag(slot)
   if bag:
    for f in bag.fcurves:
     for k in f.keyframe_points:k.interpolation='LINEAR'
actions['farm']=a;rig.data.pose_position='REST';bpy.context.view_layer.update()
# Long hoe: simple handle and a flat blade perpendicular to the shaft.
verts=[];faces=[];colors=[]
def box(center,half,color):
 base=len(verts)
 for y in [-1,1]:
  for x,z in [(-1,-1),(1,-1),(1,1),(-1,1)]:verts.append((center[0]+x*half[0],center[1]+y*half[1],center[2]+z*half[2]))
 for f in [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:faces.append(tuple(base+i for i in f));colors.append(color)
box((0,.39,0),(.018,.45,.018),'99683B');box((0,.79,-.09),(.13,.021,.12),'808C91')
bind=rig.data.bones['MiningPick'].matrix_local
prop('FarmingV1_Hoe_Source',[tuple(bind@Vector(v)) for v in verts],faces,colors,[10]*len(faces),'MiningPick')
# Three low-poly grain stalks above the shared sack. Ore geometry stays hidden.
verts=[];faces=[];colors=[]
for x,y,z in [(-.075,-.40,1.28),(0,-.43,1.35),(.075,-.38,1.30)]:
 box((x,y,(1.04+z)/2),(.009,.009,(z-1.04)/2),'B99546')
 base=len(verts);r=.04;verts.extend([(x+r,y,z),(x,y+.027,z),(x-r,y,z),(x,y-.027,z),(x,y,z+.07),(x,y,z-.07)])
 for i in range(4):faces.extend([(base+i,base+(i+1)%4,base+4),(base+(i+1)%4,base+i,base+5)]);colors.extend(['E6C56B','C3A04D'])
prop('FarmingV1_Grain_Source',verts,faces,colors,[11]*len(faces),'BerryBasket')
for obj in scene.objects:
 if obj.type=='MESH' and 'LOD' not in obj.name:obj.hide_set(not obj.name.startswith('FarmingV1_Hoe'));obj.hide_render=not obj.name.startswith('FarmingV1_Hoe')
scene.name='Farmer_v3_Prepared_FarmingV1';scene.frame_start=1;scene.frame_end=37;scene.render.fps=24;sample(a,16)
report={'farm':{'duration':1.5,'key_poses':32,'loop_closed':max(abs(poses[0][n][r][c]-poses[-1][n][r][c]) for n in poses[0] for r in range(4) for c in range(4))<.0001},'grip':'evaluated closed-hand mesh centers; left support, right guide','carry':'reuse approved carry pose and sack; distinct grain attachment'}
bpy.data.libraries.write(str(OUT/'farmer_farming_v1.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'authoring-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print('FARMING_V1_SOURCE',json.dumps(report))
