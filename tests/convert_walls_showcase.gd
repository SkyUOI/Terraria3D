extends SceneTree

# Rendered Vulkan showcase for TASK-0025 WorldGen.Convert types 0..7 wall/tile conversion.
# Run via bash scripts/capture-game.sh convert_walls_1280x720 tests/convert_walls_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	var ui: Control = world.get_node("MainGameUI")
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	for _i in range(30):
		await physics_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := Vector3i(base.x - 5, base.y + 6, base.z - 2)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(120):
		if tool.is_area_editable(AABB(Vector3(origin.x - 2, origin.y - 2, origin.z - 2), Vector3(12, 8, 8))):
			break
		await physics_frame
	for x in range(origin.x - 2, origin.x + 10):
		for y in range(origin.y - 2, origin.y + 6):
			for z in range(origin.z - 2, origin.z + 6):
				tool.set_voxel(Vector3i(x, y, z), 0)

	var normal := Vector3i.BACK
	var specs := [
		["StoneWall", "PurpleSolution", Vector3i(0, 0, 0)],
		["StoneWall", "BlueSolution", Vector3i(0, 2, 0)],
		["StoneWall", "RedSolution", Vector3i(0, 4, 0)],
		["DirtWallUnsafe", "SandSolution", Vector3i(3, 0, 0)],
		["StoneWall", "SnowSolution", Vector3i(3, 2, 0)],
		["StoneWall", "DirtSolution", Vector3i(3, 4, 0)],
		["MudWallUnsafe", "DarkBlueSolution", Vector3i(6, 0, 0)],
		["CorruptGrassWallUnsafe", "GreenSolution", Vector3i(6, 2, 0)],
		["GrassWallUnsafe", "PurpleSolution", Vector3i(6, 4, 0)],
	]
	var progress = world.get_node("WorldProgress")
	var converted_walls := 0
	var before_walls := int(progress.AreaConvertedWalls)
	for spec in specs:
		var cell: Vector3i = origin + spec[2]
		tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
		if not world.Walls.PlaceWall(cell, normal, str(spec[0])):
			print("place wall failed: ", spec[0], " at ", cell)
		progress.ConvertArea(cell, 0, str(spec[1]), 1)
	converted_walls = int(progress.AreaConvertedWalls) - before_walls
	tool = null

	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	root.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 3.0, origin.y + 2.0, origin.z + 0.5))
	cam.global_position = center + Vector3(0.0, 0.4, 6.4)
	cam.look_at(center, Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.97, 0.94)
	fill.light_energy = 3.0
	fill.omni_range = 14.0
	fill.shadow_enabled = false
	root.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.0, 3.5)
	for _i in range(150):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await shot("01_solution_wall_tile_conversions")
	print("convert_walls_showcase walls=%d ok=%s" % [converted_walls, str(converted_walls == specs.size())])
	quit(0 if converted_walls == specs.size() else 1)
