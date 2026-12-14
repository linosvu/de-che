"""Append a two-handed mining strike and ore props to the approved berry source."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/mining-v1'
SOURCE=ROOT/'model3d/farmer/berry-v1/farmer_berry_v1.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('BerryV1_')]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
names=['idle','walk','run','chop','carry_wood_walk','carry_wood_idle','berry_pick','carry_berry_walk','carry_berry_idle']
actions={k:next(a for a in dst.actions if a.name=='BerryV1_'+k) for k in names}
for k,a in actions.items():a.name='MiningV1_'+k;a.use_fake_user=True
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
b=rig.data.edit_bones.new('MiningPick');b.head=(0,-.40,1.10);b.tail=(0,-.40,1.20);b.parent=rig.data.edit_bones['mixamorig:Spine2']
bpy.ops.object.mode_set(mode='OBJECT')
def sample(a,frame):
 rig.data.pose_position='POSE';rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
def orient(b,target):
 m=b.matrix.copy();q=(m.to_3x3()@Vector((0,1,0))).rotation_difference((target-m.translation).normalized())
 b.matrix=Matrix.Translation(m.translation)@q.to_matrix().to_4x4()@m.to_3x3().to_4x4();bpy.context.view_layer.update()
def arm(side,target):
 sign=1 if side=='Left' else -1
 upper=rig.pose.bones['mixamorig:'+side+'Arm'];lower=rig.pose.bones['mixamorig:'+side+'ForeArm'];hand=rig.pose.bones['mixamorig:'+side+'Hand']
 start=upper.head.copy();d=target-start;length=min(d.length,upper.bone.length+lower.bone.length-.001);direction=d.normalized()
 along=(upper.bone.length**2-lower.bone.length**2+length**2)/(2*length)
 pole=Vector((sign,.2,-.12));bend=(pole-direction*pole.dot(direction)).normalized()
 elbow=start+direction*along+bend*math.sqrt(max(0,upper.bone.length**2-along**2))
 orient(upper,elbow);orient(lower,start+direction*length)
 hand.matrix=Matrix.Translation(hand.head)@Vector((-sign*.45,-.6,.5)).normalized().to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 for b in rig.pose.bones:
  if b.name.startswith('mixamorig:'+side+'Hand') and b!=hand:b.rotation_mode='QUATERNION';b.rotation_quaternion=(1,0,0,0)
 bpy.context.view_layer.update()
def strike(t):
 keys=[(0,(.10,-.23,1.18),(-.09,-.34,1.40),5),(.22,(.12,-.18,1.25),(-.08,-.30,1.48),0),(.47,(.10,-.37,1.00),(-.05,-.57,.88),23),(.58,(.10,-.37,1.00),(-.05,-.57,.88),23),(.80,(.10,-.29,1.12),(-.08,-.40,1.22),12),(1,(.10,-.23,1.18),(-.09,-.34,1.40),5)]
 for (a,p,q,lean),(b,r,s,endlean) in zip(keys,keys[1:]):
  if a<=t<=b:
   v=(t-a)/(b-a);v=v*v*(3-2*v)
   return Vector(p).lerp(Vector(r),v),Vector(q).lerp(Vector(s),v),lean+(endlean-lean)*v
poses=[]
for i in range(17):
 sample(actions['idle'],1)
 lower,upper,lean=strike((i%16)/16)
 spine=rig.pose.bones['mixamorig:Spine'];m=spine.matrix.copy()
 spine.matrix=Matrix.Translation(m.translation)@Matrix.Rotation(math.radians(lean),4,'X')@m.to_3x3().to_4x4();bpy.context.view_layer.update()
 chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
 # Solve hands first, then align the shared handle to their actual grip positions.
 arm('Right',skin@lower);arm('Left',skin@upper)
 right=rig.pose.bones['mixamorig:RightHand'].head.copy();left=rig.pose.bones['mixamorig:LeftHand'].head.copy()
 direction=(left-right).normalized()
 pick=rig.pose.bones['MiningPick'];pick.matrix=Matrix.Translation(right)@direction.to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
action=bpy.data.actions.new('MiningV1_mine');action.use_fake_user=True;rig.animation_data.action=action;prev={}
for i,pose in enumerate(poses):
 for b in rig.pose.bones:
  b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
  if b.name in prev and prev[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
  prev[b.name]=b.rotation_quaternion.copy()
  for prop in ['location','rotation_quaternion','scale']:b.keyframe_insert(prop,frame=1+i*24/16,group=b.name)
for layer in action.layers:
 for strip in layer.strips:
  for slot in action.slots:
   bag=strip.channelbag(slot)
   if bag:
    for curve in bag.fcurves:
     for key in curve.keyframe_points:key.interpolation='LINEAR'
actions['mine']=action
rig.data.pose_position='REST';bpy.context.view_layer.update()
def linear(h):
 return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in [int(h[i:i+2],16)/255 for i in (0,2,4)])
def prop(name,verts,faces,colors,tags,bone):
 mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
 obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
 uv=mesh.uv_layers.new(name='UVMap');mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');mesh.color_attributes.new(name='TeamMask',type='FLOAT_COLOR',domain='CORNER')
 for p in mesh.polygons:
  for li in p.loop_indices:
   uv.data[li].uv=(-tags[p.index],.5);mesh.color_attributes['Col'].data[li].color=(*linear(colors[p.index]),1);mesh.color_attributes['TeamMask'].data[li].color=(0,0,0,1)
 group=obj.vertex_groups.new(name=bone);group.add(list(range(len(verts))),1,'REPLACE');obj.parent=rig
 mod=obj.modifiers.new('PropSkin','ARMATURE');mod.object=rig
 mat=bpy.data.materials.new(name+'_Palette');mat.use_nodes=True;bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.9
 cn=mat.node_tree.nodes.new('ShaderNodeVertexColor');cn.layer_name='Col';mat.node_tree.links.new(cn.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
 import bmesh
 bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
 return obj
# Pick geometry is authored in the custom bone's bind coordinates.
verts=[];faces=[];colors=[]
def add_face(ids,c):faces.append(ids);colors.append(c)
for y in [-.06,.58]:
 for x,z in [(-.018,-.018),(.018,-.018),(.018,.018),(-.018,.018)]:verts.append((x,y,z))
for f in [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:add_face(f,'986437')
profile=[(-.29,.42),(-.12,.56),(0,.60),(.12,.56),(.29,.42),(.10,.49),(0,.51),(-.10,.49)]
for z in [-.025,.025]:
 for x,y in profile:verts.append((x,y,z))
add_face(tuple(8+i for i in reversed(range(8))),'89959A');add_face(tuple(16+i for i in range(8)),'A6B1B4')
for i in range(8):add_face((8+i,8+(i+1)%8,16+(i+1)%8,16+i),'65747D')
bind=rig.data.bones['MiningPick'].matrix_local
verts=[tuple(bind@Vector(v)) for v in verts]
prop('MiningV1_Pick_Source',verts,faces,colors,[7]*len(faces),'MiningPick')
# Reuse the approved basket carry pose/bone, with a squat ore sack instead of a basket.
verts=[];faces=[];colors=[];tags=[]
for radius,z in [(.15,.85),(.23,1.01),(.20,1.11)]:
 for i in range(6):
  a=i*math.tau/6;verts.append((radius*math.cos(a),-.40+radius*.75*math.sin(a),z))
for ring in range(2):
 for i in range(6):faces.append((ring*6+i,ring*6+(i+1)%6,(ring+1)*6+(i+1)%6,(ring+1)*6+i));colors.append(['8E704D','AE8F62'][i%2]);tags.append(8)
faces.extend([tuple(reversed(range(6))),tuple(12+i for i in range(6))]);colors.extend(['725637','80633D']);tags.extend([8,8])
for x,y,z,r in [(-.08,-.40,1.13,.075),(.07,-.43,1.14,.078),(0,-.32,1.14,.07)]:
 base=len(verts);verts.extend([(x+r,y,z),(x,y+r,z),(x-r,y,z),(x,y-r,z),(x,y,z+r),(x,y,z-r)])
 for i in range(4):
  faces.extend([(base+i,base+(i+1)%4,base+4),(base+(i+1)%4,base+i,base+5)]);colors.extend(['CEAB4C','A78331']);tags.extend([9,9])
prop('MiningV1_OreSack_Source',verts,faces,colors,tags,'BerryBasket')
for obj in scene.objects:
 if obj.type=='MESH' and 'LOD' not in obj.name:obj.hide_set(not obj.name.startswith('MiningV1_Pick'));obj.hide_render=not obj.name.startswith('MiningV1_Pick')
scene.name='Farmer_v3_Prepared_MiningV1';scene.render.fps=24;scene.frame_start=1;scene.frame_end=25
sample(action,10)
report={'mine':{'duration':1,'key_poses':16,'loop_closed':max(abs(poses[0][n][r][c]-poses[-1][n][r][c]) for n in poses[0] for r in range(4) for c in range(4))<.0001},'ore_carry':'reuse approved berry carry pose; distinct ore sack and gold/stone color'}
bpy.data.libraries.write(str(OUT/'farmer_mining_v1.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'authoring-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print('MINING_V1_SOURCE',json.dumps(report))
