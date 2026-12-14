"""Authoring modules from the foot-corrected full-detail source.
No new cuts, simplification, skinning changes or production game edits.
"""
import bpy,bmesh,json,math
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/sample2/modules-v2'

def main():
    OUT.mkdir(exist_ok=True);assert not bpy.data.scenes.get('Sample2_Modules_V2_Assembled')
    source=bpy.data.scenes.get('Sample2_Feet_Checked');assert source
    obj=next(o for o in source.objects if o.type=='MESH');srcrig=obj.modifiers[0].object
    s=bpy.data.scenes.new('Sample2_Modules_V2_Assembled');s.world=source.world;s.render.fps=24;s.frame_start=1;s.frame_end=57
    rig=srcrig.copy();rig.data=srcrig.data.copy();s.collection.objects.link(rig);rig.name='Sample2_Modular_V2_Rig'
    a=srcrig.animation_data.action.copy();a.name='Sample2_Modular_V2_Walk';rig.animation_data.action=a;rig.animation_data.action_slot=a.slots[0]
    bpy.context.window.scene=s
    m=obj.data
    audit=json.loads((ROOT/'model3d/sample2/partition-analysis/uv-topology-audit.json').read_text(encoding='utf8'))
    face_island={int(k):v for k,v in audit['face_island'].items()}
    assert set(face_island)==set(range(len(m.polygons))), 'Source face layout changed since analysis'
    island_slots={1:'Pants',2:'Skirt',3:'ShirtSleeves',4:'Hair',5:'Boot_R',6:'Boot_L',7:'Belt',8:'Boot_L',9:'Boot_R',10:'ShirtSleeves',11:'ShirtSleeves',12:'Bracer_L',13:'Bracer_R',14:'HeadNeck',15:'UpperArm_R',16:'UpperArm_L',17:'Hand_R',18:'Hand_L',19:'Belt',20:'Boot_L',21:'Boot_R',22:'Boot_L',23:'Boot_R',24:'HeadNeck',25:'Boot_L',26:'Boot_R',27:'Belt',28:'ShirtSleeves',29:'ShirtSleeves',30:'Belt',31:'HeadNeck',32:'HeadNeck',33:'HeadNeck',34:'HeadNeck',35:'HeadNeck',36:'HeadNeck',37:'Hair'}
    # Verify the saved audit still describes the full-detail source before using face IDs.
    for island in audit['islands']:
        faces=[i for i,j in face_island.items() if j==island['id']]
        assert len(faces)==island['faces']
        coords=[m.vertices[v].co for i in faces for v in m.polygons[i].vertices]
        for axis in range(3):
            assert abs(min(v[axis] for v in coords)-island['bounds'][0][axis])<1e-5
            assert abs(max(v[axis] for v in coords)-island['bounds'][1][axis])<1e-5
    partitions={}
    for p in m.polygons:
        slot=island_slots[face_island[p.index]]
        partitions.setdefault(slot,[]).append(p.index)
    assert len(partitions)==14 and sum(map(len,partitions.values()))==len(m.polygons)

    # Store source IDs to make the seam contract and assembly checks reproducible.
    source_mesh=m.copy();bm=bmesh.new();bm.from_mesh(source_mesh);bm.verts.ensure_lookup_table();bm.faces.ensure_lookup_table()
    vid=bm.verts.layers.int.new('SourceVertex');fid=bm.faces.layers.int.new('SourceFace')
    for i,v in enumerate(bm.verts):v[vid]=i
    for i,f in enumerate(bm.faces):f[fid]=i
    bm.to_mesh(source_mesh);bm.free()
    original_normals={p.index:[tuple(m.corner_normals[li].vector) for li in p.loop_indices] for p in m.polygons}
    modules=[];manifest=[];members={};total_tris=0
    for kind,face_ids in sorted(partitions.items()):
        data=source_mesh.copy();bm=bmesh.new();bm.from_mesh(data);fl=bm.faces.layers.int['SourceFace']
        drop=[f for f in bm.faces if f[fl] not in set(face_ids)]
        bmesh.ops.delete(bm,geom=drop,context='FACES')
        loose=[v for v in bm.verts if not v.link_faces]
        if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
        bm.to_mesh(data);bm.free();data.update()
        module=obj.copy();module.data=data;module.name='S2V2_'+kind;module.parent=rig;s.collection.objects.link(module)
        for mod in module.modifiers:
            if mod.type=='ARMATURE':mod.object=rig
        # Preserve source corner normals exactly, including duplicated seam vertices.
        face_attr=data.attributes['SourceFace'];vert_attr=data.attributes['SourceVertex'];normals=[]
        for p in data.polygons:
            source_id=face_attr.data[p.index].value
            source_poly=m.polygons[source_id];source_corners={m.loops[li].vertex_index:tuple(m.corner_normals[li].vector) for li in source_poly.loop_indices}
            for li in p.loop_indices:
                source_vertex=vert_attr.data[data.loops[li].vertex_index].value;normals.append(source_corners[source_vertex])
        data.normals_split_custom_set(normals)
        module['module_slot']=kind;module['source']='sample2-feet-corrected.blend';module['seam_rule']='Shared source vertex IDs must retain position, weights and normals'
        data.calc_loop_triangles();total_tris+=len(data.loop_triangles)
        bm=bmesh.new();bm.from_mesh(data);boundary=sum(e.is_boundary for e in bm.edges);bad=sum(len(e.link_faces)>2 for e in bm.edges);bm.free();assert bad==0
        ids=[vert_attr.data[v.index].value for v in data.vertices]
        for i in ids:members.setdefault(i,[]).append(kind)
        manifest.append({'slot':kind,'object':module.name,'vertices':len(data.vertices),'faces':len(data.polygons),'triangles':len(data.loop_triangles),'boundary_edges_at_seams':boundary})
        modules.append(module)
    bpy.data.meshes.remove(source_mesh)
    m.calc_loop_triangles();assert total_tris==len(m.loop_triangles)
    max_error=0;uv_error=0;weight_error=0
    for module in modules:
        data=module.data;va=data.attributes['SourceVertex'];fa=data.attributes['SourceFace']
        for v in data.vertices:
            src=m.vertices[va.data[v.index].value];wa={g.group:g.weight for g in v.groups};wb={g.group:g.weight for g in src.groups}
            weight_error=max(weight_error,sum(abs(wa.get(g,0)-wb.get(g,0)) for g in set(wa)|set(wb)))
        for p in data.polygons:
            sp=m.polygons[fa.data[p.index].value];lookup={m.loops[li].vertex_index:li for li in sp.loop_indices}
            for li in p.loop_indices:
                vi=va.data[data.loops[li].vertex_index].value
                uv_error=max(uv_error,(data.uv_layers.active.data[li].uv-m.uv_layers.active.data[lookup[vi]].uv).length)
    frames=(source.frame_current,s.frame_current)
    try:
        for fr in range(1,58):
            bpy.context.window.scene=source;source.frame_set(fr);bpy.context.view_layer.update()
            ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh();reference=[ev.matrix_world@v.co for v in em.vertices];ev.to_mesh_clear()
            bpy.context.window.scene=s;s.frame_set(fr);bpy.context.view_layer.update()
            for module in modules:
                ev=module.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh();va=module.data.attributes['SourceVertex']
                max_error=max(max_error,max((ev.matrix_world@v.co-reference[va.data[v.index].value]).length for v in em.vertices));ev.to_mesh_clear()
    finally:
        source.frame_set(frames[0]);bpy.context.window.scene=s;s.frame_set(1);bpy.context.view_layer.update()
    assert max_error<1e-6 and weight_error<1e-6 and uv_error<1e-6
    seams=[]
    for i,slots in members.items():
        if len(slots)>1:seams.append({'source_vertex':i,'position':list(m.vertices[i].co),'modules':slots,'weights':[(obj.vertex_groups[g.group].name,g.weight) for g in m.vertices[i].groups]})
    rig.data.pose_position='REST';bpy.context.view_layer.update()
    for o in list(bpy.context.selected_objects):o.select_set(False)
    torso=next(o for o in modules if o['module_slot']=='ShirtSleeves');torso.select_set(True);bpy.context.view_layer.objects.active=torso
    manifest_data={'source':'model3d/sample2/foot-fix/sample2-feet-corrected.blend','modules':manifest,'total_triangles':total_tris,'sum_module_vertices':sum(len(o.data.vertices) for o in modules),'source_vertices':len(m.vertices),'bones':len(rig.data.bones),'walk_frames_verified':57,'max_animated_assembly_error':max_error,'max_weight_difference':weight_error,'max_uv_difference':uv_error,'shared_seam_vertices':len(seams),'boundary_caps_added':False,'game_updated':False,'lods_split':False}
    (OUT/'manifest.json').write_text(json.dumps(manifest_data,indent=2),encoding='utf8');(OUT/'seam-contract.json').write_text(json.dumps(seams,indent=2),encoding='utf8')
    bpy.data.libraries.write(str(OUT/'sample2-modular-library.blend'),{s},fake_user=True)
    print(json.dumps(manifest_data))

if __name__=='__main__':main()

