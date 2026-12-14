import bpy,bmesh,json
from pathlib import Path
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/stone-wall/v2';OUT.mkdir(parents=True,exist_ok=True)
assert not (OUT/'wall_modules_v2.blend').exists()
h={'__name__':'wall_helpers'};p=ROOT/'model3d/tools/build_tower_market.py';exec(compile(p.read_text(encoding='utf8'),str(p),'exec'),h)
s=bpy.data.scenes.new('StoneWall_Modules_v2');bpy.context.window.scene=s
m=bpy.data.materials.new('WallPaletteV2');m.use_nodes=True
bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.95
vc=m.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';m.node_tree.links.new(vc.outputs['Color'],bs.inputs['Base Color'])
stone=(.29,.31,.29,0);light=(.43,.44,.39,0);dark=(.16,.18,.17,0);report=[]
for state in ['intact','damaged','rubble']:
 for part in ['pier','arm']:
  for lod in range(3):
   b=h['Builder']();d=state=='damaged';r=state=='rubble'
   if part=='pier':
    height=.34 if r else (2.35 if d else 2.75)
    b.rings((0,0),[(0,.52),(.16,.52),(.24,.4),(height,.34)],8 if lod<2 else 4,stone)
    if not r:
     b.rings((0,0),[(height,.45),(height+.14,.45)],8 if lod<2 else 4,light)
     if not d:
      for x,y in [(-.25,-.25),(.25,-.25),(.25,.25),(-.25,.25)]:b.box((x,y,height+.30),(.24,.24,.32),light)
     if lod<2:b.box((0,-.353,1.7),(.23,.025,.42),(.25,.25,.25,1))
   elif r:
    for i in range(3 if lod==0 else 2):b.box((.22+i*.28,(-1 if i%2 else 1)*.12,.12),(.34,.38,.24),stone)
   else:
    b.box((.5,0,.13),(1,.72,.26),dark);b.box((.5,0,.9 if d else 1.24),(1,.48,1.54 if d else 2.22),stone)
    b.box((.5,0,1.77 if d else 2.4),(1,.65,.18),light)
    for x in [.24] if d else [.24,.78]:b.box((x,0,2.0 if d else 2.68),(.30,.64,.40),light)
    if lod==0:
     for z in [.6,1.2] if d else [.6,1.2,1.8]:
      for side in [-1,1]:b.box((.5,side*.247,z),(1,.018,.035),dark)
   bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces));assert all(e.is_manifold for e in b.bm.edges)
   mesh=bpy.data.meshes.new(f'{part}_{state}_{lod}');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(m)
   o=bpy.data.objects.new(mesh.name,mesh);s.collection.objects.link(o)
   for old in bpy.context.selected_objects:old.select_set(False)
   o.select_set(True);bpy.context.view_layer.objects.active=o
   name=f'{part}_{state}_lod{lod}.glb';option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
   bpy.ops.export_scene.gltf(filepath=str(OUT/name),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_vertex_color=option,export_vertex_color_name='HousePalette')
   report.append({'file':name,'triangles':len(mesh.polygons)});o.hide_set(True);o.hide_render=True
s.objects['pier_intact_0'].hide_set(False);s.objects['pier_intact_0'].hide_render=False
bpy.data.libraries.write(str(OUT/'wall_modules_v2.blend'),{s},fake_user=True,compress=True)
(OUT/'manifest.json').write_text(json.dumps({'version':2,'modules':report,'textures':0},indent=2));print(json.dumps(report))
