extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-FTW-FINISHGEN-ASH-LAVA-POCKETS-AND-SKY-PLANT-CLEANUP:
# Vanilla WorldGen.FinishGetGoodWorld (WorldGen.cs:21439):
# - converts 1/15 active Ash tiles (Tile 57) into full-lava pockets (non-Remix only);
# - converts grass above the lowest cloud row to CorruptGrass/CrimsonGrass and removes
#   small plants growing above the converted grass tiles.
# Compressed 3D mapping:
# - exposed Underworld floor Ash within the bounded Hell Fortress region has a
#   deterministic 1/15 chance to become an air cavity backed by a persisted full-level
#   FluidSystem lava simulation cell (seeded once, non-Remix only);
# - floating Sky Island and Sky Lake rim grass becomes evil grass with all small plants
#   removed on For the Worthy worlds, while normal worlds retain deterministic sky flora.

const PLANT_IDS := ["TallGrass", "YellowMarigold", "SkyBlueFlower"]

func _write_world_file(get_good: bool, remix: bool) -> void:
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
		"GetGoodWorld": get_good,
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(clear_state: bool, get_good: bool = true, remix: bool = false) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(get_good, remix)
	var world: Node = Helper.spawn_world(self)
	# Freeze liquid simulation right after _Ready seeds lava pockets so assertions see
	# the exact initial seeded cells rather than post-tick flow.
	world.FluidSystem.set_process(false)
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
	return [world, player]


func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf


func _count_id(progress: Node, buf: VoxelBuffer, target: String) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) == target:
					count += 1
	return count


func _count_plants(progress: Node, buf: VoxelBuffer) -> int:
	var count := 0
	for plant_id in PLANT_IDS:
		count += _count_id(progress, buf, str(plant_id))
	return count


func _cell_world_pos(terrain: Node, cell: Vector3i) -> Vector3:
	return terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))


func test_get_good_ash_lava_pockets_seeded_persisted_and_reloaded() -> void:
	var holder: Array = await _spawn_world(true, true, false)
	var world: Node = holder[0]
	assert_bool(bool(world.GetGoodWorldActiveForTest)).is_true()
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_false()
	assert_bool(bool(world.GetGoodLavaPocketsSeededForTest)).override_failure_message(
		"FinishGetGoodWorld lava pockets must seed once on world load").is_true()

	var pocket_count := int(world.GetGoodLavaPocketCountForTest)
	var candidate_count := int(world.CountGetGoodAshLavaPocketCandidatesForTest())
	assert_int(pocket_count).override_failure_message(
		"Exposed Hell Fortress Ash must yield lava pockets").is_greater(20)
	assert_int(candidate_count).override_failure_message(
		"Expected the deterministic 1/15 roll (pockets=%d candidates=%d)" % [pocket_count, candidate_count]
		).is_greater_equal(pocket_count)
	assert_int(candidate_count).override_failure_message(
		"Pocket density must stay near vanilla 1/15 (pockets=%d candidates=%d)" % [pocket_count, candidate_count]
		).is_between(pocket_count * 8, pocket_count * 24)

	var cells: Array = []
	for i in range(pocket_count):
		cells.append(world.GetGoodLavaPocketCellAtForTest(i))
	assert_int(cells.size()).is_equal(pocket_count)
	var terrain: Node = world.Terrain
	var fluids: Node = world.FluidSystem
	var progress = world.get_node("WorldProgress")
	var hf_site: Vector2i = progress.HellFortSite
	var region_origin := Vector3i(hf_site.x - 28, int(world.HellFortFloorY) - 24, hf_site.y - 24)
	var region_size := Vector3i(57, 49, 49)
	var region_buf := _gen(world, region_origin, region_size)
	for raw in cells:
		var cell: Vector3i = raw
		assert_bool(abs(cell.x - hf_site.x) <= 28 and abs(cell.z - hf_site.y) <= 24).override_failure_message(
			"Pocket %s must stay in the bounded Hell Fortress region" % str(cell)).is_true()
		var local := cell - region_origin
		assert_int(int(region_buf.get_voxel(local.x, local.y, local.z, 0))).override_failure_message(
			"Pocket cell %s must be an air cavity" % str(cell)).is_equal(0)
		assert_int(int(region_buf.get_voxel(local.x, local.y + 1, local.z, 0))).is_equal(0)
		var below_model := int(region_buf.get_voxel(local.x, local.y - 1, local.z, 0))
		assert_bool(below_model != 0 and str(progress.GetBlockIdForModel(below_model)) == "AshBlock").override_failure_message(
			"Pocket cell %s must sit on Ash support" % str(cell)).is_true()
		var pos: Vector3 = _cell_world_pos(terrain, cell)
		assert_int(int(fluids.GetSimulationFluidTypeAt(pos))).override_failure_message(
			"Pocket %s must hold Lava simulation fluid" % str(cell)).is_equal(2)
		assert_int(int(fluids.GetSimulationLevelAt(pos))).override_failure_message(
			"Pocket %s must start full (level 8)" % str(cell)).is_equal(8)
	assert_int(int(fluids.SimulationCellCount)).is_greater_equal(pocket_count)

	# Player consumes one pocket; reload must preserve that change and restore the rest
	# instead of regenerating/seeding the pocket pass again.
	var consumed: Vector3i = cells[0]
	var kept: Vector3i = cells[cells.size() / 2]
	fluids.SetSimulationCell(consumed, 0, 0)
	assert_int(int(fluids.GetSimulationLevelAt(_cell_world_pos(terrain, consumed)))).is_equal(0)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("GetGoodLavaPocketsSeeded")).override_failure_message(
		"State must persist GetGoodLavaPocketsSeeded").is_true()
	assert_bool(state_text.contains("\"FluidCells\"")).override_failure_message(
		"Seeded lava pockets must persist through FluidCells").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	assert_bool(bool(world2.GetGoodLavaPocketsSeededForTest)).override_failure_message(
		"Reload must keep the persisted lava-pocket seeded flag").is_true()
	var terrain2: Node = world2.Terrain
	var fluids2: Node = world2.FluidSystem
	# Saved liquids restore lazily once their chunk becomes editable, matching streamed
	# world loading. Teleport the observer to the Hell Fortress region and wait for the
	# pending FluidCells to apply there.
	player2.global_position = _cell_world_pos(terrain2, kept)
	for _i in range(600):
		await get_tree().process_frame
		if int(fluids2.GetSimulationLevelAt(_cell_world_pos(terrain2, kept))) == 8:
			break
	var region_buf2 := _gen(world2, region_origin, region_size)
	var consumed_local := consumed - region_origin
	assert_int(int(region_buf2.get_voxel(consumed_local.x, consumed_local.y, consumed_local.z, 0))).override_failure_message(
		"Generated pocket cavity must remain deterministic after reload").is_equal(0)
	assert_int(int(fluids2.GetSimulationLevelAt(_cell_world_pos(terrain2, consumed)))).override_failure_message(
		"Consumed pocket must not be reseeded on reload").is_equal(0)
	assert_int(int(fluids2.GetSimulationFluidTypeAt(_cell_world_pos(terrain2, kept)))).is_equal(2)
	assert_int(int(fluids2.GetSimulationLevelAt(_cell_world_pos(terrain2, kept)))).override_failure_message(
		"Untouched lava pockets must restore from saved FluidCells").is_equal(8)
	await Helper.dispose_world(self, world2)


func test_normal_and_remix_worlds_skip_lava_pockets_and_get_good_cleans_sky_flora() -> void:
	# Normal world: no GetGood lava pockets, vanilla sky island / sky lake flora present.
	var normal: Array = await _spawn_world(true, false, false)
	var world: Node = normal[0]
	assert_bool(bool(world.GetGoodWorldActiveForTest)).is_false()
	assert_bool(bool(world.GetGoodLavaPocketsSeededForTest)).is_false()
	assert_int(int(world.GetGoodLavaPocketCountForTest)).is_equal(0)
	assert_int(int(world.CountGetGoodAshLavaPocketCandidatesForTest())).is_equal(0)
	assert_int(int(world.FluidSystem.SimulationCellCount)).override_failure_message(
		"Normal world must not seed FinishGetGoodWorld lava simulation cells").is_equal(0)
	var progress = world.get_node("WorldProgress")
	var sky_site: Vector2i = progress.SkyIslandSite
	var lake_site: Vector2i = progress.SkyLakeSite
	var sky_top := int(world.SkyIslandTopY)
	var sky := _gen(world, Vector3i(sky_site.x - 10, sky_top - 1, sky_site.y - 9), Vector3i(21, 9, 19))
	assert_int(_count_id(progress, sky, "Grass")).override_failure_message(
		"Normal sky island must keep normal Grass").is_greater(20)
	assert_int(_count_plants(progress, sky)).override_failure_message(
		"Normal sky island must keep vanilla-style flora").is_greater(0)
	var lake_top := int(world.SkyLakeTopY)
	var lake := _gen(world, Vector3i(lake_site.x - 10, lake_top - 1, lake_site.y - 8), Vector3i(21, 7, 17))
	assert_int(_count_id(progress, lake, "Grass")).override_failure_message(
		"Normal sky lake rim must keep normal Grass").is_greater(0)
	assert_int(_count_plants(progress, lake)).override_failure_message(
		"Normal sky lake rim must keep vanilla-style flora").is_greater(0)
	await Helper.dispose_world(self, world)

	# For the Worthy: evil sky grass with all small sky plants removed.
	var get_good: Array = await _spawn_world(true, true, false)
	var world2: Node = get_good[0]
	var progress2 = world2.get_node("WorldProgress")
	var sky_site2: Vector2i = progress2.SkyIslandSite
	var lake_site2: Vector2i = progress2.SkyLakeSite
	var sky_top2 := int(world2.SkyIslandTopY)
	var sky2 := _gen(world2, Vector3i(sky_site2.x - 10, sky_top2 - 1, sky_site2.y - 9), Vector3i(21, 9, 19))
	assert_int(_count_id(progress2, sky2, "Grass")).override_failure_message(
		"GetGood sky island Grass must convert to evil grass").is_equal(0)
	assert_int(_count_id(progress2, sky2, "CorruptGrass")).is_greater(20)
	assert_int(_count_plants(progress2, sky2)).override_failure_message(
		"FinishGetGoodWorld must clean sky island plants above converted grass").is_equal(0)
	var lake_top2 := int(world2.SkyLakeTopY)
	var lake2 := _gen(world2, Vector3i(lake_site2.x - 10, lake_top2 - 1, lake_site2.y - 8), Vector3i(21, 7, 17))
	assert_int(_count_id(progress2, lake2, "Grass")).override_failure_message(
		"GetGood sky lake rim Grass must convert to evil grass").is_equal(0)
	assert_int(_count_id(progress2, lake2, "CorruptGrass")).is_greater(0)
	assert_int(_count_plants(progress2, lake2)).override_failure_message(
		"FinishGetGoodWorld must clean sky lake rim plants above converted grass").is_equal(0)
	await Helper.dispose_world(self, world2)

	# Get Fixed Boi / Mechdusa (GetGood + Remix): vanilla `!remixWorldGen` guard skips
	# the Ash lava-pocket conversion entirely.
	var remix: Array = await _spawn_world(true, true, true)
	var world3: Node = remix[0]
	assert_bool(bool(world3.GetGoodWorldActiveForTest)).is_true()
	assert_bool(bool(world3.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(world3.GetGoodLavaPocketsSeededForTest)).override_failure_message(
		"Remix GetGood worlds must not seed Ash lava pockets").is_false()
	assert_int(int(world3.GetGoodLavaPocketCountForTest)).is_equal(0)
	assert_int(int(world3.CountGetGoodAshLavaPocketCandidatesForTest())).is_equal(0)
	assert_int(int(world3.FluidSystem.SimulationCellCount)).is_equal(0)
	await Helper.dispose_world(self, world3)
