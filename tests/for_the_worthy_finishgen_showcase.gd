extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-FTW-FINISHGEN-ASH-LAVA-POCKETS-AND-SKY-PLANT-CLEANUP:
# 01: For the Worthy Underworld floor around the Hell Fortress with seeded glowing
#     FinishGetGoodWorld 1/15 Ash lava pockets (bounded compressed region).
# 02: Close-up of the densest lava-pocket cluster in the Underworld Ash floor.
# 03: For the Worthy floating Sky Island with CorruptGrass, Sunplate house intact and
#     all small sky flora removed by FinishGetGoodWorld plant cleanup.

const PLANT_IDS := ["TallGrass", "YellowMarigold", "SkyBlueFlower"]

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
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

func _write_getgood_world_file() -> void:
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
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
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

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _count_id(buf: VoxelBuffer, target: String) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) == target:
					count += 1
	return count

func _count_plants(buf: VoxelBuffer) -> int:
	var count := 0
	for id in PLANT_IDS:
		count += _count_id(buf, str(id))
	return count

func _pick_cluster(cells: Array) -> Array:
	var best: Vector3i = cells[0]
	var best_score := -1
	for raw in cells:
		var c: Vector3i = raw
		var score := 0
		for raw2 in cells:
			var o: Vector3i = raw2
			if abs(c.x - o.x) <= 6 and abs(c.y - o.y) <= 4 and abs(c.z - o.z) <= 6:
				score += 1
		if score > best_score:
			best_score = score
			best = c
	return [best, best_score]

func _cell_world_pos(cell: Vector3i) -> Vector3:
	return terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func run() -> void:
	_write_getgood_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	# Keep seeded pocket lava cells frozen so the showcase frames the exact
	# FinishGetGoodWorld initial pockets rather than post-tick flow.
	world.FluidSystem.set_process(false)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(180):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	player.visible = false
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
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
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var flags_ok := bool(world.GetGoodWorldActiveForTest) and bool(world.GetGoodLavaPocketsSeededForTest)
	var pocket_count := int(world.GetGoodLavaPocketCountForTest)
	var candidate_count := int(world.CountGetGoodAshLavaPocketCandidatesForTest())
	var cells: Array = []
	for i in range(pocket_count):
		cells.append(world.GetGoodLavaPocketCellAtForTest(i))
	var pockets_ok := flags_ok and pocket_count > 20 and candidate_count >= pocket_count * 8 and candidate_count <= pocket_count * 24
	for raw in cells:
		var cell: Vector3i = raw
		var pos := _cell_world_pos(cell)
		if int(world.FluidSystem.GetSimulationFluidTypeAt(pos)) != 2 or int(world.FluidSystem.GetSimulationLevelAt(pos)) != 8:
			pockets_ok = false
			break
	var cluster: Array = _pick_cluster(cells) if not cells.is_empty() else [Vector3i(18, int(world.HellFortFloorY), 0), 0]
	var cluster_cell: Vector3i = cluster[0]
	var cluster_score := int(cluster[1])

	# For the Worthy sky island: evil grass, zero small plants.
	var sky_top := int(world.SkyIslandTopY)
	var sky := _gen(Vector3i(96 - 10, sky_top - 1, -96 - 9), Vector3i(21, 9, 19))
	var sky_corrupt := _count_id(sky, "CorruptGrass")
	var sky_grass := _count_id(sky, "Grass")
	var sky_plants := _count_plants(sky)
	var sky_ok := sky_corrupt > 20 and sky_grass == 0 and sky_plants == 0

	# Showcase-only lights for Underworld readability.
	var lava_light := OmniLight3D.new()
	lava_light.light_color = Color(1.0, 0.62, 0.34)
	lava_light.light_energy = 3.2
	lava_light.omni_range = 26.0
	lava_light.shadow_enabled = false
	root.add_child(lava_light)
	lava_light.global_position = terrain.to_global(Vector3(cluster_cell.x + 1.0, cluster_cell.y + 5.0, cluster_cell.z + 1.0))
	var fill_light := OmniLight3D.new()
	fill_light.light_color = Color(1.0, 0.72, 0.5)
	fill_light.light_energy = 1.6
	fill_light.omni_range = 26.0
	fill_light.shadow_enabled = false
	root.add_child(fill_light)
	fill_light.global_position = terrain.to_global(Vector3(cluster_cell.x + 12.0, cluster_cell.y + 11.0, cluster_cell.z + 12.0))

	# 01: Wide view of the Underworld Ash floor near the Hell Fortress with lava pockets.
	await _look_at_site(
		Vector3(cluster_cell.x + 13.0, cluster_cell.y + 10.0, cluster_cell.z + 13.0),
		Vector3(cluster_cell.x, cluster_cell.y + 0.5, cluster_cell.z),
		220)
	free_cam.fov = 66.0
	await shot("01_ftw_underworld_lava_pockets_wide")

	# 02: Close-up of the densest lava-pocket cluster.
	await _look_at_site(
		Vector3(cluster_cell.x + 4.8, cluster_cell.y + 3.4, cluster_cell.z + 4.8),
		Vector3(cluster_cell.x, cluster_cell.y - 0.4, cluster_cell.z),
		80)
	free_cam.fov = 58.0
	await shot("02_ftw_underworld_lava_pocket_closeup")

	# 03: Evil sky island with CorruptGrass, house intact and all flora cleaned.
	await _look_at_site(
		Vector3(106.5, sky_top + 5.5, -88.5),
		Vector3(96.0, sky_top + 1.8, -96.0),
		220)
	free_cam.fov = 62.0
	await shot("03_ftw_evil_sky_island_no_plants")

	var ok := pockets_ok and sky_ok
	print("For the Worthy FinishGen remaining showcase complete: ok=%s flags=%s pockets=%s sky=%s pocket_count=%d candidate_count=%d cluster=%s cluster_score=%d lava_cells=%d corrupt_grass=%d grass=%d sky_plants=%d" % [
		str(ok), str(flags_ok), str(pockets_ok), str(sky_ok),
		pocket_count, candidate_count, str(cluster_cell), cluster_score,
		int(world.FluidSystem.SimulationCellCount), sky_corrupt, sky_grass, sky_plants])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
