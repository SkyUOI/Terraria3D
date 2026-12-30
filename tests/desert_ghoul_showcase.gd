extends SceneTree

# Rendered Vulkan showcase for VISUAL-DESERT-GHOULS-3RES:
# 01_desert_ghoul_family: Desert Ghoul (NPC 524), Vile Ghoul (525), Tainted
#    Ghoul (526) and Dreamer Ghoul (527) 3D models / vanilla sheets with HUD.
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

func _find_enemy(type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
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
	fill.light_color = Color(0.95, 0.92, 0.85)
	fill.light_energy = 3.8
	fill.omni_range = 36.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 3.0, -8.2)
	cam.look_at(floor_top + Vector3(0.0, 1.65, -0.5), Vector3.UP)

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func run() -> void:
	await setup_world()
	var dims_ok := true
	for npc_id in [524, 525, 526, 527]:
		var tex := load("res://resources/images/NPC_%d.png" % npc_id) as Texture2D
		if tex == null or tex.get_size() != Vector2(36, 416):
			dims_ok = false
	var lineup := [
		["DesertGhoul", -4.5],
		["DesertGhoulCorruption", -1.5],
		["DesertGhoulCrimson", 1.5],
		["DesertGhoulHallow", 4.5],
	]
	var nodes: Array = []
	for row in lineup:
		scene.SpawnManager.SpawnMinion(str(row[0]), floor_top + Vector3(float(row[1]), 1.45, -0.5))
		var enemy: Node = _find_enemy(str(row[0]))
		if enemy != null:
			enemy.set_physics_process(false)
			if enemy.has_node("Ai"):
				enemy.get_node("Ai").set_physics_process(false)
			if enemy.has_method("ResetAi003GhoulStateForTest"):
				enemy.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
			enemy.rotation_degrees = Vector3.ZERO
		nodes.append(enemy)
	await process_frame
	await process_frame
	for i in range(nodes.size()):
		if not is_instance_valid(nodes[i]):
			nodes[i] = _find_enemy(str(lineup[i][0]))
		if nodes[i] != null:
			nodes[i].set_physics_process(false)
	var spawned_ok := true
	for enemy in nodes:
		if enemy == null:
			spawned_ok = false
	await create_timer(0.35).timeout
	await shot("01_desert_ghoul_family")
	var res := DisplayServer.window_get_size()
	print("Desert Ghoul showcase complete: resolution=%dx%d dims_ok=%s spawned_ok=%s" % [
		res.x, res.y, str(dims_ok), str(spawned_ok)])
	var ok := dims_ok and spawned_ok
	if scene != null and is_instance_valid(scene):
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
