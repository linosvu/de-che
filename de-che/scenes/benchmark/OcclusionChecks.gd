extends Node3D
var failed:=false
@onready var renderer=$WorldRenderer
@onready var camera: Camera3D=$Camera3D
func check(ok: bool, message: String) -> void:
	if not ok:
		failed=true
		push_error("OCCLUSION_CHECK FAIL: "+message)

func frame() -> Image:
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	return get_viewport().get_texture().get_image()

func changed_near(a: Image,b: Image,point: Vector2,radius: int=22) -> int:
	var changed:=0
	for y in range(maxi(0,int(point.y)-radius),mini(a.get_height(),int(point.y)+radius)):
		for x in range(maxi(0,int(point.x)-radius),mini(a.get_width(),int(point.x)+radius)):
			var first:=a.get_pixel(x,y)
			var second:=b.get_pixel(x,y)
			if absf(first.r-second.r)+absf(first.g-second.g)+absf(first.b-second.b)>.09: changed+=1
	return changed

func _ready() -> void:
	get_window().content_scale_mode=Window.CONTENT_SCALE_MODE_DISABLED
	get_window().size=Vector2i(1600,900)
	Engine.max_fps=120
	var terrain:=preload("res://nodes/visuals/TerrainVisual.gd").new()
	add_child(terrain)
	camera.position=Vector3(0,20,28)
	camera.look_at(Vector3.ZERO)
	SimulationManager.initialize_game({"debug_units_per_player":0})
	var town: int=SimulationManager.debug_spawn_building("town_center",1,Vector3.ZERO)
	var tree: int=SimulationManager.debug_spawn_resource("wood",Vector3(-6,0,1),125,1,1)
	SimulationManager.debug_spawn_resource("wood",Vector3(-11,0,1),125,1,1)
	var hidden: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(-6,0,-1))
	var behind_house: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(0,0,-5))
	var visible: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(6,0,4))
	var enemy: int=SimulationManager.debug_spawn_unit("villager",2,Vector3(-11,0,-1))
	var overlap_back: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(10,0,0))
	var overlap_front: int=SimulationManager.debug_spawn_unit("villager",1,Vector3(10,0,.8))
	# Preserve an intentionally overlapping pair for the rendering regression;
	# ordinary idle units now automatically spread apart.
	SimulationManager.submit_command("hold",{"player_id":1,"unit_ids":[overlap_back,overlap_front]})
	for i in 4: await SimulationManager.tick_completed
	await get_tree().process_frame
	renderer._update_farmer_lod()
	# Freeze pose/time so image differences measure the occlusion effect alone.
	renderer.set_process(false)
	var material: ShaderMaterial=renderer._visual_catalog.farmer_material(1,renderer.TEAM_COLORS[1],renderer._farmer_lod)
	var ghost: Material=material.next_pass
	check(ghost!=null,"own units have depth-aware visibility pass")
	check(renderer._visual_catalog.farmer_material(2,renderer.TEAM_COLORS[2],renderer._farmer_lod).next_pass==null,"no enemy x-ray pass")
	material.next_pass=null
	var before:=await frame()
	material.next_pass=ghost
	var after:=await frame()
	var tree_point:=camera.unproject_position(Vector3(-6,.85,-1))
	var house_point:=camera.unproject_position(Vector3(0,.85,-5))
	var visible_point:=camera.unproject_position(Vector3(6,.85,4))
	var enemy_point:=camera.unproject_position(Vector3(-11,.85,-1))
	var overlap_point:=camera.unproject_position(Vector3(10,.85,0))
	var tree_changes:=changed_near(before,after,tree_point)
	var house_changes:=changed_near(before,after,house_point)
	check(tree_changes>15,"hidden farmer appears through tree")
	check(house_changes>15,"hidden farmer appears through house")
	check(changed_near(before,after,visible_point)<5,"visible farmer retains ordinary rendering")
	check(changed_near(before,after,enemy_point)<5,"hidden enemy is not exposed")
	check(changed_near(before,after,overlap_point,40)==0,"overlapping units never trigger silhouette")
	check(renderer.pick_at_screen(camera,overlap_point,true).get("id",-1)==overlap_front,"regression fixture actually has a unit in front of another unit")
	check(renderer.pick_at_screen(camera,tree_point).get("kind")=="resource","normal click still hits foreground tree")
	var own: Dictionary=renderer.pick_at_screen(camera,tree_point,true,true)
	check(own.get("id",-1)==hidden,"explicit own-unit selection through tree")
	check(renderer.pick_at_screen(camera,enemy_point,true,true).is_empty(),"through selection excludes enemy units")
	var rig:=preload("res://nodes/camera/CameraController.gd").new()
	rig.name="Rig"
	var input_camera:=Camera3D.new()
	input_camera.name="Camera3D"
	rig.add_child(input_camera)
	add_child(rig)
	rig.set_process(false)
	input_camera.global_transform=camera.global_transform
	input_camera.fov=camera.fov
	input_camera.current=true
	var handler:=preload("res://nodes/input/GameInputHandler.gd").new()
	handler.renderer_path=NodePath("../WorldRenderer")
	handler.camera_rig_path=NodePath("../Rig")
	add_child(handler)
	handler._click_select(tree_point,false)
	check(renderer.marked_kind()=="resource" and renderer.marked_id()==tree,"normal input still selects tree")
	var press:=InputEventMouseButton.new()
	press.button_index=MOUSE_BUTTON_LEFT
	press.position=tree_point
	press.alt_pressed=true
	press.pressed=true
	handler._on_mouse_button(press)
	press.pressed=false
	handler._on_mouse_button(press)
	check(SelectionManager.selected_unit_ids==PackedInt32Array([hidden]),"Alt+click mouse event selects hidden own unit")
	handler._click_select(house_point,true,true)
	check(SelectionManager.selected_unit_ids.has(hidden) and SelectionManager.selected_unit_ids.has(behind_house),"Shift+Alt adds occluded units to selection")
	SelectionManager.select_single(hidden)
	var ring: MeshInstance3D=renderer._overlays[hidden].get_node("SelectionIndicator")
	check(not ring.material_override.no_depth_test,"selection ring respects scene depth")
	check(is_equal_approx(ring.position.y,.05),"selection ring stays at ground level")
	SelectionManager.clear()
	var no_rings:=await frame()
	SelectionManager.select_single(behind_house)
	var hidden_ring:=await frame()
	var hidden_foot:=camera.unproject_position(Vector3(0,.05,-5))
	var faint_changes:=changed_near(no_rings,hidden_ring,hidden_foot,30)
	check(faint_changes>10,"covered selected ring appears faintly through static geometry")
	var covered_material: ShaderMaterial=renderer._overlays[behind_house].get_node("SelectionIndicator").material_override.next_pass
	check(covered_material!=null,"ground ring has a separate faint static-only pass")
	# Contrast at the same covered ring must be far below an opaque on-top ring.
	var base_material: StandardMaterial3D=renderer._overlays[behind_house].get_node("SelectionIndicator").material_override
	base_material.no_depth_test=true
	base_material.next_pass=null
	var opaque_ring:=await frame()
	base_material.no_depth_test=false
	base_material.next_pass=covered_material
	var faint_energy:=0.0
	var opaque_energy:=0.0
	for y in range(int(hidden_foot.y)-30,int(hidden_foot.y)+30):
		for x in range(int(hidden_foot.x)-30,int(hidden_foot.x)+30):
			var base:=no_rings.get_pixel(x,y)
			var faint:=hidden_ring.get_pixel(x,y)
			var opaque:=opaque_ring.get_pixel(x,y)
			faint_energy+=absf(faint.g-base.g)
			opaque_energy+=absf(opaque.g-base.g)
	check(faint_energy>0 and faint_energy<opaque_energy*.45,"covered ring is substantially dimmer than opaque green ring")
	SelectionManager.select_single(overlap_back)
	var unit_ring:=await frame()
	base_material.next_pass=null
	var unit_ring_without_fade:=await frame()
	base_material.next_pass=covered_material
	check(changed_near(unit_ring,unit_ring_without_fade,overlap_point,60)==0,"unit-over-unit cover never activates faint ring pass")
	SelectionManager.select_single(visible)
	var exposed_ring:=await frame()
	var exposed_foot:=camera.unproject_position(Vector3(6,.05,4))
	check(changed_near(no_rings,exposed_ring,exposed_foot,30)>10,"exposed selected unit retains its ground ring")
	check(not renderer._overlays.has(enemy),"unselected enemy has no selection ring")
	SelectionManager.select_many([renderer.get_unit_info(hidden),renderer.get_unit_info(behind_house),renderer.get_unit_info(visible)],false)
	var directory:=ProjectSettings.globalize_path("res://../docs/art/occlusion")
	DirAccess.make_dir_recursive_absolute(directory)
	before.save_png(directory+"/before.png")
	(await frame()).save_png(directory+"/after.png")
	# Include all LODs and time synchronisation, with no extra node per farmer.
	for lod in 3:
		var mat: ShaderMaterial=renderer._visual_catalog.farmer_material(1,renderer.TEAM_COLORS[1],lod)
		check(mat.next_pass.get_shader_parameter("animation_texture")==mat.get_shader_parameter("animation_texture"),"shared animation texture at each LOD")
	renderer._visual_catalog.set_time(4.25)
	check(is_equal_approx(float(ghost.get_shader_parameter("crowd_time")),4.25),"occluded pose time matches normal pose")
	print("OCCLUSION_PIXELS tree=%s house=%s visible=%s enemy=%s overlap=%s covered_ring=%s ring_contrast_ratio=%s" % [tree_changes,house_changes,changed_near(before,after,visible_point),changed_near(before,after,enemy_point),changed_near(before,after,overlap_point,40),faint_changes,faint_energy/maxf(opaque_energy,.001)])
	print("OCCLUSION_CHECK "+("FAIL" if failed else "PASS"))
	get_tree().quit(1 if failed else 0)
