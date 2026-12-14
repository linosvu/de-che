"""Correct only walk's left forearm retarget; preserve rig/weights and other clips."""
import bpy,json,math
from pathlib import Path
from mathutils import Matrix,Vector
s=bpy.context.scene;r=bpy.data.objects['Farmer_v3_Rig'];o=bpy.data.objects['Farmer_v3_LOD0']
a=bpy.data.actions['Farmer_v3_walk']
assert not a.get('left_forearm_retarget_fixed'), 'Already corrected'
r.animation_data.action=a;r.animation_data.action_slot=a.slots[0]
start,end=map(int,a.frame_range);period=end-start
left=r.pose.bones['mixamorig:LeftForeArm'];right=r.pose.bones['mixamorig:RightForeArm']
mirror=Matrix.Diagonal(Vector((-1,1,1,1)))
def sample(fr):
 s.frame_set(int(fr),subframe=fr-int(fr));bpy.context.view_layer.update()
def fcurves(action):
 return [f for layer in action.layers for strip in layer.strips for slot in action.slots for bag in [strip.channelbag(slot)] if bag for f in bag.fcurves]
def arm_bends():
 groups={}
 for side,sign in [('Left',1),('Right',-1)]:
  groups[side]={key:[v.index for v in o.data.vertices if v.co.x*sign>.28 and lo<v.co.z<hi] for key,lo,hi in [('elbow',1.,1.10),('wrist',.86,.94)]}
 values={side:[] for side in groups}
 for fr in range(start,end):
  sample(fr);ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
  for side,regions in groups.items():
   E,W=[sum((m.vertices[i].co for i in regions[key]),Vector())/len(regions[key]) for key in ['elbow','wrist']]
   S=r.pose.bones['mixamorig:'+side+'Arm'].head
   u=E-S;v=W-E
   # Positive means forearm bends backward relative to upper arm in the sagittal plane.
   angle=math.degrees(math.atan2(u.y*v.z-u.z*v.y,u.y*v.y+u.z*v.z))
   values[side].append(angle)
  ev.to_mesh_clear()
 return {k:{'min':min(v),'max':max(v)} for k,v in values.items()}
before=arm_bends()
# This source walk has two stride cycles in 56 intervals. The opposite arm is
# one half-stride (14 frames) out of phase, not half the complete Action.
targets={}
for fr in range(start,end+1):
 other=start+((fr-start+period/4)%period)
 sample(other)
 skin=right.matrix@right.bone.matrix_local.inverted()
 desired=mirror@skin@mirror@left.bone.matrix_local
 sample(fr)
 desired.translation=left.matrix.translation
 basis=left.bone.convert_local_to_pose(desired,left.bone.matrix_local,parent_matrix=left.parent.matrix,parent_matrix_local=left.parent.bone.matrix_local,invert=True)
 targets[fr]=basis.to_quaternion().normalized()
path='pose.bones["mixamorig:LeftForeArm"].rotation_quaternion'
fs=[next(f for f in fcurves(a) if f.data_path==path and f.array_index==j) for j in range(4)]
previous=None
for fr,q in targets.items():
 if previous is not None and previous.dot(q)<0:q.negate()
 previous=q.copy()
 for j,f in enumerate(fs):
  key=f.keyframe_points.insert(fr,q[j]);key.interpolation='LINEAR'
for f in fs:f.update()
a['left_forearm_retarget_fixed']=True
after=arm_bends()
assert after['Left']['max']<1.0, after
assert abs(targets[start].dot(targets[end]))>.99999, 'Walk loop rotation must close'
sample(8)
report={'changed_action':a.name,'changed_bone':left.name,'phase_shift_frames':period/4,'mesh_elbow_sagittal_degrees_before':before,'mesh_elbow_sagittal_degrees_after':after}
out=Path(r'D:\APP\GAME1\docs\art\farmer-walkfix');out.mkdir(exist_ok=True)
(out/'correction.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
