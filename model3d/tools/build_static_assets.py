"""Build lightweight staging assets from immutable Tripo sources in background Blender.
No writes to de-che; source hashes are verified before/after. Re-bakes every LOD.
"""
import bpy, math, json, hashlib, time, struct
from pathlib import Path
from mathutils import Vector, Matrix

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'docs/art/static-assets-prepared'
ART.mkdir(exist_ok=True)
SPECS=[
 dict(key='town_center',folder='home',source='castle tower 3d model.glb',budgets=[8000,2000,600],height=7.8),
 dict(key='pine',folder='tree',source='low-poly tree 3d model.glb',budgets=[1000,300,80],height=4.0),
]
def log(*args):print('STATIC_BUILD',*args,flush=True)
def activate(obj,others=()):
 bpy.ops.object.select_all(action='DESELECT')
 for o in others:o.hide_set(False);o.hide_render=False;o.select_set(True)
 obj.hide_set(False);obj.hide_render=False;obj.select_set(True);bpy.context.view_layer.objects.active=obj
def tri_count(obj):return sum(len(p.vertices)-2 for p in obj.data.polygons)
def apply(obj,mod):
 activate(obj);bpy.ops.object.modifier_apply(modifier=mod.name)
def reduce(obj,target):
 count=tri_count(obj)
 while count>target:
  next_count=max(target, min(60000,int(count*.15)))
  d=obj.modifiers.new('Reduction','DECIMATE');d.ratio=next_count/count;d.use_collapse_triangulate=True
  apply(obj,d);new=tri_count(obj)
  log('reduce',obj.name,count,'->',new,'target',target)
  if new>=count:break
  count=new
 # Clean generated normals; normal texture will capture the detailed source.
 for p in obj.data.polygons:p.use_smooth=True
 if obj.data.has_custom_normals:obj.data.normals_split_custom_set([(0,0,0)]*len(obj.data.loops))
def make_mask_material(high):
 mat=high.data.materials[0];nt=mat.node_tree;ns=nt.nodes;links=nt.links
 principled=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
 output=next(n for n in ns if n.type=='OUTPUT_MATERIAL')
 color=principled.inputs['Base Color'].links[0].from_socket
 separate=ns.new('ShaderNodeSeparateColor');links.new(color,separate.inputs['Color'])
 geom=ns.new('ShaderNodeNewGeometry');xyz=ns.new('ShaderNodeSeparateXYZ');links.new(geom.outputs['Position'],xyz.inputs[0])
 def mathnode(op,a,b=None):
  n=ns.new('ShaderNodeMath');n.operation=op
  for i,value in enumerate([a,b]):
   if value is None:continue
   if isinstance(value,(float,int)):n.inputs[i].default_value=value
   else:links.new(value,n.inputs[i])
  return n.outputs[0]
 def mul(*v):
  out=v[0]
  for x in v[1:]:out=mathnode('MULTIPLY',out,x)
  return out
 red=mul(mathnode('GREATER_THAN',separate.outputs['Red'],mathnode('MULTIPLY',separate.outputs['Green'],1.25)),mathnode('GREATER_THAN',separate.outputs['Red'],mathnode('MULTIPLY',separate.outputs['Blue'],1.25)))
 blue=mul(mathnode('GREATER_THAN',separate.outputs['Blue'],mathnode('MULTIPLY',separate.outputs['Red'],1.3)),mathnode('GREATER_THAN',separate.outputs['Blue'],mathnode('MULTIPLY',separate.outputs['Green'],1.05)))
 z=xyz.outputs['Z'];y=xyz.outputs['Y'];x=mathnode('ABSOLUTE',xyz.outputs['X'])
 front=mul(mathnode('LESS_THAN',y,-.19),mathnode('LESS_THAN',x,.15))
 flag=mul(red,mathnode('GREATER_THAN',z,.80))
 banner=mul(front,red,mathnode('GREATER_THAN',z,.18),mathnode('LESS_THAN',z,.50))
 shield=mul(front,blue,mathnode('GREATER_THAN',z,.46),mathnode('LESS_THAN',z,.70))
 mask=mathnode('MAXIMUM',flag,mathnode('MAXIMUM',banner,shield))
 emit=ns.new('ShaderNodeEmission');links.new(mask,emit.inputs['Color'])
 return output,principled.outputs['BSDF'],emit.outputs[0]
def bake(high,low,outdir,key,level,res,team):
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1
 scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.035;scene.render.bake.max_ray_distance=.12
 scene.render.bake.margin=max(4,int(res*.008))
 mat=bpy.data.materials.new(f'{key}_LOD{level}_Material');mat.use_nodes=True;mat.use_backface_culling=True
 low.data.materials.clear();low.data.materials.append(mat)
 nt=mat.node_tree;ns=nt.nodes;p=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
 p.inputs['Roughness'].default_value=.85;p.inputs['Metallic'].default_value=0
 maps={};nodes={}
 for kind,mode in [('albedo','DIFFUSE'),('normal','NORMAL')]+([('team_mask','EMIT')] if team else []):
  log('bake_begin',key,level,kind,res)
  im=bpy.data.images.new(f'{key}_lod{level}_{kind}',width=res,height=res,alpha=False)
  if kind!='albedo':im.colorspace_settings.name='Non-Color'
  im.generated_color=(.5,.5,1,1) if kind=='normal' else (0,0,0,1)
  node=ns.new('ShaderNodeTexImage');node.image=im;ns.active=node
  activate(low,[high])
  if mode=='DIFFUSE':
   scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True
  if mode=='EMIT':
   output,surface,mask=make_mask_material(high);high.data.materials[0].node_tree.links.new(mask,output.inputs['Surface'])
  bpy.ops.object.bake(type=mode)
  if mode=='EMIT':high.data.materials[0].node_tree.links.new(surface,output.inputs['Surface'])
  im.filepath_raw=str(outdir/f'{key}_lod{level}_{kind}.png');im.file_format='PNG';im.save();im.pack()
  maps[kind]=Path(im.filepath_raw).name;nodes[kind]=node
  log('bake_done',key,level,kind)
 nt.links.new(nodes['albedo'].outputs['Color'],p.inputs['Base Color'])
 normal=ns.new('ShaderNodeNormalMap');nt.links.new(nodes['normal'].outputs['Color'],normal.inputs['Color']);nt.links.new(normal.outputs['Normal'],p.inputs['Normal'])
 if team:low['team_mask']=maps['team_mask']
 high.hide_set(True);high.hide_render=True
 return maps
def add_floor(scene,size):
 m=bpy.data.meshes.new('Review_Floor');m.from_pydata([(-size,-size,-.02),(size,-size,-.02),(size,size,-.02),(-size,size,-.02)],[],[(0,1,2,3)])
 o=bpy.data.objects.new('Review_Floor',m);scene.collection.objects.link(o)
 mat=bpy.data.materials.new('Review_Floor');mat.diffuse_color=(.16,.19,.22,1);o.data.materials.append(mat);return o
def render_setup(scene,height):
 scene.render.engine='BLENDER_EEVEE';scene.render.resolution_percentage=100;scene.render.resolution_x=900;scene.render.resolution_y=900
 scene.render.image_settings.file_format='PNG'
 scene.world=bpy.data.worlds.new('ReviewWorld');scene.world.use_nodes=True
 bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.12,.15,.19,1);bg.inputs[1].default_value=.7
 data=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',data);scene.collection.objects.link(cam);data.type='ORTHO';scene.camera=cam
 for pos,power in [((2,-3,4),100),((-3,-1,2),50),((1,3,3),75)]:
  d=bpy.data.lights.new('ReviewArea','AREA');d.energy=power*height*height;d.size=height*2
  o=bpy.data.objects.new('ReviewArea',d);scene.collection.objects.link(o);o.location=Vector(pos)*height
  o.rotation_euler=(Vector((0,0,height*.5))-o.location).to_track_quat('-Z','Y').to_euler()
 return cam
def shot(scene,cam,path,center,height,direction=(2,-3,1.5),width=None):
 center=Vector(center);cam.location=center+Vector(direction)*height;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
 cam.data.ortho_scale=width or height*1.35;scene.render.filepath=str(path);bpy.ops.render.render(write_still=True)
def export(obj,path):
 activate(obj)
 bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=False,export_yup=True,export_materials='EXPORT',export_normals=True,export_texcoords=True)
def create_stump(height):
 # Source remains detailed; runtime stump uses a simple closed 10-sided mesh.
 bpy.ops.mesh.primitive_cone_add(vertices=10,radius1=.27,radius2=.21,depth=.48,location=(0,0,.24))
 stump=bpy.context.object;stump.name='Pine_Stump';bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 bark=bpy.data.materials.new('Stump_Bark');bark.diffuse_color=(.22,.115,.055,1);bark.use_nodes=True
 p=next(n for n in bark.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(.22,.115,.055,1);p.inputs['Roughness'].default_value=.9
 cut=bpy.data.materials.new('Stump_Cut');cut.diffuse_color=(.62,.39,.17,1);cut.use_nodes=True
 p=next(n for n in cut.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(.62,.39,.17,1);p.inputs['Roughness'].default_value=.9
 stump.data.materials.append(bark)
 colors=stump.data.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER')
 for face in stump.data.polygons:
  color=(.62,.39,.17,1) if face.normal.z>.5 else (.22,.115,.055,1)
  for li in face.loop_indices:colors.data[li].color=color
 n=bark.node_tree.nodes.new('ShaderNodeVertexColor');n.layer_name='Col'
 p=next(n for n in bark.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bark.node_tree.links.new(n.outputs['Color'],p.inputs['Base Color'])
 return stump
def make_variant(source,index):
 o=source.copy();o.data=source.data.copy();bpy.context.scene.collection.objects.link(o);o.name=f'Pine_Variant{index}'
 # Share material/UV; small geometry changes avoid texture re-baking.
 if index==1:scale=(.90,1.02,1.12);angle=.55
 else:scale=(1.12,.94,.88);angle=-.45
 transform=Matrix.Rotation(angle,4,'Z')@Matrix.Diagonal(Vector((*scale,1)))
 o.data.transform(transform);o.hide_set(False);o.hide_render=False;return o

all_results=[]
for spec in SPECS:
 source=ROOT/'model3d'/spec['folder']/spec['source'];source_hash=hashlib.sha256(source.read_bytes()).hexdigest()
 outdir=source.parent/'runtime-prepared';outdir.mkdir(exist_ok=True)
 log('begin',spec['key'])
 bpy.ops.wm.read_factory_settings(use_empty=True);scene=bpy.context.scene;scene.name=spec['key']+'_Prepared'
 bpy.ops.import_scene.gltf(filepath=str(source));high=next(o for o in scene.objects if o.type=='MESH');high.name=spec['key']+'_HighReference'
 result={'asset':spec['key'],'source':str(source.relative_to(ROOT)),'source_sha256':source_hash,'height':spec['height'],'forward_gltf':'+Z','origin':'ground center','lods':[],'variants':[]}
 # Keep the original reference until all LOD rebakes finish, in normalized coordinates.
 base=high.copy();base.data=high.data.copy();scene.collection.objects.link(base);base.name=spec['key']+'_ReductionBase'
 weld=base.modifiers.new('Weld_ExportSeams','WELD');weld.merge_threshold=1e-6;apply(base,weld)
 reduce(base,60000)
 high.hide_set(True);high.hide_render=True;base.hide_set(True);base.hide_render=True
 lods=[]
 for level,target in enumerate(spec['budgets']):
  obj=base.copy();obj.data=base.data.copy();scene.collection.objects.link(obj);obj.name=f'{spec["key"]}_LOD{level}';obj.hide_set(False);obj.hide_render=False
  reduce(obj,target)
  activate(obj);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
  bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.02)
  bpy.ops.object.mode_set(mode='OBJECT')
  maps=bake(high,obj,outdir,spec['key'],level,[1024,512,256][level],spec['key']=='town_center')
  lods.append(obj);result['lods'].append({'level':level,'triangles':tri_count(obj),'vertices':len(obj.data.vertices),'maps':maps})
  obj.hide_set(True);obj.hide_render=True
 bpy.data.objects.remove(base,do_unlink=True)
 bpy.data.objects.remove(high,do_unlink=True)
 # Normalize each LOD height and floor, keeping a uniform shape scale per LOD.
 for obj in lods:
  points=[obj.matrix_world@v.co for v in obj.data.vertices];lo=Vector(tuple(map(min,zip(*points))));hi=Vector(tuple(map(max,zip(*points))))
  scale=spec['height']/(hi.z-lo.z);center=Vector(((lo.x+hi.x)*.5,(lo.y+hi.y)*.5,lo.z))
  for v,p in zip(obj.data.vertices,points):v.co=(p-center)*scale
  for v in obj.data.vertices:
   if v.co.z<spec['height']*(.07 if spec['key']=='pine' and obj.name.endswith('LOD2') else .012):v.co.z=0
  obj.matrix_world=Matrix.Identity(4);obj.data.update()
  obj['source_reference']=str(source);obj['lod_level']=int(obj.name.rsplit('LOD',1)[1])
  level=obj['lod_level'];path=outdir/f'{spec["key"]}_lod{level}.glb';export(obj,path)
  result['lods'][level]['glb']=path.name;result['lods'][level]['bytes']=path.stat().st_size
  result['lods'][level]['dimensions']=list(obj.dimensions)
  obj.hide_set(True);obj.hide_render=True
 if spec['key']=='pine':
  for index in [1,2]:
   for level,source_lod in enumerate(lods):
    obj=make_variant(source_lod,index);path=outdir/f'pine_variant{index}_lod{level}.glb';export(obj,path)
    result['variants'].append({'variant':index,'level':level,'glb':path.name,'triangles':tri_count(obj),'dimensions':list(obj.dimensions)})
    obj.hide_set(True);obj.hide_render=True
  stump=create_stump(spec['height']);export(stump,outdir/'pine_stump.glb');result['stump']={'glb':'pine_stump.glb','triangles':tri_count(stump)};stump.hide_set(True);stump.hide_render=True
 result['collision_note']='Use a simple proxy, never render-mesh collision.'
 result['team_mask_note']='Separate grayscale texture for flag/banner/blue shield; preserve roof/stone/gold crest.' if spec['key']=='town_center' else None
 result['integration_status']='Staging only; no game files changed.'
 cam=render_setup(scene,spec['height']);floor=add_floor(scene,spec['height']*4)
 for view,direction in [('front',(0,-3,1.0)),('back',(0,3,1.0)),('three_quarter',(2,-3,1.5))]:
  lods[0].hide_set(False);lods[0].hide_render=False
  shot(scene,cam,ART/f'{spec["key"]}-{view}.png',(0,0,spec['height']*.5),spec['height'],direction)
 for level,obj in enumerate(lods):
  obj.hide_set(False);obj.hide_render=False;obj.location.x=(level-1)*spec['height']*.95
 scene.render.resolution_x=1500;scene.render.resolution_y=700
 shot(scene,cam,ART/f'{spec["key"]}-lods.png',(0,0,spec['height']*.48),spec['height'],(0,-3,1),spec['height']*3.2)
 for level,obj in enumerate(lods):obj.location.x=0;obj.hide_set(level!=0);obj.hide_render=level!=0
 # Save a clean authoring scene: review lights/camera retained, no high-poly copy.
 bpy.data.objects.remove(floor,do_unlink=True)
 activate(lods[0]);bpy.ops.wm.save_as_mainfile(filepath=str(outdir/f'{spec["key"]}_prepared.blend'))
 assert hashlib.sha256(source.read_bytes()).hexdigest()==source_hash,'Source changed'
 (outdir/'manifest.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
 all_results.append(result);log('asset_done',json.dumps(result))
(ART/'build-results.json').write_text(json.dumps(all_results,indent=2),encoding='utf-8')
log('DONE')
