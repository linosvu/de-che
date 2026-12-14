"""Clone optimized cottage into barracks, with a low-poly weapons stand.
No source scene/file is changed. One mesh/material per LOD, vertex-color palette.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT = Path('D:/APP/GAME1')
OUT = ROOT/'model3d/barracks/runtime-prepared'
SCENE = 'Barracks_Runtime_v1'
PROMPT = 'Barracks cloned from cottage, spear sword shield in front of entrance'
WOOD = (.18,.085,.035,0)
STEEL = (.47,.55,.61,0)
EDGE = (.20,.25,.28,0)
BRASS = (.57,.36,.10,0)
TEAM = (.47,.16,.065,1)


def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'barracks_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE)
    bpy.context.window.scene=scene
    helper={'__name__':'house_helpers'}
    exec(compile((ROOT/'model3d/tools/prepare_house.py').read_text(encoding='utf8'),'prepare_house.py','exec'),helper,helper)
    report=[]
    for lod in range(3):
        base=bpy.data.objects[f'House_Optimized_LOD{lod}']
        mesh=base.data.copy()
        bm=bmesh.new();bm.from_mesh(mesh)
        color=bm.loops.layers.float_color.get('HousePalette')
        assert color
        for v in bm.verts:v.co*=1.25

        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for face in faces:
                f=bm.faces.new([vs[i] for i in face])
                f.smooth=False
                for loop in f.loops:loop[color]=rgba

        def box(center,size,rgba):
            x,y,z=center; a,b,c=[v*.5 for v in size]
            poly([(x+i*a,y+j*b,z+k*c) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                 [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)

        def shaft(a,b,radius,rgba,sides):
            a,b=Vector(a),Vector(b); axis=(b-a).normalized()
            u=axis.cross(Vector((0,1,0))).normalized();v=axis.cross(u)
            coords=[tuple(p+radius*(math.cos(i*math.tau/sides)*u+math.sin(i*math.tau/sides)*v)) for p in [a,b] for i in range(sides)]
            faces=[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]
            faces += [(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
            poly(coords,faces,rgba)

        def prism(outline,y,thick,rgba):
            n=len(outline)
            coords=[(x,yy,z) for yy in [y-thick*.5,y+thick*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)

        # Stand is to the left of the door, wholly inside the 6x6 footprint.
        sides=6 if lod==0 else 4
        for x in [-1.95,-.65]:box((x,-1.55,.62),(.11,.15,1.24),WOOD)
        for z in ([.43,1.08] if lod<2 else [.95]):box((-1.30,-1.55,z),(1.48,.13,.12),WOOD)
        # Long spear: wood shaft, broad steel leaf head; reads clearly at RTS scale.
        shaft((-1.87,-1.72,.10),(-1.78,-1.68,2.12),.035,WOOD,sides)
        prism([(-1.90,2.12),(-1.78,2.50),(-1.65,2.12),(-1.78,1.98)],-1.70,.045,STEEL)
        if lod==0:shaft((-1.79,-1.70,1.96),(-1.78,-1.70,2.10),.048,BRASS,6)
        # Heater shield, dark rim plus colored inset facing the camera/front.
        outline=[(-1.72,1.25),(-.88,1.25),(-.88,.76),(-1.30,.28),(-1.72,.76)]
        prism(outline,-1.86,.10,EDGE)
        inset=[(-1.65,1.18),(-.95,1.18),(-.95,.78),(-1.30,.37),(-1.65,.78)]
        prism(inset,-1.925,.025,TEAM)
        if lod<2:
            box((-1.30,-1.954,.85),(.09,.025,.67),BRASS)
            box((-1.30,-1.955,.95),(.49,.025,.085),BRASS)
        # Upright sword beside the shield: steel blade, gold crossguard, dark grip.
        prism([(-.72,.68),(-.56,.68),(-.56,1.55),(-.64,1.76),(-.72,1.55)],-1.91,.045,STEEL)
        box((-.64,-1.91,.65),(.46,.10,.09),BRASS)
        shaft((-.64,-1.91,.35),(-.64,-1.91,.61),.055,WOOD,sides)
        if lod<2:box((-.64,-1.91,.32),(.13,.12,.10),BRASS)
        # Commit once: no separate weapon nodes/materials in the runtime model.
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh);bm.free();mesh.update()
        helper['clean_export_mesh'](mesh)
        obj=bpy.data.objects.new(f'Barracks_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        props=bpy.ops.export_scene.gltf.get_rna_type().properties
        color_option=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'barracks_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,
            export_animations=False,export_texcoords=False,export_normals=True,
            export_vertex_color=color_option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        p=g['meshes'][0]['primitives'][0]
        info=dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,
                  render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),
                  size=list(obj.dimensions),**helper['health'](mesh))
        assert info['nonmanifold_edges']==info['zero_area_faces']==info['inconsistent_edges']==0
        report.append(info)
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    scene['description']=PROMPT
    bpy.data.libraries.write(str(OUT/'barracks_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(source='model3d/house/runtime-optimized/house_optimized.blend',
        footprint=[6,6],weapons=['spear','sword','shield'],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))


if __name__=='__main__':build()
