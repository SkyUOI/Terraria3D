extends SceneTree

# Rendered Vulkan showcase for NPC-HOUSING-HAPPINESS-3D:
# 01: 3D 9x7x6 enclosed room with walls, door, torch, table, chair and the
#     Equipment menu Housing page showing a successful Housing Query.
# 02: Assigning the Guide to the same room from the Housing page (status feedback).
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
	var ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
			npc.global_position = player.global_position + Vector3(400.0, 0.0, 400.0)
			npc.HomePosition = npc.global_position
			npc.HasMovedIn = false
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
	ui.visible = true

	var cam := Camera3D.new()
	cam.fov = 72.0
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
	for _i in range(20): await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.0).timeout
	for _i in range(18): await process_frame

	# Interior 11x8x8 (704 voxels, valid vanilla 60..750 range) with a front door.
	var origin := Vector3i(floor_x - 5, floor_y + 1, floor_z - 4)
	var size := Vector3i(11, 8, 8)
	var stone: int = world.GetBlockModel("Stone")
	tool.value = stone
	tool.do_box(origin + Vector3i(-1, -1, -1), origin + size)
	tool.value = 0
	tool.do_box(origin, origin + size - Vector3i.ONE)
	var door_cell := origin + Vector3i(size.x / 2, 0, -1)
	tool.set_voxel(door_cell, 0)
	await process_frame

	# Background wall panels across the back and both side walls.
	for x in range(size.x):
		for y in range(size.y):
			world.Walls.PlaceWall(origin + Vector3i(x, y, size.z), Vector3i.FORWARD, "WoodWall")
	for z in range(size.z):
		for y in range(size.y):
			world.Walls.PlaceWall(origin + Vector3i(-1, y, z), Vector3i.RIGHT, "WoodWall")
			world.Walls.PlaceWall(origin + Vector3i(size.x, y, z), Vector3i.LEFT, "StoneWall")

	# Furniture: door, table, chair and two torches.
	player.GiveItem("WoodenDoor", 1)
	player.GiveItem("WoodenTable", 1)
	player.GiveItem("WoodenChair", 1)
	player.GiveItem("Torch", 2)
	player.SelectItemById("WoodenDoor")
	player.PlaceSelectedBlockAt(door_cell)
	var table_cell := origin + Vector3i(1, 0, size.z - 2)
	var chair_cell := origin + Vector3i(2, 0, size.z - 2)
	var torch_a := origin + Vector3i(1, 3, size.z - 1)
	var torch_b := origin + Vector3i(size.x - 2, 3, size.z - 1)
	for pair in [["WoodenTable", table_cell], ["WoodenChair", chair_cell], ["Torch", torch_a], ["Torch", torch_b]]:
		player.SelectItemById(str(pair[0]))
		player.PlaceSelectedBlockAt(pair[1])
	await process_frame

	var center_cell := origin + Vector3i(size.x / 2, 2, size.z / 2)
	var center_global: Vector3 = terrain.to_global(Vector3(center_cell.x + 0.5, center_cell.y + 0.5, center_cell.z + 0.5))
	var guide: CharacterBody3D = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Guide":
			guide = npc
			break
	if guide != null:
		guide.visible = true
		guide.global_position = terrain.to_global(Vector3(origin.x + size.x - 2.4, origin.y + 0.05, origin.z + size.z - 2.8))
		guide.HomePosition = guide.global_position
		guide.HasMovedIn = false

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.86, 0.7)
	fill.light_energy = 2.6
	fill.omni_range = 12.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = terrain.to_global(Vector3(origin.x + size.x * 0.5, origin.y + 4.0, origin.z + 3.0))
	player.visible = false
	cam.global_position = terrain.to_global(Vector3(origin.x + size.x * 0.45, origin.y + 4.2, origin.z + 1.1))
	cam.look_at(terrain.to_global(Vector3(origin.x + size.x * 0.58, origin.y + 1.5, origin.z + size.z - 1.6)), Vector3.UP)
	await create_timer(2.4).timeout
	for _i in range(20): await process_frame

	# 01: Housing Query from the Equipment menu Housing page.
	ui.ShowHousingPage()
	await process_frame
	ui.BeginHousingQuery()
	var valid: bool = bool(ui.HousingQueryAtWorld(center_global))
	for _i in range(8): await process_frame
	await shot("01_housing_query_ui")

	# 02: Assign the Guide to the queried room (status feedback in the housing page).
	var assigned := false
	if ui.BeginHousingAssignment("Guide"):
		assigned = bool(ui.AssignHousingAt("Guide", center_global))
	for _i in range(8): await process_frame
	await shot("02_housing_assigned_guide")
	print("Housing showcase complete: valid=%s assigned=%s guide_moved_in=%s" % [
		str(valid), str(assigned), str(guide != null and guide.HasMovedIn)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
