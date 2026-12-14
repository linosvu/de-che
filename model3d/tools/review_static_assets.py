"""Final staging QA, collision helpers and team/variant renders; no game writes."""
import bpy,bmesh,json,math,struct,hashlib
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];ART=ROOT/'docs/art/static-assets-prepared'
report=[]
def export(o,path):
 bpy.ops.object.select_all(action='DESELECT');o.hide_set(False);o.hide_render=False;o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=False,export_yup=True,export_materials='EXPORT',export_normals=True,export_texcoords=True)
def render(path,center,height,width):
 s=bpy.context.scene;c=s.camera;center=Vector(center);c.location=center+Vector((0,-3,1.5))*height;c.rotation_euler=(center-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=width
 s.render.resolution_x=1500;s.render.resolution_y=700;s.render.filepath=str(path);bpy.ops.render.render(write_still=True)
def linear(hex):
 return tuple(c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4 for c in [int(hex[i:i+2],16)/255 for i in (0,2,4)])
for key,folder,height in [('town_center','home',7.8),('pine','tree',4.)]:
 out=ROOT/'model3d'/folder/'runtime-prepared';manifest=json.loads((out/'manifest.json').read_text())
 bpy.ops.wm.open_mainfile(filepath=str(out/f'{key}_prepared.blend'));s=bpy.context.scene
 for old in [o for o in s.objects if o.name.startswith('CollisionProxy_')]:bpy.data.objects.remove(old,do_unlink=True)
 lods=sorted([o for o in s.objects if o.type=='MESH' and o.name.startswith(key+'_LOD')],key=lambda o:o.name)
 for o in [o for o in s.objects if o.type=='MESH']:
  o.hide_set(True);o.hide_render=True
  if o.name.startswith(key+'_LOD') or o.name.startswith('Pine_Variant'):
   threshold=height*(.07 if o.name.endswith('LOD2') and key=='pine' else .012)
   for v in o.data.vertices:
    if v.co.z<threshold:v.co.z=0
   o.data.update()
 # Stump uses one material with vertex color, allowing one MultiMesh surface.
 if key=='pine':
  stump=bpy.data.objects['Pine_Stump'];m=stump.data
  col=m.color_attributes.get('Col') or m.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER')
  for face in m.polygons:
   rgba=(.62,.39,.17,1) if face.normal.z>.5 else (.22,.115,.055,1)
   for li in face.loop_indices:col.data[li].color=rgba
   face.material_index=0
  mat=m.materials[0];m.materials.clear();m.materials.append(mat)
  node=mat.node_tree.nodes.new('ShaderNodeVertexColor');node.layer_name='Col';p=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');mat.node_tree.links.new(node.outputs['Color'],p.inputs['Base Color'])
  export(stump,out/'pine_stump.glb');stump.hide_set(True);stump.hide_render=True
  manifest['stump']['surfaces']=1
 validations=[]
 for o in lods:
  bm=bmesh.new();bm.from_mesh(o.data)
  stats={'name':o.name,'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'vertices':len(o.data.vertices),'non_manifold_edges':sum(not e.is_manifold for e in bm.edges),'degenerate_faces':sum(f.calc_area()<1e-10 for f in bm.faces),'min_z':min(v.co.z for v in o.data.vertices),'finite':all(all(math.isfinite(c) for c in v.co) for v in o.data.vertices),'uv_layers':len(o.data.uv_layers)}
  bm.free();assert stats['finite'] and stats['min_z']>=-1e-6 and stats['uv_layers']>0,stats
  validations.append(stats);level=int(o.name.rsplit('LOD',1)[1]);export(o,out/f'{key}_lod{level}.glb');o.hide_set(True);o.hide_render=True
  manifest['lods'][level]['bytes']=(out/f'{key}_lod{level}.glb').stat().st_size
 if key=='pine':
  variants=sorted([o for o in s.objects if o.name.startswith('Pine_Variant')],key=lambda o:o.name)
  # The authoring file uses unique Blender suffixes; map to manifest creation order.
  # Group variants by their actual geometry height, then choose LOD by triangle count.
  for o in variants:
   h=max(v.co.z for v in o.data.vertices);index=1 if h>4 else 2
   tris=sum(len(p.vertices)-2 for p in o.data.polygons);level=0 if tris>500 else (1 if tris>100 else 2)
   export(o,out/f'pine_variant{index}_lod{level}.glb');o.hide_set(True);o.hide_render=True
 # Add lightweight collision guides in the authoring file only (not the visual GLBs).
 if key=='town_center':
  bpy.ops.mesh.primitive_cube_add(size=1,location=(0,0,4));proxy=bpy.context.object;proxy.scale=(8,8,8)
  manifest['collision']={'type':'box','size':[8,8,8],'center':[0,4,0],'in_visual_glb':False}
 else:
  bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.4,depth=1,location=(0,0,.5));proxy=bpy.context.object
  manifest['collision']={'type':'cylinder','radius':.4,'height':1,'center':[0,.5,0],'footprint':[1,1],'in_visual_glb':False}
 proxy.name='CollisionProxy_'+key;proxy.display_type='WIRE';proxy.hide_render=True;proxy.hide_set(True);proxy['role']='Guide only; recreate as primitive physics shape in engine.'
 previews=[]
 if key=='town_center':
  src=lods[0]
  for i,color in enumerate(['3373F2','E64033','40B34D']):
   o=src.copy();s.collection.objects.link(o);o.hide_set(False);o.hide_render=False;o.location.x=(i-1)*height*.95
   o.data=src.data.copy();mat=src.data.materials[0].copy();o.data.materials.clear();o.data.materials.append(mat)
   p=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');original=p.inputs['Base Color'].links[0].from_socket
   mask=next(n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'team_mask' in n.image.name)
   mix=mat.node_tree.nodes.new('ShaderNodeMixRGB');mat.node_tree.links.new(mask.outputs['Color'],mix.inputs[0]);mat.node_tree.links.new(original,mix.inputs[1]);mix.inputs[2].default_value=(*linear(color),1)
   mat.node_tree.links.new(mix.outputs[0],p.inputs['Base Color']);previews.append(o)
  render(ART/'town_center-teams.png',(0,0,height*.48),height,height*3.2)
 else:
  objects=[lods[0],bpy.data.objects.get('Pine_Variant1'),bpy.data.objects.get('Pine_Variant2'),bpy.data.objects['Pine_Stump']]
  for i,src in enumerate(objects):
   assert src is not None
   o=src.copy();s.collection.objects.link(o);o.hide_set(False);o.hide_render=False;o.location.x=(i-1.5)*3.8;previews.append(o)
  render(ART/'pine-variants-stump.png',(0,0,height*.45),height,15.5)
 for o in previews:bpy.data.objects.remove(o,do_unlink=True)
 for o in lods:o.hide_set(o!=lods[0]);o.hide_render=o!=lods[0]
 # Re-render final LOD comparison after flattening the tree ground contact.
 for i,o in enumerate(lods):o.hide_set(False);o.hide_render=False;o.location.x=(i-1)*height*.95
 render(ART/f'{key}-lods.png',(0,0,height*.48),height,height*3.2)
 for o in lods:o.location.x=0;o.hide_set(o!=lods[0]);o.hide_render=o!=lods[0]
 bpy.context.view_layer.objects.active=lods[0]
 bpy.ops.wm.save_as_mainfile(filepath=str(out/f'{key}_prepared.blend'))
 # Verify all exported files, not just the scene in memory.
 glbs=[]
 for path in sorted(out.glob('*.glb')):
  raw=path.read_bytes();size=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+size]);prims=[p for m in g['meshes'] for p in m['primitives']]
  entry={'file':path.name,'bytes':len(raw),'surfaces':len(prims),'triangles':sum(g['accessors'][p['indices']]['count']//3 for p in prims),'gpu_vertices':sum(g['accessors'][p['attributes']['POSITION']]['count'] for p in prims)}
  assert entry['surfaces']==1 and not g.get('skins') and not g.get('animations'),entry
  glbs.append(entry)
 manifest['validation']=validations;manifest['exports']=glbs
 assert hashlib.sha256((ROOT/manifest['source']).read_bytes()).hexdigest()==manifest['source_sha256']
 (out/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8');report.append(manifest)
 print('STATIC_QA',json.dumps({'asset':key,'validation':validations,'exports':glbs}),flush=True)
(ART/'build-results.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('STATIC_QA DONE',flush=True)
