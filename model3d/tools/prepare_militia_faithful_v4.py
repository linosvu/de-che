"""Repair original user mesh without slicing or collapsing close-LOD silhouette."""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/militiaman/faithful-v4'

def repair(bm):
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0016)
    removed=0
    while any(len(e.link_faces)>2 for e in bm.edges):
        fs={f for e in bm.edges if len(e.link_faces)>2 for f in e.link_faces}
        f=max(fs,key=lambda f:(sum(len(e.link_faces)>2 for e in f.edges),-len(f.verts),-f.calc_area()))
        bmesh.ops.delete(bm,geom=[f],context='FACES_ONLY');removed+=1
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-7)
    bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
    remaining={e for e in bm.edges if e.is_boundary};holes=0
    while remaining:
        e=remaining.pop();start=e.verts[0];chain=[start];cur=e.verts[1]
        while cur!=start:
            chain.append(cur);choices=[q for q in cur.link_edges if q in remaining];assert len(choices)==1
            e=choices[0];remaining.remove(e);cur=e.other_vert(cur)
        bm.faces.new(chain);holes+=1
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    return removed

def main():
    OUT.mkdir(exist_ok=True);assert not bpy.data.scenes.get('Militiaman_Faithful_v4')
    src=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    scene=bpy.data.scenes.new('Militiaman_Faithful_v4');bpy.context.window.scene=scene
    bm=bmesh.new();bm.from_mesh(src.data);removed=repair(bm)
    # Preserve connected body; no plane cuts across clothing or joints.
    todo=set(bm.verts);components=[]
    while todo:
        seed=todo.pop();group={seed};stack=[seed]
        while stack:
            v=stack.pop()
            for e in v.link_edges:
                q=e.other_vert(v)
                if q in todo:todo.remove(q);group.add(q);stack.append(q)
        components.append(group)
    components.sort(key=len,reverse=True);sources=[]
    for group in components:
        vs=list(group);mapping={v:i for i,v in enumerate(vs)};fs={f for v in vs for f in v.link_faces}
        mesh=bpy.data.meshes.new('Faithful_Source_Component');mesh.from_pydata([tuple(v.co) for v in vs],[],[[mapping[v] for v in f.verts] for f in fs]);mesh.update();sources.append(mesh)
    bm.free()
    palette={'team':(.043,.141,.456),'skin':(.54,.29,.14),'hair':(.095,.048,.024),'linen':(.68,.62,.49),'leather':(.19,.094,.043),'pants':(.105,.073,.048),'wood':(.29,.145,.057),'iron':(.30,.34,.35)}
    mat=bpy.data.materials.new('Militia_Faithful_Palette');mat.use_nodes=True
    bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='Col';mat.node_tree.links.new(vc.outputs['Color'],bs.inputs['Base Color'])
    report=[]
    for lod,ratio in enumerate([1.0,.68,.42]):
        vertices=[];faces=[];attrs=[]
        for ci,source in enumerate(sources):
            obj=bpy.data.objects.new('Faithful_Temp',source.copy());scene.collection.objects.link(obj);bpy.context.view_layer.objects.active=obj
            if lod and ci==0:
                mod=obj.modifiers.new('Distance_LOD_Only','DECIMATE');mod.decimate_type='DISSOLVE';mod.angle_limit=math.radians(8 if lod==1 else 18);bpy.ops.object.modifier_apply(modifier=mod.name)
            mesh=obj.data
            mesh.update();offset=len(vertices)
            vertices.extend([tuple((v.co-Vector((0,.125,0)))*(1.77/.99951171875)) for v in mesh.vertices])
            center=sum((v.co for v in mesh.vertices),Vector())/len(mesh.vertices)
            for p in mesh.polygons:
                x,y,z=p.center
                if ci:
                    part=3 if center.x<0 else 4;color='wood' if part==3 else 'iron'
                    team=part==3 and p.normal.y<-.3 and abs(x+.17)<.045
                    if team:color='team'
                else:
                    part=4 if x>.145+.05*(.78-z) and z>.35 else (3 if x<-.10-.05*(.78-z) and z>.35 else (1 if x<.03 else 2) if z<.39 else 0)
                    team=False
                    if z>.955:color='hair'
                    elif z>.815:color='skin'
                    elif part in [3,4]:color='linen' if z>.68 else ('skin' if z<.48 else 'leather')
                    elif z<.21:color='leather'
                    elif z<.42:color='pants'
                    elif .565<z<.595:color='leather'
                    else:color='team';team=True
                faces.append(tuple(offset+i for i in p.vertices));attrs.append((part,team,color))
            bpy.data.objects.remove(obj,do_unlink=True);bpy.data.meshes.remove(mesh)
        mesh=bpy.data.meshes.new(f'Militiaman_User_LOD{lod}');mesh.from_pydata(vertices,[],faces);mesh.update()
        low=min(v.co.z for v in mesh.vertices);high=max(v.co.z for v in mesh.vertices)
        for v in mesh.vertices:v.co.z=(v.co.z-low)*1.77/(high-low)
        col=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');uv=mesh.uv_layers.new(name='UVMap');tags=mesh.uv_layers.new(name='RigidPart')
        for p,(part,team,color) in zip(mesh.polygons,attrs):
            p.use_smooth=True
            for li in p.loop_indices:col.data[li].color=(*palette[color],1);uv.data[li].uv=(.5,.5);tags.data[li].uv=(part,1-float(team))
        mesh.color_attributes.active_color=col;mesh.materials.append(mat)
        normals=bmesh.new();normals.from_mesh(mesh)
        for e in normals.edges:e.smooth=e.is_manifold and e.calc_face_angle()<math.radians(55)
        assert all(e.is_manifold for e in normals.edges)
        normals.to_mesh(mesh);normals.free();mesh.update();mesh.calc_loop_triangles()
        o=bpy.data.objects.new(f'Militiaman_User_LOD{lod}',mesh);scene.collection.objects.link(o)
        report.append({'lod':lod,'triangles':len(mesh.loop_triangles),'vertices':len(mesh.vertices),'boundary_edges':0,'nonmanifold_edges':0})
        o.hide_set(lod>0);o.hide_render=lod>0
    for mesh in sources:bpy.data.meshes.remove(mesh)
    bpy.data.libraries.write(str(OUT/'militiaman_optimized.blend'),{scene},fake_user=True)
    (OUT/'repair-manifest.json').write_text(json.dumps({'source_triangles':1085,'removed_faces':removed,'lods':report,'close_lod_decimated':False,'body_sliced':False},indent=2),encoding='utf8')
    print(json.dumps(report))

if __name__=='__main__':main()
