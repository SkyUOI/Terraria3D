extends SceneTree

# Rendered Vulkan showcase for NPC-WORM-CHAIN-SEGMENTS-AI:
# Live multi-segment worm chains (Devourer / Wyvern / Giant Worm) spawned by
# their heads with vanilla AI_006 link spacing, frozen mid-pursuit for capture.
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
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	await create_timer(3.0).timeout
	for _i in range(20): await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.0).timeout
	for _i in range(24): await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(18.0, 0.93, 18.0)
	player.velocity = Vector3.ZERO
	player.visible = false
	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.4
	fill.omni_range = 38.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 8.0, -2.0)
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = floor_top + Vector3(12.0, 9.0, -17.0)
	cam.look_at(floor_top + Vector3(0.0, 1.8, -2.0), Vector3.UP)
	await create_timer(1.5).timeout
	for _i in range(16): await process_frame

func run() -> void:
	await setup_world()
	scene.SpawnManager.MaxSpawns = 200
	scene.SpawnManager.SpawnMinion("DevourerHead", floor_top + Vector3(-8.5, 4.5, 1.0))
	scene.SpawnManager.SpawnMinion("WyvernHead", floor_top + Vector3(-1.5, 5.5, -1.0))
	scene.SpawnManager.SpawnMinion("GiantWormHead", floor_top + Vector3(5.0, 3.0, 1.5))
	scene.SpawnManager.SpawnMinion("DuneSplicerHead", floor_top + Vector3(11.0, 4.0, -2.0))
	for _i in range(10):
		await physics_frame
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.set_physics_process(false)
			if enemy.has_node("Ai"): enemy.get_node("Ai").set_physics_process(false)
	await shot("01_live_worm_chains")
	var total := 0
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and bool(enemy.IsWormSegment): total += 1
	print("Worm chain showcase complete: live_trailing_segments=%d" % total)
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
