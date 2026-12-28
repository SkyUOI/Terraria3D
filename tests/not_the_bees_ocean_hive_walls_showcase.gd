extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-OCEAN-HONEY-AND-HIVE-WALLS:
# 01: Inside the Not the Bees Underground Beehive dome showing natural HiveWall
#     background panels (HiveWall 108 uses the identical Wall_86 sheet) around the
#     honey pool / HiveBlock chamber.
# 02: West (opposite Dungeon) ocean volume converted to Honey.
# 03: Dungeon-side East ocean volume kept as Water.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: VoxelTerrain
var free_cam: Camera3D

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

func _write_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_from(local_cam: Vector3, local_target: Vector3, wait_frames: int = 200) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 68.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _count_hive_walls(cx: int, cy: int, cz: int) -> Dictionary:
	var dirs := [Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD]
	var counts := {}
	var entries: Array = []
	for y in range(cy - 9, cy + 10):
		for z in range(cz - 11, cz + 12):
			for x in range(cx - 11, cx + 12):
				var air := Vector3i(x, y, z)
				for dir in dirs:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
					if entries.is_empty():
						entries.append([solid, normal, wall_id])
	return {"counts": counts, "entries": entries}

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 24
	viewer.view_distance_vertical_ratio = 0.7
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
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
	player.visible = false
	world.SetWorldDifficulty("Classic")
	ui.visible = false
	await create_timer(0.8).timeout
	await process_frame

	var cx := -74
	var cz := -40
	var cy := int(world.HiveCenterY)
	var scan := _count_hive_walls(cx, cy, cz)
	var counts: Dictionary = scan["counts"]
	var entries: Array = scan["entries"]
	var sample_path := ""
	if not entries.is_empty():
		var e: Array = entries[0]
		sample_path = str(world.Walls.GetWallTexturePathForTest(e[0], e[1]))
	var fluids = world.FluidSystem
	var west_type := int(fluids.FluidVolumeType("WestOcean"))
	var east_type := int(fluids.FluidVolumeType("EastOcean"))
	var sky1 := int(fluids.FluidVolumeType("SkyLake"))
	var sky2 := int(fluids.FluidVolumeType("SkyLake2"))
	var pond := int(fluids.FluidVolumeType("ForestPond"))

	# Camera inside the hive air cavity looking across the honey pool and HiveWall shell.
	await _look_from(
		Vector3(cx + 5.4, cy + 1.6, cz + 5.4),
		Vector3(cx - 1.0, cy - 1.0, cz - 1.0),
		220)
	await shot("01_not_the_bees_hive_interior_hivewall")

	var viewer2 = world.get_node("Player/VoxelViewer")
	viewer2.view_distance = 44
	await _look_from(Vector3(-176.0, 58.0, 28.0), Vector3(-214.0, 38.0, 0.0), 260)
	await shot("02_not_the_bees_west_ocean_honey")
	await _look_from(Vector3(176.0, 58.0, 28.0), Vector3(214.0, 38.0, 0.0), 260)
	await shot("03_not_the_bees_east_ocean_water")

	# Confirm wall sample resolved to the HiveWall sheet and fluid conversion values.
	var ok: bool = int(counts.get("HiveWall", 0)) > 100 \
		and counts.size() == 1 \
		and sample_path.ends_with("Wall_108.png") \
		and west_type == 3 and east_type == 1 \
		and sky1 == 3 and sky2 == 1 and pond == 1
	print("Not the Bees ocean/hive walls showcase complete: ok=%s hiveWalls=%d sample=%s westOcean=%d eastOcean=%d skyLake=%d skyLake2=%d pond=%d size=%s" % [
		str(ok), int(counts.get("HiveWall", 0)), sample_path,
		west_type, east_type, sky1, sky2, pond, str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
