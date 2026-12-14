"""Original RTS university: central hall, side classrooms, scholar tower, books.
Single opaque vertex-colored mesh per LOD, no ground tile or prop nodes.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/university/runtime-prepared';SCENE='University_Runtime_v1'
WALL=(.57,.48,.33,0);STONE=(.34,.33,.29,0);TRIM=(.45,.43,.37,0)
WOOD=(.23,.115,.047,0);ROOF=(.29,.095,.04,0);DARK=(.07,.065,.05,0)
PAPER=(.65,.58,.39,0);BRASS=(.52,.34,.09,0);TEAM=(.47,.16,.065,1)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'university_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    helper={'__name__':'university_geometry'}
    exec(compile((ROOT/'model3d/tools/build_tower_market.py').read_text(encoding='utf8'),'build_tower_market.py','exec'),helper,helper)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('University_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        b=helper['Builder']()
        # Central two-storey hall at rear, with projecting side classrooms.
        b.box((0,.95,.13),(2.72,2.84,.26),STONE)
        b.box((0,.95,1.58),(2.46,2.60,2.90),WALL)
        b.prism([(-1.46,3.02),(0,3.90),(0,3.77),(-1.46,2.89)],.95,3.08,ROOF)
        b.prism([(0,3.90),(1.46,3.02),(1.46,2.89),(0,3.77)],.95,3.08,ROOF)
        for cx in [-1.97,1.97]:
            b.box((cx,-.05,.10),(1.55,4.25,.20),STONE)
            b.box((cx,-.05,1.14),(1.39,4.08,2.08),WALL)
            b.prism([(cx-.91,2.20),(cx,2.83),(cx,2.71),(cx-.91,2.08)],-.05,4.50,ROOF)
            b.prism([(cx,2.83),(cx+.91,2.20),(cx+.91,2.08),(cx,2.71)],-.05,4.50,ROOF)
        # Portico: tall stone posts and a small triangular academic pediment.
        for x in [-.83,.83]:
            b.box((x,-.73,1.19),(.18,.20,2.38),TRIM)
            if lod<2:b.box((x,-.73,.14),(.31,.34,.28),STONE)
        b.box((0,-.73,2.39),(1.98,.40,.20),TRIM)
        b.prism([(-1.02,2.49),(1.02,2.49),(0,3.06)],-.73,.40,TRIM)
        b.prism([(-.83,2.52),(.83,2.52),(0,2.95)],-.95,.025,TEAM)
        b.prism([(-.53,.26),(.53,.26),(.53,1.65),(.29,1.95),(0,2.05),(-.29,1.95),(-.53,1.65)],-.363,.04,DARK)
        b.prism([(-.44,.26),(.44,.26),(.44,1.62),(.22,1.87),(0,1.98),(-.22,1.87),(-.44,1.62)],-.39,.04,WOOD)
        b.box((0,-1.05,.10),(1.86,.76,.20),STONE)
        b.box((0,-1.44,.045),(2.10,.37,.09),TRIM)
        # Front/classroom windows and small masonry trim.
        for cx in [-1.97,1.97]:
            b.prism([(cx-.25,.92),(cx+.25,.92),(cx+.25,1.65),(cx,1.88),(cx-.25,1.65)],-2.102,.025,DARK)
            if lod<2:
                b.box((cx,-2.126,1.32),(.045,.025,.78),BRASS)
                b.box((cx,-2.126,1.32),(.52,.025,.045),BRASS)
                for y in [-1.02,.55]:
                    x=cx+(.707 if cx>0 else -.707)
                    b.box((x,y,1.40),(.025,.39,.65),DARK)
        if lod<2:
            for x in [-.72,.72]:b.box((x,-.365,2.63),(.26,.03,.48),DARK)
            b.box((0,.95,2.13),(2.53,2.67,.10),TRIM)
        # Compact scholar's turret behind hall: no bell or religious symbols.
        b.box((0,1.55,3.74),(.75,.82,.60),WALL)
        for x in [-.385,.385]:b.box((x,1.55,3.78),(.025,.24,.34),DARK)
        b.poly([(-.54,1.00,4.05),(.54,1.00,4.05),(.54,2.10,4.05),(-.54,2.10,4.05),(0,1.55,4.66)],
               [(0,3,2,1),(0,1,4),(1,2,4),(2,3,4),(3,0,4)],ROOF)
        b.box((0,1.55,4.78),(.055,.055,.35),WOOD)
        b.prism([(0,4.94),(.64,4.87),(.50,4.60),(0,4.66)],1.55,.025,TEAM)
        # An open book on a low courtyard lectern: primary academic identifier.
        b.box((0,-2.20,.12),(.74,.63,.24),STONE)
        b.box((0,-2.20,.55),(.22,.22,.70),WOOD)
        b.box((0,-2.20,.94),(1.00,.57,.09),WOOD)
        b.prism([(-.44,.99),(0,1.11),(0,1.15),(-.44,1.03)],-2.20,.48,PAPER)
        b.prism([(0,1.11),(.44,.99),(.44,1.03),(0,1.15)],-2.20,.48,PAPER)
        if lod==0:
            for x in [-.30,-.17,.17,.30]:b.box((x,-2.20,1.07-abs(x)*.20),(.015,.34,.012),WOOD)
            # A small scroll chest in courtyard, fully inside footprint.
            b.box((.85,-1.49,.22),(.39,.62,.44),WOOD)
            b.rings((.85,-1.49),[(.45,.11),(.68,.11)],6,PAPER)
        bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
        assert all(f.calc_area()>1e-12 for f in b.bm.faces)
        mesh=bpy.data.meshes.new(f'University_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'University_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'university_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'university_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],godot_runtime_verified=False,lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
