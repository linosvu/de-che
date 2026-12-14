"""RTS mining supply camp, 4x4 footprint; timber canopy, ore cart, pickaxes.
No actual mine opening or ground tile: usable beside stone or gold deposits.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/mining_camp/runtime-prepared'
SCENE='MiningCamp_Runtime_v1'
WOOD=(.23,.115,.047,0);PLANK=(.36,.21,.095,0);DARK=(.10,.065,.038,0)
STEEL=(.34,.40,.45,0);ROCK=(.27,.29,.30,0);GOLD=(.60,.39,.075,0)
TEAM=(.47,.16,.065,1)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'mining_camp_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    material=bpy.data.materials.new('MiningCamp_Palette');material.use_nodes=True;material.use_backface_culling=True
    bsdf=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=material.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette'
    material.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('HousePalette')
        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for indices in faces:
                f=bm.faces.new([vs[i] for i in indices]);f.smooth=False
                for loop in f.loops:loop[color]=rgba
        def box(c,s,rgba):
            x,y,z=c;a,b,d=[v*.5 for v in s]
            poly([(x+i*a,y+j*b,z+k*d) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                 [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def beam(a,b,width,rgba):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,1,0))).normalized()*width*.5;v=axis.cross(u).normalized()*width*.5
            poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def prism(outline,y,depth,rgba):
            n=len(outline);coords=[(x,yy,z) for yy in [y-depth*.5,y+depth*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)
        def rock(x,y,z,r,rgba):
            poly([(x-r,y-r*.65,z),(x+r*.8,y-r*.7,z),(x+r,y+r*.5,z),(x-r*.7,y+r*.7,z),
                  (x-r*.45,y-r*.35,z+r*.8),(x+r*.4,y-r*.2,z+r),(x+r*.35,y+r*.35,z+r*.7)],
                 [(0,3,2,1),(0,1,5,4),(1,2,6,5),(2,3,6),(3,0,4,6),(4,5,6)],rgba)
        # A compact gabled canopy: heavier frame than the logging lean-to.
        for x in [-1.43,1.43]:
            for y in [-.15,1.40]:box((x,y,.96),(.19,.19,1.92),WOOD)
        for y in [-.15,1.40]:box((0,y,1.91),(3.13,.20,.20),WOOD)
        prism([(-1.72,1.95),(0,2.55),(0,2.43),(-1.72,1.83)],.63,2.18,PLANK)
        prism([(0,2.55),(1.72,1.95),(1.72,1.83),(0,2.43)],.63,2.18,PLANK)
        box((0,-.49,1.94),(3.40,.08,.17),TEAM)
        if lod<2:
            for x in [-1.43,1.43]:
                beam((x,-.15,1.44),(x,.26,1.90),.12,WOOD)
                beam((x,1.40,1.44),(x,1.0,1.90),.12,WOOD)
        # Backboard for tools and ore sorting table.
        box((0,1.45,.86),(2.74,.11,.68),DARK)
        box((.61,.90,.68),(1.28,.66,.12),PLANK)
        if lod<2:
            for x in [.10,1.12]:box((x,.90,.32),(.12,.46,.64),WOOD)
        rock(.35,.93,.74,.22,ROCK);rock(.80,.90,.74,.18,GOLD)
        # Ore cart in foreground, open rim; no animated wheels or extra nodes.
        box((-.68,-.88,.37),(1.04,1.18,.16),DARK)
        for x in [-1.20,-.16]:box((x,-.88,.65),(.09,1.22,.49),PLANK)
        for y in [-1.49,-.27]:box((-.68,y,.65),(1.12,.09,.49),PLANK)
        if lod==0:
            for z in [.51,.76]:
                for x in [-1.255,-.105]:box((x,-.88,z),(.025,1.21,.035),STEEL)
        sides=8 if lod==0 else (6 if lod==1 else 4)
        for x in [-1.29,-.07]:
            for y in [-1.20,-.53]:
                coords=[(xx,y+.22*math.cos(i*math.tau/sides),.23+.22*math.sin(i*math.tau/sides)) for xx in [x-.055,x+.055] for i in range(sides)]
                poly(coords,[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]+[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)],STEEL)
        rock(-.85,-1.10,.84,.28,ROCK);rock(-.43,-.72,.84,.24,ROCK)
        if lod<2:rock(-.65,-.80,1.00,.16,GOLD)
        # Distinct ore stockpile to the right.
        for x,y,z,r in [( .72,-.80,0,.33),(1.29,-.60,0,.29),(.98,-.38,.14,.29)]:rock(x,y,z,r,ROCK)
        if lod==0:rock(1.22,-.95,0,.19,GOLD)
        # Prominent crossed pickaxes on front frame, visible from RTS camera.
        for flip in [-1,1]:
            beam((flip*.35,-.30,1.05),(flip*-.35,-.30,1.72),.065,WOOD)
            cx=flip*-.35
            prism([(cx-.38,1.68),(cx-.13,1.83),(cx+.16,1.79),(cx+.37,1.63),(cx+.07,1.68),(cx-.10,1.71)],-.30,.06,STEEL)
        if lod<2:
            # A spare shovel leaning on the right post.
            beam((1.58,-1.30,.38),(1.36,-.92,1.25),.055,WOOD)
            prism([(1.43,.08),(1.67,.08),(1.73,.30),(1.58,.44),(1.40,.30)],-1.32,.055,STEEL)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'MiningCamp_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(material);mesh.update()
        obj=bpy.data.objects.new(f'MiningCamp_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'mining_camp_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'mining_camp_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[4,4],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
