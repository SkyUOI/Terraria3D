extends SceneTree

# Rendered Vulkan showcase for TASK-0029 remaining mining/world TileIDs:
# GolfGrass(477)/GolfGrassHallowed(492), CorruptJungleGrass(661)/CrimsonJungleGrass(662),
# JungleThorns(69) and PlanteraThorns(655) with their vanilla support/plant combinations.
# Run via bash scripts/capture-game.sh missing_tileids_1280x720 tests/missing_tileids_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")

const SHOWCASE := [
	["GolfGrass", "YellowMarigold"],
	["GolfGrassHallowed", "HallowedPlants"],
	["CorruptJungleGrass", "CorruptThorns"],
	["CrimsonJungleGrass", "CrimsonThorns"],
	["JungleGrass", "JungleThorns"],
	["JungleGrass", "PlanteraThorns"],
]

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
	var wall_z := base.z - 2
	var origin := Vector3i(base.x - 3, base.y + 2, wall_z)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 3, origin.y - 2, wall_z - 1), Vector3(14, 9, 18))):
			break
		await physics_frame
	for x in range(origin.x - 3, origin.x + 11):
		for y in range(origin.y - 2, origin.y + 6):
			for z in range(wall_z - 1, wall_z + 14):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for x in range(origin.x - 2, origin.x + 10):
		for y in range(origin.y - 1, origin.y + 5):
			tool.set_voxel(Vector3i(x, y, wall_z - 2), int(world.GetBlockModel("Dirt")))
	for x in range(origin.x - 1, origin.x + 8):
		tool.set_voxel(Vector3i(x, origin.y - 1, wall_z), int(world.GetBlockModel("Stone")))
	for i in range(SHOWCASE.size()):
		var support := str(SHOWCASE[i][0])
		var plant := str(SHOWCASE[i][1])
		var x := origin.x + i
		tool.set_voxel(Vector3i(x, origin.y, wall_z), int(world.GetBlockModel(support)))
		tool.set_voxel(Vector3i(x, origin.y + 1, wall_z), int(world.GetBlockModel(plant)))
	tool = null

	var cam := Camera3D.new()
	cam.fov = 38.0
	cam.near = 0.05
	root.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 2.5, origin.y + 0.8, wall_z + 0.5))
	cam.global_position = center + Vector3(0.0, 1.7, 5.8)
	cam.look_at(center, Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.98, 0.98, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 12.0
	fill.shadow_enabled = false
	root.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.0, 3.0)
	var fill_left := OmniLight3D.new()
	fill_left.light_color = Color(0.95, 0.97, 1.0)
	fill_left.light_energy = 1.1
	fill_left.omni_range = 10.0
	fill_left.shadow_enabled = false
	root.add_child(fill_left)
	fill_left.global_position = center + Vector3(-4.0, -0.5, 2.5)

	for _i in range(180):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await shot("01_golf_evil_jungle_thorns")
	print("missing_tileids_showcase passed")
	quit(0)
