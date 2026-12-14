"""Minimal four-row vegetable farm, three manual LODs, one opaque material.
Source scenes are preserved; plants are continuous strips, no leaf objects.
"""
import bpy
import bmesh
import json
import struct
from pathlib import Path

ROOT=Path('D:/APP/GAME1')
OUT=ROOT/'model3d/farm/runtime-prepared'
SCENE='Farm_Runtime_v1'
EARTH=(.30,.16,.065,1)
SOIL=(.16,.085,.032,1)
GREENS=[(.15,.32,.035,1),(.23,.43,.055,1),(.32,.49,.075,1)]


def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'farm_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    material=bpy.data.materials.new('Farm_VertexPalette_Opaque');material.use_nodes=True;material.use_backface_culling=True
    bsdf=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value=.95
    vc=material.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='FarmPalette'
    material.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('FarmPalette')

        def face(points,rgba):
            f=bm.faces.new([bm.verts.new(p) for p in points]);f.smooth=False
            for loop in f.loops:loop[color]=rgba

        def quad(x0,x1,y0,y1,z,rgba):
            face([(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z)],rgba)

        # Thin soil tile: no underside; the visible surface is a few cm above terrain.
        quad(-2.9,2.9,-2.9,2.9,.04 if lod==0 else .02,EARTH)
        if lod==0:
            corners=[(-2.9,-2.9),(2.9,-2.9),(2.9,2.9),(-2.9,2.9)]
            for i,(x,y) in enumerate(corners):
                xx,yy=corners[(i+1)%4]
                face([(x,y,0),(xx,yy,0),(xx,yy,.04),(x,y,.04)],EARTH)
        for row,cx in enumerate([-2.10,-.90,.90,2.10]):
            if lod==0:
                # Raised soil bed, only its exposed sides/top and end triangles.
                a=[(cx-.49,-2.55,.045),(cx,-2.55,.12),(cx+.49,-2.55,.045)]
                b=[(x,2.55,z) for x,y,z in a]
                for j in range(2):face([a[j],a[j+1],b[j+1],b[j]],SOIL)
                face(list(reversed(a)),SOIL);face(b,SOIL)
            else:
                quad(cx-.49,cx+.49,-2.55,2.55,.035,SOIL)
            if lod==2:
                quad(cx-.36,cx+.36,-2.42,2.42,.055,GREENS[row%3])
                continue
            count=13 if lod==0 else 5
            stations=[]
            for i in range(count):
                y=-2.42+4.84*i/(count-1)
                crest=(.40 if (i+row)%2 else .24) if lod==0 else (.33 if i%2 else .24)
                shift=.055 if (i+row)%2 else -.055
                # One connected crop strip; six alternating crowns in the near mesh.
                stations.append([(cx-.37,y,.115),(cx+shift,y,crest),(cx+.37,y,.115)])
            for i in range(count-1):
                for side in range(2):
                    face([stations[i][side],stations[i+1][side],stations[i+1][side+1],stations[i][side+1]],GREENS[(row+side+i//2)%3])
            face(stations[0],GREENS[row%3]);face(list(reversed(stations[-1])),GREENS[(row+1)%3])
        # Weld same-position corners; keep color and hard normals only where needed.
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert not any(f.calc_area()<1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'Farm_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(material);mesh.update()
        obj=bpy.data.objects.new(f'Farm_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        props=bpy.ops.export_scene.gltf.get_rna_type().properties
        option=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'farm_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,
            export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='FarmPalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        p=g['meshes'][0]['primitives'][0]
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,
            render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'farm_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],crop_rows=4,path='central gap',
        material='opaque vertex color, no textures',lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))


if __name__=='__main__':build()
