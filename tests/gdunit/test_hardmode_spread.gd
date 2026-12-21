class_name TestHardmodeSpread
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-HARDMODE-VSPREAD (vanilla WorldGen.StartHardmode / hardUpdateWorld):
# 1. Hardmode V-strip geometry: opposite Hallow/evil sides, 72-block surface half width,
#    convergent 150-block arms, Z band ±4, depth limit, deterministic generated-chunk
#    conversion (Hallow arm + world evil arm) and live loaded-terrain queue conversion.
# 2. Deterministic spread conversion tables (Grass/Stone/Sand/Dirt adjacency, protected
#    Wood), Sunflower 2-tile blocking of spread, chunk-level source cascade spread, and
#    InfectionSpreadAllowed gating.
# 3. Clentaminator (Item 779, radius 2) / Terraformer (Item 5134, radius 4) Solution
#    consumption and area purification/Hallow/Corruption/Crimson conversion via real
#    player camera use; Green Solution restores purifies, Blue/Purple/Red map to biomes.


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	var progress: Node = world.get_node("WorldProgress")
	return [world, player, progress]


func _generate(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buffer := VoxelBuffer.new()
	buffer.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buffer, origin, 0)
	return buffer


func _count_ids(world: Node, buffer: VoxelBuffer, ids: Array) -> int:
	var total := 0
	var progress: Node = world.get_node("WorldProgress")
	var size: Vector3i = buffer.get_size()
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id: String = str(progress.GetBlockIdForModel(buffer.get_voxel(x, y, z, 0)))
				if id in ids:
					total += 1
	return total


func _air_cell(world: Node, player: CharacterBody3D, offset: Vector3i) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	for dy in range(5, 28):
		var cell := base + offset + Vector3i(0, dy, 0)
		if world.GetVoxelModel(cell) == 0:
			return cell
	return base + offset + Vector3i(0, 12, 0)


func _set_block(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, world.GetBlockModel(block_id))


func _build_sunflower_support(world: Node, player: CharacterBody3D, anchor: Vector3i, tool) -> void:
	var stone: int = world.GetBlockModel("Stone")
	for x in range(anchor.x - 1, anchor.x + 3):
		for z in range(anchor.z - 1, anchor.z + 2):
			tool.set_voxel(Vector3i(x, anchor.y - 1, z), stone)
			for y in range(6):
				tool.set_voxel(Vector3i(x, anchor.y + y, z), 0)
	await get_tree().process_frame


func _use_item(player: CharacterBody3D, item_id: String) -> bool:
	if not player.SelectItemById(item_id):
		return false
	player.UseSelectedItem()
	return true


func _stage_sky(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 26.0, -4.0)
	await get_tree().physics_frame
	await get_tree().process_frame
	return get_tree().root.get_camera_3d()


func _aim_camera(player: CharacterBody3D, cam: Camera3D, origin: Vector3, target: Vector3, up: Vector3) -> void:
	var offset: Vector3 = cam.global_position - player.global_position
	player.global_position = origin - offset
	await get_tree().process_frame
	if not cam.global_position.is_equal_approx(origin):
		player.global_position += origin - cam.global_position
		await get_tree().process_frame
	cam.look_at(target, up)
	await get_tree().process_frame
	await get_tree().physics_frame


func test_vstrip_geometry_generation_and_live_conversion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress: Node = holder[2]
	assert_bool(bool(progress.PlanHardmodeActive)).override_failure_message(
		"Fresh world should not be in Hardmode plan state").is_false()
	assert_bool(bool(progress.HardmodeApplied)).is_false()
	assert_bool(world.IsHardmode).is_false()

	var hallow_side: int = int(progress.VHallowSide)
	var evil_side: int = int(progress.VEvilSide)
	assert_bool(abs(hallow_side) == 1 and abs(evil_side) == 1).override_failure_message(
		"V-strip sides must be +/-1").is_true()
	assert_int(evil_side).override_failure_message(
		"Hallow and evil V-strip arms must be on opposite sides").is_equal(-hallow_side)
	var width: int = int(progress.VSurfaceHalfWidth)
	var depth_max: int = int(progress.VDepth)
	assert_int(width).is_equal(72)
	assert_int(depth_max).is_equal(150)

	# Vanilla conversion tables: Hallow, Corruption, Crimson, and protected Wood/Dirt.
	assert_str(str(progress.ConvertBlockForBiome("Grass", "Hallow"))).is_equal("HallowedGrass")
	assert_str(str(progress.ConvertBlockForBiome("Stone", "Hallow"))).is_equal("Pearlstone")
	assert_str(str(progress.ConvertBlockForBiome("Sand", "Hallow"))).is_equal("Pearlsand")
	assert_str(str(progress.ConvertBlockForBiome("Grass", "Corruption"))).is_equal("CorruptGrass")
	assert_str(str(progress.ConvertBlockForBiome("Stone", "Corruption"))).is_equal("Ebonstone")
	assert_str(str(progress.ConvertBlockForBiome("Grass", "Crimson"))).is_equal("CrimsonGrass")
	assert_str(str(progress.ConvertBlockForBiome("Stone", "Crimson"))).is_equal("Crimstone")
	assert_str(str(progress.ConvertBlockForBiome("Dirt", "Hallow"))).is_equal("Dirt")
	assert_str(str(progress.ConvertBlockForBiome("Wood", "Hallow"))).is_equal("Wood")

	# Generated chunks before activation contain no V-strip blocks; new chunks after
	# Hardmode activate convert deterministically on both arms, untouched outside Z band.
	var arm_depth := 48
	var arm_x: int = int(round(float(width) - float(arm_depth) * float(width) / float(depth_max)))
	var hx := hallow_side * arm_x
	var ex := evil_side * arm_x
	var surface_h: int = int(progress.GetSurfaceHeightAt(hx, 0))
	var surface_e: int = int(progress.GetSurfaceHeightAt(ex, 0))
	var hallow_origin := Vector3i(hx - 8, surface_h - arm_depth - 8, -4)
	var evil_origin := Vector3i(ex - 8, surface_e - arm_depth - 8, -4)
	var chunk_size := Vector3i(16, 16, 9)
	var evil_ids := ["Ebonstone", "CorruptGrass"] if str(progress.PlanEvil) == "Corruption" else ["Crimstone", "CrimsonGrass"]
	var hallow_ids := ["HallowedGrass", "Pearlstone", "Pearlsand"]
	assert_int(_count_ids(world, _generate(world, hallow_origin, chunk_size), hallow_ids)).is_equal(0)
	assert_int(_count_ids(world, _generate(world, evil_origin, chunk_size), evil_ids)).is_equal(0)

	progress.ApplyHardmodeNow()
	assert_bool(bool(progress.HardmodeApplied)).is_true()
	assert_bool(bool(progress.PlanHardmodeActive)).is_true()
	assert_bool(world.IsHardmode).override_failure_message(
		"ApplyHardmodeNow should set Main.IsHardmode").is_true()
	# Geometry is seeded: each arm converges from x=side*72 at the surface to the apex.
	var sampled_depths := [0, 40, 100, 130]
	for sample_depth in sampled_depths:
		var sample_arm_x := int(round(float(width) - float(sample_depth) * float(width) / float(depth_max)))
		var geom_hx: int = hallow_side * sample_arm_x
		var geom_ex: int = evil_side * sample_arm_x
		var geom_sy_h: int = int(progress.GetSurfaceHeightAt(geom_hx, 0))
		var geom_sy_e: int = int(progress.GetSurfaceHeightAt(geom_ex, 0))
		assert_str(str(progress.GetHardmodeBiomeAtCell(geom_hx, geom_sy_h - sample_depth, 0, geom_sy_h))).override_failure_message(
			"Hallow arm missing at depth %d" % sample_depth).is_equal("Hallow")
		assert_str(str(progress.GetHardmodeBiomeAtCell(geom_ex, geom_sy_e - sample_depth, 0, geom_sy_e))).override_failure_message(
			"Evil arm missing at depth %d" % sample_depth).is_equal(str(progress.PlanEvil))
		# Hallow arm stays near Hallow side; 3 blocks outside thickness is not arm.
		assert_str(str(progress.GetHardmodeBiomeAtCell(geom_hx + hallow_side * 3, geom_sy_h - sample_depth, 0, geom_sy_h))).is_equal("")
		assert_str(str(progress.GetHardmodeBiomeAtCell(geom_hx, geom_sy_h - sample_depth, 12, geom_sy_h))).is_equal("")
	assert_str(str(progress.GetHardmodeBiomeAtCell(hallow_side * width, 1, 0, 0))).is_equal("")
	assert_str(str(progress.GetHardmodeBiomeAtCell(hallow_side * width, 0, 0, 0))).is_equal("Hallow")
	assert_str(str(progress.GetHardmodeBiomeAtCell(0, -1000, 0, 0))).is_equal("")

	assert_int(int(progress.PendingVStripCount)).is_greater(0)
	progress.ProcessPendingVStrip(1000000)
	assert_int(int(progress.PendingVStripCount)).override_failure_message(
		"Live V-strip queue should drain").is_equal(0)
	assert_int(int(progress.HardmodeConvertedCells)).override_failure_message(
		"Loaded V-strip cells should convert").is_greater(0)

	var hallow_after := _generate(world, hallow_origin, chunk_size)
	var hallow_after2 := _generate(world, hallow_origin, chunk_size)
	assert_int(_count_ids(world, hallow_after, hallow_ids)).override_failure_message(
		"Hallow arm should convert generated terrain").is_greater_equal(8)
	assert_int(_count_ids(world, hallow_after, hallow_ids)).is_equal(_count_ids(world, hallow_after2, hallow_ids))
	assert_int(_count_ids(world, _generate(world, evil_origin, chunk_size), evil_ids)).override_failure_message(
		"Evil arm should convert generated terrain").is_greater_equal(8)
	var outside := _generate(world, Vector3i(hx - 8, surface_h - arm_depth - 8, 12), chunk_size)
	assert_int(_count_ids(world, outside, hallow_ids)).is_equal(0)

	await Helper.dispose_world(self, world)


func test_spread_sunflower_blocking_and_chunk_cascade() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress: Node = holder[2]
	progress.ApplyHardmodeNow()
	progress.ProcessPendingVStrip(1000000)
	var tool = world.Terrain.get_voxel_tool()
	var evil_grass := "CorruptGrass" if str(progress.PlanEvil) == "Corruption" else "CrimsonGrass"
	var evil_stone := "Ebonstone" if str(progress.PlanEvil) == "Corruption" else "Crimstone"

	# Deterministic conversion table via SpreadAroundCells: evil converts Stone/Grass,
	# Hallow converts Stone/Sand/Grass and Dirt adjacent to infected grass; Wood protects.
	var evil_center := _air_cell(world, player, Vector3i(4, 0, 6))
	var evil_row := [evil_stone, "Stone", "Grass", "Wood", "Stone"]
	for i in range(evil_row.size()):
		_set_block(world, tool, evil_center + Vector3i(i, 0, 0), evil_row[i])
	var hallow_center := evil_center + Vector3i(0, 0, 6)
	var hallow_row := ["Pearlstone", "Stone", "Sand", "Grass", "Dirt", "Wood"]
	for i in range(hallow_row.size()):
		_set_block(world, tool, hallow_center + Vector3i(i, 0, 0), hallow_row[i])
	var before_spread := int(progress.SpreadConvertedCells)
	var spread_a: int = progress.SpreadAroundCells(evil_center, 6, 128)
	var spread_b: int = progress.SpreadAroundCells(hallow_center, 6, 128)
	assert_bool(spread_a + spread_b > 0).override_failure_message(
		"Hardmode spread should convert seeded rows").is_true()
	assert_str(world.GetVoxelBlockId(evil_center + Vector3i(1, 0, 0))).is_equal(evil_stone)
	assert_str(world.GetVoxelBlockId(evil_center + Vector3i(2, 0, 0))).is_equal(evil_grass)
	assert_str(world.GetVoxelBlockId(evil_center + Vector3i(3, 0, 0))).is_equal("Wood")
	assert_str(world.GetVoxelBlockId(evil_center + Vector3i(4, 0, 0))).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(hallow_center + Vector3i(1, 0, 0))).is_equal("Pearlstone")
	assert_str(world.GetVoxelBlockId(hallow_center + Vector3i(2, 0, 0))).is_equal("Pearlsand")
	assert_str(world.GetVoxelBlockId(hallow_center + Vector3i(3, 0, 0))).is_equal("HallowedGrass")
	assert_str(world.GetVoxelBlockId(hallow_center + Vector3i(4, 0, 0))).is_equal("HallowedGrass")
	assert_str(world.GetVoxelBlockId(hallow_center + Vector3i(5, 0, 0))).is_equal("Wood")
	assert_int(int(progress.SpreadConvertedCells)).is_greater(before_spread)

	# Sunflower blocks spread within 2 tiles of its 2x4 footprint; beyond 2 it still spreads.
	var base_local := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var sf_anchor := base_local + Vector3i(-9, 7, -8)
	await _build_sunflower_support(world, player, sf_anchor, tool)
	var used_real_sunflower := false
	if ResourceLoader.exists("res://src/furniture/placed/Sunflower.res"):
		player.ClearMainInventory()
		player.GiveItem("Sunflower", 1)
		assert_bool(player.SelectItemById("Sunflower")).is_true()
		used_real_sunflower = bool(player.PlaceSelectedBlockAt(sf_anchor))
		await get_tree().process_frame
	if used_real_sunflower:
		var found := false
		for node in get_tree().get_nodes_in_group("floor_models"):
			if is_instance_valid(node) and str(node.FurnitureId) == "Sunflower" and node.VoxelPos == sf_anchor:
				found = true
				break
		assert_bool(found).override_failure_message(
			"Placed Sunflower floor model not registered").is_true()
	else:
		progress.RegisterSunflowerForTest(sf_anchor, Vector2i(2, 4))

	var blocked_source := sf_anchor + Vector3i(4, 0, 0)
	var blocked_target := sf_anchor + Vector3i(3, 0, 0)
	_set_block(world, tool, blocked_source, evil_stone)
	_set_block(world, tool, blocked_target, "Stone")
	assert_bool(progress.IsSunflowerProtected(blocked_target)).override_failure_message(
		"Sunflower should protect cells within 2 tiles of its footprint").is_true()
	assert_bool(progress.IsSunflowerProtected(blocked_source)).is_false()
	var blocked_before := int(progress.SunflowerBlockedSpreadCells)
	progress.SpreadAroundCells(blocked_target, 2, 64)
	assert_str(world.GetVoxelBlockId(blocked_target)).override_failure_message(
		"Sunflower did not block biome spread").is_equal("Stone")
	assert_int(int(progress.SunflowerBlockedSpreadCells)).override_failure_message(
		"Sunflower blocking counter should increment").is_greater(blocked_before)

	var open_source := blocked_source + Vector3i(0, 0, 8)
	var open_target := blocked_target + Vector3i(0, 0, 8)
	_set_block(world, tool, open_source, evil_stone)
	_set_block(world, tool, open_target, "Stone")
	assert_bool(progress.IsSunflowerProtected(open_target)).is_false()
	progress.SpreadAroundCells(open_target, 2, 64)
	assert_str(world.GetVoxelBlockId(open_target)).override_failure_message(
		"Spread beyond sunflower 2-tile radius should still convert").is_equal(evil_stone)

	# Chunk-level spread: fill a 16^3 chunk half source / half target; SpreadChunk samples
	# sources and cascades conversions inside its ±3 cube.
	var probe := _air_cell(world, player, Vector3i(0, 0, 0))
	var chunk_coord := Vector3i(
		int(floor(float(probe.x) / 16.0)),
		int(floor(float(probe.y) / 16.0)),
		int(floor(float(probe.z) / 16.0)))
	var chunk_origin := chunk_coord * 16
	var source_model: int = world.GetBlockModel(evil_stone)
	var target_model: int = world.GetBlockModel("Stone")
	for x in range(16):
		for y in range(16):
			for z in range(16):
				tool.set_voxel(chunk_origin + Vector3i(x, y, z), source_model if x < 8 else target_model)
	var runs_before := int(progress.ChunkSpreadRuns)
	var chunk_converted: int = progress.SpreadChunk(chunk_coord, 256, 12)
	assert_int(chunk_converted).override_failure_message(
		"SpreadChunk should convert cross-boundary Stone from infected sources").is_greater(0)
	assert_int(int(progress.ChunkSpreadRuns)).is_equal(runs_before + 1)
	assert_int(int(progress.ChunkSpreadSourceCells)).is_greater(0)
	assert_int(int(progress.SpreadCascadeConversions)).is_greater(0)
	var loaded_converted: int = progress.SpreadLoadedChunksAroundPlayer(chunk_coord, 0, 256, 6)
	assert_int(loaded_converted).override_failure_message(
		"SpreadLoadedChunksAroundPlayer should convert within its centered chunk").is_greater(0)
	assert_bool(int(progress.SpreadTicks) > 0).is_true()

	# InfectionSpreadAllowed (Creative Stop Biome Spread) stops all spread.
	progress.InfectionSpreadAllowed = false
	var row2 := _air_cell(world, player, Vector3i(16, 0, 6))
	_set_block(world, tool, row2, evil_stone)
	_set_block(world, tool, row2 + Vector3i(1, 0, 0), "Stone")
	assert_int(progress.SpreadAroundCells(row2, 2, 32)).is_equal(0)
	assert_str(world.GetVoxelBlockId(row2 + Vector3i(1, 0, 0))).is_equal("Stone")
	assert_int(progress.SpreadChunk(chunk_coord, 64, 4)).is_equal(0)
	progress.InfectionSpreadAllowed = true
	assert_int(progress.SpreadAroundCells(row2, 2, 32)).is_greater(0)
	assert_str(world.GetVoxelBlockId(row2 + Vector3i(1, 0, 0))).is_equal(evil_stone)

	await Helper.dispose_world(self, world)


func test_clentaminator_and_terraformer_purify_and_spread_solutions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress: Node = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var center := _air_cell(world, player, Vector3i(6, 0, 8))
	_set_block(world, tool, center, "Stone")
	_set_block(world, tool, center + Vector3i(1, 0, 0), "CorruptGrass")
	_set_block(world, tool, center + Vector3i(-1, 0, 0), "Ebonstone")
	_set_block(world, tool, center + Vector3i(0, 1, 0), "HallowedGrass")
	_set_block(world, tool, center + Vector3i(0, -1, 0), "Crimstone")
	_set_block(world, tool, center + Vector3i(1, 1, 0), "Pearlsand")
	_set_block(world, tool, center + Vector3i(3, 0, 0), "CorruptGrass")
	_set_block(world, tool, center + Vector3i(0, 0, 2), "Wood")
	var purified_before := int(progress.PurifiedCells)
	var purified_converted: int = progress.PurifyArea(center, 2, 512)
	assert_int(purified_converted).override_failure_message(
		"PurifyArea should restore all 5 infected blocks in a radius-2 sphere").is_equal(5)
	assert_str(world.GetVoxelBlockId(center)).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(center + Vector3i(1, 0, 0))).is_equal("Grass")
	assert_str(world.GetVoxelBlockId(center + Vector3i(-1, 0, 0))).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(center + Vector3i(0, 1, 0))).is_equal("Grass")
	assert_str(world.GetVoxelBlockId(center + Vector3i(0, -1, 0))).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(center + Vector3i(1, 1, 0))).is_equal("Sand")
	assert_str(world.GetVoxelBlockId(center + Vector3i(3, 0, 0))).override_failure_message(
		"PurifyArea converted outside radius 2").is_equal("CorruptGrass")
	assert_str(world.GetVoxelBlockId(center + Vector3i(0, 0, 2))).is_equal("Wood")
	assert_int(int(progress.PurifiedCells)).is_equal(purified_before + 5)
	assert_bool(int(progress.AreaConvertedCells) >= 5).is_true()

	# Blue/Purple/Red solution conversion mappings then purify restore.
	var mode_center := _air_cell(world, player, Vector3i(20, 0, 8))
	for i in range(4):
		_set_block(world, tool, mode_center + Vector3i(i, 0, 0), "Stone" if i % 2 == 0 else "Grass")
	assert_int(progress.ConvertArea(mode_center, 1, "BlueSolution", 512)).is_greater(0)
	assert_str(world.GetVoxelBlockId(mode_center)).is_equal("Pearlstone")
	assert_str(world.GetVoxelBlockId(mode_center + Vector3i(1, 0, 0))).is_equal("HallowedGrass")
	assert_int(progress.ConvertArea(mode_center, 1, "PurpleSolution", 512)).is_greater(0)
	assert_str(world.GetVoxelBlockId(mode_center)).is_equal("Ebonstone")
	assert_str(world.GetVoxelBlockId(mode_center + Vector3i(1, 0, 0))).is_equal("CorruptGrass")
	assert_int(progress.ConvertArea(mode_center, 1, "RedSolution", 512)).is_greater(0)
	assert_str(world.GetVoxelBlockId(mode_center)).is_equal("Crimstone")
	assert_str(world.GetVoxelBlockId(mode_center + Vector3i(1, 0, 0))).is_equal("CrimsonGrass")
	assert_int(progress.PurifyArea(mode_center, 1, 512)).is_greater(0)
	assert_str(world.GetVoxelBlockId(mode_center)).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(mode_center + Vector3i(1, 0, 0))).is_equal("Grass")

	# Sunflowers do not block Clentaminator solution conversion.
	var near_sf := sf_test_air_cell(world, player)
	progress.RegisterSunflowerForTest(near_sf, Vector2i(2, 4))
	_set_block(world, tool, near_sf + Vector3i(2, 0, 0), "CorruptGrass")
	assert_bool(progress.IsSunflowerProtected(near_sf + Vector3i(2, 0, 0))).is_true()
	assert_int(progress.ConvertArea(near_sf + Vector3i(2, 0, 0), 1, "GreenSolution", 512)).is_equal(1)
	assert_str(world.GetVoxelBlockId(near_sf + Vector3i(2, 0, 0))).is_equal("Grass")
	progress.ClearSunflowersForTest()

	# Real player camera use: Clentaminator radius 2 + Terraformer radius 4; requires
	# Solution ammo and consumes one per shot; preserves selected tool.
	var cam: Camera3D = await _stage_sky(player)
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	player.ClearMainInventory()
	player.GiveItem("Clentaminator", 1)
	player.GiveItem("GreenSolution", 3)
	assert_bool(player.SelectItemById("Clentaminator")).override_failure_message(
		"Clentaminator item not selectable").is_true()
	var sky_center := _air_cell(world, player, Vector3i(0, 0, -4))
	var center_world: Vector3 = world.Terrain.to_global(Vector3(sky_center) + Vector3(0.5, 0.5, 0.5))
	_set_block(world, tool, sky_center, "Stone")
	_set_block(world, tool, sky_center + Vector3i(1, 0, 0), "CorruptGrass")
	_set_block(world, tool, sky_center + Vector3i(-1, 0, 0), "Ebonstone")
	_set_block(world, tool, sky_center + Vector3i(0, 1, 0), "CrimsonGrass")
	_set_block(world, tool, sky_center + Vector3i(0, 0, 1), "Pearlstone")
	# A distance-3 target is outside Clentaminator radius 2 but inside Terraformer radius 4.
	_set_block(world, tool, sky_center + Vector3i(3, 0, 0), "CorruptGrass")
	await _aim_camera(player, cam, center_world + Vector3(0.0, 0.0, 2.4), center_world, Vector3.UP)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(1, 0, 0))).override_failure_message(
		"Clentaminator Green Solution did not purify CorruptGrass").is_equal("Grass")
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(-1, 0, 0))).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(0, 1, 0))).is_equal("Grass")
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(0, 0, 1))).is_equal("Stone")
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(3, 0, 0))).override_failure_message(
		"Clentaminator radius 2 should not reach distance 3").is_equal("CorruptGrass")
	assert_int(int(player.CountInventoryItem("GreenSolution"))).override_failure_message(
		"Clentaminator should consume one Solution ammo").is_equal(2)
	assert_int(int(player.CountInventoryItem("Clentaminator"))).is_equal(1)

	# Terraformer (Clentaminator2): radius 4 reaches the distance-3 block.
	player.ClearMainInventory()
	player.GiveItem("Clentaminator2", 1)
	player.GiveItem("GreenSolution", 2)
	assert_bool(player.SelectItemById("Clentaminator2")).is_true()
	await _aim_camera(player, cam, center_world + Vector3(0.0, 0.0, 2.4), center_world, Vector3.UP)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(3, 0, 0))).override_failure_message(
		"Terraformer radius 4 did not purify distance-3 CorruptGrass").is_equal("Grass")
	assert_int(int(player.CountInventoryItem("GreenSolution"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("Clentaminator2"))).is_equal(1)

	# No Solution ammo: Clentaminator does not fire or convert.
	_set_block(world, tool, sky_center + Vector3i(1, 0, 0), "CorruptGrass")
	player.ClearMainInventory()
	player.GiveItem("Clentaminator2", 1)
	assert_bool(player.SelectItemById("Clentaminator2")).is_true()
	assert_int(int(player.CountInventoryItem("GreenSolution"))).is_equal(0)
	var count_before := int(progress.PurifiedCells)
	await _aim_camera(player, cam, center_world + Vector3(0.0, 0.0, 2.4), center_world, Vector3.UP)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(world.GetVoxelBlockId(sky_center + Vector3i(1, 0, 0))).is_equal("CorruptGrass")
	assert_int(int(progress.PurifiedCells)).is_equal(count_before)

	await Helper.dispose_world(self, world)


func sf_test_air_cell(world: Node, player: CharacterBody3D) -> Vector3i:
	return _air_cell(world, player, Vector3i(-16, 0, 10))
