"""Compact original RTS windmill: tapered timber tower, four sails, sacks.
Single opaque vertex-color mesh per LOD, no leaf/tool nodes or texture.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/mill/runtime-prepared'
SCENE='Mill_Runtime_v1'
WOOD=(.23,.115,.047,0);PLANK=(.39,.25,.12,0);STONE=(.29,.28,.25,0)
DARK=(.10,.065,.034,0);CLOTH=(.63,.55,.36,0);TEAM=(.47,.16,.065,1)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'mill_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Mill_VertexPalette');mat.use_nodes=True;mat.use_backface_culling=True
    bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette'
    mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
    report=[]
    for lod in range(3):
        bm=bmesh.new();color=bm.loops.layers.float_color.new('HousePalette')
        def poly(coords,faces,rgba):
            vs=[bm.verts.new(p) for p in coords]
            for ids in faces:
                f=bm.faces.new([vs[i] for i in ids]);f.smooth=False
                for loop in f.loops:loop[color]=rgba
        def box(c,s,rgba):
            x,y,z=c;a,b,d=[v*.5 for v in s]
            poly([(x+i*a,y+j*b,z+k*d) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
                 [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def beam(a,b,w,rgba):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,1,0))).normalized()*w*.5;v=axis.cross(u).normalized()*w*.5
            poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def rings(center,levels,sides,rgba):
            x,y=center
            coords=[(x+r*math.cos(i*math.tau/sides+math.pi/8),y+r*math.sin(i*math.tau/sides+math.pi/8),z) for z,r in levels for i in range(sides)]
            faces=[tuple(reversed(range(sides))),tuple(range((len(levels)-1)*sides,len(levels)*sides))]
            faces += [(k*sides+i,k*sides+(i+1)%sides,(k+1)*sides+(i+1)%sides,(k+1)*sides+i) for k in range(len(levels)-1) for i in range(sides)]
            poly(coords,faces,rgba)
        n=8 if lod<2 else 6
        rings((0,.32),[(0,.96),(.24,.96)],n,STONE)
        rings((0,.32),[(.24,.88),(2.58,.62)],n,PLANK)
        rings((0,.32),[(2.51,.85),(2.65,.82),(3.15,.08)],n,WOOD)
        # Strong timber corners and bands, removed from far LOD.
        if lod<2:
            for i in range(8):
                a=i*math.tau/8+math.pi/8
                beam((.89*math.cos(a),.32+.89*math.sin(a),.24),(.63*math.cos(a),.32+.63*math.sin(a),2.52),.055,WOOD)
            rings((0,.32),[(1.24,.775),(1.32,.766)],8,WOOD)
        box((0,-.53,.73),(.52,.09,1.02),DARK)
        box((0,-.59,.75),(.41,.045,.91),WOOD)
        if lod==0:
            box((.13,-.63,.73),(.045,.025,.07),STONE)
            box((0,-.67,.12),(.68,.45,.24),STONE)
            box((.66,.06,1.63),(.035,.33,.36),DARK)
        # Four broad linen sails on an X-shaped frame; stable static silhouette.
        hub=Vector((0,-.83,2.05))
        for i in range(4):
            a=math.pi/4+i*math.pi/2
            radial=Vector((math.cos(a),0,math.sin(a)));tangent=Vector((-math.sin(a),0,math.cos(a)))
            start=hub+radial*.12;end=hub+radial*1.75
            beam(start,end,.085,WOOD)
            # Solid thin sail panel: no transparency, flutter or animation overhead.
            corners=[hub+radial*r+tangent*t for r,t in [(.60,-.035),(1.72,-.035),(1.72,.30),(.60,.23)]]
            coords=[tuple(p+Vector((0,offset,0))) for offset in [-.035,.0] for p in corners]
            poly(coords,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],CLOTH)
            # Team-colored tip binding provides ownership without recoloring the tower.
            beam(hub+radial*1.64-tangent*.045,hub+radial*1.64+tangent*.30,.055,TEAM)
            if lod==0:
                for r in [.85,1.12,1.39]:beam(hub+radial*r-tangent*.035,hub+radial*r+tangent*.28,.025,WOOD)
        # Axle cap, supply sacks and flour chest.
        box((0,-.92,2.05),(.23,.20,.23),WOOD)
        for x,y,h in [(1.18,-.10,.57),(1.51,.38,.49)]+([(1.18,.71,.42)] if lod==0 else []):
            rings((x,y),[(0,.22),(.12,.29),(h*.75,.25),(h,.12)],6 if lod==0 else 4,CLOTH)
            if lod==0:rings((x,y),[(h-.055,.14),(h,.14)],6,WOOD)
        box((-.98,.85,.21),(.47,.65,.42),WOOD)
        if lod<2:box((-.98,.85,.44),(.50,.68,.055),PLANK)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'Mill_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(mat);mesh.update()
        obj=bpy.data.objects.new(f'Mill_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'mill_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'mill_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[4,4],sails=4,animated=False,lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
