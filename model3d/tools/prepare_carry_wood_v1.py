"""Author carry actions and a low-poly bundle, in a new standalone source file."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'model3d/farmer/carry-wood-v1'
SOURCE=ROOT/'model3d/farmer/farmer_v3_chop10s.blend'
with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):
 dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
 dst.actions=[n for n in src.actions if n.startswith('Chop10s_')]
scene=dst.scenes[0];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
actions={k:next(a for a in dst.actions if a.name.startswith('Chop10s_'+k)) for k in ['idle','walk','run','chop']}
for k,a in actions.items():a.name='CarryWoodV1_'+k;a.use_fake_user=True
walk=actions['walk'];rig.data.pose_position='POSE'
def sample(a,frame):
 rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()

def orient(bone,target):
 # Rotate the source bone toward the desired child position without changing length.
 m=bone.matrix.copy();q=(m.to_3x3()@Vector((0,1,0))).rotation_difference((target-m.translation).normalized())
 m=Matrix.Translation(m.translation)@q.to_matrix().to_4x4()@m.to_3x3().to_4x4()
 bone.matrix=m;bpy.context.view_layer.update()

def support_pose():
 chest=rig.pose.bones['mixamorig:Spine2'];skin=chest.matrix@chest.bone.matrix_local.inverted()
 for side,sign in [('Left',1),('Right',-1)]:
  upper=rig.pose.bones['mixamorig:'+side+'Arm'];lower=rig.pose.bones['mixamorig:'+side+'ForeArm'];hand=rig.pose.bones['mixamorig:'+side+'Hand']
  shoulder=upper.head.copy();target=skin@Vector((sign*.205,-.315,1.085))
  direction=(target-shoulder).normalized();distance=(target-shoulder).length
  length_a=upper.bone.length;length_b=lower.bone.length
  distance=min(distance,length_a+length_b-.001)
  along=(length_a*length_a-length_b*length_b+distance*distance)/(2*distance)
  pole=skin.to_3x3()@Vector((sign*1.,.4,-.15))
  bend=(pole-direction*pole.dot(direction)).normalized()
  elbow=shoulder+direction*along+bend*math.sqrt(max(0,length_a*length_a-along*along))
  orient(upper,elbow);orient(lower,target)
  # Hand extends toward the fingers at the underside of the bundle.
  hand.matrix=Matrix.Translation(hand.head)@Vector((-sign*.65,-.7,.5)).normalized().to_track_quat('Y','Z').to_matrix().to_4x4()
  bpy.context.view_layer.update()
  for b in rig.pose.bones:
   if b.name.startswith('mixamorig:'+side+'Hand') and b!=hand:
    b.rotation_mode='QUATERNION';b.rotation_quaternion=(1,0,0,0)
 bpy.context.view_layer.update()

report={}
for name,moving in [('carry_wood_walk',True),('carry_wood_idle',False)]:
 poses=[]
 for i in range(9):
  frame=1+28*(i%8)/8
  sample(walk if moving else actions['idle'],frame if moving else 1)
  if not moving:
   # Keep the support pose, with only a small periodic breathing lift.
   hips=rig.pose.bones['mixamorig:Hips'];m=hips.matrix.copy();m.translation.z+=.004*math.sin(i*math.tau/8);hips.matrix=m
   bpy.context.view_layer.update()
  support_pose()
  poses.append({b.name:b.matrix_basis.copy() for b in rig.pose.bones})
 action=bpy.data.actions.new('CarryWoodV1_'+name);action.use_fake_user=True
 rig.animation_data.action=action
 previous_quaternions={}
 for i,pose in enumerate(poses):
  for b in rig.pose.bones:
   b.rotation_mode='QUATERNION';b.matrix_basis=pose[b.name]
   if b.name in previous_quaternions and previous_quaternions[b.name].dot(b.rotation_quaternion)<0:b.rotation_quaternion.negate()
   previous_quaternions[b.name]=b.rotation_quaternion.copy()
   fr=1+i*28/8
   b.keyframe_insert('location',frame=fr,group=b.name)
   b.keyframe_insert('rotation_quaternion',frame=fr,group=b.name)
   b.keyframe_insert('scale',frame=fr,group=b.name)
 for layer in action.layers:
  for strip in layer.strips:
   for slot in action.slots:
    bag=strip.channelbag(slot)
    if bag:
     for curve in bag.fcurves:
      for key in curve.keyframe_points:key.interpolation='LINEAR'
 actions[name]=action
 report[name]={'key_poses':8,'duration':28/24,'loop_closed':all((poses[0][n].translation-poses[-1][n].translation).length<1e-5 for n in poses[0])}

# Bundle source is kept separately for editing; runtime merges it into each LOD.
rig.data.pose_position='REST';bpy.context.view_layer.update()
vertices=[];faces=[];face_colors=[]
def linear(h):
 return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in [int(h[i:i+2],16)/255 for i in (0,2,4)])
for j,(y,z,length,radius) in enumerate([(-.24,1.11,.64,.091),(-.405,1.11,.61,.091),(-.322,1.258,.67,.09)]):
 base=len(vertices);sides=6
 for end in [-1,1]:
  for k in range(sides):
   angle=math.tau*k/sides
   vertices.append((end*length/2,y+radius*math.cos(angle),z+radius*math.sin(angle)))
 for k in range(sides):
  faces.append((base+k,base+(k+1)%sides,base+sides+(k+1)%sides,base+sides+k));face_colors.append(linear(['82512C','986033','A36C38'][k%3]))
 faces.extend([tuple(base+k for k in reversed(range(sides))),tuple(base+sides+k for k in range(sides))]);face_colors.extend([linear('C18C50'),linear('D3A66A')])
mesh=bpy.data.meshes.new('CarryWoodV1_Bundle');mesh.from_pydata(vertices,[],faces);mesh.update()
bundle=bpy.data.objects.new('CarryWoodV1_Bundle_Source',mesh);scene.collection.objects.link(bundle)
uv=mesh.uv_layers.new(name='UVMap');col=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');mask=mesh.color_attributes.new(name='TeamMask',type='FLOAT_COLOR',domain='CORNER')
for p in mesh.polygons:
 for li in p.loop_indices:uv.data[li].uv=(-3,.5);col.data[li].color=(*face_colors[p.index],1);mask.data[li].color=(0,0,0,1)
group=bundle.vertex_groups.new(name='mixamorig:Spine2');group.add(list(range(len(vertices))),1,'REPLACE')
bundle.parent=rig
mod=bundle.modifiers.new('BundleChestSkin','ARMATURE');mod.object=rig
mat=bpy.data.materials.new('CarryWoodV1_BarkAndCut');mat.use_nodes=True
bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.95
cn=mat.node_tree.nodes.new('ShaderNodeVertexColor');cn.layer_name='Col';mat.node_tree.links.new(cn.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
bundle.hide_render=False;bundle.hide_set(False)
scene['carry_wood_v1']=json.dumps(report);scene.frame_start=1;scene.frame_end=29;scene.render.fps=24
scene.name='Farmer_v3_Prepared_CarryWoodV1'
sample(actions['carry_wood_walk'],1);rig.data.pose_position='POSE'
bpy.data.libraries.write(str(OUT/'farmer_carry_wood_v1.blend'),{scene,*actions.values()},fake_user=True)
(OUT/'authoring-report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('CARRY_WOOD_SOURCE',json.dumps(report))
