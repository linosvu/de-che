"""Repair opposite-leg weight bleed and ground contact; preserve source snapshots."""
import bpy,json,math,bmesh
from pathlib import Path
from mathutils import Vector
ROOT=Path('D:/APP/GAME1');OUT=ROOT/'model3d/sample2/foot-fix'

def main():
    OUT.mkdir(exist_ok=True);assert not bpy.data.scenes.get('Sample2_Feet_Checked')
    original=bpy.data.scenes['Sample2_Structure_Repaired']
    scene=bpy.data.scenes.new('Sample2_Feet_Checked');scene.world=original.world;scene.render.fps=24;scene.frame_start=1;scene.frame_end=57
    copies={}
    for o in original.objects:
        c=o.copy()
        if o.data:c.data=o.data.copy()
        scene.collection.objects.link(c);copies[o]=c
    for o,c in copies.items():
        if o.parent in copies:c.parent=copies[o.parent]
        for mod in c.modifiers:
            if mod.type=='ARMATURE' and mod.object in copies:mod.object=copies[mod.object]
    bpy.context.window.scene=scene
    obj=next(o for o in scene.objects if o.type=='MESH');obj.name='Sample2_Feet_Corrected';rig=obj.modifiers[0].object;rig.name='Sample2_Feet_Rig'
    action=rig.animation_data.action.copy();action.name='Sample2_Walk_Feet_Corrected';rig.animation_data.action=action;rig.animation_data.action_slot=action.slots[0]
    mesh=obj.data;adj={v.index:set() for v in mesh.vertices}
    for e in mesh.edges:
        a,b=e.vertices;adj[a].add(b);adj[b].add(a)
    todo=set(adj);foot_sides={};components=[]
    while todo:
        seed=todo.pop();ids={seed};stack=[seed]
        while stack:
            for i in adj[stack.pop()]:
                if i in todo:todo.remove(i);ids.add(i);stack.append(i)
        components.append(ids)
        if max(mesh.vertices[i].co.z for i in ids)<.22:
            side='Left' if sum(mesh.vertices[i].co.x for i in ids)>0 else 'Right'
            foot_sides.update({i:side for i in ids})
    assert len(set(foot_sides.values()))==2
    affected=[];bleed_before=0
    for v in mesh.vertices:
        side=foot_sides.get(v.index)
        if side is None and v.co.z<.38:side='Left' if v.co.x>0 else 'Right'
        if side is None:continue
        opposite='Right' if side=='Left' else 'Left';weights={obj.vertex_groups[g.group].name:g.weight for g in v.groups};new={}
        for name,w in weights.items():
            target=name.replace('mixamorig:'+opposite,'mixamorig:'+side) if name.startswith('mixamorig:'+opposite) else name
            if target!=name:bleed_before+=w
            new[target]=new.get(target,0)+w
        if new!=weights:
            affected.append(v.index)
            for g in list(v.groups):obj.vertex_groups[g.group].remove([v.index])
            total=sum(new.values())
            for name,w in new.items():obj.vertex_groups[name].add([v.index],w/total,'REPLACE')
    # Preserve the original poses, adding only vertical root correction.
    hips=rig.pose.bones['mixamorig:Hips'];assert hips.parent is None
    original_locations={};lifts=[]
    for sample in range(225):
        frame=1+sample*.25;scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
        ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
        low=min((ev.matrix_world@em.vertices[i].co).z for i in foot_sides);ev.to_mesh_clear()
        lift=.0005-low
        original_locations[frame]=hips.location.copy();lifts.append(lift)
    for (frame,location),lift in zip(original_locations.items(),lifts):
        hips.location=location+rig.data.bones[hips.name].matrix_local.to_3x3().inverted()@Vector((0,0,lift))
        hips.keyframe_insert('location',frame=frame)
    for layer in action.layers:
        for strip in layer.strips:
            for slot in action.slots:
                bag=strip.channelbag(slot)
                if bag:
                    for fc in bag.fcurves:
                        if fc.data_path=='pose.bones["mixamorig:Hips"].location':
                            for key in fc.keyframe_points:key.interpolation='LINEAR'
    # Validate beyond the authored sampling frequency, including between frames.
    minima=[];stretch=[]
    for sample in range(449):
        frame=1+sample*.125;scene.frame_set(int(frame),subframe=frame-int(frame));bpy.context.view_layer.update()
        ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());em=ev.to_mesh()
        minima.append(min((ev.matrix_world@em.vertices[i].co).z for i in foot_sides))
        maxratio=1
        for e in mesh.edges:
            a,b=e.vertices
            if a not in foot_sides or b not in foot_sides:continue
            length=(mesh.vertices[a].co-mesh.vertices[b].co).length
            if length>.005:maxratio=max(maxratio,(em.vertices[a].co-em.vertices[b].co).length/length)
        stretch.append(maxratio);ev.to_mesh_clear()
    bleed_after=0
    for i,side in foot_sides.items():
        opposite='Right' if side=='Left' else 'Left'
        bleed_after+=sum(g.weight for g in mesh.vertices[i].groups if obj.vertex_groups[g.group].name.startswith('mixamorig:'+opposite))
    assert bleed_after<1e-6 and min(minima)>-.0005 and max(minima)<.002
    assert max(stretch)<2.0, 'Foot deformation still stretches excessively'
    assert all(abs(sum(g.weight for g in v.groups)-1)<1e-5 for v in mesh.vertices)
    bm=bmesh.new();bm.from_mesh(mesh);assert all(e.is_manifold for e in bm.edges);bm.free()
    scene.frame_set(1)
    for o in list(bpy.context.selected_objects):o.select_set(False)
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.data.libraries.write(str(OUT/'sample2-feet-corrected.blend'),{scene},fake_user=True)
    report={'changed_weight_vertices':len(affected),'foot_vertices':len(foot_sides),'opposite_leg_weight_sum_before':bleed_before,'opposite_leg_weight_sum_after':bleed_after,'ground_min_source_units':min(minima),'ground_max_source_units':max(minima),'max_foot_edge_stretch_ratio':max(stretch),'validation_samples':len(minima),'max_root_lift':max(lifts),'min_root_lift':min(lifts),'geometry_changed':False,'uv_changed':False,'game_production_changed':False}
    (OUT/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf8');print(json.dumps(report))

if __name__=='__main__':main()
