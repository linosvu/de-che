"""Original low-poly RTS watch tower and market, shared opaque vertex palette.
Each building/LOD exports one mesh and one material; preserve prior scenes.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1')
WOOD=(.23,.115,.047,0);PLANK=(.36,.21,.095,0);STONE=(.30,.29,.26,0)
DARK=(.08,.055,.031,0);CLOTH=(.62,.54,.36,0);TEAM=(.47,.16,.065,1)

class Builder:
    def __init__(self):
        self.bm=bmesh.new();self.color=self.bm.loops.layers.float_color.new('HousePalette')
    def poly(self,coords,faces,rgba):
        vs=[self.bm.verts.new(p) for p in coords]
        for ids in faces:
            f=self.bm.faces.new([vs[i] for i in ids]);f.smooth=False
            for loop in f.loops:loop[self.color]=rgba
    def box(self,c,s,rgba):
        x,y,z=c;a,b,d=[v*.5 for v in s]
        self.poly([(x+i*a,y+j*b,z+k*d) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]],
            [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
    def beam(self,a,b,w,rgba):
        a,b=Vector(a),Vector(b);axis=(b-a).normalized();ref=Vector((1,0,0)) if abs(axis.y)>.95 else Vector((0,1,0))
        u=axis.cross(ref).normalized()*w*.5;v=axis.cross(u).normalized()*w*.5
        self.poly([tuple(p+i*u+j*v) for p in [a,b] for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],rgba)
    def prism(self,outline,y,depth,rgba):
        n=len(outline);coords=[(x,yy,z) for yy in [y-depth*.5,y+depth*.5] for x,z in outline]
        self.poly(coords,[tuple(range(n)),tuple(reversed(range(n,2*n)))]+[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)],rgba)
    def rings(self,center,levels,sides,rgba):
        x,y=center
        coords=[(x+r*math.cos(i*math.tau/sides),y+r*math.sin(i*math.tau/sides),z) for z,r in levels for i in range(sides)]
        faces=[tuple(reversed(range(sides))),tuple(range((len(levels)-1)*sides,len(levels)*sides))]
        faces += [(k*sides+i,k*sides+(i+1)%sides,(k+1)*sides+(i+1)%sides,(k+1)*sides+i) for k in range(len(levels)-1) for i in range(sides)]
        self.poly(coords,faces,rgba)

def tower(b,lod):
    b.box((0,0,.12),(1.90,1.90,.24),STONE)
    b.poly([(-.80,-.80,.24),(.80,-.80,.24),(.80,.80,.24),(-.80,.80,.24),(-.59,-.59,3.32),(.59,-.59,3.32),(.59,.59,3.32),(-.59,.59,3.32)],
           [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],STONE)
    b.box((0,-.81,.70),(.47,.05,.95),WOOD)
    if lod<2:
        b.box((0,-.68,2.17),(.13,.04,.60),DARK)
        b.box((.68,0,2.17),(.04,.13,.60),DARK)
        for z in [1.30,2.65]:b.box((0,0,z),(1.48,1.48,.09),STONE)
    b.box((0,0,3.35),(1.95,1.95,.19),WOOD)
    # Four timber guard posts and half-height protective parapet.
    for x in [-.81,.81]:
        for y in [-.81,.81]:b.box((x,y,3.95),(.13,.13,1.20),WOOD)
    for y in [-.88,.88]:b.box((0,y,3.65),(1.90,.12,.48),PLANK)
    for x in [-.88,.88]:b.box((x,0,3.65),(.12,1.70,.48),PLANK)
    if lod==0:
        for x in [-.78,.78]:b.beam((x,-.60,3.25),(x,-.93,2.88),.09,WOOD)
    # Compact hip roof and short flag; silhouette stays within 2x2 footprint.
    b.poly([(-.98,-.98,4.51),(.98,-.98,4.51),(.98,.98,4.51),(-.98,.98,4.51),(0,0,5.08)],
           [(0,3,2,1),(0,1,4),(1,2,4),(2,3,4),(3,0,4)],WOOD)
    b.box((0,0,5.23),(.055,.055,.60),WOOD)
    b.prism([(0,5.48),(.60,5.42),(.48,5.18),(0,5.20)],0,.028,TEAM)
    b.box((0,-.955,3.65),(.50,.025,.38),TEAM)

def market(b,lod):
    # Two stalls flanking a generous open central lane. No ground tile.
    for side in [-1,1]:
        cx=side*1.64
        for x in [cx-.77,cx+.77]:
            for y in [-1.47,1.47]:b.box((x,y,1.14),(.10,.10,2.28),WOOD)
        for y in [-1.47,1.47]:b.box((cx,y,2.22),(1.80,.13,.13),WOOD)
        # Four solid strips form a peaked fabric awning with colored/cream bands.
        strips=4 if lod<2 else 2
        for i in range(strips):
            y=-1.65+(i+.5)*3.30/strips
            b.prism([(cx-.96,2.25),(cx,2.88),(cx+.96,2.25),(cx+.96,2.17),(cx,2.80),(cx-.96,2.17)],y,3.30/strips,TEAM if i%2==0 else CLOTH)
        b.box((cx,0,.77),(1.48,2.54,.16),PLANK)
        if lod<2:
            for y in [-.97,.97]:b.box((cx,y,.36),(.15,.15,.72),WOOD)
        b.box((cx,-1.32,.45),(1.50,.09,.70),WOOD)
        # Goods: low containers, round produce piles and folded fabric.
        if side<0:
            for i,rgba in enumerate([(.28,.38,.045,0),(.55,.14,.055,0),(.57,.40,.075,0)]):
                y=-.75+i*.75
                b.box((cx,y,.90),(.96,.58,.13),DARK)
                for j in range(2 if lod<2 else 1):b.rings((cx-.23+j*.46,y),[(.95,.20),(1.14,.13)],6 if lod==0 else 4,rgba)
        else:
            for i in range(2):b.box((cx,-.64+i*.80,.98),(1.10,.55,.25),CLOTH if i==0 else TEAM)
        if lod==0:
            b.box((cx,-1.38,.45),(1.35,.025,.04),PLANK)
    # Back-of-market storage stack and grain sacks, leaving front lane clear.
    for x,z in [(-.45,.23),(.16,.23),(-.14,.66)][:3 if lod<2 else 1]:
        b.box((x,1.95,z),(.50,.61,.46),WOOD)
        if lod==0:
            b.beam((x-.22,1.63,z-.20),(x+.22,1.63,z+.20),.045,PLANK)
    for x in [-.42,.28]:b.rings((x,2.64),[(0,.20),(.13,.25),(.48,.20),(.60,.10)],6 if lod==0 else 4,CLOTH)
    # Small overhead trade sign supported at the rear.
    if lod<2:
        for x in [-.62,.62]:b.box((x,1.53,1.20),(.075,.075,2.40),WOOD)
        b.box((0,1.53,2.24),(1.34,.10,.13),WOOD)
        b.box((0,1.50,1.97),(.69,.08,.38),TEAM)

def build():
    report_all={}
    for kind,fn in [('watch_tower',tower),('market',market)]:
        out=ROOT/f'model3d/{kind}/runtime-prepared';name=f'{kind}_Runtime_v1'
        assert not bpy.data.scenes.get(name) and not (out/f'{kind}_prepared.blend').exists()
        out.mkdir(parents=True,exist_ok=True)
        scene=bpy.data.scenes.new(name);bpy.context.window.scene=scene
        mat=bpy.data.materials.new(f'{kind}_Palette');mat.use_nodes=True;mat.use_backface_culling=True
        bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bsdf.inputs['Roughness'].default_value=.9
        vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='HousePalette';mat.node_tree.links.new(vc.outputs['Color'],bsdf.inputs['Base Color'])
        report=[]
        for lod in range(3):
            b=Builder();fn(b,lod)
            bmesh.ops.recalc_face_normals(b.bm,faces=list(b.bm.faces));bmesh.ops.triangulate(b.bm,faces=list(b.bm.faces))
            assert all(f.calc_area()>1e-12 for f in b.bm.faces)
            mesh=bpy.data.meshes.new(f'{kind}_LOD{lod}_mesh');b.bm.to_mesh(mesh);b.bm.free();mesh.materials.append(mat);mesh.update()
            obj=bpy.data.objects.new(f'{kind}_LOD{lod}',mesh);scene.collection.objects.link(obj)
            for other in scene.objects:other.select_set(False)
            obj.select_set(True);bpy.context.view_layer.objects.active=obj
            option=next(e.identifier for e in bpy.ops.export_scene.gltf.get_rna_type().properties['export_vertex_color'].enum_items if e.name=='Name')
            path=out/f'{kind}_lod{lod}.glb'
            bpy.ops.export_scene.gltf(filepath=str(path),use_selection=True,use_active_scene=True,export_animations=False,export_texcoords=False,export_normals=True,export_vertex_color=option,export_vertex_color_name='HousePalette')
            data=path.read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
            assert len(g['meshes'])==1 and len(g['meshes'][0]['primitives'])==1 and not g.get('textures')
            report.append(dict(lod=lod,file=path.name,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(data),size=list(obj.dimensions)))
            obj.select_set(False);obj.hide_set(lod!=0);obj.hide_render=lod!=0
        bpy.data.libraries.write(str(out/f'{kind}_prepared.blend'),{scene},path_remap='RELATIVE',fake_user=True,compress=True)
        (out/'manifest.json').write_text(json.dumps(dict(footprint=[2,2] if kind=='watch_tower' else [6,6],lods=report),indent=2),encoding='utf8')
        report_all[kind]=report
    print(json.dumps(report_all))
if __name__=='__main__':build()
