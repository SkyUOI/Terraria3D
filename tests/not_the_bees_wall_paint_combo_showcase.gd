extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-WALL-PAINT-COMBO-OVERRIDES:
# 01: Not the Bees + Drunk Dungeon interior: FinishDrunkGen overrides NotTheBees
#     DeepOrange(14) dungeon walls to BlackPaint(25).
# 02: Not the Bees + Drunk Jungle Temple chamber: FinishDrunkGen paints
#     LihzahrdWallUnsafe(87) with DeepLime(16).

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
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_from(local_cam: Vector3, local_target: Vector3, wait_frames: int = 220) -> void:
	player.global_position = terrain.to_global(local_target)
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 72.0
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

func _lamp(local_pos: Vector3, color: Color, energy: float) -> void:
	var lamp := OmniLight3D.new()
	lamp.light_color = color
	lamp.light_energy = energy
	lamp.omni_range = 12.0
	root.add_child(lamp)
	lamp.global_position = terrain.to_global(local_pos)

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 26
	viewer.view_distance_vertical_ratio = 0.65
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

	# 01 Dungeon colonnade with orange-painted dungeon wall panels.
	var dtop := int(world.DungeonTopY)
	var dcx := 118
	var dcz := -26
	_lamp(Vector3(dcx, dtop + 4.5, dcz), Color(1.0, 0.82, 0.58), 1.8)
	await _look_from(
		Vector3(dcx + 3.2, dtop + 4.8, dcz + 3.2),
		Vector3(dcx - 2.5, dtop + 3.2, dcz - 2.5),
		240)
	await shot("01_not_the_bees_drunk_dungeon_black_walls")

	# 02 Jungle Temple Golem altar chamber with LihzahrdWallUnsafe panels.
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	_lamp(Vector3(tcx, ttop - 24.0, tcz), Color(1.0, 0.86, 0.62), 2.2)
	await _look_from(
		Vector3(tcx + 5.5, ttop - 24.0, tcz + 5.5),
		Vector3(tcx - 2.0, ttop - 25.0, tcz - 2.0),
		240)
	await shot("02_not_the_bees_drunk_temple_deeplime_walls")

	var seed_ok := bool(world.NotTheBeesStructureWallsSeededForTest)
	var dungeon_wall_sample := Vector3i(dcx + 5, dtop + 3, dcz)
	var dungeon_wall_paint := int(player.WallPaintColorForTest(dungeon_wall_sample, Vector3i.LEFT))
	var ok := seed_ok and dungeon_wall_paint == 25
	print("Not the Bees wall paint combo showcase complete: ok=%s seeded=%s dungeonSamplePaint=%d size=%s" % [
		str(ok), str(seed_ok), dungeon_wall_paint, str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
