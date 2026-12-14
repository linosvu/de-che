import bpy,json,bmesh
from pathlib import Path
from mathutils import Vector
OUT=Path(r'D:\APP\GAME1\docs\art\farmer-v3-prepared')
s=bpy.context.scene;r=next(o for o in s.objects if o.type=='ARMATURE');lods=sorted([o for o in s.objects if o.type=='MESH'],key=lambda o:o.name)
result={'lods':{},'clips':{}}
for o in lods:
 bm=bmesh.new();bm.from_mesh(o.data)
 result['lods'][o.name]={'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'non_manifold':sum(not e.is_manifold for e in bm.edges),'unweighted':sum(not v.groups for v in o.data.vertices),'height':max(v.co.z for v in o.data.vertices)-min(v.co.z for v in o.data.vertices)}
 bm.free()
for a in sorted(bpy.data.actions,key=lambda a:a.name):
 if not a.name.startswith('Farmer_v3_'):continue
 r.animation_data.action=a;r.animation_data.action_slot=a.slots[0]
 start,end=map(int,a.frame_range);mins=[];roots=[];ends=[]
 for frame in range(start,end+1):
  s.frame_set(frame);bpy.context.view_layer.update();roots.append(list(r.pose.bones['mixamorig:Hips'].head))
  for o in lods:
   ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=ev.to_mesh();ps=[ev.matrix_world@v.co for v in m.vertices]
   assert all(all(abs(c)<20 for c in p) for p in ps)
   mins.append(min(v.z for v in ps))
   if o==lods[0] and frame in (start,end):ends.append(ps)
   ev.to_mesh_clear()
 result['clips'][a.name]={'frames_checked':end-start+1,'min_z_all_lods':min(mins),'hips_horizontal_range':[max(p[j] for p in roots)-min(p[j] for p in roots) for j in (0,1)],'loop_max_vertex_delta':max((x-y).length for x,y in zip(*ends))}
(OUT/'validation.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('VALIDATION',json.dumps(result))

# Real Blender renders of evaluated meshes; review staging is discarded afterward.
qa=bpy.data.scenes.new('Farmer_Review_Only');qa.render.engine=s.render.engine
qa.render.resolution_percentage=100;qa.render.resolution_y=500
qa.render.image_settings.file_format='PNG'
qa.world=bpy.data.worlds.new('Review_World');qa.world.use_nodes=True
bg=next(n for n in qa.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.13,.15,.19,1);bg.inputs[1].default_value=.5
def link(data,name,pos):
 o=bpy.data.objects.new(name,data);qa.collection.objects.link(o);o.location=pos;return o
cam=link(bpy.data.cameras.new('Review_Camera'),'Review_Camera',(3,-12,5))
cam.rotation_euler=(Vector((3,0,.85))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=8.4;qa.camera=cam
for pos,power,size in [((1,-4,6),1300,6),((6,2,5),1000,5)]:
 d=bpy.data.lights.new('Review_Area','AREA');d.energy=power;d.shape='DISK';d.size=size
 o=link(d,'Review_Area',pos);o.rotation_euler=(Vector((3,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
floor=bpy.data.meshes.new('Review_Floor');floor.from_pydata([(-15,-15,-.015),(15,-15,-.015),(15,15,-.015),(-15,15,-.015)],[],[(0,1,2,3)])
link(floor,'Review_Floor',(0,0,0))
fm=bpy.data.materials.new('Review_Floor');fm.diffuse_color=(.14,.17,.21,1);floor.materials.append(fm)
def snapshot(name,frame,lod,index):
 bpy.context.window.scene=s
 a=bpy.data.actions['Farmer_v3_'+name];r.animation_data.action=a;r.animation_data.action_slot=a.slots[0];s.frame_set(frame);bpy.context.view_layer.update()
 source=lods[lod];hidden=source.hide_get();source.hide_set(False);bpy.context.view_layer.update()
 ev=source.evaluated_get(bpy.context.evaluated_depsgraph_get());m=bpy.data.meshes.new_from_object(ev,preserve_all_data_layers=True,depsgraph=bpy.context.evaluated_depsgraph_get())
 o=link(m,'Review_'+name,(index*2,0,0));source.hide_set(hidden)
 return o
items=[snapshot(name,fr,0,i) for i,(name,fr) in enumerate([('idle',100),('walk',15),('run',9),('chop',40)])]
bpy.context.window.scene=qa;qa.render.resolution_x=1400;qa.render.filepath=str(OUT/'animations.png');bpy.ops.render.render(write_still=True)
for o in items:bpy.data.objects.remove(o,do_unlink=True)
items=[snapshot('idle',1,i,i) for i in range(3)]
cam.location.x=2;cam.rotation_euler=(Vector((2,0,.85))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=6.4
bpy.context.window.scene=qa;qa.render.resolution_x=1100;qa.render.filepath=str(OUT/'lods.png');bpy.ops.render.render(write_still=True)
bpy.context.window.scene=s
for o in list(qa.objects):bpy.data.objects.remove(o,do_unlink=True)
bpy.data.scenes.remove(qa)
r.animation_data.action=bpy.data.actions['Farmer_v3_idle'];r.animation_data.action_slot=r.animation_data.action.slots[0];s.frame_set(1)
for o in lods:o.hide_set(o!=lods[0]);o.hide_render=o!=lods[0]
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
print('RENDERS',str(OUT/'animations.png'),str(OUT/'lods.png'))
