"""Build manual trial LODs from foot-corrected sample2, validate before export."""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/sample2/lod-trial'

def main():
    OUT.mkdir(exist_ok=True);assert not bpy.data.scenes.get('Sample2_LOD_Trial')
    source=bpy.data.scenes['Sample2_Feet_Checked'];src=next(o for o in source.objects if o.type=='MESH');srcrig=src.modifiers[0].object
    scene=bpy.data.scenes.new('Sample2_LOD_Trial');scene.world=source.world;scene.render.fps=24;scene.frame_start=1;scene.frame_end=57
    rig=srcrig.copy();rig.data=srcrig.data.copy();scene.collection.objects.link(rig);rig.name='Sample2_LOD_Rig'
    action=srcrig.animation_data.action.copy();action.name='Sample2_LOD_Walk';rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
    bpy.context.window.scene=scene;rig.data.pose_position='REST'
    objects=[];report=[]
    for lod,ratio in enumerate([.56,.24,.12]):
        o=src.copy();o.data=src.data.copy();scene.collection.objects.link(o);o.name=f'Sample2_LOD{lod}';o.parent=rig
        for mod in list(o.modifiers):o.modifiers.remove(mod)
        bpy.context.view_layer.objects.active=o
        dec=o.modifiers.new('Distance reduction','DECIMATE');dec.ratio=ratio;bpy.ops.object.modifier_apply(modifier=dec.name)
        m=o.data
        # Imported split normals are invalid after topology reduction.
        custom=m.attributes.get('custom_normal')
        if custom:m.attributes.remove(custom)
        clean=bmesh.new();clean.from_mesh(m)
        # Irregular source cap ngons can triangulate into small boundary flaps.
        # Remove only a triangle with two exposed sides and one three-face edge.
        removed=0
        while True:
            flaps=[f for f in clean.faces if len(f.verts)==3 and sum(e.is_boundary for e in f.edges)==2 and any(len(e.link_faces)>2 for e in f.edges)]
            if not flaps:break
            bmesh.ops.delete(clean,geom=[flaps[0]],context='FACES_ONLY');removed+=1
        wires=[e for e in clean.edges if not e.link_faces]
        if wires:bmesh.ops.delete(clean,geom=wires,context='EDGES')
        loose=[v for v in clean.verts if not v.link_edges]
        if loose:bmesh.ops.delete(clean,geom=loose,context='VERTS')
        bmesh.ops.recalc_face_normals(clean,faces=list(clean.faces));clean.to_mesh(m);clean.free()
        m.validate(verbose=False,clean_customdata=False)
        thin=bmesh.new();thin.from_mesh(m);todo=set(thin.verts);discard=[]
        while todo:
            seed=todo.pop();group={seed};stack=[seed]
            while stack:
                v=stack.pop()
                for e in v.link_edges:
                    q=e.other_vert(v)
                    if q in todo:todo.remove(q);group.add(q);stack.append(q)
            fs={f for v in group for f in v.link_faces}
            if len(group)<4 or len(fs)<4:discard.extend(group)
        if discard:bmesh.ops.delete(thin,geom=discard,context='VERTS')
        for f in thin.faces:f.smooth=True
        for e in thin.edges:e.smooth=e.is_manifold and e.calc_face_angle()<math.radians(55)
        thin.to_mesh(m);thin.free();m.update();m.calc_loop_triangles()
        # Normalize interpolated weights without changing side membership.
        for v in m.vertices:
            weights=[(g.group,g.weight) for g in v.groups if g.weight>1e-5];weights.sort(key=lambda p:p[1],reverse=True);weights=weights[:4]
            total=sum(w for g,w in weights);assert total>0
            for g in list(v.groups):o.vertex_groups[g.group].remove([v.index])
            for g,w in weights:o.vertex_groups[g].add([v.index],w/total,'REPLACE')
        bm=bmesh.new();bm.from_mesh(m)
        stats={'lod':lod,'triangles':len(m.loop_triangles),'vertices':len(m.vertices),'triangulation_flaps_removed':removed,'boundary_edges':sum(e.is_boundary for e in bm.edges),'multi_face_edges':sum(len(e.link_faces)>2 for e in bm.edges),'nonmanifold_vertices':sum(not v.is_manifold for v in bm.verts),'degenerate_faces':sum(f.calc_area()<1e-12 for f in bm.faces)}
        bm.free()
        bvh=BVHTree.FromPolygons([v.co for v in m.vertices],[tuple(p.vertices) for p in m.polygons])
        distances=sorted(bvh.find_nearest(v.co)[3] for v in src.data.vertices)
        stats['surface_error_max_source_units']=max(distances);stats['surface_error_p95_source_units']=distances[int(.95*len(distances))]
        arm=o.modifiers.new('Original corrected rig','ARMATURE');arm.object=rig;objects.append(o);report.append(stats)
    rig.data.pose_position='POSE';scene.frame_set(1)
    # Each LOD gets the same corrected walk plus its own small ground compensation.
    for lod,o in enumerate(objects):
        if lod:
            r=rig.copy();r.data=rig.data.copy();scene.collection.objects.link(r);r.name=f'Sample2_LOD{lod}_Rig'
            a=action.copy();a.name=f'Sample2_LOD{lod}_Walk';r.animation_data.action=a;r.animation_data.action_slot=a.slots[0]
            o.parent=r;o.modifiers[0].object=r
        r=o.parent;hips=r.pose.bones['mixamorig:Hips'];samples=[]
        for sample in range(225):
            fr=1+sample*.25;scene.frame_set(int(fr),subframe=fr-int(fr));bpy.context.view_layer.update()
            ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
            low=min((ev.matrix_world@v.co).z for v in em.vertices if o.data.vertices[v.index].co.z<.22);ev.to_mesh_clear()
            samples.append((fr,hips.location.copy(),.0005-low))
        for fr,location,lift in samples:
            hips.location=location+r.data.bones[hips.name].matrix_local.to_3x3().inverted()@Vector((0,0,lift));hips.keyframe_insert('location',frame=fr)
        for layer in r.animation_data.action.layers:
            for strip in layer.strips:
                for slot in r.animation_data.action.slots:
                    bag=strip.channelbag(slot)
                    if bag:
                        for fc in bag.fcurves:
                            if fc.data_path=='pose.bones["mixamorig:Hips"].location':
                                for k in fc.keyframe_points:k.interpolation='LINEAR'
    # Every quarter frame includes heel/toe lift phases and interpolation.
    for o,stats in zip(objects,report):
        m=o.data;feet=[v.index for v in m.vertices if v.co.z<.22];ground=[];maxstretch=1.0;wrong=0
        for i in feet:
            side='Left' if m.vertices[i].co.x>0 else 'Right'
            opposite='Right' if side=='Left' else 'Left'
            wrong+=sum(g.weight for g in m.vertices[i].groups if o.vertex_groups[g.group].name.startswith('mixamorig:'+opposite))
        for sample in range(225):
            fr=1+sample*.25;scene.frame_set(int(fr),subframe=fr-int(fr));bpy.context.view_layer.update()
            ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
            ground.append(min((ev.matrix_world@em.vertices[i].co).z for i in feet))
            for e in m.edges:
                a,b=e.vertices
                if m.vertices[a].co.z>=.22 or m.vertices[b].co.z>=.22:continue
                length=(m.vertices[a].co-m.vertices[b].co).length
                if length>.005:maxstretch=max(maxstretch,(em.vertices[a].co-em.vertices[b].co).length/length)
            ev.to_mesh_clear()
        stats.update(ground_min_source_units=min(ground),ground_max_source_units=max(ground),max_foot_edge_stretch_ratio=maxstretch,validation_samples=225)
    scene.frame_set(1)
    for lod,o in enumerate(objects):
        o.hide_set(False);o.parent.hide_set(False)
        assert report[lod]['boundary_edges']==report[lod]['multi_face_edges']==report[lod]['nonmanifold_vertices']==0
        assert report[lod]['max_foot_edge_stretch_ratio']<2
        for selected in list(bpy.context.selected_objects):selected.select_set(False)
        o.select_set(True);o.parent.select_set(True);bpy.context.view_layer.objects.active=o.parent
        mode=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_animation_mode'].enum_items if e.name=='Active actions merged')
        path=OUT/f'sample2_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_animations=True,export_animation_mode=mode,export_frame_range=True,export_force_sampling=True,export_materials='EXPORT',export_normals=True,export_texcoords=True,export_skins=True)
        raw=path.read_bytes();g=json.loads(raw[20:20+struct.unpack_from('<I',raw,12)[0]]);p=g['meshes'][0]['primitives'][0]
        report[lod]['export_triangles']=g['accessors'][p['indices']]['count']//3
        report[lod]['render_vertices']=g['accessors'][p['attributes']['POSITION']]['count'];report[lod]['glb_bytes']=len(raw)
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1
    for lod,o in enumerate(objects):o.hide_set(lod>0);o.hide_render=lod>0;o.parent.hide_set(lod>0)
    manifest={'source':'model3d/sample2/foot-fix/sample2-feet-corrected.blend','source_triangles':2518,'lods':report,'game_production_changed':False}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    bpy.data.libraries.write(str(OUT/'sample2-three-lods.blend'),{scene},fake_user=True)
    print(json.dumps(manifest))

if __name__=='__main__':main()
