"""Low single-rail fence baked into farm mesh, entrances on front/back."""
import bpy,bmesh,json,struct
from pathlib import Path
ROOT=Path('D:/APP/GAME1')
OUT=ROOT/'model3d/farm/runtime-fenced'
def build():
    assert not (OUT/'farm_fenced.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    scene=bpy.data.scenes.new('Farm_Fenced_v1');bpy.context.window.scene=scene
    report=[]
    for lod in range(3):
        mesh=bpy.data.objects[f'Farm_v2_LOD{lod}'].data.copy()
        bm=bmesh.new();bm.from_mesh(mesh);color=bm.loops.layers.float_color.get('FarmPalette')
        def box(center,size):
            x,y,z=center;a,b,c=[s*.5 for s in size]
            vs=[bm.verts.new((x+i*a,y+j*b,z+k*c)) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
            # No buried bottom faces.
            for indices in [(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
                f=bm.faces.new([vs[i] for i in indices]);f.smooth=False
                for loop in f.loops:loop[color]=(.20,.115,.052,.5)
        if lod<2:
            for x in [-2.78,2.78]:
                for y in [-2.78,0,2.78]:box((x,y,.24),(.085,.085,.48))
                box((x,0,.30),(.065,5.56,.065))
            for y in [-2.78,2.78]:
                for x in [-.65,.65]:box((x,y,.24),(.085,.085,.48))
                for x in [-1.715,1.715]:box((x,y,.30),(2.13,.065,.065))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free();mesh.update()
        obj=bpy.data.objects.new(f'Farm_Fenced_LOD{lod}',mesh);scene.collection.objects.link(obj)
        for other in scene.objects:other.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        props=bpy.ops.export_scene.gltf.get_rna_type().properties
        option=next(e.identifier for e in props['export_vertex_color'].enum_items if e.name=='Name')
        path=OUT/f'farm_lod{lod}.glb'
        bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='FarmPalette')
        data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1
        report.append(dict(lod=lod,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data)))
        obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
    bpy.data.libraries.write(str(OUT/'farm_fenced.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
    (OUT/'manifest.json').write_text(json.dumps(dict(fence_height=.48,entrance_width=1.30,alpha='soil=0 fence=.5 crop=1',lods=report),indent=2),encoding='utf8')
    print(json.dumps(report))
if __name__=='__main__':build()
