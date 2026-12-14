"""Outdoor forge: stone hearth/chimney, anvil, bellows and tool rack.
One mesh/material per LOD; alpha 0=base, .5=embers, 1=team cloth.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/blacksmith/runtime-prepared'
SCENE='Blacksmith_Outdoor_v1'
STONE=(.25,.245,.23,0);DARK=(.055,.045,.035,0);WOOD=(.23,.115,.047,0)
STEEL=(.30,.35,.39,0);EDGE=(.45,.49,.51,0);LEATHER=(.25,.12,.055,0)
EMBER=(.8,.15,.015,.5);TEAM=(.47,.16,.065,1)
def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'blacksmith_outdoor.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Blacksmith_Outdoor_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='ForgePalette'
    mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();col=bm.loops.layers.float_color.new('ForgePalette')
        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for indices in faces:
                f=bm.faces.new([vs[i] for i in indices]);f.smooth=False
                for loop in f.loops:loop[col]=rgba
        def box(c,s,rgba):
            x,y,z=c;a,b,d=[v*.5 for v in s]
            poly([(x+i*a,y+j*b,z+k*d) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def beam(a,b,w,rgba):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,1,0))).normalized()*w*.5;v=axis.cross(u).normalized()*w*.5
            poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def prism(outline,y,depth,rgba):
            n=len(outline);coords=[(x,yy,z) for yy in [y-depth*.5,y+depth*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)
        # Freestanding stone hearth, open at front and on top. No building/roof.
        box((-.90,.95,.36),(1.90,1.64,.72),STONE)
        box((-.90,.95,.745),(1.62,1.36,.07),DARK)
        for x in [-1.79,-.01]:box((x,1.05,1.03),(.18,1.45,.62),STONE)
        box((-.90,1.72,1.15),(1.90,.22,.86),STONE)
        # Chimney masonry behind the exposed coals, with a dark open mouth.
        box((-.90,1.54,1.94),(.76,.62,1.80),STONE)
        for x in [-1.30,-.50]:box((x,1.54,2.91),(.16,.82,.20),STONE)
        for y in [1.18,1.90]:box((-.90,y,2.91),(.64,.16,.20),STONE)
        box((-.90,1.54,2.825),(.63,.58,.025),DARK)
        if lod==0:
            for z in [.25,.52]:
                for x in [-1.50,-.92,-.34]:box((x,.115,z),(.52,.028,.028),DARK)
            for z in [1.45,1.90,2.35]:box((-.90,1.215,z),(.73,.02,.022),DARK)
        # Low-poly coals: emission uses shared shader, no light/particles per forge.
        for i in range(6 if lod==0 else (4 if lod==1 else 2)):
            x=-1.48+(i%3)*.48;y=.55+int(i/3)*.50
            prism([(x-.13,.80),(x,.93),(x+.18,.84),(x+.10,.77)],y,.30,EMBER)
        # Bellows next to hearth.
        prism([(.16,.46),(.22,.74),(.91,.64),(1.14,.50),(.86,.36)],1.10,.52,LEATHER)
        box((.60,1.10,.76),(.82,.57,.075),WOOD)
        beam((.18,1.10,.52),(-.13,1.10,.82),.10,STEEL)
        if lod<2:
            for x in [.32,.58,.84]:box((x,.82,.55),(.035,.025,.25),DARK)
        # Anvil silhouette on timber block: foot, waist, broad steel face and horn.
        box((-.50,-.95,.30),(.72,.70,.60),WOOD)
        prism([(-.98,.62),(-.05,.62),(-.18,.79),(-.34,.89),(-.38,1.08),(-.78,1.08),(-.80,.86)],-.95,.42,STEEL)
        box((-.52,-.95,1.12),(1.16,.51,.16),EDGE)
        prism([(.06,1.20),(.65,1.12),(.12,1.02),(.02,1.02)],-.95,.27,STEEL)
        # Hammer resting on the anvil, readable as one broad metal head and handle.
        beam((-.90,-1.12,1.25),(-.12,-.87,1.25),.055,WOOD)
        box((-.88,-1.12,1.29),(.17,.35,.20),STEEL)
        # Tool rack, team-colored apron and spare tongs at right rear.
        for x in [1.42,2.32]:box((x,.75,.88),(.11,.13,1.76),WOOD)
        box((1.87,.75,1.64),(1.10,.14,.12),WOOD)
        prism([(1.48,1.58),(1.94,1.58),(1.98,.90),(1.74,.76),(1.45,.92)],.65,.035,TEAM)
        if lod<2:
            for x in [2.08,2.22]:beam((x,.58,1.57),(x-.04,.58,.94),.035,STEEL)
        # Quench trough and metal stock, no water transparency.
        box((1.58,-.85,.20),(.92,.82,.40),WOOD)
        box((1.58,-.85,.415),(.73,.63,.035),(.055,.11,.13,0))
        if lod==0:
            for z in [.10,.31]:
                for x in [1.10,2.06]:box((x,-.85,z),(.025,.84,.035),STEEL)
        for i in range(3 if lod<2 else 1):box((1.26+i*.26,-1.83,.09),(.20,.65,.18),STEEL)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'Blacksmith_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'Blacksmith_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'blacksmith_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='ForgePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'blacksmith_outdoor.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],outdoor=True,alpha='base=0 ember=.5 team=1',lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
