extends SceneTree

# Rendered Vulkan showcase for VISUAL-SHARKRON-AI071-3RES:
# 01_sharkron_372_373_opaque: Sharkron (NPC 372) and Sharkron2 (NPC 373) 3D
#    models / vanilla sheets at alpha 0 (opaque) in the snow arena with real HUD.
# 02_sharkron_alpha_fade: same pair at vanilla mid-fade alpha 80/170 rendered
#    through EnemyModel3D.SetOpacity / Hd2dQuad.Transparency.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _first_geometry(node: Node) -> GeometryInstance3D:
	if node is GeometryInstance3D:
		return node
	for child in node.get_children():
		var found := _first_geometry(child)
		if found != null:
			return found
	return null

func _sharkron_transparency(shark: Node) -> float:
	var model = shark.get_node_or_null("Enemy3dModel")
	var geom: GeometryInstance3D = _first_geometry(model) if model != null else null
	if geom != null:
		return float(geom.transparency)
	var quad = shark.get_node_or_null("Hd2dSprite/Hd2dQuad")
	if quad is GeometryInstance3D:
		return float((quad as GeometryInstance3D).transparency)
	return -1.0

func _find_enemy(type_id: String, index: int = 0) -> Node:
	var seen := 0
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			if seen == index:
				return node
			seen += 1
	return null

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Snow"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.82, 0.92, 1.0)
	fill.light_energy = 3.4
	fill.omni_range = 36.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 3.8, -7.5)
	cam.look_at(floor_top + Vector3(0.0, 2.2, -0.5), Vector3.UP)

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func run() -> void:
	await setup_world()
	var tex372 := load("res://resources/images/NPC_372.png") as Texture2D
	var tex373 := load("res://resources/images/NPC_373.png") as Texture2D
	var dims_ok := tex372 != null and tex372.get_size() == Vector2(120, 296) \
		and tex373 != null and tex373.get_size() == Vector2(120, 296)

	scene.SpawnManager.SpawnMinion("Sharkron", floor_top + Vector3(-1.5, 2.0, -0.5))
	scene.SpawnManager.SpawnMinion("Sharkron2", floor_top + Vector3(1.5, 2.0, -0.5))
	var shark: Node = _find_enemy("Sharkron")
	var shark2: Node = _find_enemy("Sharkron2")
	if shark != null:
		shark.set_physics_process(false)
	if shark2 != null:
		shark2.set_physics_process(false)
	await process_frame
	await process_frame
	await create_timer(0.25).timeout
	shark = shark if is_instance_valid(shark) else _find_enemy("Sharkron")
	shark2 = shark2 if is_instance_valid(shark2) else _find_enemy("Sharkron2")
	var spawned_ok := shark != null and shark2 != null
	if shark == null or shark2 == null:
		push_error("Failed to spawn Sharkron/Sharkron2 for showcase")
		scene.queue_free()
		quit(1)
		return
	for e in [shark, shark2]:
		e.set_physics_process(false)
		if e.has_node("Ai"):
			e.get_node("Ai").set_physics_process(false)
	shark.ResetSharkronStateForTest()
	shark.SetSharkronStateForTest(1.0, 1.0, 0.0, 0.0, 0.0, 1.0)
	shark.SetSharkronVelocityForTest(Vector3.ZERO)
	shark.rotation_degrees = Vector3(0.0, -90.0, 0.0)
	shark2.ResetSharkronStateForTest()
	shark2.SetSharkronStateForTest(0.0, 55.0, 150.0, -1.5, 0.0, 1.0)
	shark2.SetSharkronVelocityForTest(Vector3.ZERO)
	shark2.rotation_degrees = Vector3(0.0, 90.0, 0.0)
	await create_timer(0.3).timeout
	var t372_opaque := _sharkron_transparency(shark)
	var t373_opaque := _sharkron_transparency(shark2)
	await shot("01_sharkron_372_373_opaque")

	# Vanilla mid-fade alpha values: 80 => opacity 0.686, 170 => opacity 0.333.
	shark.SetSharkronStateForTest(1.0, 1.0, 0.0, 0.0, 80.0, 1.0)
	shark2.SetSharkronStateForTest(0.0, 55.0, 150.0, -1.5, 170.0, 1.0)
	await create_timer(0.3).timeout
	var t372_fade := _sharkron_transparency(shark)
	var t373_fade := _sharkron_transparency(shark2)
	await shot("02_sharkron_alpha_fade")

	var opacity_ok := absf(t372_opaque) < 0.01 and absf(t373_opaque) < 0.01 \
		and absf(t372_fade - 80.0 / 255.0) < 0.01 and absf(t373_fade - 170.0 / 255.0) < 0.01
	var model_ok := shark.get_node_or_null("Enemy3dModel") != null or shark.get_node_or_null("Hd2dSprite/Hd2dQuad") != null
	var res := DisplayServer.window_get_size()
	print("Sharkron showcase complete: resolution=%dx%d dims_ok=%s spawned_ok=%s model_ok=%s opacity_ok=%s t372_opaque=%.3f t373_opaque=%.3f t372_fade=%.3f t373_fade=%.3f" % [
		res.x, res.y, str(dims_ok), str(spawned_ok), str(model_ok), str(opacity_ok),
		t372_opaque, t373_opaque, t372_fade, t373_fade])
	var ok := dims_ok and spawned_ok and model_ok and opacity_ok
	if scene != null and is_instance_valid(scene):
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
