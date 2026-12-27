extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-ASHPLANTS-TILE-637-AND-DROPS:
# 01: Remix Underworld starting mound AshGrass rim/lip with Tile 637 AshPlants and AshTrees.
# 02: Outer Underworld Ash Forest floor carpeted with AshPlants on AshGrass (Remix world).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D
var light: OmniLight3D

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

func _write_remix_world_file() -> void:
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
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _id(m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 160) -> void:
	player.global_position = terrain.to_global(local_target)
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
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

func _line_of_sight_air(buf: VoxelBuffer, from_cell: Vector3i, to_cell: Vector3i, size: Vector3i) -> bool:
	var delta := to_cell - from_cell
	var steps := maxi(absi(delta.x), maxi(absi(delta.y), absi(delta.z))) * 2
	if steps <= 0:
		return true
	for i in range(1, steps):
		var t := float(i) / float(steps)
		var p := Vector3(from_cell).lerp(Vector3(to_cell), t).floor()
		if int(p.x) < 0 or int(p.y) < 0 or int(p.z) < 0 \
			or int(p.x) >= size.x or int(p.y) >= size.y or int(p.z) >= size.z:
			return false
		var pc := Vector3i(int(p.x), int(p.y), int(p.z))
		if pc == from_cell or pc == to_cell:
			continue
		var m := int(buf.get_voxel(pc.x, pc.y, pc.z, 0))
		if m != 0 and _id(m) != "AshPlants":
			return false
	return true

func _find_camera_near(buf: VoxelBuffer, size: Vector3i, target: Vector3i, min_d2: int, max_d2: int) -> Vector3i:
	var best_cam := Vector3i(-1, -1, -1)
	var best_score := -1
	for dz in range(-12, 13):
		for dy in range(0, 11):
			for dx in range(-12, 13):
				var d2 := dx * dx + dy * dy + dz * dz
				if d2 < min_d2 or d2 > max_d2:
					continue
				var cam := target + Vector3i(dx, dy, dz)
				if cam.x < 1 or cam.y < 1 or cam.z < 1 or cam.x >= size.x - 1 or cam.y >= size.y - 1 or cam.z >= size.z - 1:
					continue
				if int(buf.get_voxel(cam.x, cam.y, cam.z, 0)) != 0:
					continue
				if not _line_of_sight_air(buf, cam, target, size):
					continue
				var open := 0
				for az in range(-2, 3):
					for ax in range(-2, 3):
						for ay in range(-2, 3):
							var q := cam + Vector3i(ax, ay, az)
							if q.x < 0 or q.y < 0 or q.z < 0 or q.x >= size.x or q.y >= size.y or q.z >= size.z:
								continue
							if int(buf.get_voxel(q.x, q.y, q.z, 0)) == 0:
								open += 1
				if open > best_score:
					best_score = open
					best_cam = cam
	return best_cam

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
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
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	var flags_ok := bool(world.RemixTerrainActiveForTest)
	var plant_model := int(world.GetBlockModel("AshPlants"))
	var flags_and_model := flags_ok and plant_model > 0

	# 1. Remix starting mound AshGrass rim/lip plant count and floor validation.
	var floor_y := int(world.RemixSpawnFloorY)
	var mound_origin := Vector3i(-16, floor_y - 2, -14)
	var mound_size := Vector3i(32, 24, 28)
	var mound_buf := _gen(mound_origin, mound_size)
	var mound_plants := 0
	var mound_bad_floor := 0
	var mound_models := {}
	for z in mound_size.z:
		for x in mound_size.x:
			for y in range(1, mound_size.y):
				var mm := int(mound_buf.get_voxel(x, y, z, 0))
				if _id(mm) != "AshPlants":
					continue
				mound_plants += 1
				mound_models[mm] = int(mound_models.get(mm, 0)) + 1
				if _id(int(mound_buf.get_voxel(x, y - 1, z, 0))) != "AshGrass":
					mound_bad_floor += 1

	# 2. Outer Underworld Ash Forest region (-160, 20): find a roomy plant target + camera.
	var center_surf := int(progress.GetSurfaceHeightAt(-160, 20))
	var forest_origin := Vector3i(-176, center_surf - 485, 4)
	var forest_size := Vector3i(32, 60, 32)
	var forest_buf := _gen(forest_origin, forest_size)
	var forest_plants := 0
	var forest_bad_floor := 0
	var forest_models := {}
	var plant_cells: Array[Vector3i] = []
	for z in forest_size.z:
		for x in forest_size.x:
			for y in range(1, forest_size.y):
				var fm := int(forest_buf.get_voxel(x, y, z, 0))
				if _id(fm) != "AshPlants":
					continue
				forest_plants += 1
				forest_models[fm] = int(forest_models.get(fm, 0)) + 1
				if _id(int(forest_buf.get_voxel(x, y - 1, z, 0))) != "AshGrass":
					forest_bad_floor += 1
				if x >= 8 and x < forest_size.x - 8 and z >= 8 and z < forest_size.z - 8 and y < forest_size.y - 8:
					plant_cells.append(Vector3i(x, y, z))

	var best_target := Vector3i(-1, -1, -1)
	var best_cam := Vector3i(-1, -1, -1)
	var best_score := -1000000000
	for pcell in plant_cells:
		var clearance := 0
		for cdy in range(1, 7):
			if pcell.y + cdy >= forest_size.y or int(forest_buf.get_voxel(pcell.x, pcell.y + cdy, pcell.z, 0)) != 0:
				break
			clearance += 1
		if clearance < 4:
			continue
		var cam := _find_camera_near(forest_buf, forest_size, pcell, 25, 160)
		if cam.x < 0:
			continue
		var nearby := 0
		var nearby_trunks := 0
		for dz in range(-8, 9):
			for dx in range(-8, 9):
				for dy in range(-1, 8):
					var q := pcell + Vector3i(dx, dy, dz)
					if q.x < 0 or q.y < 0 or q.z < 0 or q.x >= forest_size.x or q.y >= forest_size.y or q.z >= forest_size.z:
						continue
					var qm := int(forest_buf.get_voxel(q.x, q.y, q.z, 0))
					if _id(qm) == "AshPlants" and absi(dz) <= 5 and absi(dx) <= 5 and dy >= 0 and dy <= 2:
						nearby += 1
					elif qm != 0 and _id(qm) == "AshTrunk":
						nearby_trunks += 1
		var score := nearby * 25 + (5 if nearby_trunks > 0 else 0) * 30 + clearance * 6 \
			+ (pcell - Vector3i(16, 36, 16)).length_squared() * -1
		if score > best_score:
			best_score = score
			best_target = pcell
			best_cam = cam

	var frames_ok := mound_models.size() >= 4 and forest_models.size() >= 3
	for mk in mound_models.keys():
		if int(mk) < plant_model + 6 or int(mk) > plant_model + 10:
			frames_ok = false
	for mk in forest_models.keys():
		if int(mk) < plant_model or int(mk) > plant_model + 5:
			frames_ok = false
	var counts_ok := flags_and_model and mound_plants > 30 and forest_plants > 50 \
		and mound_bad_floor == 0 and forest_bad_floor == 0 and best_target.x >= 0 and frames_ok

	light = OmniLight3D.new()
	light.omni_range = 30.0
	light.shadow_enabled = false
	root.add_child(light)

	# 01: Remix starting mound AshGrass rim with AshPlants.
	light.light_color = Color(1.0, 0.62, 0.34)
	light.light_energy = 5.0
	light.global_position = terrain.to_global(Vector3(0.0, floor_y + 10.0, 0.0))
	await _look_at_site(
		Vector3(0.0, floor_y + 22.0, 18.0),
		Vector3(0.0, floor_y + 2.5, 0.0),
		180)
	free_cam.fov = 58.0
	await shot("01_remix_mound_ash_plants")

	# 02: Outer Ash Forest AshGrass floor with AshPlants and AshTrees.
	if best_target.x >= 0:
		var cam_world := Vector3(forest_origin + best_cam) + Vector3(0.5, 0.5, 0.5)
		var look_world := Vector3(forest_origin + best_target) + Vector3(0.5, 0.5, 0.5)
		light.light_color = Color(1.0, 0.72, 0.48)
		light.light_energy = 4.6
		light.global_position = terrain.to_global(look_world + Vector3(0, 2.5, 0))
		await _look_at_site(cam_world, look_world, 180)
		free_cam.fov = 68.0
		await shot("02_ash_forest_ash_plants")
	else:
		await shot("02_ash_forest_ash_plants")

	var ok := counts_ok and best_target.x >= 0
	print("Ash plants showcase complete: ok=%s flags_model=%s counts=%s frames=%s mound_plants=%d forest_plants=%d mound_models=%s forest_models=%s mound_bad=%d forest_bad=%d target=%s cam=%s forest_origin=%s" % [
		str(ok), str(flags_and_model), str(counts_ok), str(frames_ok), mound_plants, forest_plants,
		str(mound_models), str(forest_models), mound_bad_floor, forest_bad_floor,
		str(forest_origin + best_target), str(forest_origin + best_cam), str(forest_origin)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
