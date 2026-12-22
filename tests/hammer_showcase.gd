extends SceneTree

# Rendered Vulkan showcase for WORLD-SLOPES-HAMMER:
# 01: full/half/4 slopes in Stone + four WoodPlatform stair states.
# 02: hammer shapes across Hardmode/Aether/brick/biome block atlas rows.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var cam := Camera3D.new()
	cam.fov = 52.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(3.5).timeout
	for _i in range(20): await process_frame

	var tool = terrain.get_voxel_tool()
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 24, floor_y - 2, floor_z - 14), Vector3i(floor_x + 24, floor_y, floor_z + 14))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 24, floor_y + 1, floor_z - 14), Vector3i(floor_x + 24, floor_y + 14, floor_z + 14))
	await create_timer(2.2).timeout
	for _i in range(20): await process_frame

	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")

	# Row 1: Stone full, half, slope1..4 (y = floor_y+1, z = floor_z-2).
	for i in range(6):
		var cell := Vector3i(floor_x - 6 + i * 2, floor_y + 1, floor_z - 2)
		tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
		for _hit in range(i):
			player.HammerVoxelAt(cell)

	# Row 2: WoodPlatform flat, slope1, slope2, half (y = floor_y+1, z = floor_z+1).
	var platform_hits := [0, 1, 2, 3]
	for i in range(4):
		var cell := Vector3i(floor_x - 5 + i * 2, floor_y + 1, floor_z + 1)
		tool.set_voxel(cell, int(world.GetBlockModel("WoodPlatform")))
		for _hit in range(platform_hits[i]):
			player.HammerVoxelAt(cell)

	# Row 3: material textures across new shapeable block groups (z = floor_z+4).
	var material_ids := ["Pearlstone", "HallowedGrass", "ShimmerBlock", "GrayBrick", "JungleGrass", "LifeCrystalBlock"]
	var material_hits := [1, 2, 3, 4, 5, 3]
	for i in range(material_ids.size()):
		var cell := Vector3i(floor_x - 6 + i * 2, floor_y + 1, floor_z + 4)
		tool.set_voxel(cell, int(world.GetBlockModel(str(material_ids[i]))))
		for _hit in range(material_hits[i]):
			player.HammerVoxelAt(cell)

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.86)
	fill.light_energy = 3.0
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = terrain.to_global(Vector3(floor_x, floor_y + 8, floor_z))
	player.visible = false

	# 01: Stone shapes + WoodPlatform stairs.
	cam.global_position = terrain.to_global(Vector3(floor_x - 0.2, floor_y + 4.6, floor_z - 12.5))
	cam.look_at(terrain.to_global(Vector3(floor_x, floor_y + 2.0, floor_z - 0.5)), Vector3.UP)
	await create_timer(1.8).timeout
	for _i in range(20): await process_frame
	await shot("01_hammer_slopes_and_platform_stairs")

	# 02: Hammer shapes on Hardmode/Aether/brick/biome atlas rows.
	cam.global_position = terrain.to_global(Vector3(floor_x - 0.2, floor_y + 4.4, floor_z + 12.5))
	cam.look_at(terrain.to_global(Vector3(floor_x, floor_y + 2.0, floor_z + 4.0)), Vector3.UP)
	await create_timer(0.6).timeout
	for _i in range(12): await process_frame
	await shot("02_hammer_material_shapes")
	print("Hammer showcase complete: stone_shapes=6 platform_states=4 material_shapes=%d" % material_ids.size())
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
