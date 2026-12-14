"""Retime the source skeletal chop, preserving geometry/rest bones/other clips."""
import bpy,json,math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'model3d/farmer/farmer_v3_prepared.blend'
OUT=ROOT/'model3d/farmer/farmer_v3_chop5s.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=['Farmer_v3_Prepared']
 dst.actions=['Farmer_v3_'+k for k in ['idle','walk','run','chop']]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
old=next(a for a in dst.actions if a.name.startswith('Farmer_v3_chop'))
new=old.copy();new.name='Farmer_v3_chop_5s';new.use_fake_user=True
def curves(a):
 return [f for layer in a.layers for strip in layer.strips for slot in a.slots for bag in [strip.channelbag(slot)] if bag for f in bag.fcurves]
# At 24fps: approach/ready .5s, lift 1.5s, swing 1.3s, recovery1.1s, settle .6s.
mapping=[(1,1),(13,29),(49,45),(80.2,57),(106.6,81),(121,159)]
def source_frame(frame):
 for (t0,s0),(t1,s1) in zip(mapping,mapping[1:]):
  if frame<=t1:return s0+(s1-s0)*(frame-t0)/(t1-t0)
 return 159
for original,target in zip(curves(old),curves(new)):
 samples=[original.evaluate(source_frame(f)) for f in range(1,122)]
 target.keyframe_points.clear()
 for f,value in enumerate(samples,1):
  key=target.keyframe_points.insert(f,value,options={'FAST'});key.interpolation='LINEAR'
 target.update()
rig.animation_data.action=new;rig.animation_data.action_slot=new.slots[0]
rig.data.pose_position='POSE';scene.frame_start=1;scene.frame_end=121;scene.render.fps=24;scene.frame_set(1)
keep=[a for a in dst.actions if a!=old]+[new]
# Save canonical clip names in the library, without changing any existing loaded action.
for action in keep:
 key='chop' if action==new else next(k for k in ['idle','walk','run'] if ('_'+k) in action.name)
 action.name='Chop5s_'+key
scene['chop_timing']=json.dumps({'seconds':5,'fps':24,'mapping':mapping,'source':str(SOURCE),'rest_rig_unchanged':True})
bpy.data.libraries.write(str(OUT),{scene,*keep},fake_user=True)
print('CHOP_RETIMED',str(OUT),list(new.frame_range),len(curves(new)))
