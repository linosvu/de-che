"""Original RTS archery yard: open armory, bow rack, two round targets.
Single opaque mesh/material per LOD; 6x6 footprint, no individual prop nodes.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/archery_range/runtime-prepared'
SCENE='ArcheryRange_Runtime_v1'
WOOD=(.23,.115,.047,0);PLANK=(.36,.21,.095,0);WALL=(.56,.42,.26,0)
STRAW=(.49,.38,.14,0);WHITE=(.65,.58,.41,0);RED=(.42,.075,.035,0)
DARK=(.08,.055,.031,0);STEEL=(.35,.41,.45,0);TEAM=(.47,.16,.065,1)

def target(b,cx,cy,lod):
    n=12 if lod==0 else (8 if lod==1 else 6)
    for x in [cx-.36,cx+.36]:b.beam((x,cy+.08,0),(x,cy,1.38),.09,WOOD)
    if lod<2:b.beam((cx,cy+.70,0),(cx,cy+.04,1.48),.09,WOOD)
    # Stacked solid discs, front-facing negative Y; no textures or alpha blending.
    for radius,y,depth,rgba in [(.61,cy,.18,STRAW),(.46,cy-.105,.025,WHITE),(.30,cy-.126,.02,RED),(.13,cy-.143,.02,STRAW)]:
        outline=[(cx+radius*math.cos(i*math.tau/n),1.31+radius*math.sin(i*math.tau/n)) for i in range(n)]
        if radius==.61:
            b.prism(outline,y,depth,rgba)
        else:
            # Painted rings need only one opaque face, not three nested solid discs.
            b.poly([(x,y-depth*.5,z) for x,z in outline],[tuple(range(n))],rgba)
    if lod==0:
        b.beam((cx-.14,cy-.68,1.24),(cx-.04,cy-.15,1.36),.024,WOOD)
        b.beam((cx+.19,cy-.64,1.50),(cx+.11,cy-.15,1.43),.024,WOOD)

def build(rebuild=False):
    if rebuild:
        old=bpy.data.scenes.get(SCENE)
        assert old and all(o.name.startswith('ArcheryRange_LOD') for o in old.objects)
        bpy.context.window.scene=next(s for s in bpy.data.scenes if s!=old)
        for obj in list(old.objects):bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.scenes.remove(old)
    else:
        assert not bpy.data.scenes.get(SCENE) and not (OUT/'archery_range_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    helper={'__name__':'archery_geometry'}
    exec(compile((ROOT/'model3d/tools/build_tower_market.py').read_text(encoding='utf8'),'build_tower_market.py','exec'),helper,helper)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('ArcheryRange_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        b=helper['Builder']()
        # Compact rear armory under gabled timber roof, open on the front.
        for x in [-2.10,2.10]:
            for y in [.75,2.10]:b.box((x,y,1.06),(.15,.15,2.12),WOOD)
        b.box((0,2.16,1.02),(4.20,.12,2.04),WALL)
        for x in [-2.10,2.10]:b.box((x,1.43,.57),(.12,1.44,1.14),PLANK)
        b.box((0,.75,2.10),(4.38,.16,.16),WOOD)
        b.prism([(-2.38,2.16),(0,2.96),(0,2.84),(-2.38,2.04)],1.44,2.04,WOOD)
        b.prism([(0,2.96),(2.38,2.16),(2.38,2.04),(0,2.84)],1.44,2.04,WOOD)
        b.box((0,.37,2.13),(4.70,.07,.17),TEAM)
        # Bow stand: curved silhouettes with straight strings, two bows at all LODs.
        for x in [-1.68,-.42]:b.box((x,1.64,.73),(.09,.10,1.46),WOOD)
        b.box((-1.05,1.64,1.38),(1.45,.12,.12),WOOD)
        for cx in [-1.37,-.73]:
            steps=6 if lod==0 else (4 if lod==1 else 3)
            points=[(cx-.22*math.sin(math.pi*i/steps),1.48,.39+1.30*i/steps) for i in range(steps+1)]
            for i in range(steps):b.beam(points[i],points[i+1],.045,PLANK)
            b.beam(points[0],points[-1],.012,WHITE)
        # Quiver barrels with broad arrow fletching; reduce arrows at distance.
        for cx in [.72,1.47]:
            b.rings((cx,1.45),[(0,.20),(.57,.23),(.66,.20)],6 if lod==0 else 4,WOOD)
            for i in range(3 if lod==0 else 1):
                x=cx-.10+i*.10
                b.beam((x,1.45,.43),(x+.05,1.44,1.17),.023,PLANK)
                b.prism([(x-.035,1.08),(x+.05,1.19),(x+.12,1.13),(x+.07,1.03)],1.44,.025,WHITE)
        # Bench, supply chest, and two circular practice targets.
        b.box((.95,.83,.64),(1.37,.46,.12),PLANK)
        if lod<2:
            for x in [.45,1.45]:b.box((x,.83,.31),(.10,.37,.62),WOOD)
        b.box((-1.04,2.02,.22),(.65,.43,.44),WOOD)
        target(b,-1.35,-.72,lod);target(b,1.35,-.72,lod)
        # Low side boundary rails, central shooting/entry lane stays open.
        for x in [-2.62,2.62]:
            for y in [-2.52,-1.10,.25]:b.box((x,y,.38),(.09,.09,.76),WOOD)
            b.box((x,-1.13,.52),(.065,2.80,.075),WOOD)
            if lod==0:b.box((x,-1.13,.25),(.065,2.80,.065),WOOD)
        if lod<2:
            # Bow emblem above the entry for extra recognition from the camera.
            b.box((0,.60,1.60),(.55,.08,.60),TEAM)
            b.beam((-.15,.54,1.40),(.15,.54,1.83),.035,WHITE)
            b.beam((-.18,.54,1.78),(.18,.54,1.45),.035,WHITE)
        bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
        assert all(f.calc_area()>1e-12 for f in b.bm.faces)
        mesh=bpy.data.meshes.new(f'ArcheryRange_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'ArcheryRange_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'archery_range_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'archery_range_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()

