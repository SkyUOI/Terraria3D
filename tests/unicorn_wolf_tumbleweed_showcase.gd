extends SceneTree

# Rendered Vulkan showcase for VISUAL-UNICORN-WOLF-TUMBLEWEED-3RES:
# 01_unicorn_wolf_tumbleweed: Unicorn (NPC 86), Wolf (NPC 155) and Tumbleweed
#    (NPC 546) 3D models / vanilla sheets in the snow arena with real HUD.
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
	fill.light_color = Color(0.95, 0.95, 1.0)
	fill.light_energy = 3.8
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 2.9, -6.2)
	cam.look_at(floor_top + Vector3(0.0, 1.55, -0.5), Vector3.UP)

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func run() -> void:
	await setup_world()
	var tex86 := load("res://resources/images/NPC_86.png") as Texture2D
	var tex155 := load("res://resources/images/NPC_155.png") as Texture2D
	var tex546 := load("res://resources/images/NPC_546.png") as Texture2D
	var dims_ok := tex86 != null and tex86.get_size() == Vector2(126, 1312) \
		and tex155 != null and tex155.get_size() == Vector2(90, 676) \
		and tex546 != null and tex546.get_size() == Vector2(42, 42)
	var lineup := [
		["Unicorn", -2.5, Vector3(1.0, 0.0, 0.0), 90.0],
		["Wolf", 0.0, Vector3(1.0, 0.0, 0.0), 0.0],
		["Tumbleweed", 2.5, Vector3(1.0, 0.0, 0.0), 0.0],
	]
	var nodes: Array = []
	for row in lineup:
		scene.SpawnManager.SpawnMinion(str(row[0]), floor_top + Vector3(float(row[1]), 1.45, -0.5))
		var enemy: Node = _find_enemy(str(row[0]))
		if enemy != null:
			enemy.set_physics_process(false)
			if enemy.has_node("Ai"):
				enemy.get_node("Ai").set_physics_process(false)
			if enemy.has_method("ResetAi026StateForTest"):
				enemy.ResetAi026StateForTest(row[2], Vector3.ZERO)
			enemy.rotation_degrees = Vector3(0.0, float(row[3]), 0.0)
		nodes.append(enemy)
	await process_frame
	await process_frame
	for i in range(nodes.size()):
		if not is_instance_valid(nodes[i]):
			nodes[i] = _find_enemy(str(lineup[i][0]))
		if nodes[i] != null:
			nodes[i].set_physics_process(false)
	var spawned_ok := nodes.size() == 3 and nodes[0] != null and nodes[1] != null and nodes[2] != null
	await create_timer(0.35).timeout
	await shot("01_unicorn_wolf_tumbleweed")
	var res := DisplayServer.window_get_size()
	print("Unicorn/Wolf/Tumbleweed showcase complete: resolution=%dx%d dims_ok=%s spawned_ok=%s" % [
		res.x, res.y, str(dims_ok), str(spawned_ok)])
	var ok := dims_ok and spawned_ok
	if scene != null and is_instance_valid(scene):
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
