"""Clean a tiny source seam and derive team masks from rebaked albedo+position."""
import bpy,bmesh,json
import numpy as np
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];out=ROOT/'model3d/home/runtime-prepared'
bpy.ops.wm.open_mainfile(filepath=str(out/'town_center_prepared.blend'))
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=1;s.cycles.device='CPU'
manifest=json.loads((out/'manifest.json').read_text());records=[]
for obj in sorted([o for o in s.objects if o.type=='MESH' and o.name.startswith('town_center_LOD')],key=lambda o:o.name):
 level=int(obj.name.rsplit('LOD',1)[1]);mat=obj.data.materials[0]
 bm=bmesh.new();bm.from_mesh(obj.data)
 bad=[e for e in bm.edges if not e.is_manifold]
 if bad:
  # Source has a sub-millimetre normalized sliver/T-junction, not a usable opening.
  bmesh.ops.remove_doubles(bm,verts=list({v for e in bad for v in e.verts}),dist=.006)
  bmesh.ops.dissolve_degenerate(bm,dist=1e-6,edges=list(bm.edges))
 boundary=[e for e in bm.edges if e.is_boundary]
 patch=[]
 if boundary:
  print('CAP_BOUNDARY',level,[[tuple(v.co) for v in e.verts] for e in boundary],flush=True)
  uv=bm.loops.layers.uv.active
  new=bmesh.ops.holes_fill(bm,edges=boundary,sides=3)['faces']
  for face in new:
   for loop in face.loops:
    candidates=[l for l in loop.vert.link_loops if l.face not in new]
    if candidates:loop[uv].uv=candidates[0][uv].uv
   patch.append(face.calc_area())
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);obj.data.update()
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);obj.data.update()
 remaining=sum(not e.is_manifold for e in bm.edges)
 assert remaining==0,remaining
 bm.free()
 albedo=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'albedo' in n.image.name)
 mask=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'team_mask' in n.image.name)
 res=albedo.size[0]
 pos=bpy.data.images.new('Temporary_Position',width=res,height=res,float_buffer=True,alpha=False);pos.colorspace_settings.name='Non-Color'
 temp=bpy.data.materials.new('Temporary_Position');temp.use_nodes=True;ns=temp.node_tree.nodes;links=temp.node_tree.links
 for n in list(ns):ns.remove(n)
 image=ns.new('ShaderNodeTexImage');image.image=pos;ns.active=image
 geometry=ns.new('ShaderNodeNewGeometry');multiply=ns.new('ShaderNodeVectorMath');multiply.operation='MULTIPLY'
 scale=7.8/.97882080078125;multiply.inputs[1].default_value=(1/scale,)*3;links.new(geometry.outputs['Position'],multiply.inputs[0])
 add=ns.new('ShaderNodeVectorMath');add.operation='ADD';add.inputs[1].default_value=(.5,.5,0);links.new(multiply.outputs['Vector'],add.inputs[0])
 emit=ns.new('ShaderNodeEmission');output=ns.new('ShaderNodeOutputMaterial');links.new(add.outputs['Vector'],emit.inputs['Color']);links.new(emit.outputs[0],output.inputs['Surface'])
 obj.data.materials.clear();obj.data.materials.append(temp)
 bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.hide_render=False;obj.select_set(True);bpy.context.view_layer.objects.active=obj
 s.render.bake.use_selected_to_active=False;s.render.bake.margin=max(4,int(res*.008));bpy.ops.object.bake(type='EMIT')
 xyz=np.empty(res*res*4,dtype=np.float32);pos.pixels.foreach_get(xyz);xyz=xyz.reshape(-1,4)
 rgb=np.empty(res*res*4,dtype=np.float32);albedo.pixels.foreach_get(rgb);rgb=rgb.reshape(-1,4)
 x=xyz[:,0]-.5;y=xyz[:,1]-.5;z=xyz[:,2]
 red=(rgb[:,0]>rgb[:,1]*1.25)&(rgb[:,0]>rgb[:,2]*1.25)&(rgb[:,0]>.025)
 blue=(rgb[:,2]>rgb[:,0]*1.3)&(rgb[:,2]>rgb[:,1]*1.05)&(rgb[:,2]>.025)
 gold=(rgb[:,0]>rgb[:,1]*1.15)&(rgb[:,1]>rgb[:,2]*1.5)&(rgb[:,0]>.1)&(z>.38)&(z<.56)&(y<-.235)&(abs(x)<.105)
 # Repair tiny cross-projection blue flecks on the raised gold badge.
 badge_width=.055*np.clip((z-.425)/.035,0,1)
 badge=(z>.425)&(z<.525)&(y<-.276)&(abs(x)<badge_width)
 # Fill small projection holes in the gold islands without changing the stone/roof.
 g=gold.reshape(res,res);expanded=g.copy()
 for dy in range(-3,4):
  for dx in range(-3,4):expanded|=np.roll(g,(dy,dx),(0,1))
 badge|=expanded.ravel()&(z>.39)&(z<.54)&(y<-.25)&(abs(x)<.065)
 if np.any(gold):rgb[badge,:3]=np.median(rgb[gold,:3],axis=0)
 fresh_color=bpy.data.images.new(f'town_center_lod{level}_albedo_final',width=res,height=res,alpha=False)
 fresh_color.colorspace_settings.name='sRGB';fresh_color.pixels.foreach_set(rgb.ravel());fresh_color.update()
 fresh_color.filepath_raw=str(out/f'town_center_lod{level}_albedo.png');fresh_color.file_format='PNG';fresh_color.save();fresh_color.pack()
 for node in mat.node_tree.nodes:
  if node.type=='TEX_IMAGE' and node.image==albedo:node.image=fresh_color
 bpy.data.images.remove(albedo)
 flag=red&(z>.80)
 banner=red&(z>.13)&(z<.50)&(y<-.19)&(abs(x)<.15)
 shield=blue&(z>.38)&(z<.56)&(y<-.235)&(abs(x)<.105)&~badge&~gold
 data=np.zeros((res*res,4),dtype=np.float32);data[:,:3]=(flag|banner|shield)[:,None];data[:,3]=1
 mask.pixels.foreach_set(data.ravel());mask.update();mask.filepath_raw=str(out/f'town_center_lod{level}_team_mask.png');mask.file_format='PNG';mask.save()
 # Repacking an already packed FILE image can keep its original encoded buffer.
 # Load the saved pixels into a fresh datablock before packing the delivery .blend.
 fresh=bpy.data.images.load(mask.filepath_raw,check_existing=False);fresh.colorspace_settings.name='Non-Color';fresh.pack()
 for node in mat.node_tree.nodes:
  if node.type=='TEX_IMAGE' and node.image==mask:node.image=fresh
 bpy.data.images.remove(mask)
 obj.data.materials.clear();obj.data.materials.append(mat);obj.hide_set(True);obj.hide_render=True
 bpy.data.images.remove(pos);bpy.data.materials.remove(temp)
 tris=sum(len(p.vertices)-2 for p in obj.data.polygons);manifest['lods'][level]['triangles']=tris
 records.append({'level':level,'triangles':tris,'filled_faces':len(patch),'patch_areas':patch,'mask_pixels':int(np.count_nonzero(flag|banner|shield))})
s.render.engine='BLENDER_EEVEE'
lod0=bpy.data.objects['town_center_LOD0'];lod0.hide_set(False);lod0.hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(out/'town_center_prepared.blend'))
manifest['mask_method']='Albedo color key + rebaked low-mesh world position; flag/banner/shield only.'
(out/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
(ROOT/'docs/art/static-assets-prepared/mask-and-cap-validation.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
print('STATIC_FINALIZE',json.dumps(records),flush=True)
