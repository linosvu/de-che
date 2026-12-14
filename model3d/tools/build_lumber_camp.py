"""Original RTS logging shelter: open timber shed, logs, sawbuck and axe.
One opaque vertex-colored mesh per LOD, inside gameplay footprint 4x4.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1')
OUT=ROOT/'model3d/lumber_camp/runtime-prepared'
SCENE='LumberCamp_Runtime_v1'
WOOD=(.23,.115,.047,0)
BARK=(.105,.052,.024,0)
CUT=(.57,.36,.16,0)
PLANK=(.36,.21,.095,0)
STEEL=(.40,.48,.53,0)
TEAM=(.47,.16,.065,1)

def build():
    assert not bpy.data.scenes.get(SCENE) and not (OUT/'lumber_camp_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new(SCENE);bpy.context.window.scene=scene
    material=bpy.data.materials.new('LumberCamp_Palette');material.use_nodes=True;material.use_backface_culling=True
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
        def prism(outline,y,depth,rgba):
            n=len(outline);coords=[(x,yy,z) for yy in [y-depth*.5,y+depth*.5] for x,z in outline]
            poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)
        def beam(a,b,width,rgba):
            a,b=Vector(a),Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,1,0))).normalized()*width*.5;v=axis.cross(u).normalized()*width*.5
            poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
        def log(x,y,z,length,radius,sides):
            coords=[(x+radius*math.cos(i*math.tau/sides),yy,z+radius*math.sin(i*math.tau/sides)) for yy in [y-length*.5,y+length*.5] for i in range(sides)]
            vs=[bm.verts.new(p) for p in coords]
            for i in range(sides):
                f=bm.faces.new([vs[i],vs[(i+1)%sides],vs[(i+1)%sides+sides],vs[i+sides]])
                for loop in f.loops:loop[color]=BARK
            for indices in [tuple(reversed(range(sides))),tuple(range(sides,2*sides))]:
                f=bm.faces.new([vs[i] for i in indices])
                for loop in f.loops:loop[color]=CUT
        # Open-front timber lean-to on the rear half; no square ground tile.
        for x in [-1.45,1.45]:
            for y,z in [(-.15,1.90),(1.40,2.30)]:box((x,y,z*.5),(.16,.16,z),WOOD)
        for y,z in [(-.15,1.90),(1.40,2.30)]:box((0,y,z),(3.12,.17,.17),WOOD)
        # Sloping roof is a single simple solid slab, with a narrow team-color fascia.
        coords=[(-1.70,-.43,1.95),(1.70,-.43,1.95),(1.70,1.70,2.50),(-1.70,1.70,2.50),
                (-1.70,-.43,1.85),(1.70,-.43,1.85),(1.70,1.70,2.40),(-1.70,1.70,2.40)]
        poly(coords,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],PLANK)
        box((0,-.46,1.91),(3.38,.08,.15),TEAM)
        if lod<2:
            for x in [-.92,-.30,.30,.92]:beam((x,-.38,1.98),(x,1.65,2.51),.045,WOOD)
            for x in [-1.45,1.45]:beam((x,.9,2.14),(x,1.40,1.55),.10,WOOD)
        # Low back screen and substantial timber stock distinguish it from a house.
        if lod==0:
            for z in [.30,.59,.88]:box((0,1.47,z),(2.84,.10,.22),PLANK)
        else:box((0,1.47,.59),(2.84,.10,.80),PLANK)
        sides=8 if lod==0 else (6 if lod==1 else 4)
        logs=[(-.72,.68,.22),(-.28,.68,.22),(.16,.68,.22),(-.50,.68,.60),(-.06,.68,.60)] if lod<2 else [(-.64,.68,.25),(-.08,.68,.25),(-.36,.68,.68)]
        for i,(x,y,z) in enumerate(logs):log(x,y,z,1.15+.12*(i%2),.22,sides)
        # A side pile of squared planks.
        box((1.03,.64,.12),(.53,1.46,.24),CUT)
        if lod==0:
            for z in [.14,.27]:box((1.03,.64,z),(.56,1.48,.035),PLANK)
        # Front workbench/sawbuck; broad log cross sections remain visible at distance.
        for y in [-1.48,-.82]:
            if lod<2:
                beam((-.89,y,.02),(-.12,y,.77),.10,WOOD)
                beam((-.12,y,.02),(-.89,y,.77),.10,WOOD)
            else:box((-.50,y,.35),(.60,.12,.70),WOOD)
        log(-.50,-1.15,.80,1.32,.19,sides)
        if lod<2:
            # Saw blade hangs on the front beam, tooth silhouette at near LOD.
            outline=[(-1.15,1.76),(.30,1.76),(.30,1.56)]
            if lod==0:
                outline += [( .30-i*.12,1.56-(.07 if i%2 else 0)) for i in range(1,13)]
            else:outline.append((-1.15,1.56))
            prism(outline,-.30,.025,STEEL)
            box((-.42,-.30,1.84),(1.66,.07,.07),WOOD)
            for x in [-1.21,.37]:box((x,-.30,1.72),(.08,.08,.32),WOOD)
        # Axe planted in a chopping block on the right of the approach.
        # Vertical low-poly stump, only 6 sides near / 4 far.
        n=6 if lod==0 else 4
        poly([(1.05+.30*math.cos(i*math.tau/n),-1.17+.30*math.sin(i*math.tau/n),z) for z in [0,.42] for i in range(n)],
             [tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],BARK)
        box((1.05,-1.17,.425),(.36,.36,.025),CUT)
        beam((.99,-1.17,.42),(1.32,-1.17,1.15),.07,WOOD)
        prism([(1.16,1.04),(1.48,1.19),(1.64,1.10),(1.65,.86),(1.45,.81),(1.23,.90)],-1.17,.07,STEEL)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-12 for f in bm.faces)
        mesh=bpy.data.meshes.new(f'LumberCamp_LOD{lod}_mesh');bm.to_mesh(mesh);bm.free();mesh.materials.append(material);mesh.update()
        obj=bpy.data.objects.new(f'LumberCamp_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'lumber_camp_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
        report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'lumber_camp_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(footprint=[4,4],lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
