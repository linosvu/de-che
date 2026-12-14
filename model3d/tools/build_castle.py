"""Original compact RTS castle: curtain walls, four crenellated towers, keep.
Single opaque mesh/material per LOD; 8x8 gameplay footprint, no ground tile.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/castle/runtime-prepared';SCENE='Castle_Runtime_v1'
STONE=(.31,.305,.28,0);TRIM=(.40,.39,.35,0);DARK=(.065,.055,.043,0)
WOOD=(.23,.115,.047,0);ROOF=(.27,.085,.035,0);TEAM=(.47,.16,.065,1);BRASS=(.52,.34,.09,0)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'castle_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    helper={'__name__':'castle_geometry'}
    exec(compile((ROOT/'model3d/tools/build_tower_market.py').read_text(encoding='utf8'),'build_tower_market.py','exec'),helper,helper)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Castle_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.92
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        b=helper['Builder']()
        # Central keep: raised above walls, roof and banner form a clear silhouette.
        b.box((0,.65,.16),(3.36,3.18,.32),TRIM)
        b.box((0,.65,2.86),(3.05,2.90,5.40),STONE)
        b.box((0,.65,5.53),(3.32,3.15,.22),TRIM)
        b.poly([(-1.88,-1.08,5.62),(1.88,-1.08,5.62),(1.88,2.38,5.62),(-1.88,2.38,5.62),(-.65,.65,6.96),(.65,.65,6.96)],
               [(0,3,2,1),(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)],ROOF)
        b.box((0,.65,7.13),(.075,.075,.67),WOOD)
        b.prism([(0,7.43),(1.05,7.35),(.84,6.97),(0,7.03)],.65,.035,TEAM)
        # Keep front windows and ownership banner, no transparent glass.
        for x in [-.90,.90]:
            b.prism([(x-.16,3.85),(x+.16,3.85),(x+.16,4.53),(x,4.73),(x-.16,4.53)],-.818,.035,DARK)
        b.prism([(-.35,5.15),(.35,5.15),(.35,4.37),(0,4.12),(-.35,4.37)],-.84,.035,TEAM)
        if lod<2:
            for y in [0,1.30]:b.box((1.538,y,4.20),(.028,.24,.68),DARK)
            for z in [1.25,3.30]:b.box((0,.65,z),(3.11,2.96,.10),TRIM)
        # Curtain walls enclose courtyard without an extra rectangular soil platform.
        b.box((0,2.83,1.72),(5.70,.46,3.44),STONE)
        for x in [-2.83,2.83]:b.box((x,0,1.72),(.46,5.70,3.44),STONE)
        for x in [-1.92,1.92]:b.box((x,-2.83,1.72),(1.78,.46,3.44),STONE)
        # True doorway gap under a shallow polygonal stone arch.
        b.box((0,-2.83,3.12),(2.10,.50,.64),STONE)
        b.prism([(-1.05,2.12),(-1.05,2.80),(0,2.80),(-.50,2.62),(-.78,2.38)],-2.83,.50,TRIM)
        b.prism([(1.05,2.12),(.78,2.38),(.50,2.62),(0,2.80),(1.05,2.80)],-2.83,.50,TRIM)
        b.prism([(-.88,.05),(.88,.05),(.88,2.12),(.65,2.38),(0,2.65),(-.65,2.38),(-.88,2.12)],-2.58,.10,WOOD)
        if lod<2:
            for x in [-.65,-.32,0,.32,.65]:b.box((x,-2.65,1.10),(.055,.045,2.12),DARK)
            for z in [.45,1.38]:b.box((0,-2.68,z),(1.68,.04,.09),TRIM)
        b.box((0,-3.24,.08),(2.10,.66,.16),TRIM)
        # Walkway lips and crenellations remain readable even on the far mesh.
        for x in [-2.83,2.83]:b.box((x,0,3.43),(.65,5.60,.16),TRIM)
        for y in [-2.83,2.83]:b.box((0,y,3.43),(5.60,.65,.16),TRIM)
        battlements=[-1.7,-.85,0,.85,1.7] if lod<2 else [-1.5,0,1.5]
        for value in battlements:
            for y in [-2.83,2.83]:b.box((value,y,3.70),(.40,.48,.45),TRIM)
            for x in [-2.83,2.83]:b.box((x,value,3.70),(.48,.40,.45),TRIM)
        # Four corner towers: stone shafts, open tops, and four corner merlons each.
        for cx in [-2.83,2.83]:
            for cy in [-2.83,2.83]:
                b.box((cx,cy,.13),(1.80,1.80,.26),TRIM)
                b.box((cx,cy,2.47),(1.46,1.46,4.68),STONE)
                b.box((cx,cy,4.80),(1.80,1.80,.24),TRIM)
                b.box((cx,cy,4.94),(1.32,1.32,.045),DARK)
                for dx in [-.66,.66]:
                    for dy in [-.66,.66]:b.box((cx+dx,cy+dy,5.15),(.45,.45,.52),TRIM)
                if lod<2:
                    b.box((cx,cy-.739,3.25),(.12,.025,.69),DARK)
                    b.box((cx+.739,cy,3.25),(.025,.12,.69),DARK)
                if lod==0:
                    for z in [1.30,2.40]:b.box((cx,cy,z),(1.50,1.50,.075),TRIM)
        if lod==0:
            # Paired cloth standards at gate, no cloth simulation.
            for x in [-1.34,1.34]:
                b.box((x,-3.13,3.21),(.05,.05,1.36),WOOD)
                b.prism([(x-.22,3.80),(x+.22,3.80),(x+.22,3.15),(x,2.97),(x-.22,3.15)],-3.16,.028,TEAM)
        bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
        assert all(f.calc_area()>1e-12 for f in b.bm.faces)
        mesh=bpy.data.meshes.new(f'Castle_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'Castle_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'castle_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'castle_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[8,8],godot_runtime_verified=False,lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
