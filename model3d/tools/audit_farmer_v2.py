"""Read farmer_v2 in the live Blender; write diagnostics/images outside the game.
Never save the blend or export/import a runtime asset. Pose tests use private copies.
"""
import bpy
import bmesh
import collections
import hashlib
import json
import math
from pathlib import Path
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'model3d/farmer/farmer_v2.blend'
OUT = ROOT / 'docs/art/farmer-v2-audit'
OUT.mkdir(exist_ok=True)
assert Path(bpy.data.filepath).resolve() == SOURCE.resolve(), 'Open farmer_v2 first'
original = bpy.context.scene
source_hash = hashlib.sha256(SOURCE.read_bytes()).hexdigest()
runtime = list((ROOT/'de-che/assets/units/villager').glob('*'))
runtime += [ROOT/'de-che/nodes/WorldRenderer.gd', ROOT/'de-che/nodes/UnitRenderBuffer.cs',
            ROOT/'de-che/nodes/UnitRenderRegistry.cs', ROOT/'de-che/nodes/visuals/UnitVisualCatalog.gd']
hashes = {str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in runtime if p.is_file()}
report = {'source':str(SOURCE), 'sha256':source_hash,'bytes':SOURCE.stat().st_size,
          'source_dirty_at_start':bpy.data.is_dirty,'runtime_hashes':hashes,
          'actions':[a.name for a in bpy.data.actions],'meshes':[],'rigs':[]}

for obj in original.objects:
    if obj.type == 'ARMATURE':
        used = {g.name for o in original.objects if o.type=='MESH' for g in o.vertex_groups}
        report['rigs'].append({'name':obj.name,'bones':len(obj.data.bones),
          'deform_bones':sum(b.use_deform for b in obj.data.bones),
          'bones_without_vertex_group':[b.name for b in obj.data.bones if b.use_deform and b.name not in used],
          'pose_position':obj.data.pose_position,'constraints':sum(len(b.constraints) for b in obj.pose.bones),
          'nonrest_pose':[b.name for b in obj.pose.bones if max(abs(b.matrix_basis[i][j]-float(i==j)) for i in range(4) for j in range(4))>1e-5],
          'bone_rest':{b.name:{'head':list(b.head_local),'tail':list(b.tail_local)} for b in obj.data.bones}})
    if obj.type != 'MESH':continue
    m=obj.data;m.calc_loop_triangles()
    bm=bmesh.new();bm.from_mesh(m)
    seen=set();components=[]
    for v in bm.verts:
        if v in seen:continue
        q=[v];seen.add(v);count=0
        while q:
            w=q.pop();count+=1
            for e in w.link_edges:
                u=e.other_vert(w)
                if u not in seen:seen.add(u);q.append(u)
        components.append(count)
    topology={'boundary_edges':sum(e.is_boundary for e in bm.edges),
      'inconsistent_winding_edges':sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
      'nonmanifold_including_boundary':sum(not e.is_manifold for e in bm.edges),
      'loose_vertices':sum(not v.link_edges for v in bm.verts),
      'zero_area_faces':sum(f.calc_area()<1e-12 for f in bm.faces),
      'quads':sum(len(f.verts)==4 for f in bm.faces),'tris':sum(len(f.verts)==3 for f in bm.faces),
      'ngons':sum(len(f.verts)>4 for f in bm.faces),'components':sorted(components,reverse=True),
      'signed_volume_local':bm.calc_volume(signed=True)}
    before=len(bm.verts);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
    topology['coincident_vertices_1e-6']=before-len(bm.verts);bm.free()
    rig=obj.find_armature()
    deform={g.index for g in obj.vertex_groups if rig and g.name in rig.data.bones and rig.data.bones[g.name].use_deform}
    counts=collections.Counter();unweighted=[];sums=[]
    for v in m.vertices:
        weights=[g.weight for g in v.groups if g.group in deform and g.weight>1e-6]
        counts[len(weights)]+=1
        if not weights:unweighted.append(v.index)
        elif abs(sum(weights)-1)>1e-3:sums.append((v.index,sum(weights)))
    group_use={g.name:sum(any(a.group==g.index and a.weight>1e-6 for a in v.groups) for v in m.vertices) for g in obj.vertex_groups}
    points=[obj.matrix_world@v.co for v in m.vertices]
    materials=[]
    for mat in m.materials:
        nodes=[];bsdf=[]
        if mat.use_nodes:
            nodes=[n.type for n in mat.node_tree.nodes]
            for n in mat.node_tree.nodes:
                if n.type=='BSDF_PRINCIPLED':
                    bsdf.append({key:(list(n.inputs[key].default_value) if key=='Base Color' else n.inputs[key].default_value) for key in ['Base Color','Metallic','Roughness','Alpha']})
        materials.append({'name':mat.name,'use_backface_culling':mat.use_backface_culling,'nodes':nodes,'principled':bsdf})
    report['meshes'].append({'name':obj.name,'vertices':len(m.vertices),'faces':len(m.polygons),
      'triangles':len(m.loop_triangles),'dimensions':list(obj.dimensions),
      'world_bounds_min':list(map(min,zip(*points))),'world_bounds_max':list(map(max,zip(*points))),
      'origin_world':list(obj.matrix_world.translation),'scale':list(obj.scale),
      'uv_layers':[u.name for u in m.uv_layers],'color_layers':[c.name for c in m.color_attributes],
      'smooth_faces':sum(p.use_smooth for p in m.polygons),'materials':materials,
      'topology':topology,'weights':{'influences_histogram':dict(counts),'unweighted':unweighted,
        'non_normalized':sums,'group_use':group_use}})

# Private scene with mesh and rig data copies. Original rest pose and scene remain unchanged.
scene=bpy.data.scenes.new('FarmerV2_Audit_Temporary')
source_mesh=next(o for o in original.objects if o.type=='MESH')
source_rig=source_mesh.find_armature()
rig=source_rig.copy();rig.data=source_rig.data.copy();scene.collection.objects.link(rig)
mesh=source_mesh.copy();mesh.data=source_mesh.data.copy();scene.collection.objects.link(mesh)
mesh.parent=rig
for mod in mesh.modifiers:
    if mod.type=='ARMATURE':mod.object=rig
world=bpy.data.worlds.new('FarmerV2_Audit_World');world.use_nodes=True;scene.world=world
bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.17,.19,.22,1);bg.inputs['Strength'].default_value=.7
cd=bpy.data.cameras.new('FarmerV2_Audit_Camera');cam=bpy.data.objects.new('FarmerV2_Audit_Camera',cd);scene.collection.objects.link(cam);scene.camera=cam;cd.type='ORTHO';cd.ortho_scale=1.35
ld=bpy.data.lights.new('FarmerV2_Audit_Key','AREA');light=bpy.data.objects.new('FarmerV2_Audit_Key',ld);scene.collection.objects.link(light);light.location=(-2,-3,4);ld.energy=400;ld.size=4
light.rotation_euler=(Vector((0,0,.5))-light.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine=original.render.engine;scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
old_scene=bpy.context.window.scene
report['pose_checks']=[]
rig_data=rig.data;mesh_data=mesh.data
try:
    bpy.context.window.scene=scene
    for name,eye in [('front',(0,-3,.6)),('back',(0,3,.6)),('rts',(1.5,-2,3.4))]:
        cam.location=eye;cam.rotation_euler=(Vector((0,0,.5))-cam.location).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True,scene=scene.name)
    # Limited stress poses, not authored clips or an animation approval.
    tests=[('elbow_60',{'mixamorig:LeftForeArm':(0,0,60)}),
           ('knee_60',{'mixamorig:LeftLeg':(60,0,0)}),
           ('shoulder_45',{'mixamorig:LeftArm':(0,0,45)})]
    cam.location=(1.5,-2,1.3);cam.rotation_euler=(Vector((0,0,.5))-cam.location).to_track_quat('-Z','Y').to_euler()
    for name,pose in tests:
        for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
        for bone,angles in pose.items():
            pb=rig.pose.bones[bone];pb.rotation_mode='XYZ';pb.rotation_euler=[math.radians(a) for a in angles]
        bpy.context.view_layer.update()
        ev=mesh.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
        ratios=[]
        for e in mesh.data.edges:
            a,b=e.vertices;rest=(mesh.data.vertices[a].co-mesh.data.vertices[b].co).length
            if rest>1e-5:ratios.append((em.vertices[a].co-em.vertices[b].co).length/rest)
        report['pose_checks'].append({'name':name,'local_bone_rotation_degrees':pose,
          'max_edge_length_ratio':max(ratios),'edges_over_2x_rest':sum(r>2 for r in ratios)})
        ev.to_mesh_clear()
        scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True,scene=scene.name)
finally:
    bpy.context.window.scene=old_scene
    for ob in list(scene.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.scenes.remove(scene)
    bpy.data.meshes.remove(mesh_data);bpy.data.armatures.remove(rig_data)
    bpy.data.cameras.remove(cd);bpy.data.lights.remove(ld);bpy.data.worlds.remove(world)

assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==source_hash
assert all(hashlib.sha256((ROOT/p).read_bytes()).hexdigest()==h for p,h in hashes.items())
report['source_and_runtime_unchanged']=True
(OUT/'audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
for item in report['meshes']:print('MESH_AUDIT',json.dumps(item,ensure_ascii=False))
print('POSE_CHECKS',json.dumps(report['pose_checks']))
print('UNCHANGED',report['source_and_runtime_unchanged'])
