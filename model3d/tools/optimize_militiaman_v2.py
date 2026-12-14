"""Prepare the user's repaired militia; keep their silhouette and equipment.
Run after source-original/source-repaired snapshots have been saved via Blender MCP.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/militiaman/user-rework-v2'
PALETTE={'team':(.043,.141,.456),'skin':(.54,.29,.14),'hair':(.095,.048,.024),'linen':(.68,.62,.49),'leather':(.19,.094,.043),'pants':(.105,.073,.048),'wood':(.29,.145,.057),'iron':(.30,.34,.35)}

def close(bm):
    for iteration in range(100):
        bad=[e for e in bm.edges if len(e.link_faces)>2]
        if not bad:break
        faces={f for e in bad for f in e.link_faces}
        victim=max(faces,key=lambda f:(sum(len(e.link_faces)>2 for e in f.edges),-f.calc_area()))
        bmesh.ops.delete(bm,geom=[victim],context='FACES_ONLY')
    loose=[e for e in bm.edges if not e.link_faces]
    if loose:bmesh.ops.delete(bm,geom=loose,context='EDGES')
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
    remaining={e for e in bm.edges if e.is_boundary}
    while remaining:
        e=remaining.pop();start=e.verts[0];chain=[start];cur=e.verts[1]
        while cur!=start:
            chain.append(cur);choices=[q for q in cur.link_edges if q in remaining]
            assert len(choices)==1,'Non-loop boundary'
            edge=choices[0];remaining.remove(edge);cur=edge.other_vert(cur)
        bm.faces.new(chain)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)

def remove_flat_shells(bm):
    todo=set(bm.verts);remove=[]
    while todo:
        seed=todo.pop();group={seed};stack=[seed]
        while stack:
            v=stack.pop()
            for e in v.link_edges:
                q=e.other_vert(v)
                if q in todo:todo.remove(q);group.add(q);stack.append(q)
        faces={f for v in group for f in v.link_faces};volume=0.0
        for f in faces:
            vs=list(f.verts)
            for i in range(1,len(vs)-1):volume+=vs[0].co.dot(vs[i].co.cross(vs[i+1].co))/6
        if len(group)<4 or len(faces)<4 or abs(volume)<1e-9:remove.extend(group)
    if remove:bmesh.ops.delete(bm,geom=remove,context='VERTS')

def main():
    assert not bpy.data.scenes.get('Militiaman_User_Optimized_v2')
    base=bpy.data.objects.get('Militia_Repaired_Base')
    if base is None:
        with bpy.data.libraries.load(str(OUT/'source-repaired.blend'),link=False) as (available,loaded):
            loaded.objects=[name for name in available.objects if name=='Militia_Repaired_Base']
        base=next((o for o in loaded.objects if o),None)
    assert base,'The repaired source snapshot is required'
    scene=bpy.data.scenes.new('Militiaman_User_Optimized_v2');bpy.context.window.scene=scene
    # Identify connected source components before cutting body articulation seams.
    # Stable traversal, independent of mesh element indices.
    bm=bmesh.new();bm.from_mesh(base.data);todo=set(bm.verts);components=[]
    while todo:
        seed=todo.pop();group={seed};stack=[seed]
        while stack:
            v=stack.pop()
            for e in v.link_edges:
                q=e.other_vert(v)
                if q in todo:todo.remove(q);group.add(q);stack.append(q)
        components.append(group)
    components.sort(key=len,reverse=True)
    pieces=[]
    for ci,group in enumerate(components):
        faces={f for v in group for f in v.link_faces};verts=list(group);mapping={v:i for i,v in enumerate(verts)}
        mesh=bpy.data.meshes.new('Militia_Component');mesh.from_pydata([tuple(v.co) for v in verts],[],[[mapping[v] for v in f.verts] for f in faces]);mesh.update()
        cb=bmesh.new();cb.from_mesh(mesh);bpy.data.meshes.remove(mesh)
        if ci==0:
            for co,no in [((.145,0,.78),(1,0,.05)),((-.10,0,.78),(-1,0,.05)),((0,0,.39),(0,0,1)),((.03,0,0),(1,0,0))]:
                bmesh.ops.bisect_plane(cb,geom=list(cb.verts)+list(cb.edges)+list(cb.faces),dist=1e-6,plane_co=co,plane_no=no)
            groups={i:[] for i in range(5)}
            for f in cb.faces:
                x,y,z=f.calc_center_median()
                if z>.35 and x>.145+.05*(.78-z):part=4
                elif z>.35 and x<-.10-.05*(.78-z):part=3
                elif z<.39:part=1 if x<.03 else 2
                else:part=0
                groups[part].append(f)
        else:
            center=sum((v.co for v in cb.verts),Vector())/len(cb.verts)
            groups={3 if center.x<0 else 4:list(cb.faces)}
        for part,faceset in groups.items():
            if not faceset:continue
            verts=list({v for f in faceset for v in f.verts});mapping={v:i for i,v in enumerate(verts)}
            mesh=bpy.data.meshes.new('Militia_Part');mesh.from_pydata([tuple(v.co) for v in verts],[],[[mapping[v] for v in f.verts] for f in faceset]);mesh.update()
            pb=bmesh.new();pb.from_mesh(mesh);close(pb)
            bmesh.ops.triangulate(pb,faces=list(pb.faces));close(pb);pb.to_mesh(mesh);pb.free()
            pieces.append((part,ci,mesh))
        cb.free()
    bm.free()
    mat=bpy.data.materials.new('Militia_User_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='Col';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    objects=[];report=[];scale=1.77/.99951171875
    for lod,ratio in enumerate([.48,.28,.15]):
        combined_v=[];combined_f=[];metadata=[]
        for part,ci,source in pieces:
            mesh=source.copy();obj=bpy.data.objects.new('Militia_Decimate_Part',mesh);scene.collection.objects.link(obj);bpy.context.view_layer.objects.active=obj
            mod=obj.modifiers.new('Conservative silhouette reduction','DECIMATE');mod.ratio=ratio
            bpy.ops.object.modifier_apply(modifier=mod.name)
            mesh=obj.data;pb=bmesh.new();pb.from_mesh(mesh)
            bmesh.ops.dissolve_degenerate(pb,edges=list(pb.edges),dist=1e-7)
            close(pb);bmesh.ops.triangulate(pb,faces=list(pb.faces));close(pb);remove_flat_shells(pb);pb.to_mesh(mesh);pb.free();mesh.update()
            offset=len(combined_v);combined_v.extend([tuple((v.co-Vector((0,.125,0)))*scale) for v in mesh.vertices])
            for p in mesh.polygons:
                x,y,z=p.center;team=False
                if ci>0:
                    color='wood' if part==3 else 'iron'
                    if part==3 and p.normal.y<-.3 and abs(x+.17)<.045:color='team';team=True
                elif part in [1,2]:color='leather' if z<.205 else 'pants'
                elif part in [3,4]:
                    color='linen' if z>.69 else ('leather' if z>.48 else 'skin')
                elif z>.95:color='hair'
                elif z>.82:color='skin'
                elif .56<z<.605:color='leather'
                else:color='team';team=True
                combined_f.append(tuple(offset+i for i in p.vertices));metadata.append((part,team,color))
            bpy.data.objects.remove(obj,do_unlink=True);bpy.data.meshes.remove(mesh)
        mesh=bpy.data.meshes.new(f'Militiaman_User_LOD{lod}');mesh.from_pydata(combined_v,[],combined_f);mesh.update()
        # Keep identical ground contact and height across manually authored LODs.
        low=min(v.co.z for v in mesh.vertices);high=max(v.co.z for v in mesh.vertices)
        for v in mesh.vertices:v.co.z=(v.co.z-low)*1.77/(high-low)
        mesh.update()
        colors=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');uv=mesh.uv_layers.new(name='UVMap');tags=mesh.uv_layers.new(name='RigidPart')
        for p,(part,team,color) in zip(mesh.polygons,metadata):
            for i in p.loop_indices:
                colors.data[i].color=(*PALETTE[color],1);uv.data[i].uv=(.5,.5);tags.data[i].uv=(part,1-float(team))
            p.use_smooth=True
        mesh.color_attributes.active_color=colors;mesh.materials.append(mat)
        # Split normals at hard creases, average the near-coplanar triangulation.
        normals=bmesh.new();normals.from_mesh(mesh)
        for e in normals.edges:e.smooth=e.is_manifold and e.calc_face_angle()<math.radians(45)
        normals.to_mesh(mesh);normals.free();mesh.update()
        obj=bpy.data.objects.new(f'Militiaman_User_LOD{lod}',mesh);scene.collection.objects.link(obj);objects.append(obj)
        for selected in list(bpy.context.selected_objects):selected.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        bpy.ops.export_scene.gltf(filepath=str(OUT/f'militiaman_lod{lod}.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_normals=True,export_texcoords=True,export_materials='EXPORT',export_animations=False)
        raw=(OUT/f'militiaman_lod{lod}.glb').read_bytes();g=json.loads(raw[20:20+struct.unpack_from('<I',raw,12)[0]]);p=g['meshes'][0]['primitives'][0]
        check=bmesh.new();check.from_mesh(mesh);nm=sum(not e.is_manifold for e in check.edges);check.free();assert nm==0
        report.append(dict(lod=lod,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(raw),nonmanifold_edges=nm))
        obj.hide_set(lod>0);obj.hide_render=lod>0
    for part,ci,mesh in pieces:bpy.data.meshes.remove(mesh)
    manifest=dict(height=1.77,source_triangles=1085,lods=report,godot_runtime_verified=False,source_backup='source-original.blend',repaired_source='source-repaired.blend')
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    bpy.data.libraries.write(str(OUT/'militiaman_optimized.blend'),{scene},fake_user=True)
    print(json.dumps(manifest))

if __name__=='__main__':main()
