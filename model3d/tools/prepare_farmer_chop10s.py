"""Promote the approved Blender preview to a ten-game-second source action."""
import bpy,json,shutil
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'model3d/farmer/farmer_v3_chop5s_2hits_preview.blend'
OUT=ROOT/'model3d/farmer/farmer_v3_chop10s.blend'
load_source=SOURCE
if Path(bpy.data.filepath).resolve()==SOURCE.resolve():
 load_source=ROOT/'model3d/farmer/chop10s-preview-snapshot.blend'
 shutil.copy2(SOURCE,load_source)
with bpy.data.libraries.load(str(load_source),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=['Chop5s_chop_2hits_PREVIEW','Chop5s_idle','Chop5s_walk','Chop5s_run']
assert all(dst.actions)
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
actions={k:next(a for a in dst.actions if ('_'+k) in a.name) for k in ['idle','walk','run','chop']}
chop=actions['chop']
for layer in chop.layers:
 for strip in layer.strips:
  for slot in chop.slots:
   bag=strip.channelbag(slot)
   if not bag:continue
   for curve in bag.fcurves:
    for point in curve.keyframe_points:
     for co in [point.co,point.handle_left,point.handle_right]:co.x=1+(co.x-1)*2
    curve.update()
for name,action in actions.items():action.name='Chop10s_'+name;action.use_fake_user=True
rig.animation_data.action=chop;rig.animation_data.action_slot=chop.slots[0]
rig.data.pose_position='POSE';scene.render.fps=24;scene.render.fps_base=1
scene.frame_start=1;scene.frame_end=241;scene.use_preview_range=True
scene.frame_preview_start=1;scene.frame_preview_end=240
for marker in scene.timeline_markers:marker.frame=1+(marker.frame-1)*2
scene['chop_preview']=json.dumps({'cycle_seconds':10,'source':str(SOURCE),'action':chop.name,'status':'approved for runtime'})
scene.frame_set(1)
assert abs((chop.frame_range[1]-chop.frame_range[0])/24-10)<1e-6
bpy.data.libraries.write(str(OUT),{scene,*actions.values()},fake_user=True)
print('CHOP10_SOURCE',str(OUT),'frames',list(chop.frame_range),'seconds',10)
