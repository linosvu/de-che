import bpy, math
from mathutils import Vector, Matrix
from pathlib import Path
out=Path(__file__).parent
root=out.parent
bpy.ops.wm.open_mainfile(filepath=str(root/'farmer/building-v2/farmer_building_v2.blend'))
scene=next(s for s in bpy.data.scenes if s.name=='Farmer_v3_Prepared_BuildingV1')
bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
body=next(o for o in scene.objects if 'LOD0' in o.name and o.type=='MESH')
action=bpy.data.actions['BuildingV2_idle']
rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
scene.frame_set(1)
rig.data.pose_position='POSE'
for o in scene.objects:
 if o.type=='MESH':
  o.hide_set(o!=body);o.hide_render=o!=body
bpy.context.view_layer.update()
# Pose only the preview frame, leaving the original idle action intact.
for name,direction in [('RightArm',(-.65,.05,.55)),('RightForeArm',(-.1,-.5,.85)),('LeftArm',(.65,-.15,-.7)),('LeftForeArm',(-.18,-.95,-.08))]:
 b=rig.pose.bones['mixamorig:'+name]
 q=(b.tail-b.head).normalized().rotation_difference(Vector(direction).normalized())
 m=(q.to_matrix().to_4x4()@b.matrix);m.translation=b.head
 b.matrix=m
 bpy.context.view_layer.update()
pose={b.name:b.matrix_basis.copy() for b in rig.pose.bones}
rig.animation_data_clear()
for b in rig.pose.bones:
 b.matrix_basis=pose[b.name]
 b.rotation_mode='QUATERNION'
 b.keyframe_insert(data_path='rotation_quaternion',frame=1)
 b.keyframe_insert(data_path='location',frame=1)
 b.keyframe_insert(data_path='scale',frame=1)
rig.animation_data.action.name='Farmer | armed preview'
bpy.context.view_layer.update()
coords=[body.matrix_world@v.co for v in body.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices]
lo=min(v.z for v in coords);hi=max(v.z for v in coords);h=hi-lo
gear=bpy.data.collections.new('Equipment | sword and shield');scene.collection.children.link(gear)
def material(n,c,metal=0):
 m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*c,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=.43
 return m
steel=material('Steel | blue grey',(.25,.38,.53),.54)
edge=material('Steel | cutting bevel',(.45,.59,.73),.56)
bronze=material('Bronze | fittings',(.46,.25,.089),.48)
leather=material('Leather | grip',(.074,.029,.019))
red=material('Crimson | shield',(.40,.027,.028),.13)
def mesh(n,v,f,mats,indices=None):
 d=bpy.data.meshes.new(n);d.from_pydata(v,[],f);d.update()
 o=bpy.data.objects.new(n,d);gear.objects.link(o)
 for m in mats:d.materials.append(m)
 if indices:
  for p,i in zip(d.polygons,indices):p.material_index=i
 return o
def box(n,c,s,m):
 v=[tuple(c[k]+p[k]*s[k]/2 for k in range(3)) for p in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
 return mesh(n,v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],[m])
# Sword local Z points along blade; origin is centre of the grip.
v=[]
for z,w,t in [(.075,.028,.009),(.31,.041,.009),(.42,.031,.007)]:
 v.extend([(-w,0,z),(0,-t,z),(w,0,z),(0,t,z)])
v.append((0,0,.56))
f=[(3,2,1,0)]+[(j*4+i,j*4+(i+1)%4,(j+1)*4+(i+1)%4,(j+1)*4+i) for j in range(2) for i in range(4)]+[(8+i,8+(i+1)%4,12) for i in range(4)]
sword=[mesh('Sword | blade',v,f,[steel,edge],[0]+[0,1,0,1]*3),
 box('Sword | guard',(0,0,.070),(.126,.041,.027),bronze),
 box('Sword | grip',(0,0,0),(.034,.034,.125),leather),
 box('Sword | pommel',(0,0,-.070),(.049,.043,.030),bronze)]
# Shield front is -Y. Raised center keeps the silhouette readable at RTS distance.
outline=[(-.16,.15),(-.093,.195),(.093,.195),(.16,.15),(.145,-.055),(.084,-.148),(0,-.209),(-.084,-.148),(-.145,-.055)]
n=len(outline)
v=[(x,y,z) for scale,y in [(1,0),(1,-.032),(.88,-.040)] for a,b in outline for x,z in [(a*scale,b*scale)]]
v.append((0,-.067,0))
f=[tuple(reversed(range(n)))]+[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(2) for i in range(n)]+[(2*n+i,2*n+(i+1)%n,3*n) for i in range(n)]
shield=[mesh('Shield | crimson face and bronze rim',v,f,[red,bronze,leather],[2]+[1]*(2*n)+[0]*n),
 box('Shield | rear handle',(0,.022,0),(.031,.037,.135),leather)]
v=[(.05*math.cos(i*math.tau/6),-.068,.05*math.sin(i*math.tau/6)) for i in range(6)]+[(0,-.104,0)]
shield.append(mesh('Shield | hexagonal boss',v,[(i,(i+1)%6,6) for i in range(6)],[bronze]))
import bmesh
for o in sword+shield:
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
for o in bpy.context.selected_objects:o.select_set(False)
# Export standalone pieces side by side, before parenting to the source rig.
for o in sword+shield:o.select_set(True)
for o in shield:o.location.x=.30
def attach(objects,bone,world):
 a=bpy.data.objects.new(bone.split(':')[-1]+' | gear socket',None);gear.objects.link(a)
 a.parent=rig;a.parent_type='BONE';a.parent_bone=bone;a.empty_display_size=h*.02
 bpy.context.view_layer.update();a.matrix_world=world
 for o in objects:o.parent=a;o.matrix_basis=Matrix.Identity(4)
def grip(name):
 b=rig.pose.bones[name]
 return rig.matrix_world@(b.head.lerp(b.tail,.32))
R='mixamorig:RightHand';L='mixamorig:LeftHand'
s=Matrix.Diagonal((h,h,h,1))
p=grip(R);rot=Vector((0,0,1)).rotation_difference(Vector((-.20,-.17,1)).normalized()).to_matrix().to_4x4()
attach(sword,R,Matrix.Translation(p)@rot@s)
p=grip(L)+Vector((0,-.05*h,0))
attach(shield,L,Matrix.Translation(p)@Matrix.Rotation(math.radians(-22),4,'Z')@s)
# Fit the previous helmet in head rest space so it follows all head motion.
head_name='mixamorig:Head'
head=rig.pose.bones[head_name]
rest=rig.matrix_world@head.bone.matrix_local
rest_points=[body.matrix_world@v.co for v in body.data.vertices]
top=max(p.z for p in rest_points)
upper=[p for p in rest_points if p.z>top-.12*h]
mid_x=(min(p.x for p in upper)+max(p.x for p in upper))*.5
mid_y=(min(p.y for p in upper)+max(p.y for p in upper))*.5
fit=max((max(p.x for p in upper)-min(p.x for p in upper))/.272,(max(p.y for p in upper)-min(p.y for p in upper))/.283)
with bpy.data.libraries.load(str(root/'soldier-helmet/soldier-helmet.blend'),link=False) as (src,dst):
 dst.objects=[n for n in src.objects if n[:2].isdigit()]
helmet=dst.objects
for o in helmet:gear.objects.link(o)
assert len(helmet) == 12
helmet_rest=Matrix.Translation((mid_x,mid_y,top-.266*fit))@Matrix.Diagonal((fit,fit,fit,1))
attach(helmet,head_name,(rig.matrix_world@head.matrix)@rest.inverted()@helmet_rest)
print('FIT',h,grip(R),grip(L),flush=True)
studio=bpy.data.collections.new('Equipment preview');scene.collection.children.link(studio)
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
center=Vector((0,0,lo+.64*h))
d=bpy.data.cameras.new('Equipment camera');cam=bpy.data.objects.new('Equipment camera',d);studio.objects.link(cam);scene.camera=cam
cam.location=center+Vector((-.62,-2.7,.48))*h;aim(cam,center);d.type='ORTHO';d.ortho_scale=1.75*h;d.clip_end=1000
for name,ofs,power,size in [('Key',(-1,-1.3,2),160,1.5),('Fill',(1,-.6,1),78,1.4),('Rim',(1,1,1.6),120,1)]:
 d=bpy.data.lights.new(name,'AREA');d.energy=power*h*h;d.shape='DISK';d.size=size*h
 o=bpy.data.objects.new(name,d);studio.objects.link(o);o.location=center+Vector(ofs)*h;aim(o,center)
scene.world=bpy.data.worlds.new('Equipment studio');scene.world.use_nodes=True
next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.13,.16,.22,1)
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_x=850;scene.render.resolution_y=850;scene.render.resolution_percentage=100
scene.render.filepath=str(out/'farmer-sword-shield.png')
bpy.ops.render.render(write_still=True)
for o in studio.objects:o.hide_set(True)
for o in bpy.context.selected_objects:o.select_set(False)
bpy.context.view_layer.objects.active=body
for screen in bpy.data.screens:
 for a in screen.areas:
  if a.type=='VIEW_3D':
   sp=a.spaces.active;sp.shading.color_type='MATERIAL';sp.region_3d.view_location=center;sp.region_3d.view_distance=1.9*h;sp.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
bpy.ops.wm.save_as_mainfile(filepath=str(out/'farmer-sword-shield.blend'))


