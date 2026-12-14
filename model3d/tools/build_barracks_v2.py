"""Single hall, exactly two roof slopes, no chimney/annex; weapon displays.
Keep v1 and house sources intact. All decorations are baked into one mesh/LOD.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT=Path('D:/APP/GAME1')
OUT=ROOT/'model3d/barracks/runtime-v2'
SCENE='Barracks_Runtime_v2'
WOOD=(.18,.085,.035,0)
WALL=(.66,.49,.29,0)
STONE=(.32,.29,.25,0)
STEEL=(.47,.55,.61,0)
EDGE=(.20,.25,.28,0)
BRASS=(.57,.36,.10,0)
TEAM=(.47,.16,.065,1)


def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'barracks_v2.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    helper={'__name__':'helpers'}
    exec(compile((ROOT/'model3d/tools/prepare_house.py').read_text(encoding='utf8'),'prepare_house.py','exec'),helper,helper)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    material=bpy.data.materials.new('Barracks_v2_VertexPalette')
    material.use_nodes=True;material.use_backface_culling=True
    bsdf=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value=.88
    vc=material.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette'
    material.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('HousePalette')
        part=bm.faces.layers.int.new('BarracksPart')
        current_part=0

        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for face in faces:
                f=bm.faces.new([vs[i] for i in face]);f.smooth=False;f[part]=current_part
                for loop in f.loops:loop[color]=rgba

        def box(center,size,rgba):
            x,y,z=center;a,b,c=[v*.5 for v in size]
            poly([(x+i*a,y+j*b,z+k*c) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)

        def shaft(a,b,r,rgba,sides=4):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized()
            u=axis.cross(Vector((0,1,0))).normalized();v=axis.cross(u)
            coords=[tuple(p+r*(math.cos(i*math.tau/sides)*u+math.sin(i*math.tau/sides)*v)) for p in [a,b] for i in range(sides)]
            faces=[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]
            faces += [(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
            poly(coords,faces,rgba)

        def prism(outline,y,thickness,rgba):
            n=len(outline)
            coords=[(x,yy,z) for yy in [y-thickness*.5,y+thickness*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)

        # One rectangular hall, open entrance with recessed timber door.
        box((0,0,.10),(4.20,3.60,.20),STONE)
        for x in [-1.92,1.92]:box((x,0,1.26),(.16,3.36,2.12),WALL)
        box((0,1.62,1.26),(3.84,.16,2.12),WALL)
        for x in [-1.26,1.26]:box((x,-1.62,1.26),(1.48,.16,2.12),WALL)
        box((0,-1.62,2.14),(1.04,.16,.36),WALL)
        box((0,-1.52,1.10),(.94,.08,1.80),WOOD)
        if lod<2:
            box((.30,-1.575,1.12),(.07,.035,.10),BRASS)
            box((0,-1.80,.11),(1.20,.48,.22),STONE)
        # Timber corners, lintel and eaves, retaining the cottage palette.
        for x in [-1.96,1.96]:
            for y in [-1.66,1.66]:box((x,y,1.26),(.15,.15,2.14),WOOD)
        for x in [-.53,.53]:box((x,-1.72,1.15),(.11,.12,1.90),WOOD)
        box((0,-1.72,2.12),(1.24,.14,.14),WOOD)
        for y in [-1.69,1.69]:
            box((0,y,2.32),(4.12,.14,.15),WOOD)
            prism([(-1.95,2.36),(1.95,2.36),(0,3.49)],y,.10,WALL)
            if lod<2:
                shaft((-1.96,y-.065,2.34),(0,y-.065,3.49),.075,WOOD)
                shaft((0,y-.065,3.49),(1.96,y-.065,2.34),.075,WOOD)
        # Exactly TWO solid roof slabs. No dormer, lean-to, canopy or chimney.
        current_part=1
        prism([(-2.34,2.29),(0,3.64),(0,3.50),(-2.34,2.15)],0,3.98,TEAM)
        current_part=2
        prism([(0,3.64),(2.34,2.29),(2.34,2.15),(0,3.50)],0,3.98,TEAM)
        current_part=0
        if lod==0:
            for x in [-2.025,2.025]:
                box((x,.25,1.45),(.025,.68,.66),WOOD)
                box((x*1.008,.25,1.45),(.025,.50,.48),EDGE)

        # Display racks leave the middle 1.1m clear. Every LOD keeps all weapon types.
        current_part=3
        for center in [-1.33,1.33]:
            for x in [center-.47,center+.47]:box((x,-1.95,.65),(.095,.12,1.30),WOOD)
            for z in ([.48,1.12] if lod<2 else [1.0]):box((center,-1.95,z),(1.06,.12,.10),WOOD)
        sides=6 if lod==0 else 4
        # Two tall spears rising beside the door, heads below the roof ridge.
        for x,tip in [(-2.05,2.82),(2.05,2.98)]:
            shaft((x,-2.05,.16),(x,-2.05,tip-.35),.035,WOOD,sides)
            prism([(x-.12,tip-.35),(x,tip),(x+.12,tip-.35),(x,tip-.48)],-2.05,.05,STEEL)
        # Shield retained from v1, with an inset team-colored face.
        prism([(-1.75,1.30),(-.94,1.30),(-.94,.80),(-1.34,.32),(-1.75,.80)],-2.12,.09,EDGE)
        prism([(-1.68,1.23),(-1.01,1.23),(-1.01,.82),(-1.34,.41),(-1.68,.82)],-2.18,.025,TEAM)
        if lod<2:
            prism([(-1.43,.92),(-1.34,1.04),(-1.25,.92),(-1.34,.80)],-2.20,.025,BRASS)
        # Straight sword and curved sabre (gươm): readable broad steel silhouettes.
        prism([(.70,.69),(.88,.69),(.88,1.66),(.79,1.90),(.70,1.66)],-2.15,.05,STEEL)
        box((.79,-2.15,.65),(.44,.11,.095),BRASS)
        shaft((.79,-2.15,.33),(.79,-2.15,.61),.055,WOOD,sides)
        prism([(1.11,.66),(1.29,.66),(1.32,1.20),(1.48,1.62),(1.66,1.83),(1.53,1.87),(1.30,1.67),(1.15,1.26)],-2.17,.05,STEEL)
        box((1.20,-2.17,.62),(.40,.11,.09),BRASS)
        shaft((1.20,-2.17,.30),(1.20,-2.17,.58),.055,WOOD,sides)
        # Broad axe blade and contrasting wooden haft, right of the swords.
        shaft((1.73,-2.16,.20),(1.73,-2.16,1.72),.045,WOOD,sides)
        prism([(1.70,1.62),(2.02,1.82),(2.23,1.73),(2.28,1.38),(2.08,1.24),(1.72,1.44)],-2.17,.08,STEEL)
        if lod==0:
            box((1.73,-2.225,1.52),(.11,.025,.13),BRASS)
            for x in [.79,1.20]:box((x,-2.17,.29),(.13,.12,.09),BRASS)

        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        part_triangles={str(i):sum(len(f.verts)-2 for f in bm.faces if f[part]==i) for i in range(4)}
        mesh=bpy.data.meshes.new(f'Barracks_v2_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(material)
        helper['clean_export_mesh'](mesh)
        obj=bpy.data.objects.new(f'Barracks_v2_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        props=bpy.ops.export_scene.gltf.get_rna_type().properties
        option=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'barracks_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,
            export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        p=g['meshes'][0]['primitives'][0]
        info=dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,
            render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions),
            parts=part_triangles,**helper['health'](mesh))
        assert info['nonmanifold_edges']==info['zero_area_faces']==info['inconsistent_edges']==info['boundary_edges']==0
        report.append(info);obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'barracks_v2.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],roof_slopes=2,annex=False,chimney=False,
        weapons=['two spears','straight sword','curved sabre','axe','shield'],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))


if __name__=='__main__':build()
