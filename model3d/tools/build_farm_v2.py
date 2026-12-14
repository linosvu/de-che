"""Organic crop rosettes over irregular beds, no rectangular soil tile.
Vertex alpha is crop/soil mask for staged construction, never transparency.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT=Path('D:/APP/GAME1')
OUT=ROOT/'model3d/farm/runtime-v2'
SCENE='Farm_Runtime_v2'
SOIL=(.115,.080,.041,0)
GREENS=[(.095,.205,.033,1),(.13,.265,.045,1),(.17,.30,.055,1)]


def build(rebuild=False):
    if rebuild:
        old=bpy.data.scenes.get(SCENE)
        assert old and all(o.name.startswith('Farm_v2_LOD') for o in old.objects)
        bpy.context.window.scene=next(s for s in bpy.data.scenes if s!=old)
        for obj in list(old.objects):bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.scenes.remove(old)
    else:
        assert not bpy.data.scenes.get(SCENE) and not (OUT/'farm_v2.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    material=bpy.data.materials.new('Farm_v2_Palette');material.use_nodes=True;material.use_backface_culling=True
    bsdf=next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value=.95
    vc=material.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='FarmPalette'
    material.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('FarmPalette')

        def face(vs,rgba,smooth=False):
            f=bm.faces.new(vs);f.smooth=smooth
            for loop in f.loops:loop[color]=rgba

        def patch(coords,rgba):
            # Fan triangulation follows an irregular tapered outline, no hard frame.
            vs=[bm.verts.new(p) for p in coords]
            center=bm.verts.new(sum((Vector(p) for p in coords),Vector())/len(coords))
            for i in range(len(vs)):face([center,vs[i],vs[(i+1)%len(vs)]],rgba)

        for row,cx in enumerate([-2.05,-.85,.85,2.05]):
            segments=5 if lod==0 else 3
            left=[];right=[]
            for i in range(segments):
                y=-2.58+5.16*i/(segments-1)
                taper=.23 if i in [0,segments-1] else .43
                jitter=.035*math.sin(row*3.2+i*2.1)
                left.append((cx-taper+jitter,y,.022))
                right.append((cx+taper+jitter,y+.045*math.sin(i+row),.022))
            patch(left+list(reversed(right)),SOIL)
            if lod==2:
                # Tapered low green patch; no crop geometry at overview distances.
                patch([(cx-.20,-2.40,.04),(cx+.20,-2.40,.04),(cx+.34,-.3,.04),
                       (cx+.20,2.35,.04),(cx-.20,2.35,.04),(cx-.34,.3,.04)],GREENS[row%3])
                continue
            plants=6 if lod==0 else 3
            sides=8 if lod==0 else 6
            for plant in range(plants):
                y=-2.15+4.30*plant/(plants-1)+.055*math.sin(plant*3.1+row)
                x=cx+.055*math.sin(plant*1.7+row*2.2)
                radius=.35 if lod==0 else .42
                height=.30+.045*math.sin(plant*1.9+row*.7)
                ring=[]
                for i in range(sides):
                    angle=math.tau*i/sides+.20*row
                    r=radius*(1 if i%2==0 else .94)
                    ring.append(bm.verts.new((x+math.cos(angle)*r,y+math.sin(angle)*r,.065+.012*math.sin(angle*2+plant))))
                crown=bm.verts.new((x+.025,y-.015,height))
                for i in range(sides):face([crown,ring[i],ring[(i+1)%sides]],GREENS[(row+plant)%3],True)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        mesh=bpy.data.meshes.new(f'Farm_v2_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(material);mesh.update()
        # Smooth rounded leaves; upward radial normals avoid the old triangular ridge look.
        normals=[tuple(n.vector) for n in mesh.corner_normals]
        attr=mesh.color_attributes['FarmPalette']
        for poly in mesh.polygons:
            if attr.data[poly.loop_start].color[3]>.5 and lod<2:
                for i in poly.loop_indices:
                    n=Vector(normals[i]);n.z=max(n.z,.70);n.normalize();normals[i]=tuple(n)
        mesh.normals_split_custom_set(normals)
        obj=bpy.data.objects.new(f'Farm_v2_LOD{lod}',mesh);scene.collection.objects.link(obj)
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
    bpy.data.libraries.write(str(OUT/'farm_v2.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[6,6],rectangular_base=False,crop_rows=4,
        alpha='0=soil, 1=crop, opaque construction mask',lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))


if __name__=='__main__':build()
