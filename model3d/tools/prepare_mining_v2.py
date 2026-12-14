"""Correct mine's crossed grip only. Preserve approved meshes and all other clips."""
import bpy,math,json,ast
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/mining-v2'
SOURCE=ROOT/'model3d/farmer/mining-v1/farmer_mining_v1.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('MiningV1_')]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
for obj in scene.objects:
 if obj.name.startswith('MiningV1_'):obj.name=obj.name.replace('MiningV1_','MiningV2_',1)
actions={a.name[len('MiningV1_'):]:a for a in dst.actions}
for k,a in actions.items():a.name='MiningV2_'+k;a.use_fake_user=True
# Reuse the original source sampling/IK helpers, not its scene/file mutations.
tree=ast.parse((ROOT/'model3d/tools/prepare_mining_v1.py').read_text(encoding='utf-8'))
for node in tree.body:
 if isinstance(node,ast.FunctionDef) and node.name in ['sample','orient','arm','strike']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<mining-v1-helpers>','exec'),globals())
body=next(o for o in scene.objects if o.type=='MESH' and 'LOD0' in o.name)
# The source left fist is weighted mostly to the forearm. A wrist bone is not
# its visible grip center. Sample the actual closed-hand mesh for this action.
palm_indices={side:[v.index for v in body.data.vertices if v.co.x*sign>.38 and .83<v.co.z<.96]
 for side,sign in [('Left',1),('Right',-1)]}
assert all(len(ids)>=6 for ids in palm_indices.values())
def palm_centers():
 ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=ev.to_mesh()
 centers={side:sum((ev.matrix_world@mesh.vertices[i].co for i in ids),Vector())/len(ids) for side,ids in palm_indices.items()}
 ev.to_mesh_clear();return centers
def segment_distance(a,b,c,d):
 # Dense geometric measurement for the two short forearm centerlines.
 u=b-a;v=d-c;w=a-c;aa=u.dot(u);bb=u.dot(v);cc=v.dot(v);dd=u.dot(w);ee=v.dot(w)
 den=aa*cc-bb*bb
 s=max(0,min(1,(bb*ee-cc*dd)/den)) if den>1e-10 else 0
 t=max(0,min(1,(bb*s+ee)/max(cc,1e-10)))
 s=max(0,min(1,(bb*t-dd)/max(aa,1e-10)))
 return (a+u*s-c-v*t).length
def metrics():
 l=rig.pose.bones['mixamorig:LeftForeArm'];r=rig.pose.bones['mixamorig:RightForeArm']
 lh=rig.pose.bones['mixamorig:LeftHand'].head;rh=rig.pose.bones['mixamorig:RightHand'].head
 return {'hand_span_x':lh.x-rh.x,'elbow_span_x':l.head.x-r.head.x,'forearm_clearance':segment_distance(l.head,lh,r.head,rh),'grip_spacing':(lh-rh).length}
before=[]
for i in range(96):sample(actions['mine'],1+24*i/96);before.append(metrics())
poses=[];corrected=[]
for i in range(33):
 sample(actions['idle'],1)
 lower,upper,lean=strike((i%32)/32)
 spine=rig.pose.bones['mixamorig:Spine'];m=spine.matrix.copy()
 spine.matrix=Matrix.Translation(m.translation)@Matrix.Rotation(math.radians(lean),4,'X')@m.to_3x3().to_4x4();bpy.context.view_layer.update()
 chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
 # Left = positive X = support hand at the lower handle. Right = negative X
 # = guiding hand nearer the head. V1 assigned these spatial targets in reverse.
 arm('Left',skin@lower);arm('Right',skin@upper)
 palms=palm_centers();support=palms['Left'];guide=palms['Right']
 direction=(guide-support).normalized()
 pick=rig.pose.bones['MiningPick'];pick.matrix=Matrix.Translation(support)@direction.to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 corrected.append(metrics());poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
action=bpy.data.actions.new('MiningV2_mine_corrected');action.use_fake_user=True;rig.animation_data.action=action;previous={}
for i,pose in enumerate(poses):
 for b in rig.pose.bones:
  b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
  if b.name in previous and previous[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
  previous[b.name]=b.rotation_quaternion.copy()
  for prop in ['location','rotation_quaternion','scale']:b.keyframe_insert(prop,frame=1+i*24/32,group=b.name)
for layer in action.layers:
 for strip in layer.strips:
  for slot in action.slots:
   bag=strip.channelbag(slot)
   if bag:
    for curve in bag.fcurves:
     for key in curve.keyframe_points:key.interpolation='LINEAR'
old=actions['mine'];old.name='MiningV2_mine_before_correction';old.use_fake_user=False
action.name='MiningV2_mine';actions['mine']=action
after=[]
for i in range(96):sample(action,1+24*i/96);after.append(metrics())
def summary(values):return {name:{'min':min(v[name] for v in values),'max':max(v[name] for v in values)} for name in values[0]}
report={'version':'mining-v2','before':summary(before),'after':summary(after),'sampled_frames':96,'key_poses':32,'grip_anchor':'evaluated closed-hand mesh centers, not wrist heads',
 'unchanged':'all geometry, non-mining actions, mining timing and economy','reference':'https://www.fs.usda.gov/t-d/pubs/pdfpubs/pdf05232810/pdf05232810dpi300.pdf'}
assert report['after']['hand_span_x']['min']>.025, report
assert report['after']['elbow_span_x']['min']>.1, report
assert report['after']['forearm_clearance']['min']>.065, report
assert max(abs(poses[0][n][r][c]-poses[-1][n][r][c]) for n in poses[0] for r in range(4) for c in range(4))<.0001
scene.name='Farmer_v3_Prepared_MiningV2';scene.frame_start=1;scene.frame_end=25;scene.render.fps=24
sample(action,12)
bpy.data.libraries.write(str(OUT/'farmer_mining_v2.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'grip-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('MINING_V2_GRIP',json.dumps(report))
