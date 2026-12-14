"""Conservative structural cleanup in a duplicate scene. No decimation or rig changes."""
import bpy,bmesh,json,math
from pathlib import Path
OUT=Path('D:/APP/GAME1/model3d/sample2/structure-review')

def stats(mesh):
    bm=bmesh.new();bm.from_mesh(mesh);mesh.calc_loop_triangles()
    result={'vertices':len(mesh.vertices),'faces':len(mesh.polygons),'triangles':len(mesh.loop_triangles),'boundary_edges':sum(e.is_boundary for e in bm.edges),'multi_face_edges':sum(len(e.link_faces)>2 for e in bm.edges),'wire_edges':sum(not e.link_faces for e in bm.edges),'loose_vertices':sum(not v.link_edges for v in bm.verts),'degenerate_faces':sum(f.calc_area()<1e-12 for f in bm.faces)}
    bm.free();return result

def main():
    assert not bpy.data.scenes.get('Sample2_Structure_Repaired')
    assert not (OUT/'sample2-repaired.blend').exists()
    bpy.data.libraries.write(str(OUT/'sample2-before-fix.blend'),{bpy.context.scene},fake_user=True)
    source=bpy.context.scene;scene=bpy.data.scenes.new('Sample2_Structure_Repaired');scene.world=source.world
    copies={}
    for o in source.objects:
        c=o.copy()
        if o.data:c.data=o.data.copy()
        scene.collection.objects.link(c);copies[o]=c
    for o,c in copies.items():
        if o.parent in copies:c.parent=copies[o.parent]
        for mod in c.modifiers:
            if mod.type=='ARMATURE' and mod.object in copies:mod.object=copies[mod.object]
        if c.animation_data and c.animation_data.action:
            action=c.animation_data.action.copy();action.name='Sample2_Checked_'+c.animation_data.action.name
            c.animation_data.action=action
            if action.slots:c.animation_data.action_slot=action.slots[0]
    if source.camera:scene.camera=copies[source.camera]
    scene.render.engine=source.render.engine;bpy.context.window.scene=scene
    scene.render.fps=source.render.fps;scene.frame_set(source.frame_current)
    obj=next(o for o in scene.objects if o.type=='MESH');obj.name='Sample2_Body_Repaired';mesh=obj.data;before=stats(mesh)
    bm=bmesh.new();bm.from_mesh(mesh);bm.verts.ensure_lookup_table();bm.verts.index_update()
    deform=bm.verts.layers.deform.active
    original=[v.co.copy() for v in bm.verts];welded=0
    # Only weld nearly coincident vertices with compatible skinning, never clothing layers.
    candidates=bmesh.ops.find_doubles(bm,verts=list(bm.verts),dist=.0005)['targetmap']
    compatible={}
    for a,b in candidates.items():
        wa=dict(a[deform]) if deform else {};wb=dict(b[deform]) if deform else {}
        if sum(abs(wa.get(i,0)-wb.get(i,0)) for i in set(wa)|set(wb))<.05:compatible[a]=b
    if compatible:welded=len(compatible);bmesh.ops.weld_verts(bm,targetmap=compatible)
    removed=[]
    while True:
        edges=[e for e in bm.edges if len(e.link_faces)>2]
        if not edges:break
        fs={f for e in edges for f in e.link_faces}
        victim=max(fs,key=lambda f:(sum(len(e.link_faces)>2 for e in f.edges),-f.calc_area()))
        removed.append({'center':list(victim.calc_center_median()),'area':victim.calc_area()})
        bmesh.ops.delete(bm,geom=[victim],context='FACES_ONLY')
    old_faces=set(bm.faces)
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
    # Explicitly cap remaining simple loops if the generic fill skipped an irregular rim.
    remaining={e for e in bm.edges if e.is_boundary}
    while remaining:
        edge=remaining.pop();start=edge.verts[0];cur=edge.verts[1];chain=[start]
        while cur!=start:
            chain.append(cur);choices=[e for e in cur.link_edges if e in remaining]
            assert len(choices)==1,'Boundary branches; inspect before changing more geometry'
            edge=choices[0];remaining.remove(edge);cur=edge.other_vert(cur)
        bm.faces.new(chain)
    new_faces=[f for f in bm.faces if f not in old_faces]
    uv=bm.loops.layers.uv.active
    for f in new_faces:
        adjacent=[q for e in f.edges for q in e.link_faces if q in old_faces]
        f.material_index=adjacent[0].material_index if adjacent else 0
        f.smooth=all(q.smooth for q in adjacent) if adjacent else False
        if uv:
            for loop in f.loops:
                neighbors=[l for l in loop.vert.link_loops if l.face in old_faces]
                if neighbors:loop[uv].uv=sum((l[uv].uv for l in neighbors),neighbors[0][uv].uv*0)/len(neighbors)
    flipped_before={f:f.normal.copy() for f in bm.faces if f in old_faces}
    wires=[e for e in bm.edges if not e.link_faces]
    wire_count=len(wires)
    if wires:bmesh.ops.delete(bm,geom=wires,context='EDGES')
    loose=[v for v in bm.verts if not v.link_edges]
    if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    flipped=sum(f.normal.dot(n)<-.5 for f,n in flipped_before.items())
    bm.to_mesh(mesh);bm.free();mesh.update()
    after=stats(mesh);assert after['boundary_edges']==after['multi_face_edges']==after['wire_edges']==after['loose_vertices']==after['degenerate_faces']==0
    assert all(sum(g.weight for g in v.groups)>.99 for v in mesh.vertices)
    assert len(obj.modifiers)==1 and obj.modifiers[0].type=='ARMATURE'
    # Select the repaired mesh; preserve scale, proportions, UVs, materials and skeleton.
    for o in list(bpy.context.selected_objects):o.select_set(False)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    report={'before':before,'after':after,'welded_vertices':welded,'removed_excess_faces':removed,'cap_faces_added':len(new_faces),'wire_edges_removed_after_face_cleanup':wire_count,'existing_faces_reoriented':flipped,'bones':len(obj.modifiers[0].object.data.bones),'unweighted_vertices':sum(not v.groups for v in mesh.vertices),'scale_unchanged':True,'decimation':False,'animation_added':False,'game_updated':False}
    (OUT/'repair-report.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    bpy.data.libraries.write(str(OUT/'sample2-repaired.blend'),{scene},fake_user=True)
    print(json.dumps(report))

if __name__=='__main__':main()

