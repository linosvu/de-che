"""Original RTS siege workshop and monastery, shared opaque vertex palette."""
import bpy,bmesh,json,math,struct
from pathlib import Path
ROOT=Path('D:/APP/GAME1')
WOOD=(.23,.115,.047,0);PLANK=(.36,.21,.095,0);STONE=(.30,.29,.26,0)
WALL=(.58,.48,.32,0);DARK=(.08,.055,.031,0);METAL=(.30,.35,.38,0)
TEAM=(.47,.16,.065,1);ROOF=(.30,.105,.045,0);BRASS=(.54,.35,.08,0)

def wheel(b,x,y,z,r,n):
    coords=[(xx,y+r*math.cos(i*math.tau/n),z+r*math.sin(i*math.tau/n)) for xx in [x-.065,x+.065] for i in range(n)]
    b.poly(coords,[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],WOOD)

def workshop(b,lod):
    # Tall open assembly shed; a half-built siege frame occupies the right bay.
    for x in [-2.15,0,2.15]:
        for y in [.30,2.05]:b.box((x,y,1.30),(.18,.18,2.60),WOOD)
    b.box((0,2.12,1.05),(4.30,.14,2.10),PLANK)
    for y in [.30,2.05]:b.box((0,y,2.57),(4.55,.20,.20),WOOD)
    b.prism([(-2.48,2.62),(0,3.48),(0,3.34),(-2.48,2.48)],1.15,2.45,WOOD)
    b.prism([(0,3.48),(2.48,2.62),(2.48,2.48),(0,3.34)],1.15,2.45,WOOD)
    b.box((0,-.11,2.57),(4.90,.09,.19),TEAM)
    if lod<2:
        for x in [-2.15,0,2.15]:b.beam((x,.30,2.03),(x,.82,2.57),.12,WOOD)
        for x in [-1.45,-.72,.72,1.45]:b.beam((x,-.03,2.70+(2.48-abs(x))*.345),(x,2.33,2.70+(2.48-abs(x))*.345),.035,PLANK)
    # Siege chassis with raised throwing arm, broad enough to read from camera.
    b.box((1.03,.80,.48),(1.25,1.95,.18),PLANK)
    n=8 if lod==0 else (6 if lod==1 else 4)
    for x in [.31,1.75]:
        for y in [.10,1.49]:wheel(b,x,y,.31,.31,n)
    for x in [.56,1.49]:
        b.beam((x,.03,.58),(x,.84,1.73),.13,WOOD)
        b.beam((x,1.65,.58),(x,.84,1.73),.13,WOOD)
    b.box((1.03,.84,1.67),(1.16,.18,.18),METAL)
    b.beam((1.03,1.45,.86),(1.03,-.22,2.25),.14,WOOD)
    b.box((1.03,-.24,2.26),(.49,.37,.14),DARK)
    # Workbench, beams, spare wheels and carpenter's saw in the open foreground.
    b.box((-1.22,-.95,.87),(1.70,.69,.16),PLANK)
    for x in [-1.88,-.57]:b.box((x,-.95,.42),(.13,.51,.84),WOOD)
    if lod<2:
        b.box((-1.22,-.95,1.0),(.91,.25,.09),METAL)
        b.box((-1.79,-.98,1.04),(.14,.40,.14),WOOD)
    for i in range(3 if lod==0 else 1):b.box((-.95+i*.26,1.22,.22),(.20,1.50,.44),PLANK)
    wheel(b,-2.28,-1.91,.51,.49,n)
    if lod<2:wheel(b,-1.84,-1.91,.43,.41,n)
    # Crossed timber/hammer emblem and stack of finished beams.
    if lod<2:
        b.box((-1.06,.17,1.94),(.59,.07,.61),TEAM)
        b.beam((-1.25,.10,1.72),(-.88,.10,2.15),.06,METAL)
        b.box((-.90,.10,2.12),(.31,.09,.14),METAL)
    for i in range(2):b.box((1.10+i*.37,-1.79,.16),(.28,1.42,.32),PLANK)

def monastery(b,lod):
    # A compact chapel with side bell tower. No square foundation tile.
    b.box((-.46,.35,.16),(3.24,3.65,.32),STONE)
    b.box((-.46,.43,1.42),(2.99,3.33,2.24),WALL)
    b.prism([(-2.21,2.58),(-.46,3.54),(-.46,3.40),(-2.21,2.44)],.43,3.94,ROOF)
    b.prism([(-.46,3.54),(1.29,2.58),(1.29,2.44),(-.46,3.40)],.43,3.94,ROOF)
    # Recessed arched doorway as simple opaque geometry.
    b.prism([(-1.05,.32),(.13,.32),(.13,1.62),(-.12,1.93),(-.46,2.08),(-.80,1.93),(-1.05,1.62)],-1.27,.04,DARK)
    b.prism([(-.95,.33),(.03,.33),(.03,1.58),(-.20,1.85),(-.46,1.97),(-.72,1.85),(-.95,1.58)],-1.30,.045,WOOD)
    b.box((-.46,-1.60,.13),(1.42,.67,.26),STONE)
    b.box((-.46,-1.88,.06),(1.70,.37,.12),STONE)
    if lod<2:
        for x in [-1.85,.93]:b.box((x,.35,1.28),(.22,3.50,2.20),STONE)
        for y in [-.40,.87]:
            b.box((-1.975,y,1.62),(.035,.43,.88),DARK)
            b.box((-1.999,y,1.62),(.035,.055,.91),BRASS)
    # Bell tower, open belfry and metal bell; visible at every LOD.
    b.box((1.86,1.11,1.46),(1.10,1.34,2.92),WALL)
    b.box((1.86,1.11,2.94),(1.29,1.52,.16),STONE)
    for x in [1.36,2.36]:
        for y in [.49,1.73]:b.box((x,y,3.37),(.13,.13,.83),STONE)
    b.box((1.86,1.11,3.83),(1.36,1.58,.17),STONE)
    b.poly([(1.12,.26,3.90),(2.60,.26,3.90),(2.60,1.96,3.90),(1.12,1.96,3.90),(1.86,1.11,4.48)],
           [(0,3,2,1),(0,1,4),(1,2,4),(2,3,4),(3,0,4)],ROOF)
    b.rings((1.86,1.11),[(3.10,.30),(3.18,.27),(3.44,.19),(3.51,.11)],8 if lod==0 else 6,BRASS)
    b.box((1.86,1.11,3.66),(.055,.055,.35),WOOD)
    # Small cross finial and cloth banner for ownership.
    b.box((-.46,.25,3.73),(.07,.07,.49),BRASS)
    b.box((-.46,.25,3.81),(.33,.07,.065),BRASS)
    b.prism([(1.37,2.48),(2.26,2.48),(2.26,1.72),(1.81,1.49),(1.37,1.72)],.403,.025,TEAM)
    if lod<2:
        b.box((1.81,.38,2.06),(.08,.025,.51),BRASS)
        b.box((1.81,.38,2.17),(.34,.025,.08),BRASS)
        # Courtyard relic pedestal, decorative only, no gameplay relic entity.
        b.box((1.70,-1.10,.14),(.72,.72,.28),STONE)
        b.box((1.70,-1.10,.58),(.28,.28,.64),STONE)
        b.box((1.70,-1.10,.95),(.55,.48,.12),BRASS)
    # Low courtyard edges remain open in front, no blocking visual gate.
    for x in [-2.48,2.48]:b.box((x,-1.02,.25),(.16,2.70,.50),STONE)
    if lod==0:
        for x in [-2.48,2.48]:
            for y in [-2.37,.33]:b.box((x,y,.36),(.26,.26,.72),STONE)

def build():
    helper={'__name__':'geometry'}
    exec(compile((ROOT/'model3d/tools/build_tower_market.py').read_text(encoding='utf8'),'build_tower_market.py','exec'),helper,helper)
    results={}
    for kind,fn in [('siege_workshop',workshop),('monastery',monastery)]:
        out=ROOT/f'model3d/{kind}/runtime-prepared';name=kind+'_Runtime_v1'
        assert not bpy.data.scenes.get(name) and not (out/f'{kind}_prepared.blend').exists()
        out.mkdir(parents=True,exist_ok=True)
        scene=bpy.data.scenes.new(name);bpy.context.window.scene=scene
        mat=bpy.data.materials.new(kind+'_Palette');mat.use_nodes=True;mat.use_backface_culling=True
        bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
        vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
        report=[]
        for lod in range(3):
            b=helper['Builder']();fn(b,lod)
            bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
            assert all(f.calc_area()>1e-12 for f in b.bm.faces)
            mesh=bpy.data.meshes.new(f'{kind}_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
            obj=bpy.data.objects.new(f'{kind}_LOD{lod}',mesh);scene.collection.objects.link(obj)
            for other in scene.objects:other.select_set(False)
            obj.select_set(True);bpy.context.view_layer.objects.active=obj
            option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
            path=out/f'{kind}_lod{lod}.glb'
            bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
            data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
            assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
            report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
            obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
        bpy.data.libraries.write(str(out/f'{kind}_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
        (out/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],godot_runtime_verified=False,lods=report),indent=2),encoding='utf8')
        results[kind]=report
    print(json.dumps(results))
if __name__=='__main__':build()
