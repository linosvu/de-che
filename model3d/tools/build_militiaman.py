"""Original militia, rigid-part crowd mesh. Blender Z up, forward -Y.
One opaque surface/LOD; UV2.x part ID, UV2.y team mask in exported GLB.
Runtime animation uses militia_vertex.gdshaderinc, no per-unit skeleton.
"""
import bpy,bmesh,json,math,struct
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/militiaman/runtime-prepared'

def build():
    assert not bpy.data.scenes.get('Militiaman_Runtime_v1') and not (OUT/'militiaman_prepared.blend').exists()
    OUT.mkdir(parents=True,exist_ok=True)
    # Reuse the tested bevel-ring topology writer, without running its legacy build.
    helper={'__name__':'militia_geometry','__file__':str(ROOT/'model3d/tools/build_farmer.py')}
    source=(ROOT/'model3d/tools/build_farmer.py').read_text(encoding='utf8').split('old_scene=bpy.context.window.scene')[0]
    exec(compile(source,'farmer_geometry','exec'),helper,helper)
    scene=bpy.data.scenes.new('Militiaman_Runtime_v1');bpy.context.window.scene=scene
    mat=bpy.data.materials.new('Militia_Palette');mat.use_nodes=True;mat.use_backface_culling=True
    shader=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');shader.inputs['Roughness'].default_value=.88
    vc=mat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='Col';mat.node_tree.links.new(vc.outputs['Color'],shader.inputs['Base Color'])
    helper['MAT']=mat
    report=[];objects=[]
    for lod in range(3):
        b=helper['Builder']();n=[8,6,4][lod]
        # Cloth tabard, leather belt, simple unarmoured silhouette.
        b.rings([(0,0,.66,.255,.15),(0,0,.88,.225,.15),(0,0,1.25,.285,.15),(0,0,1.34,.20,.11)],'team',n=n,team=True)
        b.rings([(0,0,.84,.237,.16),(0,0,.90,.237,.16)],'belt',n=n)
        if lod<2:
            b.box((0,-.169,.87),(.044,.013,.035),'iron')
            b.box((-.18,0,1.23),(.045,.16,.09),'belt')
        for side in [-1,1]:
            leg=1 if side<0 else 2;arm=3 if side<0 else 4
            levels=[(side*.155,0,.13,.087,.09),(side*.16,.005,.42,.095,.09),(side*.13,0,.78,.11,.115)]
            if lod==2:levels=[levels[0],levels[-1]]
            b.rings(levels,'pants',leg,4 if lod else 6)
            b.rings([(side*.16,-.07,0,.105,.17),(side*.16,-.06,.12,.105,.16),(side*.16,0,.23,.095,.10)],'boot',leg,4 if lod else 6)
            b.rings([(side*.46,-.04,.78,.075,.075),(side*.46,-.03,.88,.073,.075),(side*.35,0,1.18,.085,.085)],'skin',arm,4 if lod else 6)
            b.rings([(side*.35,0,1.12,.105,.105),(side*.28,0,1.30,.13,.13)],'linen',arm,4 if lod else 6)
            if lod==0:b.rings([(side*.46,-.03,.87,.08,.08),(side*.43,-.02,.96,.08,.08)],'belt',arm,n=6)
        b.rings([(0,0,1.29,.08,.075),(0,0,1.43,.085,.08)],'skin',n=4)
        b.rings([(0,-.01,1.40,.09,.09),(0,-.02,1.46,.12,.11),(0,0,1.65,.14,.12),(0,.01,1.70,.10,.09)],'skin',n=n)
        # Plain leather cap, no metal helmet reserved for upgraded infantry.
        b.rings([(0,.015,1.63,.146,.13),(0,.015,1.73,.13,.115),(0,.015,1.77,.075,.065)],'belt',n=n)
        if lod<2:
            b.box((0,-.125,1.55),(.022,.034,.034),'skin')
            for side in [-1,1]:b.box((side*.055,-.13,1.60),(.012,.006,.015),'eye')
        # Short sword fixed to right arm: broad flat blade with pointed tip.
        b.box((.46,-.07,.85),(.025,.025,.12),'wood',4)
        b.box((.46,-.07,.96),(.13,.035,.025),'iron',4)
        b.rings([(.46,-.07,.98,.060,.018),(.46,-.07,1.41,.049,.015),(.46,-.07,1.53,.003,.003)],'iron',4,n=4)
        # Shield on left arm, outline in XZ plane. Closed opaque geometry.
        shield_start=len(b.vertices);k=[10,8,6][lod]
        for y in [-.25,-.19]:
            for i in range(k):
                a=math.tau*i/k;b.vertices.append((-.46+math.sin(a)*.235,y,1.01+math.cos(a)*.285))
        b.face(tuple(shield_start+i for i in range(k)),'wood',3)
        b.face(tuple(shield_start+k+i for i in reversed(range(k))),'wood',3)
        for i in range(k):b.face((shield_start+i,shield_start+(i+1)%k,shield_start+k+(i+1)%k,shield_start+k+i),'belt',3)
        b.box((-.46,-.267,1.01),(.047,.012,.22),'team',3,True)
        if lod<2:
            b.box((-.46,-.284,1.01),(.067,.016,.055),'iron',3)
            if lod==0:
                for x in [-.56,-.36]:b.box((x,-.255,1.01),(.007,.006,.20),'belt',3)
        obj,stats=b.object(f'Militiaman_LOD{lod}',scene);objects.append(obj)
        obj['deche_height']=1.77;obj['rigid_parts']='0 torso,1 left leg,2 right leg,3 shield arm,4 sword arm'
        for selected in list(bpy.context.selected_objects):selected.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        bpy.ops.export_scene.gltf(filepath=str(OUT/f'militiaman_lod{lod}.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_normals=True,export_texcoords=True,export_materials='EXPORT',export_animations=False)
        raw=(OUT/f'militiaman_lod{lod}.glb').read_bytes();size=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+size]);p=g['meshes'][0]['primitives'][0]
        assert len(g['meshes'])==len(g['materials'])==len(g['meshes'][0]['primitives'])==1
        assert 'TEXCOORD_1' in p['attributes'] and 'COLOR_0' in p['attributes']
        assert not g.get('images') and not g.get('skins')
        report.append(dict(lod=lod,triangles=g['accessors'][p['indices']]['count']//3,render_vertices=g['accessors'][p['attributes']['POSITION']]['count'],bytes=len(raw)))
        obj.hide_set(lod>0);obj.hide_render=lod>0
    # Saved studio camera makes the source immediately reviewable.
    cd=bpy.data.cameras.new('Militia_Camera');cam=bpy.data.objects.new('Militia_Camera',cd);scene.collection.objects.link(cam);scene.camera=cam
    cd.type=next(e.identifier for e in cd.bl_rna.properties['type'].enum_items if e.name=='Orthographic');cd.ortho_scale=2.45
    cam.location=(2.4,-4,2.8);cam.rotation_euler=(Vector((0,0,.86))-cam.location).to_track_quat('-Z','Y').to_euler()
    world=bpy.data.worlds.new('Militia_Studio');world.use_nodes=True;scene.world=world
    bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.12,.15,.18,1);bg.inputs[1].default_value=.6
    for name,pos,power in [('Militia_Key',(-3,-4,6),550),('Militia_Fill',(3,-2,4),220)]:
        ld=bpy.data.lights.new(name,'AREA');ld.energy=power;ld.size=4;light=bpy.data.objects.new(name,ld);scene.collection.objects.link(light);light.location=pos;light.rotation_euler=(Vector((0,0,.9))-light.location).to_track_quat('-Z','Y').to_euler()
    scene.render.resolution_x=900;scene.render.resolution_y=900;scene.render.resolution_percentage=100
    scene.render.filepath=str(ROOT/'docs/militiaman-blender-preview.png');bpy.ops.render.render(write_still=True)
    for selected in list(bpy.context.selected_objects):selected.select_set(False)
    objects[0].select_set(True);bpy.context.view_layer.objects.active=objects[0]
    bpy.data.libraries.write(str(OUT/'militiaman_prepared.blend'),{scene},fake_user=True)
    manifest=dict(height=1.77,forward_gltf='+Z',lods=report,runtime_animation='GPU rigid parts: idle/walk/attack',godot_runtime_verified=False)
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8');print(json.dumps(manifest))

if __name__=='__main__':build()
