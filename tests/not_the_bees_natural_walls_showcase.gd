extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-NATURAL-MUSHROOM-MUD-WALLS:
# Inside the Not the Bees Glowing Mushroom biome cavity showing natural background
# panels: Mud shell faces keep MudWallUnsafe(15, Wall_15.png) while
# MushroomGrass/GlowingMushroomBlock faces convert MushroomUnsafe(80) to project
# HiveWall(108, identical Wall_86 sheet).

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

func _scan_mushroom_walls(cx: int, cy: int, cz: int) -> Dictionary:
	var dirs := [Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD]
	var counts := {}
	for y in range(cy - 8, cy + 9):
		for z in range(cz - 13, cz + 14):
			for x in range(cx - 15, cx + 16):
				var air := Vector3i(x, y, z)
				for dir in dirs:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
	return counts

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

	var cx := 32
	var cz := 72
	var cy := int(world.MushroomCenterY)
	var counts := _scan_mushroom_walls(cx, cy, cz)
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 76.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	player.global_position = terrain.to_global(Vector3(cx, cy, cz))
	free_cam.global_position = terrain.to_global(Vector3(cx + 6.0, cy + 2.0, cz + 4.5))
	free_cam.look_at(terrain.to_global(Vector3(cx - 1.5, cy - 2.0, cz - 1.5)), Vector3.UP)
	var lamp := OmniLight3D.new()
	lamp.light_energy = 2.4
	lamp.omni_range = 12.0
	lamp.light_color = Color(0.86, 0.92, 1.0)
	root.add_child(lamp)
	lamp.global_position = terrain.to_global(Vector3(cx, cy + 1.0, cz))
	for _i in range(220):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await shot("01_not_the_bees_mushroom_natural_walls")

	var ok: bool = int(counts.get("MudWallUnsafe", 0)) > 50 \
		and int(counts.get("HiveWall", 0)) > 50 \
		and int(counts.get("MushroomWallUnsafe", 0)) == 0 \
		and bool(world.NotTheBeesMushroomWallsSeededForTest)
	print("Not the Bees natural mushroom walls showcase complete: ok=%s mud=%d hive=%d mushroom=%d size=%s" % [
		str(ok), int(counts.get("MudWallUnsafe", 0)), int(counts.get("HiveWall", 0)),
		int(counts.get("MushroomWallUnsafe", 0)), str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
