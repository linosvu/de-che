"""Prepare the currently open v3 in a separate Blender scene/file; no game writes."""
import bpy, json, math
from pathlib import Path
from mathutils import Matrix, Vector

ROOT=Path(r'D:\APP\GAME1')
OUT=ROOT/'model3d/farmer/farmer_v3_prepared.blend'
REPORT=ROOT/'docs/art/farmer-v3-prepared'
REPORT.mkdir(exist_ok=True)
assert not OUT.exists(), 'Refuse to overwrite an existing prepared source'
original=bpy.context.scene
oldrig=next(o for o in original.objects if o.type=='ARMATURE')
oldmesh=next(o for o in original.objects if o.type=='MESH')
actions={k:next(a for a in bpy.data.actions if k in a.name.lower()) for k in ['idle','walk','run','chop']}
scene=bpy.data.scenes.new('Farmer_v3_Prepared')
bpy.context.window.scene=scene
scene.render.fps=original.render.fps
rig=oldrig.copy();rig.data=oldrig.data.copy();scene.collection.objects.link(rig)
rig.name='Farmer_v3_Rig';rig.animation_data_clear();rig.animation_data_create()
obj=oldmesh.copy();obj.data=oldmesh.data.copy();scene.collection.objects.link(obj)
obj.name='Farmer_v3_LOD0';obj.parent=rig;obj.matrix_parent_inverse=Matrix.Identity(4);obj.matrix_basis=Matrix.Identity(4)
rig.matrix_world=Matrix.Identity(4)
for mod in obj.modifiers:
 if mod.type=='ARMATURE':mod.object=rig
s=1.75/(max(v.co.z for v in obj.data.vertices)-min(v.co.z for v in obj.data.vertices))
rig.data.transform(Matrix.Scale(s,4));obj.data.transform(Matrix.Scale(s,4))
floor=min(v.co.z for v in obj.data.vertices)
obj.data.transform(Matrix.Translation((0,0,-floor)))
rig.data.transform(Matrix.Translation((0,0,-floor)))
mat=obj.data.materials[0].copy();obj.data.materials.clear();obj.data.materials.append(mat)
mat.name='Farmer_v3_Textured';mat.use_backface_culling=True
bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
bs.inputs['Roughness'].default_value=.88;bs.inputs['Metallic'].default_value=0
img=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
img.pack()
pix=list(img.pixels);w,h=img.size
col=obj.data.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER')
mask=obj.data.color_attributes.new(name='TeamMask',type='FLOAT_COLOR',domain='CORNER')
uv=obj.data.uv_layers.active
teams=0
for li in range(len(obj.data.loops)):
 u,v=uv.data[li].uv
 x=min(w-1,max(0,int(u*w)));y=min(h-1,max(0,int(v*h)));i=(y*w+x)*4
 rgb=pix[i:i+3]
 # Image pixels are scene-linear; preserve the texture's existing painted regions.
 team=float(rgb[2]>rgb[0]*1.35 and rgb[2]>rgb[1]*1.12 and rgb[2]>.08)
 col.data[li].color=(*rgb,1);mask.data[li].color=(team,team,team,1);teams+=int(team)
obj['runtime_note']='Source preparation only. UV0 retains albedo. VAT/ToolSelector require a dedicated runtime conversion.'
rig['source']='farmer_v3.blend; original file unchanged'
R=rig.data.bones['mixamorig:Hips'].matrix_local.to_3x3()
Ri=R.inverted()
def curves(a):
 return [f for l in a.layers for strip in l.strips for slot in a.slots for bag in [strip.channelbag(slot)] if bag for f in bag.fcurves]
prepared={};stats={}
for name,old in actions.items():
 a=old.copy();a.name='Farmer_v3_'+name;a.use_fake_user=True
 fs=curves(a)
 for f in fs:
  if f.data_path.endswith('.location'):
   for k in f.keyframe_points:
    k.co.y*=s;k.handle_left.y*=s;k.handle_right.y*=s
 root=[next(f for f in fs if f.data_path=='pose.bones["mixamorig:Hips"].location' and f.array_index==j) for j in range(3)]
 start,end=map(int,a.frame_range)
 samples={fr:Vector([f.evaluate(fr) for f in root]) for fr in range(start,end+1)}
 # Remove horizontal Hips offset in world/rest-bone axes, including run's constant offset.
 for f in root:f.keyframe_points.clear()
 for fr,loc in samples.items():
  world=R@loc;new=Ri@Vector((0,0,world.z))
  for j,f in enumerate(root):f.keyframe_points.insert(fr,new[j],options={'FAST'})
 for f in root:f.update()
 rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
 lifts=[]
 for fr in samples:
  scene.frame_set(fr);bpy.context.view_layer.update()
  ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());mesh=ev.to_mesh()
  low=min((ev.matrix_world@v.co).z for v in mesh.vertices);ev.to_mesh_clear()
  lift=max(0,-low);lifts.append(lift)
  delta=Ri@Vector((0,0,lift))
  for j,f in enumerate(root):
   k=f.keyframe_points[fr-start];k.co.y+=delta[j];k.interpolation='LINEAR'
 for f in root:f.update()
 prepared[name]=a
 stats[name]={'start':start,'end':end,'seconds':(end-start)/scene.render.fps,'max_ground_lift':max(lifts)}
lods=[obj]
rig.data.pose_position='REST';bpy.context.view_layer.update()
for level,ratio in [(1,.32),(2,.19)]:
 lod=obj.copy();lod.data=obj.data.copy();scene.collection.objects.link(lod);lod.name=f'Farmer_v3_LOD{level}'
 # Reduce rest mesh, then restore the live armature for inspecting deformation.
 for m in list(lod.modifiers):lod.modifiers.remove(m)
 bpy.ops.object.select_all(action='DESELECT');lod.select_set(True);bpy.context.view_layer.objects.active=lod
 d=lod.modifiers.new('LOD_Reduction','DECIMATE');d.ratio=ratio
 bpy.ops.object.modifier_apply(modifier=d.name)
 arm=lod.modifiers.new('Source_Rig','ARMATURE');arm.object=rig
 lod.hide_set(True);lod.hide_render=True;lods.append(lod)
rig.data.pose_position='POSE'
rig.animation_data.action=prepared['idle'];rig.animation_data.action_slot=prepared['idle'].slots[0]
scene.frame_start=1;scene.frame_end=int(prepared['idle'].frame_range[1]);scene.frame_set(1)
for x in bpy.context.selected_objects:x.select_set(False)
obj.select_set(True);bpy.context.view_layer.objects.active=obj
result={'file':str(OUT),'scale_factor':s,'height':1.75,'texture':list(img.size),'packed':bool(img.packed_file),'team_loops':teams,'clips':stats,'lods':[]}
for lod in lods:
 result['lods'].append({'name':lod.name,'vertices':len(lod.data.vertices),'triangles':sum(len(p.vertices)-2 for p in lod.data.polygons)})
scene['preparation_report']=json.dumps(result)
bpy.data.libraries.write(str(OUT),{scene,*prepared.values()},fake_user=True)
(REPORT/'preparation.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
bpy.ops.wm.open_mainfile(filepath=str(OUT))
print('PREPARED',json.dumps(result))
