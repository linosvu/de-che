"""Verify visible palm/shaft contact between keys and preserve approved source data."""
import bpy,json,hashlib,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/building-v2'
def load(version):
 p=ROOT/('model3d/farmer/building-v1/farmer_building_v1.blend' if version=='old' else 'model3d/farmer/building-v2/farmer_building_v2.blend');prefix='BuildingV1_' if version=='old' else 'BuildingV2_'
 with bpy.data.libraries.load(str(p),link=False) as (src,dst):
  dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
  dst.actions=[n for n in src.actions if n.startswith(prefix) and 'before_correction' not in n]
 return dst.scenes[0],{a.name[len(prefix):]:a for a in dst.actions}
def action_hash(a):
 values=[]
 for layer in a.layers:
  for strip in layer.strips:
   for slot in a.slots:
    bag=strip.channelbag(slot)
    if bag:
     for f in bag.fcurves:values.append((f.data_path,f.array_index,[(tuple(k.co),tuple(k.handle_left),tuple(k.handle_right),k.interpolation) for k in f.keyframe_points]))
 return hashlib.sha256(repr(sorted(values)).encode()).hexdigest()
def mesh_hash(scene):
 result=[]
 for o in scene.objects:
  if o.type!='MESH':continue
  coords=b''.join(struct.pack('<fff',*v.co) for v in o.data.vertices)
  polys=repr([tuple(p.vertices) for p in o.data.polygons]).encode()
  result.append(hashlib.sha256(coords+polys).hexdigest())
 return sorted(result)
old,old_actions=load('old');new,new_actions=load('new')
unchanged=[k for k in old_actions if k!='build' and action_hash(old_actions[k])==action_hash(new_actions[k])]
assert len(unchanged)==len(old_actions)-1
assert set(mesh_hash(old)).issubset(set(mesh_hash(new))),'Existing meshes must stay unchanged'
def bend_metrics(scene,actions):
 bpy.context.window.scene=scene;r=next(o for o in scene.objects if o.type=='ARMATURE')
 r.data.pose_position='POSE';r.animation_data.action=actions['build'];r.animation_data.action_slot=actions['build'].slots[0]
 heights=[];angles=[]
 for i in range(96):
  frame=1+24*i/96;scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
  head=r.pose.bones['mixamorig:Head'].head;hip=r.pose.bones['mixamorig:Hips'].head;delta=head-hip
  heights.append(head.z);angles.append(__import__('math').degrees(__import__('math').atan2(-delta.y,delta.z)))
 return {'min_head_height':min(heights),'max_forward_torso_degrees':max(angles)}
bends={'v1':bend_metrics(old,old_actions),'v2':bend_metrics(new,new_actions)}
assert bends['v2']['min_head_height']<bends['v1']['min_head_height']-.15,bends
assert bends['v2']['max_forward_torso_degrees']>bends['v1']['max_forward_torso_degrees']+20,bends
bpy.context.window.scene=new;rig=next(o for o in new.objects if o.type=='ARMATURE')
body=next(o for o in new.objects if o.type=='MESH' and 'LOD0' in o.name)
ids={side:[v.index for v in body.data.vertices if v.co.x*sign>.38 and .83<v.co.z<.96] for side,sign in [('Left',1),('Right',-1)]}
rig.animation_data.action=new_actions['build'];rig.animation_data.action_slot=new_actions['build'].slots[0];rig.data.pose_position='POSE'
errors=[];palm_spans=[]
for i in range(96):
 frame=1+24*i/96;new.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
 ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh()
 palms={side:sum((ev.matrix_world@m.vertices[j].co for j in indices),Vector())/len(indices) for side,indices in ids.items()};ev.to_mesh_clear()
 pick=rig.pose.bones['ConstructionHammer'];origin=pick.head;axis=(pick.matrix.to_3x3()@Vector((0,1,0))).normalized()
 for p in [palms['Right']]:
  length=max(-.06,min(.26,(p-origin).dot(axis)));errors.append((p-origin-axis*length).length)
 palm_spans.append(palms['Left'].x-palms['Right'].x)
report={'samples':96,'max_palm_to_shaft_centerline_metres':max(errors),'min_visible_palm_span_x_metres':min(palm_spans),
 'unchanged_actions':sorted(unchanged),'all_source_mesh_geometry_unchanged':True,'bend_comparison':bends}
assert max(errors)<.025,report
assert min(palm_spans)>.10,report
(OUT/'grip-contact-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print('GRIP_CONTACT_AUDIT',json.dumps(report))


