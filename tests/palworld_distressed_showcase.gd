extends SceneTree

# Rendered Vulkan showcase for NPC-PALWORLD-DISTRESSED-RESCUE-PARITY:
# Live PalworldCattivaDistressed (NPC 695) and PalworldFoxsparksDistressed (NPC 696)
# spawned through SpawnManager with their two GoblinArcher (NPC 111) guards.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if output.is_empty():
		output = ".godot/continuation/palworld_distressed"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(output))
	var world: Node = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(300):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(640.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.set_physics_process(false)
	player.SetThirdPersonView(false)
	var ui := world.get_node_or_null("MainGameUI")
	if ui != null: ui.visible = false
	for group in ["npc", "enemy", "ambient_critters"]:
		for n in get_nodes_in_group(group):
			if is_instance_valid(n): n.queue_free()
	await process_frame
	await process_frame

	# Stable flat stage above the local terrain so both pals and all four guards read clearly.
	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 34
	var floor_z := int(floor(p_local.z)) - 6
	await create_timer(3.0).timeout
	for _i in range(16): await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 24, floor_y - 3, floor_z - 16), Vector3i(floor_x + 24, floor_y, floor_z + 16))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 24, floor_y + 1, floor_z - 16), Vector3i(floor_x + 24, floor_y + 16, floor_z + 16))
	await create_timer(2.0).timeout
	for _i in range(20): await process_frame
	var floor_top: Vector3 = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 1.0, 14.0)
	player.visible = false
	await create_timer(1.5).timeout
	for _i in range(16): await process_frame
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.2
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.0, -1.0)

	world.SpawnManager.SpawnMinion("PalworldCattivaDistressed", floor_top + Vector3(-2.7, 0.8, -2.0))
	world.SpawnManager.SpawnMinion("PalworldFoxsparksDistressed", floor_top + Vector3(2.7, 0.8, -2.0))
	for _i in range(30):
		await physics_frame
		await process_frame
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.set_physics_process(false)
			if enemy.has_node("Ai"): enemy.get_node("Ai").set_physics_process(false)
	var cam := Camera3D.new()
	cam.fov = 50.0
	root.add_child(cam)
	cam.current = true
	cam.look_at_from_position(floor_top + Vector3(0.0, 3.2, 7.8), floor_top + Vector3(0.0, 0.7, -2.0), Vector3.UP)
	for _i in range(8):
		await process_frame
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join("01_palworld_distressed_with_guards.png"))
	var pals := 0
	var guards := 0
	for enemy in get_nodes_in_group("enemy"):
		if not is_instance_valid(enemy): continue
		if bool(enemy.IsPalworldDistressed): pals += 1
		elif str(enemy.TypeId) == "GoblinArcher": guards += 1
	print("Palworld distressed showcase complete: pals=%d guards=%d" % [pals, guards])
	world.queue_free()
	await process_frame
	quit(0)
