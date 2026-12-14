"""Compact RTS stable: two open stalls, paddock, trough and hay.
Static decoration horses are part of building mesh, not gameplay units.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/stable/runtime-prepared'
SCENE='Stable_Runtime_v1'
WOOD=(.23,.115,.047,0);PLANK=(.36,.21,.095,0);WALL=(.58,.43,.26,0)
DARK=(.08,.045,.025,0);HAY=(.47,.36,.09,0);TEAM=(.47,.16,.065,1)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'stable_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Stable_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette'
    mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('HousePalette')
        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for ids in faces:
                f=bm.faces.new([vs[i] for i in ids]);f.smooth=False
                for loop in f.loops:loop[color]=rgba
        def box(c,s,rgba):
            x,y,z=c;a,b,d=[v*.5 for v in s]
            poly([(x+i*a,y+j*b,z+k*d) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                 [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def beam(a,b,w,rgba):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized()
            reference=Vector((1,0,0)) if abs(axis.y)>.95 else Vector((0,1,0))
            u=axis.cross(reference).normalized()*w*.5;v=axis.cross(u).normalized()*w*.5
            poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def prism(outline,y,depth,rgba):
            n=len(outline);coords=[(x,yy,z) for yy in [y-depth*.5,y+depth*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)
        # Two stalls facing the open front yard, with side/back walls.
        box((0,1.68,1.12),(4.15,.14,2.24),WALL)
        for x in [-2.0,0,2.0]:
            box((x,.78,.59),(.12,1.86,1.18),PLANK)
            box((x,-.18,1.12),(.16,.16,2.24),WOOD)
        for x in [-2.0,2.0]:box((x,1.68,1.12),(.16,.16,2.24),WOOD)
        box((0,-.18,2.22),(4.26,.18,.18),WOOD)
        # Broad gable roof; colored fascia provides ownership while timber stays natural.
        prism([(-2.32,2.25),(0,3.14),(0,3.02),(-2.32,2.13)],.79,2.26,WOOD)
        prism([(0,3.14),(2.32,2.25),(2.32,2.13),(0,3.02)],.79,2.26,WOOD)
        box((0,-.39,2.22),(4.60,.085,.18),TEAM)
        if lod<2:
            for x in [-1.52,-.76,.76,1.52]:beam((x,-.32,2.30+(2.32-abs(x))*.385),(x,1.88,2.30+(2.32-abs(x))*.385),.035,PLANK)
            for x in [-2.0,0,2.0]:beam((x,-.18,1.70),(x,.25,2.20),.09,WOOD)
        # Stall half-doors, readable diagonal timber bracing at closer distances.
        for cx in [-1.0,1.0]:
            box((cx,-.25,.57),(1.74,.10,1.04),PLANK)
            if lod<2:
                for z in [.21,.94]:box((cx,-.32,z),(1.78,.06,.10),WOOD)
                beam((cx-.76,-.35,.23),(cx+.76,-.35,.92),.07,WOOD)
        # Two resting horses peeking above the stall doors: chunky, modest detail.
        for cx,coat in [(-1.0,(.28,.12,.045,0)),(1.0,(.14,.085,.045,0))]:
            prism([(cx-.19,.95),(cx+.15,.95),(cx+.22,1.70),(cx+.04,1.87),(cx-.13,1.67)],.04,.35,coat)
            box((cx,-.12,1.77),(.30,.57,.31),coat)
            box((cx,-.45,1.70),(.33,.22,.23),coat)
            box((cx,.22,1.49),(.10,.075,.54),DARK)
            for x in [cx-.10,cx+.10]:prism([(x-.045,1.88),(x,2.10),(x+.05,1.88)],.00,.10,coat)
            if lod==0:
                for x in [cx-.155,cx+.155]:box((x,-.24,1.82),(.025,.04,.035),DARK)
                box((cx,-.51,1.70),(.34,.025,.055),WOOD)
        # Low paddock around front/sides, with 1.5m gap aligned to central exit.
        for x in [-2.48,2.48]:
            for y in [-2.30,-1.20,-.20]:box((x,y,.44),(.11,.11,.88),WOOD)
            for z in ([.34,.69] if lod<2 else [.57]):box((x,-1.25,z),(.08,2.12,.085),WOOD)
        for x in [-.76,.76]:box((x,-2.30,.44),(.11,.11,.88),WOOD)
        for cx in [-1.62,1.62]:
            for z in ([.34,.69] if lod<2 else [.57]):box((cx,-2.30,z),(1.72,.08,.085),WOOD)
        # Hay bales on right; the trough sits clear of the main gate.
        for cx,cy in [(1.77,-1.35),(1.37,-.82)][:2 if lod<2 else 1]:
            box((cx,cy,.28),(.62,.54,.56),HAY)
            if lod==0:
                for x in [cx-.17,cx+.17]:box((x,cy,.29),(.035,.56,.58),WOOD)
        box((-1.70,-1.30,.24),(.62,1.10,.48),WOOD)
        box((-1.70,-1.30,.49),(.45,.92,.025),(.055,.11,.13,0))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'Stable_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'Stable_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'stable_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'stable_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],horses='static mesh decoration only',lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
