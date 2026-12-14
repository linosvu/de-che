import bpy, math
from pathlib import Path
from mathutils import Vector
out=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
parts=bpy.data.collections.new('Helmet | editable parts');scene.collection.children.link(parts)
studio=bpy.data.collections.new('Preview studio');scene.collection.children.link(studio)
def mat(name,c,metal=.0):
 m=bpy.data.materials.new(name);m.diffuse_color=(*c,1);m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 p.inputs['Base Color'].default_value=(*c,1);p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=.36
 return m
bronze=mat('Bronze | shell',(.38,.20,.075),.65)
light=mat('Bronze | raised plates',(.65,.38,.145),.65)
dark=mat('Bronze | recessed trim',(.22,.103,.035),.55)
liner=mat('Dark lining',(.025,.018,.013))
def mesh(name,v,f,m,thick=0):
 d=bpy.data.meshes.new(name);d.from_pydata(v,[],f);d.update()
 o=bpy.data.objects.new(name,d);parts.objects.link(o);d.materials.append(m)
 import bmesh
 bm=bmesh.new();bm.from_mesh(d);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(d);bm.free()
 if thick:
  d.materials.append(dark);d.materials.append(liner)
  s=o.modifiers.new('Plate thickness','SOLIDIFY');s.thickness=thick;s.material_offset=2;s.material_offset_rim=1
 return o
def plate(name,outline,center,m,thick=.022):
 return mesh(name,outline+[center],[(i,(i+1)%len(outline),len(outline)) for i in range(len(outline))],m,thick)
# Facing -Y. Helmet origin at base, measured in metres.
N=12
rings=[(.151,.161,.176),(.155,.161,.223),(.128,.136,.281),(.077,.087,.307)]
v=[]
for j,(rx,ry,z) in enumerate(rings):
 for i in range(N):
  a=i*math.tau/N
  v.append((rx*math.sin(a),-ry*math.cos(a),z+(.023*max(0,math.cos(a)) if j==0 else 0)))
v.append((0,0,.316))
f=[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(3) for i in range(N)]
f += [(36+i,36+(i+1)%N,48) for i in range(N)]
mesh('01 Crown',v,f,bronze,.007)
angles=list(range(60,301,30))
v=[(r*math.sin(math.radians(a)),-(r+.008)*math.cos(math.radians(a)),z) for r,z in [(.151,.188),(.153,.116),(.126,.060)] for a in angles]
n=len(angles)
mesh('02 Rear neck guard',v,[(j*n+i,j*n+i+1,(j+1)*n+i+1,(j+1)*n+i) for j in range(2) for i in range(n-1)],bronze,.008)
for s,label in [(1,'L'),(-1,'R')]:
 def mir(seq):return [(s*x,y,z) for x,y,z in seq]
 q=[(.049,-.162,.148),(.090,-.153,.153),(.121,-.115,.183),(.151,-.065,.207),(.160,-.045,.124),(.130,-.074,.065),(.075,-.124,.009),(.038,-.153,.001)]
 plate('03 Cheek guard '+label,mir(q),mir([(.104,-.144,.100)])[0],bronze,.009)
 q=[(.009,-.172,.181),(.057,-.165,.208),(.107,-.139,.217),(.146,-.086,.202),(.126,-.110,.186),(.093,-.150,.194),(.048,-.177,.183),(.011,-.180,.165)]
 mesh('04 Brow trim '+label,mir(q),[(0,1,6,7),(1,2,5,6),(2,3,4,5)],light,.005)
 q=[(.135,-.074,.131),(.154,-.086,.205),(.138,-.077,.291),(.164,-.038,.253),(.182,-.036,.189),(.167,-.036,.108)]
 plate('05 Temple fin '+label,mir(q),mir([(.180,-.072,.185)])[0],light,.007)
plate('06 Nose guard',[(-.046,-.169,.198),(0,-.179,.218),(.046,-.169,.198),(.018,-.188,.164),(0,-.191,.132),(-.018,-.188,.164)],(0,-.201,.181),light,.007)
plate('07 Forehead escutcheon',[(-.043,-.150,.258),(0,-.162,.267),(.043,-.150,.258),(.015,-.176,.224),(0,-.179,.213),(-.015,-.176,.224)],(0,-.178,.246),dark,.004)
profile=[(-.112,.269),(-.111,.345),(-.063,.435),(.003,.472),(.059,.438),(.103,.361),(.119,.278),(.043,.302),(-.043,.299)]
v=[(s*(.022 if z<.40 else .014 if z<.46 else .006),y,z) for s in [-1,1] for y,z in profile]
n=len(profile)
mesh('08 Tall crest',v,[tuple(range(n)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],light)
mesh('09 Crest front inlay',[(-.012,-.113,.278),(.012,-.113,.278),(.012,-.113,.338),(-.012,-.113,.338)],[(0,1,2,3)],dark,.002)
# Preview staging stays in its own collection.
ground=mat('Studio ground',(.075,.088,.108))
d=bpy.data.meshes.new('Ground');d.from_pydata([(-5,-5,-.005),(5,-5,-.005),(5,5,-.005),(-5,5,-.005)],[],[(0,1,2,3)])
o=bpy.data.objects.new('Ground',d);studio.objects.link(o);d.materials.append(ground)
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.cameras.new('Camera');o=bpy.data.objects.new('Camera',cam);studio.objects.link(o);scene.camera=o;cam.type='ORTHO';cam.ortho_scale=.59
def lamp(name,pos,power,size,color):
 d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;d.color=color
 o=bpy.data.objects.new(name,d);studio.objects.link(o);o.location=pos;aim(o,(0,0,.21))
lamp('Key',(-.55,-.65,.85),95,.65,(1,.86,.70))
lamp('Fill',(.56,-.55,.46),58,.53,(.72,.83,1))
lamp('Rim',(.35,.47,.71),125,.4,(1,.91,.77))
scene.world=bpy.data.worlds.new('Studio world');scene.world.use_nodes=True
next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.19,.19,.19,1)
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_x=700;scene.render.resolution_y=700;scene.render.resolution_percentage=100
for name,pos in [('helmet-front',(0,-1.4,.30)),('helmet-three-quarter',(.66,-1.25,.53))]:
 o=scene.camera;o.location=pos;aim(o,(0,0,.228))
 scene.render.filepath=str(out/(name+'.png'))
 bpy.ops.render.render(write_still=True)
for obj in studio.objects:obj.hide_set(True)
for obj in parts.objects:obj.select_set(True)
bpy.context.view_layer.objects.active=parts.objects[0]
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':
   sp=area.spaces.active;sp.shading.color_type='MATERIAL';sp.region_3d.view_location=(0,0,.23);sp.region_3d.view_distance=.8;sp.region_3d.view_rotation=scene.camera.rotation_euler.to_quaternion()
bpy.ops.wm.save_as_mainfile(filepath=str(out/'soldier-helmet.blend'))
bpy.ops.export_scene.gltf(filepath=str(out/'soldier-helmet.glb'),use_selection=True,export_format='GLB')
