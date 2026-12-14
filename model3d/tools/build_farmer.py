"""Deche farmer v1. Run in Blender: exec(compile(open(PATH).read(), PATH, 'exec')).

No generators, downloads or textures. Regenerates only the named Farmer workbench.
Author coordinates: Z up, face -Y. glTF export: Y up, face +Z (Deche FacingY=0).
COLOR_0 RGB = linear albedo. TEXCOORD_1.xy = rigid part ID, team mask.
"""
import bpy
import bmesh
import json
import math
import struct
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'model3d/farmer/legacy-v1-build'
SOURCE = ROOT / 'model3d/farmer'
PREVIEW = ROOT / 'docs/art/farmer-v1'
for path in (OUT, SOURCE, PREVIEW):
    path.mkdir(parents=True, exist_ok=True)

def linear(hex_color):
    c = [int(hex_color[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055)**2.4 for v in c)

COLORS = {k: linear(v) for k, v in dict(
    linen='E5D9BC', skin='C68E5E', hair='60432F', pants='594331',
    boot='805638', belt='503A29', team='3869BE', eye='302D26',
    wood='986536', iron='737876').items()}

class Builder:
    def __init__(self):
        self.vertices, self.faces, self.colors, self.parts = [], [], [], []

    def face(self, indices, color, part=0, team=False, shade=1):
        self.faces.append(tuple(indices))
        rgb = tuple(v * shade for v in COLORS[color])
        self.colors.append((*rgb, float(team)))
        self.parts.append(part)

    def rings(self, levels, color, part=0, n=8, team=False, caps=True):
        # Each level: center XYZ, half-width, half-depth. Eight-sided bevel box.
        shape = [(-.65,-1),(.65,-1),(1,-.6),(1,.6),(.65,1),(-.65,1),(-1,.6),(-1,-.6)]
        if n != 8:
            shape = [(math.cos(2*math.pi*i/n+math.pi/n), math.sin(2*math.pi*i/n+math.pi/n)) for i in range(n)]
            max_x=max(abs(p[0]) for p in shape);max_y=max(abs(p[1]) for p in shape)
            shape=[(x/max_x,y/max_y) for x,y in shape]
        base = len(self.vertices)
        for x,y,z,rx,ry in levels:
            self.vertices += [(x+u*rx,y+v*ry,z) for u,v in shape]
        for j in range(len(levels)-1):
            for i in range(n):
                a = base+j*n+i; b=base+j*n+(i+1)%n
                self.face((a,b,b+n,a+n), color, part, team, 1 if i % 3 else .97)
        if caps:
            self.face([base+i for i in reversed(range(n))], color, part, team)
            self.face([base+(len(levels)-1)*n+i for i in range(n)], color, part, team)

    def box(self, center, half, color, part=0, team=False):
        x,y,z=center;rx,ry,rz=half
        self.rings([(x,y,z-rz,rx,ry),(x,y,z+rz,rx,ry)],color,part,4,team)

    def apron(self, back=False, simple=False):
        sign=1 if back else -1
        # Closed tapered cloth panel, no transparent/double-sided material.
        self.rings([(0,sign*.146,.60,.10,.009),(0,sign*.175,.79,.12,.009),
                    (0,sign*.161,.88,.105,.009)],'team',0,4 if simple else 8,True)

    def build(self, lod):
        coarse = lod == 2
        n=4 if coarse else (6 if lod == 1 else 8)
        # Tunic and belt. Slightly overlapping closed shells are intentional.
        levels=[(0,0,.66,.255,.15),(0,0,.86,.22,.145),
                (0,0,1.19,.27,.155),(0,0,1.29,.29,.145),(0,0,1.35,.205,.11)]
        if lod: levels=[levels[i] for i in (0,1,3,4)] if not coarse else [levels[0],levels[3],levels[4]]
        self.rings(levels,'linen',n=n)
        self.rings([(0,0,.83,.229,.151),(0,0,.89,.229,.151)],'belt',n=n)
        self.apron(False, bool(lod)); self.apron(True, bool(lod))
        # A small shoulder band improves player recognition at steep RTS angles.
        if lod==0:
            self.rings([(-.205,0,1.29,.052,.15),(-.185,0,1.34,.052,.12)],'team',n=4,team=True)
        for side in (-1,1):
            leg=1 if side<0 else 2
            arm=3 if side<0 else 4
            levels=[(side*.155,0,.13,.083,.085),(side*.16,.005,.41,.092,.085),
                    (side*.125,0,.58,.10,.095),(side*.13,0,.81,.105,.115)]
            if lod: levels=[levels[0],levels[1],levels[3]]
            self.rings(levels,'pants',leg,4 if lod else 6)
            levels=[(side*.16,-.065,0,.102,.175),(side*.16,-.075,.07,.106,.18),
                    (side*.16,-.025,.16,.09,.105),(side*.16,0,.20,.10,.105)]
            if lod: levels=[levels[0],levels[2],levels[3]] if not coarse else [levels[0],levels[3]]
            self.rings(levels,'boot',leg,4 if lod else 8)
            # Whole arms rotate rigidly about shoulder on GPU; no elbow cracks.
            skin=[(side*.49,-.005,.75,.065,.065),(side*.51,-.025,.81,.075,.075),
                  (side*.475,0,.89,.053,.06),(side*.41,0,1.04,.073,.077),
                  (side*.345,0,1.18,.086,.085)]
            if lod: skin=[skin[0],skin[2],skin[4]] if not coarse else [skin[0],skin[4]]
            self.rings(skin,'skin',arm,4 if lod else 6)
            self.rings([(side*.345,0,1.14,.105,.105),(side*.28,0,1.29,.13,.13)],'linen',arm,4 if lod else 8)
        self.rings([(0,0,1.30,.085,.075),(0,0,1.43,.085,.078)],'skin',n=4 if lod else 8)
        head=[(0,-.012,1.395,.085,.085),(0,-.018,1.44,.122,.11),
              (0,0,1.64,.14,.12),(0,.005,1.70,.115,.10)]
        if lod: head=[head[0],head[2],head[3]] if not coarse else [head[0],head[2]]
        self.rings(head,'skin',n=n)
        # Faceted cap. Raised front hairline leaves the face visible.
        base=len(self.vertices)
        shape=[(-.65,-1),(.65,-1),(1,-.6),(1,.6),(.65,1),(-.65,1),(-1,.6),(-1,-.6)]
        if coarse:shape=[(-1,-1),(1,-1),(1,1),(-1,1)]
        k=len(shape)
        for level in range(3 if not coarse else 2):
            for i,(x,y) in enumerate(shape):
                if level==0:z=1.635 if y<-.8 else 1.56;rx,ry=.146,.13
                elif level==1:z=(1.75 if coarse else 1.715+(.015 if x<0 else 0));rx,ry=.14,.125
                else:z=1.75;rx,ry=.075,.07
                self.vertices.append((x*rx,y*ry+.01,z))
        for j in range((3 if not coarse else 2)-1):
            for i in range(k):self.face((base+j*k+i,base+j*k+(i+1)%k,base+(j+1)*k+(i+1)%k,base+(j+1)*k+i),'hair',shade=1 if i%2 else .92)
        self.face([base+i for i in reversed(range(k))],'hair')
        self.face([base+((3 if not coarse else 2)-1)*k+i for i in range(k)],'hair')
        if not coarse:
            # Nose, ears and eye patches are geometry, not a texture per unit.
            if lod==0:self.rings([(0,-.128,1.49,.023,.033),(0,-.119,1.59,.019,.018)],'skin',n=4)
            if lod==0:
                for side in (-1,1):
                    self.rings([(side*.14,0,1.50,.027,.031),(side*.145,0,1.57,.023,.03)],'skin',n=4)
            for side in (-1,1):
                x=side*.054;y=-.122
                base=len(self.vertices)
                self.vertices += [(x-.010,y,1.57),(x+.010,y,1.57),(x+.010,y,1.603),(x-.010,y,1.603)]
                self.face((base,base+1,base+2,base+3),'eye')
        if lod==0:
            # Tool IDs 5/6: shader collapses inactive tool vertices to the hand.
            for part,offset in [(5,0),(6,.025)]:
                self.box((.50,-.02+offset,.66),(.024,.024,.35),'wood',part)
                if part==5:self.box((.50,-.11,1.01),(.105,.11,.028),'iron',part)
                else:self.box((.56,-.02,1.00),(.12,.035,.085),'iron',part)
        return self

    def object(self,name,scene):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices,[],self.faces);mesh.update()
        # Recalculate outward winding on each connected shell; flat normals.
        bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        color=mesh.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER')
        uv=mesh.uv_layers.new(name='UVMap');uv2=mesh.uv_layers.new(name='RigidPart')
        for p,c,part in zip(mesh.polygons,self.colors,self.parts):
            for i in p.loop_indices:
                color.data[i].color=(*c[:3],1);uv.data[i].uv=(.5,.5)
                # Blender exporter flips V; exported UV2.y is the team mask.
                uv2.data[i].uv=(part,1-c[3])
        mesh.color_attributes.active_color=color
        obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj);mesh.materials.append(MAT)
        obj['deche_origin']='feet';obj['deche_forward']='+Z in glTF';obj['deche_height']=1.75
        mesh.calc_loop_triangles()
        assert len(mesh.materials)==1
        return obj,{'triangles':len(mesh.loop_triangles),'vertices_authoring':len(mesh.vertices),'surfaces':1}

old_scene=bpy.context.window.scene
scene=bpy.data.scenes.new('Deche_Farmer_v1')
bpy.context.window.scene=scene
MAT=bpy.data.materials.new('Deche_VertexPalette_v1');MAT.use_nodes=True
MAT.use_backface_culling=True
shader=next(n for n in MAT.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
shader.inputs['Roughness'].default_value=.88
vertex=MAT.node_tree.nodes.new('ShaderNodeVertexColor');vertex.layer_name='Col'
MAT.node_tree.links.new(vertex.outputs['Color'],shader.inputs['Base Color'])
metadata={'version':1,'height':1.75,'origin':'feet','forward_gltf':'+Z',
          'reference':'docs/art/farmer-model-sheet-v1.png','texture_count':0,
          'vertex_contract':{'COLOR_0.rgb':'linear albedo','TEXCOORD_1.y':'team mask (Blender V = 1-mask)',
                             'TEXCOORD_1.x':'0 body, 1/2 legs, 3/4 arms, 5 hoe, 6 axe'},'lods':[]}
objects=[]
for lod in range(3):
    obj,stats=Builder().build(lod).object('Farmer_LOD'+str(lod),scene);objects.append(obj)
    for selected in list(bpy.context.selected_objects):selected.select_set(False)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.gltf(filepath=str(OUT/f'villager_lod{lod}.glb'),export_format='GLB',use_selection=True,use_active_scene=True,
        export_yup=True,export_normals=True,export_texcoords=True,export_materials='EXPORT',
        export_attributes=False,export_animations=False)
    raw=(OUT/f'villager_lod{lod}.glb').read_bytes()
    json_length=struct.unpack_from('<I',raw,12)[0]
    exported=json.loads(raw[20:20+json_length])
    assert len(exported['meshes'])==1 and len(exported['materials'])==1
    assert not exported.get('images') and not exported.get('skins')
    primitive=exported['meshes'][0]['primitives'][0]
    assert len(exported['meshes'][0]['primitives'])==1
    assert all(a in primitive['attributes'] for a in ['COLOR_0','TEXCOORD_1'])
    assert not exported['materials'][0].get('doubleSided',False)
    stats['vertices_exported']=exported['accessors'][primitive['attributes']['POSITION']]['count']
    stats['bytes']=len(raw)
    # Existing importer sidecars retain the explicit LODs and vertex tags in shadows.
    sidecar=OUT/f'villager_lod{lod}.glb.import'
    if sidecar.exists():
        settings=sidecar.read_text(encoding='utf-8-sig')
        for option in ['meshes/ensure_tangents','meshes/generate_lods','meshes/create_shadow_meshes','animation/import']:
            settings=settings.replace(option+'=true',option+'=false')
        sidecar.write_text(settings,encoding='utf-8')
    metadata['lods'].append({'level':lod,'file':f'villager_lod{lod}.glb',**stats})
    obj.hide_render=lod>0;obj.hide_set(lod>0)

# Studio preview stored in the editable source scene only.
world=bpy.data.worlds.new('Farmer_Studio');world.use_nodes=True;scene.world=world
bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Color'].default_value=(.16,.18,.20,1);bg.inputs['Strength'].default_value=.7
cd=bpy.data.cameras.new('Farmer_Camera');camera=bpy.data.objects.new('Farmer_Camera',cd);scene.collection.objects.link(camera);scene.camera=camera;cd.type='ORTHO';cd.ortho_scale=2.3
ld=bpy.data.lights.new('Farmer_Key','AREA');light=bpy.data.objects.new('Farmer_Key',ld);scene.collection.objects.link(light);light.location=(-3,-4,6);ld.energy=550;ld.size=5
light.rotation_euler=(Vector((0,0,.8))-light.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine=old_scene.render.engine;scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
for name,eye in [('front',(0,-4,1.1)),('back',(0,4,1.1)),('rts',(2.2,-3,4.0))]:
    camera.location=eye;camera.rotation_euler=(Vector((0,0,.88))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(PREVIEW/(name+'.png'));bpy.ops.render.render(write_still=True,scene=scene.name)
for selected in list(bpy.context.selected_objects):selected.select_set(False)
objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
bpy.data.libraries.write(str(SOURCE/'farmer_v1.blend'),{scene},fake_user=True)
(SOURCE/'manifest.json').write_text(json.dumps(metadata,indent=2),encoding='utf-8')
print('FARMER_BUILD',json.dumps(metadata))
