"""Add berry picking and basket carry to the approved wood source, in a new file."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'model3d/farmer/berry-v1'
SOURCE=ROOT/'model3d/farmer/carry-wood-v1/farmer_carry_wood_v1.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('CarryWoodV1_')]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
names=['idle','walk','run','chop','carry_wood_walk','carry_wood_idle']
actions={k:next(a for a in dst.actions if a.name=='CarryWoodV1_'+k) for k in names}
for k,a in actions.items():a.name='BerryV1_'+k;a.use_fake_user=True
bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
bone=rig.data.edit_bones.new('BerryBasket');bone.head=(0,-.40,1.02);bone.tail=(0,-.40,1.12);bone.parent=rig.data.edit_bones['mixamorig:Spine2']
bpy.ops.object.mode_set(mode='OBJECT')

def sample(a,frame):
 rig.data.pose_position='POSE';rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
def orient(b,target):
 m=b.matrix.copy();q=(m.to_3x3()@Vector((0,1,0))).rotation_difference((target-m.translation).normalized())
 b.matrix=Matrix.Translation(m.translation)@q.to_matrix().to_4x4()@m.to_3x3().to_4x4();bpy.context.view_layer.update()
def arm(side,target,skin,grip):
 sign=1 if side=='Left' else -1
 upper=rig.pose.bones['mixamorig:'+side+'Arm'];lower=rig.pose.bones['mixamorig:'+side+'ForeArm'];hand=rig.pose.bones['mixamorig:'+side+'Hand']
 shoulder=upper.head.copy();target=skin@Vector(target);d=target-shoulder;distance=min(d.length,upper.bone.length+lower.bone.length-.001);direction=d.normalized()
 along=(upper.bone.length**2-lower.bone.length**2+distance**2)/(2*distance)
 pole=skin.to_3x3()@Vector((sign,.35,-.2));bend=(pole-direction*pole.dot(direction)).normalized()
 elbow=shoulder+direction*along+bend*math.sqrt(max(0,upper.bone.length**2-along**2))
 target=shoulder+direction*distance
 orient(upper,elbow);orient(lower,target)
 hand.matrix=Matrix.Translation(hand.head)@Vector(grip).normalized().to_track_quat('Y','Z').to_matrix().to_4x4();bpy.context.view_layer.update()
 for b in rig.pose.bones:
  if b.name.startswith('mixamorig:'+side+'Hand') and b!=hand:b.rotation_mode='QUATERNION';b.rotation_quaternion=(1,0,0,0)
 bpy.context.view_layer.update()
def path(phase):
 keys=[(0,(-.10,-.45,1.12)),(.2,(-.18,-.65,.94)),(.35,(-.16,-.65,.96)),(.5,(-.10,-.48,1.12)),(.72,(.09,-.50,1.13)),(.84,(.10,-.50,1.07)),(1,(-.10,-.45,1.12))]
 for (t,a),(u,b) in zip(keys,keys[1:]):
  if t<=phase<=u:
   v=(phase-t)/(u-t);v=v*v*(3-2*v)
   return Vector(a).lerp(Vector(b),v)
 return Vector(keys[0][1])
report={}
for name in ['berry_pick','carry_berry_walk','carry_berry_idle']:
 picking=name=='berry_pick';moving=name=='carry_berry_walk';count=16 if picking else 8;period=48 if picking else 28
 poses=[]
 for i in range(count+1):
  phase=(i%count)/count
  sample(actions['walk'] if moving else actions['idle'],1+28*phase if moving else 1)
  if not moving and not picking:
   hips=rig.pose.bones['mixamorig:Hips'];m=hips.matrix.copy();m.translation.z+=.003*math.sin(phase*math.tau);hips.matrix=m;bpy.context.view_layer.update()
  if picking:
   spine=rig.pose.bones['mixamorig:Spine'];m=spine.matrix.copy()
   m=Matrix.Translation(m.translation)@Matrix.Rotation(math.radians(45+4*math.sin(phase*math.tau)),4,'X')@m.to_3x3().to_4x4()
   spine.matrix=m;bpy.context.view_layer.update()
  chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
  center=Vector((.12,-.52,1.0) if picking else (0,-.48,1.02))
  basket=rig.pose.bones['BerryBasket'];basket.matrix=skin@Matrix.Translation(center)@basket.bone.matrix_local.to_3x3().to_4x4();bpy.context.view_layer.update()
  arm('Left',(.30,-.50,1.01) if picking else (.20,-.48,1.0),skin,(-.7,-.55,.6))
  arm('Right',path(phase) if picking else (-.20,-.48,1.0),skin,(.3,-.7,.4) if picking else (.7,-.55,.6))
  poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
 action=bpy.data.actions.new('BerryV1_'+name);action.use_fake_user=True;rig.animation_data.action=action;previous={}
 for i,pose in enumerate(poses):
  for b in rig.pose.bones:
   b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
   if b.name in previous and previous[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
   previous[b.name]=b.rotation_quaternion.copy()
   for prop in ['location','rotation_quaternion','scale']:b.keyframe_insert(prop,frame=1+i*period/count,group=b.name)
 for l in action.layers:
  for strip in l.strips:
   for slot in action.slots:
    bag=strip.channelbag(slot)
    if bag:
     for curve in bag.fcurves:
      for key in curve.keyframe_points:key.interpolation='LINEAR'
 actions[name]=action
 report[name]={'key_poses':count,'duration':period/24,'loop_closed':max(abs(poses[0][n][r][c]-poses[-1][n][r][c]) for n in poses[0] for r in range(4) for c in range(4))<.0001}

rig.data.pose_position='REST';bpy.context.view_layer.update()
verts=[];faces=[];colors=[];tags=[]
def face(indices,color,tag):faces.append(indices);colors.append(color);tags.append(tag)
# Open hexagonal basket: outer sides, rim and inner lining; no transparent material.
sides=6
for rx,ry,z in [(.16,.12,.84),(.23,.18,1.10),(.20,.15,1.09),(.13,.09,.92)]:
 for k in range(sides):
  a=k*math.tau/sides;verts.append((rx*math.cos(a),-.40+ry*math.sin(a),z))
for ring in range(3):
 for k in range(sides):face((ring*sides+k,ring*sides+(k+1)%sides,(ring+1)*sides+(k+1)%sides,(ring+1)*sides+k),['9B6C38','D1A365','76502C'][ring],4)
face(tuple(reversed(range(sides))),'76502C',4);face(tuple(3*sides+k for k in range(sides)),'76502C',4)
for x,y,z,r in [(-.09,-.42,1.10,.055),(.02,-.46,1.11,.056),(.09,-.37,1.10,.054),(-.035,-.33,1.11,.057),(.015,-.395,1.18,.052)]:
 base=len(verts)
 verts.extend([(x+r,y,z),(x,y+r,z),(x-r,y,z),(x,y-r,z),(x,y,z+r),(x,y,z-r)])
 for k in range(4):
  face((base+k,base+(k+1)%4,base+4),['D52B30','B71D25'][k%2],5)
  face((base+(k+1)%4,base+k,base+5),'941C28',5)
mesh=bpy.data.meshes.new('BerryV1_Basket');mesh.from_pydata(verts,[],faces);mesh.update()
prop=bpy.data.objects.new('BerryV1_Basket_Source',mesh);scene.collection.objects.link(prop)
uv=mesh.uv_layers.new(name='UVMap');mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');mesh.color_attributes.new(name='TeamMask',type='FLOAT_COLOR',domain='CORNER')
def linear(h):
 return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in [int(h[i:i+2],16)/255 for i in (0,2,4)])
for p in mesh.polygons:
 for li in p.loop_indices:
  uv.data[li].uv=(-tags[p.index],.5);mesh.color_attributes['Col'].data[li].color=(*linear(colors[p.index]),1);mesh.color_attributes['TeamMask'].data[li].color=(0,0,0,1)
group=prop.vertex_groups.new(name='BerryBasket');group.add(list(range(len(verts))),1,'REPLACE');prop.parent=rig
mod=prop.modifiers.new('BasketSkin','ARMATURE');mod.object=rig
mat=bpy.data.materials.new('BerryV1_BasketPalette');mat.use_nodes=True
bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.95
cn=mat.node_tree.nodes.new('ShaderNodeVertexColor');cn.layer_name='Col';mat.node_tree.links.new(cn.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
# Recalculate the closed basket shell consistently; octahedral fruit already faces out.
import bmesh
bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
for o in scene.objects:
 if o.name.startswith('CarryWoodV1_Bundle_Source'):o.hide_set(True);o.hide_render=True
scene.name='Farmer_v3_Prepared_BerryV1';scene.render.fps=24;scene.frame_start=1;scene.frame_end=49
sample(actions['berry_pick'],1)
bpy.data.libraries.write(str(OUT/'farmer_berry_v1.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'authoring-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('BERRY_V1_SOURCE',json.dumps(report))
