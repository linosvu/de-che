"""Read-only source inspection; run in a separate background Blender process."""
import bpy, json, collections, hashlib, struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'model3d/farmer/building-v2/farmer_building_v2.blend'
OUT = ROOT / 'docs/farmer-modularity-audit-2026-11-03.json'
bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
scene = next(s for s in bpy.data.scenes if s.name.startswith('Farmer_v3_Prepared'))
report = {'source':str(SOURCE), 'source_sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(), 'scene':scene.name, 'objects':[]}
for obj in scene.objects:
    if obj.type == 'ARMATURE':
        report['rig'] = {'name':obj.name,'bones':len(obj.data.bones),'deform_bones':sum(b.use_deform for b in obj.data.bones),'bone_names':[b.name for b in obj.data.bones]}
    if obj.type != 'MESH': continue
    mesh = obj.data
    mesh.calc_loop_triangles()
    neighbors = [set() for _ in mesh.vertices]
    for edge in mesh.edges:
        a,b = edge.vertices
        neighbors[a].add(b); neighbors[b].add(a)
    unseen = set(range(len(mesh.vertices)))
    components = []
    while unseen:
        seed = unseen.pop(); found = {seed}; queue = [seed]
        while queue:
            for v in neighbors[queue.pop()]:
                if v in unseen: unseen.remove(v);found.add(v);queue.append(v)
        points = [mesh.vertices[i].co for i in found]
        polys = [p for p in mesh.polygons if p.vertices[0] in found]
        weights = collections.Counter()
        for i in found:
            for g in mesh.vertices[i].groups:
                weights[obj.vertex_groups[g.group].name] += g.weight
        components.append({'vertices':len(found),'faces':len(polys),'bounds_min':[round(min(p[a] for p in points),5) for a in range(3)],'bounds_max':[round(max(p[a] for p in points),5) for a in range(3)],'dominant_bones':weights.most_common(5)})
    uv = mesh.uv_layers.active
    edge_use=collections.Counter(tuple(sorted((p.vertices[i],p.vertices[(i+1)%len(p.vertices)]))) for p in mesh.polygons for i in range(len(p.vertices)))
    weighted = [sum(g.weight for g in v.groups) for v in mesh.vertices]
    report['objects'].append({'name':obj.name,'vertices':len(mesh.vertices),'triangles':len(mesh.loop_triangles),'components':sorted(components,key=lambda c:-c['vertices']),'materials':[m.name for m in mesh.materials if m],'uv_layers':[u.name for u in mesh.uv_layers],'color_layers':[c.name for c in mesh.color_attributes],'modifiers':[(m.type,m.object.name if m.type=='ARMATURE' and m.object else '') for m in obj.modifiers],'parent':obj.parent.name if obj.parent else None,'parent_type':obj.parent_type,'parent_bone':obj.parent_bone,'unweighted_vertices':sum(w<1e-6 for w in weighted),'boundary_edges':sum(n==1 for n in edge_use.values()),'nonmanifold_edges':sum(n>2 for n in edge_use.values()),'uv_negative_ids':sorted(set(round(uv.data[i].uv.x,3) for p in mesh.polygons for i in p.loop_indices if uv.data[i].uv.x < 0)) if uv else []})
report['actions']=[{'name':a.name,'frame_range':list(a.frame_range)} for a in bpy.data.actions if a.name.startswith('BuildingV2_')]
report['runtime'] = []
for level in range(3):
    path = ROOT / f'de-che/assets/units/villager/villager_lod{level}.glb'
    raw = path.read_bytes(); length = struct.unpack_from('<I',raw,12)[0]; gltf = json.loads(raw[20:20+length])
    staged = ROOT / f'model3d/farmer/building-v2/runtime-build/villager_lod{level}.glb'
    report['runtime'].append({'lod':level,'matches_building_v2':raw==staged.read_bytes(),'meshes':len(gltf.get('meshes',[])),'primitives':sum(len(m['primitives']) for m in gltf.get('meshes',[])),'skins':len(gltf.get('skins',[])),'animations':len(gltf.get('animations',[]))})
OUT.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('AUDIT_REPORT',OUT)
for o in report['objects']:
    print(o['name'],o['vertices'],o['triangles'],'components',[(c['vertices'],c['bounds_min'],c['bounds_max']) for c in o['components']])
print('RUNTIME',report['runtime'])
