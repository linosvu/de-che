"""Retarget farmer idle/walk/run to the user's militia, author a sword attack,
save editable rig/actions and bake all LODs to GPU vertex animation textures.
"""
import bpy,json,math,struct
from pathlib import Path
from mathutils import Vector,Matrix,Quaternion
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/militiaman/faithful-v4/animated'

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    assert not bpy.data.scenes.get('Militiaman_Faithful_Animated_v4')
    with bpy.data.libraries.load(str(ROOT/'model3d/farmer/farmer_v3_chop10s.blend'),link=False) as (src,dst):
        dst.scenes=[next(n for n in src.scenes if n.startswith('Farmer_v3_Prepared'))]
        dst.actions=[n for n in src.actions if n in ['Chop10s_'+k for k in ['idle','walk','run']]]
    donor_scene=dst.scenes[0];donor=next(o for o in donor_scene.objects if o.type=='ARMATURE')
    donor_actions={k:next(a for a in dst.actions if a.name.startswith('Chop10s_'+k)) for k in ['idle','walk','run']}
    bpy.context.window.scene=donor_scene;donor.data.pose_position='POSE'
    donor.animation_data.action=donor_actions['idle'];donor.animation_data.action_slot=donor_actions['idle'].slots[0]
    donor_scene.frame_set(1);bpy.context.view_layer.update()
    scene=bpy.data.scenes.new('Militiaman_Faithful_Animated_v4');scene.render.fps=24
    rig_data=bpy.data.armatures.new('Militia_Skeleton');rig=bpy.data.objects.new('Militia_Rig',rig_data);scene.collection.objects.link(rig)
    # Source anatomy uses +X Left, -X Right. Shield is on -X, sword on +X.
    spec=[
      ('hips',None,'Hips',(.035,.02,.79),(.035,.02,.97)),
      ('spine','hips','Spine',(.035,.02,.97),(.02,.01,1.17)),
      ('chest','spine','Spine2',(.02,.01,1.17),(-.02,0,1.43)),
      ('neck','chest','Neck',(-.02,0,1.43),(-.025,0,1.56)),
      ('head','neck','Head',(-.025,0,1.56),(-.025,0,1.75)),
      ('shield_upper','chest','RightArm',(-.177,0,1.38),(-.28,.02,1.07)),
      ('shield_fore','shield_upper','RightForeArm',(-.28,.02,1.07),(-.31,-.015,.79)),
      ('shield_hand','shield_fore','RightHand',(-.31,-.015,.79),(-.31,-.08,.73)),
      ('sword_upper','chest','LeftArm',(.257,0,1.38),(.38,.03,1.05)),
      ('sword_fore','sword_upper','LeftForeArm',(.38,.03,1.05),(.43,-.08,.73)),
      ('sword_hand','sword_fore','LeftHand',(.43,-.08,.73),(.43,-.14,.67)),
      ('leg_l','hips','RightUpLeg',(-.159,.026,.69),(-.20,.025,.43)),
      ('shin_l','leg_l','RightLeg',(-.20,.025,.43),(-.21,.06,.16)),
      ('foot_l','shin_l','RightFoot',(-.21,.06,.16),(-.21,-.15,.07)),
      ('leg_r','hips','LeftUpLeg',(.212,.026,.69),(.25,.025,.43)),
      ('shin_r','leg_r','LeftLeg',(.25,.025,.43),(.27,.06,.16)),
      ('foot_r','shin_r','LeftFoot',(.27,.06,.16),(.27,-.15,.07))]
    mapping={n:'mixamorig:'+d for n,p,d,h,t in spec};parent={n:p for n,p,d,h,t in spec}
    bind={n:donor.pose.bones[d].matrix.copy() for n,d in mapping.items()}
    bpy.context.window.scene=scene;rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
    for name,p,d,head,tail in spec:
        b=rig_data.edit_bones.new(name);b.head=head;b.tail=tail
        if p:b.parent=rig_data.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    for b in rig.pose.bones:b.rotation_mode='QUATERNION'
    rest={b.name:b.matrix_local.copy() for b in rig.data.bones}
    def set_source_pose():
        for name,p,d,h,t in spec:
            src=donor.pose.bones[mapping[name]].matrix
            local=bind[p].inverted()@bind[name] if p else bind[name]
            posed=donor.pose.bones[mapping[p]].matrix.inverted()@src if p else src
            delta=posed.to_quaternion()@local.to_quaternion().inverted()
            # Express the source parent's rotation delta in the target parent's axes.
            coord=(rest[p].to_quaternion().inverted()@bind[p].to_quaternion()) if p else Quaternion()
            converted=coord@delta@coord.inverted()
            target_local=rest[p].inverted()@rest[name] if p else rest[name]
            q=target_local.to_quaternion()
            rig.pose.bones[name].rotation_quaternion=q.inverted()@converted@q
            rig.pose.bones[name].location=(0,0,0)
        delta_z=donor.pose.bones[mapping['hips']].matrix.translation.z-bind['hips'].translation.z
        rig.pose.bones['hips'].location=rest['hips'].to_3x3().inverted()@Vector((0,0,delta_z))
    actions={};clips={}
    for clip in ['idle','walk','run']:
        source=donor_actions[clip];action=bpy.data.actions.new('Militia_'+clip);action.use_fake_user=True
        rig.animation_data_create();rig.animation_data.action=action
        start,end=source.frame_range;frames=int(end-start)+1
        for fr in range(1,frames+1):
            bpy.context.window.scene=donor_scene;donor.animation_data.action=source;donor.animation_data.action_slot=source.slots[0];donor_scene.frame_set(int(start+fr-1));bpy.context.view_layer.update()
            bpy.context.window.scene=scene;scene.frame_set(fr);set_source_pose()
            for b in rig.pose.bones:
                b.keyframe_insert('rotation_quaternion',frame=fr)
                if b.name=='hips':b.keyframe_insert('location',frame=fr)
        actions[clip]=action;clips[clip]={'frames':[184,48,30][['idle','walk','run'].index(clip)],'duration':float(end-start)/24,'source_action':source.name}
    # A readable one-handed wind-up, downward cut and recovery. Shield guards the torso.
    attack=bpy.data.actions.new('Militia_attack');attack.use_fake_user=True;rig.animation_data.action=attack
    keyposes=[(1,-.20,.10,-.10,0),(9,-1.50,-.55,-.32,-.12),(17,-1.75,-.80,-.40,-.16),(25,-.30,.15,-.20,.12),(34,.12,.20,-.12,.08),(49,-.20,.10,-.10,0)]
    for fr,upper,fore,guard,twist in keyposes:
        scene.frame_set(fr)
        for b in rig.pose.bones:b.rotation_quaternion=Quaternion();b.location=(0,0,0)
        def rotate_world(name,axis,angle):
            b=rig.pose.bones[name];r=rest[name].to_quaternion();b.rotation_quaternion=r.inverted()@Quaternion(Vector(axis),angle)@r
        rotate_world('sword_upper',(1,0,0),upper);rotate_world('sword_fore',(1,0,0),fore)
        rotate_world('shield_upper',(1,0,0),guard);rotate_world('chest',(0,0,1),twist)
        rotate_world('head',(0,0,1),-twist*.5)
        for b in rig.pose.bones:
            b.keyframe_insert('rotation_quaternion',frame=fr)
            if b.name=='hips':b.keyframe_insert('location',frame=fr)
    actions['attack']=attack;clips['attack']={'frames':48,'duration':2.0,'impact_frame':25,'source_action':'Militia_attack (authored)'}
    # Bind all three already-optimized meshes, keeping the triangle budgets.
    with bpy.data.libraries.load(str(ROOT/'model3d/militiaman/faithful-v4/militiaman_optimized.blend'),link=False) as (src,dst):
        dst.objects=[n for n in src.objects if n.startswith('Militiaman_User_LOD')]
    sources=sorted([o for o in dst.objects if o],key=lambda o:o.name);assert len(sources)==3
    def weapon_vertices(mesh):
        tags=mesh.uv_layers[1];parts={}
        for p in mesh.polygons:
            for li in p.loop_indices:parts[mesh.loops[li].vertex_index]=round(tags.data[li].uv.x)
        adjacency={v.index:set() for v in mesh.vertices}
        for e in mesh.edges:
            a,b=e.vertices;adjacency[a].add(b);adjacency[b].add(a)
        todo=set(adjacency);result=set()
        while todo:
            seed=todo.pop();ids={seed};stack=[seed]
            while stack:
                for j in adjacency[stack.pop()]:
                    if j in todo:todo.remove(j);ids.add(j);stack.append(j)
            if {parts[i] for i in ids}=={4} and max(mesh.vertices[i].co.z for i in ids)<.86:result.update(ids)
        return result
    # Keep the recognizable sword in distant LODs as well as the close model.
    sword_ids=weapon_vertices(sources[0].data)
    for obj in sources[1:]:
        m=obj.data;discard=weapon_vertices(m);vertices=[];faces=[];attributes=[]
        for donor_mesh,selected,keep in [(m,discard,False),(sources[0].data,sword_ids,True)]:
            ids=[v.index for v in donor_mesh.vertices if (v.index in selected)==keep];indices={i:len(vertices)+j for j,i in enumerate(ids)}
            vertices.extend([tuple(donor_mesh.vertices[i].co) for i in ids])
            for p in donor_mesh.polygons:
                if all(i in indices for i in p.vertices):
                    faces.append([indices[i] for i in p.vertices]);attributes.append([(tuple(donor_mesh.color_attributes.active_color.data[li].color),tuple(donor_mesh.uv_layers[1].data[li].uv)) for li in p.loop_indices])
        new=bpy.data.meshes.new('Militia_Weapon_Preserved');new.from_pydata(vertices,[],faces);new.update()
        col=new.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='CORNER');uv=new.uv_layers.new(name='UVMap');tag=new.uv_layers.new(name='RigidPart')
        for p,data in zip(new.polygons,attributes):
            p.use_smooth=True
            for li,(color,tags) in zip(p.loop_indices,data):col.data[li].color=color;uv.data[li].uv=(.5,.5);tag.data[li].uv=tags
        new.color_attributes.active_color=col
        for mat in m.materials:new.materials.append(mat)
        obj.data=new
    def segment_distance(v,a,b):
        d=b-a;u=max(0,min(1,(v-a).dot(d)/d.length_squared));return (v-a-u*d).length
    for lod,obj in enumerate(sources):
        scene.collection.objects.link(obj);obj.name=f'Militia_Animated_LOD{lod}';obj.hide_set(False);obj.hide_render=False
        for name in mapping:obj.vertex_groups.new(name=name)
        mesh=obj.data;tags=mesh.uv_layers[1];parts={}
        for p in mesh.polygons:
            for li in p.loop_indices:parts[mesh.loops[li].vertex_index]=round(tags.data[li].uv.x)
        # Connected equipment shells receive rigid hand weights to keep blades/shields solid.
        adjacency={v.index:set() for v in mesh.vertices}
        for e in mesh.edges:
            a,b=e.vertices;adjacency[a].add(b);adjacency[b].add(a)
        todo=set(adjacency);equipment={}
        while todo:
            seed=todo.pop();ids={seed};stack=[seed]
            while stack:
                for j in adjacency[stack.pop()]:
                    if j in todo:todo.remove(j);ids.add(j);stack.append(j)
            ids_part={parts[i] for i in ids};maxz=max(mesh.vertices[i].co.z for i in ids)
            if ids_part=={3} and maxz<1.3:equipment.update({i:'shield_hand' for i in ids})
            if ids_part=={4} and maxz<.86:equipment.update({i:'sword_hand' for i in ids})
        for v in mesh.vertices:
            if v.index in equipment:weights=[(equipment[v.index],1)]
            else:
                dist=sorted([(segment_distance(v.co,b.head_local,b.tail_local),b.name) for b in rig.data.bones])[:3]
                raw=[(name,1/max(.025,d)**4) for d,name in dist];total=sum(w for n,w in raw);weights=[(n,w/total) for n,w in raw]
            for name,w in weights:obj.vertex_groups[name].add([v.index],w,'REPLACE')
        arm=obj.modifiers.new('Militia_Animation_Rig','ARMATURE');arm.object=rig
        obj.parent=rig
    # Remove floor penetration using a shared lift per source frame (all LODs).
    for clip,action in actions.items():
        rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
        start,end=map(int,action.frame_range)
        for fr in range(start,end+1):
            scene.frame_set(fr);bpy.context.view_layer.update();low=0
            for obj in sources:
                ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh();low=min(low,min(v.co.z for v in em.vertices));ev.to_mesh_clear()
            if low<0:
                hip=rig.pose.bones['hips'];hip.location+=rest['hips'].to_3x3().inverted()@Vector((0,0,-low));hip.keyframe_insert('location',frame=fr)
    rig.animation_data.action=actions['idle'];rig.animation_data.action_slot=actions['idle'].slots[0];scene.frame_start=1;scene.frame_end=369;scene.frame_set(1)
    for lod,obj in enumerate(sources):obj.hide_set(lod>0);obj.hide_render=lod>0
    bpy.data.libraries.write(str(OUT/'militiaman_animated.blend'),{scene,*actions.values()},fake_user=True)
    # VAT uses one column per author vertex; GLB UV2 stores column + team mask.
    offset=0;spec=[('rest',1,None)]+[(k,int(clips[k]['frames']),actions[k]) for k in ['idle','walk','run','attack']]
    manifest={'height':1.77,'version':'militia-v4-faithful-vat','clips':{},'lods':[],'source':'farmer_v3_chop10s.blend; idle/walk/run retargeted, attack authored','godot_runtime_verified':False}
    for name,count,action in spec:
        manifest['clips'][name]={'offset':offset,'frames':count,'duration':clips[name]['duration'] if action else 1.0};offset+=count
    manifest['clips']['attack']['impact_frame']=25
    for lod,obj in enumerate(sources):
        obj.hide_set(False);mesh=obj.data;uv=mesh.uv_layers[1];width=len(mesh.vertices)
        for p in mesh.polygons:
            for li in p.loop_indices:uv.data[li].uv.x=(mesh.loops[li].vertex_index+.5)/width
        positions=[];normals=[];bounds=[]
        for name,count,action in spec:
            rig.data.pose_position='POSE' if action else 'REST'
            if action:rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
            for sample in range(count):
                if action:
                    fr=action.frame_range[0]+(action.frame_range[1]-action.frame_range[0])*sample/count;scene.frame_set(int(fr),subframe=fr-int(fr))
                bpy.context.view_layer.update();ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh();assert len(em.vertices)==width
                for v in em.vertices:
                    p=v.co;n=v.normal;positions.extend((p.x,p.z,-p.y,1));normals.extend((n.x,n.z,-n.y,1));bounds.append((p.x,p.z,-p.y))
                ev.to_mesh_clear()
        raw=struct.pack('<'+'e'*(len(positions)+len(normals)),*(positions+normals));(OUT/f'lod{lod}.vat.bin').write_bytes(raw)
        rig.data.pose_position='REST';bpy.context.view_layer.update()
        for selected in list(bpy.context.selected_objects):selected.select_set(False)
        obj.select_set(True);bpy.context.view_layer.objects.active=obj
        # A temporary mesh copy exports the rest geometry without armature/skin.
        runtime=obj.copy();runtime.data=obj.data.copy();scene.collection.objects.link(runtime)
        for m in list(runtime.modifiers):runtime.modifiers.remove(m)
        obj.select_set(False);runtime.select_set(True)
        bpy.ops.export_scene.gltf(filepath=str(OUT/f'militiaman_lod{lod}.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_yup=True,export_normals=True,export_texcoords=True,export_materials='EXPORT',export_animations=False)
        data=(OUT/f'militiaman_lod{lod}.glb').read_bytes();g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);p=g['meshes'][0]['primitives'][0]
        assert not g.get('skins') and len(g['meshes'][0]['primitives'])==1
        manifest['lods'].append({'level':lod,'triangles':g['accessors'][p['indices']]['count']//3,'vertices_exported':g['accessors'][p['attributes']['POSITION']]['count'],'vat_width':width,'vat_height':offset*2,'normal_offset':offset,'vat_bytes':len(raw),'bounds_min':list(map(min,zip(*bounds))),'bounds_max':list(map(max,zip(*bounds)))})
        bpy.data.objects.remove(runtime,do_unlink=True);obj.hide_set(lod>0);obj.hide_render=lod>0
    rig.data.pose_position='POSE';rig.animation_data.action=actions['idle'];rig.animation_data.action_slot=actions['idle'].slots[0];scene.frame_set(1)
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    # Restore editable rigid-part tags in .blend (saved above), not runtime column indices.
    bpy.context.window.scene=scene
    print(json.dumps(manifest))

if __name__=='__main__':main()

