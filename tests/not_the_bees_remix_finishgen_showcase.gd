extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-REMNANT-FLUIDS-AND-FINISHGEN:
# 01: FTW+Not the Bees Corruption chasm surface showing JungleGrass converted to
#     CorruptGrass within 20 tiles of Ebonstone (FinishNotTheBees).
# 02: Underworld Ruined Obsidian Fortress interior showing HellstoneBrick rings
#     converted to CrispyHoneyBlock for For the Worthy + Not the Bees.
# Also prints fluid checks: WestOcean Honey, EastOcean Water, SkyLake Honey, SkyLake2 Water.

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
		"GetGoodWorld": true,
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_from(local_cam: Vector3, local_target: Vector3, wait_frames: int = 200, fov: float = 68.0) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.fov = fov
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _scan_counts(origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 34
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

	var corrupt_top := int(world.CorruptionSurfaceY)
	var corrupt_counts := _scan_counts(Vector3i(122, corrupt_top - 8, 30), Vector3i(22, 12, 21))
	var crimson_top := int(world.CrimsonSurfaceY)
	var crimson_counts := _scan_counts(Vector3i(-143, crimson_top - 8, 30), Vector3i(22, 12, 21))
	var floor_y := int(world.HellFortFloorY)
	var fort_counts := _scan_counts(Vector3i(18 - 7, floor_y + 4, -7), Vector3i(15, 9, 15))
	var fluids = world.FluidSystem
	var west_type := int(fluids.FluidVolumeType("WestOcean"))
	var east_type := int(fluids.FluidVolumeType("EastOcean"))
	var sky1 := int(fluids.FluidVolumeType("SkyLake"))
	var sky2 := int(fluids.FluidVolumeType("SkyLake2"))

	await _look_from(
		Vector3(122.0, corrupt_top + 13.0, 25.0),
		Vector3(136.0, corrupt_top - 3.0, 40.0),
		220, 70.0)
	await shot("01_finish_not_the_bees_corrupt_grass_chasm")

	await _look_from(
		Vector3(13.5, floor_y + 7.5, -4.0),
		Vector3(24.0, floor_y + 8.0, 5.0),
		220, 82.0)
	var lamp := OmniLight3D.new()
	lamp.light_energy = 3.0
	lamp.omni_range = 9.0
	lamp.light_color = Color(1.0, 0.82, 0.62)
	root.add_child(lamp)
	lamp.global_position = terrain.to_global(Vector3(18.0, floor_y + 8.5, 0.0))
	for _i in range(4):
		await process_frame
	await shot("02_finish_not_the_bees_fort_crispy_honey_ring")

	var ok: bool = int(corrupt_counts.get("CorruptGrass", 0)) > 0 \
		and int(crimson_counts.get("CrimsonGrass", 0)) > 0 \
		and int(fort_counts.get("CrispyHoneyBlock", 0)) > 20 \
		and int(fort_counts.get("HellstoneBrick", 0)) == 0 \
		and west_type == 3 and east_type == 1 and sky1 == 3 and sky2 == 1
	print("Not the Bees finishgen showcase complete: ok=%s corruptGrass=%d crimsonGrass=%d crispy=%d hellBrick=%d west=%d east=%d sky1=%d sky2=%d size=%s" % [
		str(ok), int(corrupt_counts.get("CorruptGrass", 0)), int(crimson_counts.get("CrimsonGrass", 0)),
		int(fort_counts.get("CrispyHoneyBlock", 0)), int(fort_counts.get("HellstoneBrick", 0)),
		west_type, east_type, sky1, sky2, str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
