import bpy,json
from mathutils import Vector,Quaternion
s=bpy.context.scene;r=next(o for o in s.objects if o.type=='ARMATURE')
lods=sorted([o for o in s.objects if o.type=='MESH'],key=lambda o:o.name)
def curves(a):
 return [f for l in a.layers for strip in l.strips for slot in a.slots for bag in [strip.channelbag(slot)] if bag for f in bag.fcurves]
for o in lods[1:]:
 low=min(v.co.z for v in o.data.vertices);high=max(v.co.z for v in o.data.vertices)
 for v in o.data.vertices:v.co.z=(v.co.z-low)*1.75/(high-low)
 o.data.update()
for a in bpy.data.actions:
 if not a.name.startswith('Farmer_v3_'):continue
 fs=curves(a);start,end=map(int,a.frame_range)
 if a.name.endswith('_run'):
  quats={}
  for f in fs:
   if f.data_path.endswith('rotation_quaternion'):quats.setdefault(f.data_path,{})[f.array_index]=f
  first={f:f.evaluate(start) for f in fs}
  tail={f:{fr:f.evaluate(fr) for fr in range(end-6,end+1)} for f in fs}
  for fr in range(end-6,end+1):
   t=(fr-(end-6))/6;t=t*t*(3-2*t)
   values={f:tail[f][fr]*(1-t)+first[f]*t for f in fs}
   for path,group in quats.items():
    if len(group)!=4:continue
    q=Quaternion([tail[group[j]][fr] for j in range(4)]).normalized()
    target=Quaternion([first[group[j]] for j in range(4)]).normalized()
    q=q.slerp(target,t)
    for j in range(4):values[group[j]]=q[j]
   for f,val in values.items():
    k=f.keyframe_points.insert(fr,val);k.interpolation='LINEAR'
 else:
  for f in fs:
   k=f.keyframe_points.insert(end,f.evaluate(start));k.interpolation='LINEAR'
 for f in fs:f.update()
 root=[next(f for f in fs if f.data_path=='pose.bones["mixamorig:Hips"].location' and f.array_index==j) for j in range(3)]
 r.animation_data.action=a;r.animation_data.action_slot=a.slots[0]
 Ri=r.data.bones['mixamorig:Hips'].matrix_local.to_3x3().inverted()
 corrections=[]
 for fr in range(start,end+1):
  s.frame_set(fr);bpy.context.view_layer.update();low=1e9
  for o in lods:
   ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
   low=min(low,min((ev.matrix_world@v.co).z for v in m.vertices));ev.to_mesh_clear()
  delta=Ri@Vector((0,0,max(0,-low)))
  corrections.append([f.evaluate(fr)+delta[j] for j,f in enumerate(root)])
 for j,f in enumerate(root):
  f.keyframe_points.clear()
  for fr,vals in zip(range(start,end+1),corrections):
   k=f.keyframe_points.insert(fr,vals[j],options={'FAST'});k.interpolation='LINEAR'
  f.update()
r.animation_data.action=bpy.data.actions['Farmer_v3_idle'];r.animation_data.action_slot=r.animation_data.action.slots[0];s.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print('Refined loops, LOD heights and ground contact.')
