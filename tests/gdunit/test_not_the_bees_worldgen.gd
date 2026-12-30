extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-TERRAIN-HIVE-STARTER-PARITY:
# Vanilla WorldGen.NotTheBees converts natural terrain to JungleGrass/Mud/HiveBlock
# and MushroomGrass/CrispyHoneyBlock in the lava-adjacent band, keeps protected
# ores/structures/underworld, converts non-central water to honey, and
# SpawnStarterNPCs replaces the Guide starter with Merchant (NPC 17) in non-Remix Not the Bees.

func _write_world(not_the_bees: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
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
		"NotTheBeesWorld": not_the_bees,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(not_the_bees: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(not_the_bees)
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
	return [world, player]

func _scan_counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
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

func _npc_type_count(type_id: String) -> int:
	var count := 0
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			count += 1
	return count

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_generated_world_terrain_lake_and_starter() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_true()
	assert_int(_npc_type_count("Merchant")).override_failure_message(
		"Not the Bees starter must be Merchant (vanilla NPC 17, single spawn)").is_equal(1)
	assert_int(_npc_type_count("Guide")).override_failure_message(
		"Not the Bees spawns Merchant instead of Guide").is_equal(0)
	var fluids = world.FluidSystem
	assert_int(int(fluids.FluidVolumeType("SkyLake"))).override_failure_message(
		"Non-central SkyLake water must convert to Honey (type 3)").is_equal(3)
	assert_int(int(fluids.FluidVolumeType("SkyLake2"))).override_failure_message(
		"Central 20% SkyLake2 water stays Water (type 1)").is_equal(1)

	# Surface grass -> JungleGrass, dirt -> Mud; no normal Grass/Dirt/Stone remains.
	var surf := int(progress.GetSurfaceHeightAt(-20, 30))
	var surface_counts := _scan_counts(world, Vector3i(-30, surf - 24, 20), Vector3i(21, 27, 21))
	assert_int(int(surface_counts.get("JungleGrass", 0))).override_failure_message(
		"Not the Bees surface grass must become JungleGrass, got %s" % str(surface_counts)).is_greater(10)
	assert_int(int(surface_counts.get("Mud", 0))).override_failure_message(
		"Not the Bees dirt layers must become Mud").is_greater(20)
	assert_int(int(surface_counts.get("Grass", 0))).is_equal(0)
	assert_int(int(surface_counts.get("Dirt", 0))).is_equal(0)
	assert_int(int(surface_counts.get("Stone", 0))).is_equal(0)

	# Rock layer stone -> HiveBlock; dirt/stone identities gone.
	var rock_surf := int(progress.GetSurfaceHeightAt(50, -30))
	var rock_counts := _scan_counts(world, Vector3i(40, rock_surf - 90, -40), Vector3i(21, 36, 21))
	assert_int(int(rock_counts.get("HiveBlock", 0))).override_failure_message(
		"Not the Bees stone cavern must become HiveBlock, got %s" % str(rock_counts)).is_greater(100)
	# Vanilla WorldGen.FinalSeedCleanup runs after FinishNotTheBees and hardens unsupported
	# Silt (TileID 123) to Stone (TileID 1); FinishNotTheBees itself also converts deep Silt
	# to Stone. A few post-cleanup Stone cells are therefore expected in cavern scans, while
	# bulk natural Stone must all become HiveBlock.
	assert_int(int(rock_counts.get("Stone", 0))).override_failure_message(
		"Only FinalSeedCleanup Silt->Stone remnants may remain, got %s" % str(rock_counts)).is_less_equal(20)
	assert_int(int(rock_counts.get("Dirt", 0))).is_equal(0)

	# Lava-adjacent band (compressed depth 360..408) -> CrispyHoneyBlock / MushroomGrass.
	var deep_surf := int(progress.GetSurfaceHeightAt(30, 110))
	var lava_counts := _scan_counts(world, Vector3i(20, deep_surf - 405, 100), Vector3i(21, 26, 21))
	assert_int(int(lava_counts.get("CrispyHoneyBlock", 0))).override_failure_message(
		"Not the Bees lava-adjacent band must use CrispyHoneyBlock, got %s" % str(lava_counts)).is_greater(50)
	assert_int(int(lava_counts.get("HiveBlock", 0))).is_equal(0)
	assert_int(int(lava_counts.get("Stone", 0))).is_equal(0)

	# Underworld floor remains normal Ash/Hellstone territory (no Hive/Crispy conversion).
	var hf: Vector2i = progress.HellFortSite
	var under_counts := _scan_counts(world, Vector3i(hf.x - 10, int(world.HellFortFloorY) - 2, hf.y - 8), Vector3i(21, 12, 17))
	assert_int(int(under_counts.get("HiveBlock", 0)) + int(under_counts.get("CrispyHoneyBlock", 0))).override_failure_message(
		"Underworld region should not receive Not the Bees terrain conversion, got %s" % str(under_counts)).is_equal(0)
	assert_int(int(under_counts.get("AshBlock", 0)) + int(under_counts.get("AshGrass", 0)) +
		int(under_counts.get("HellstoneOre", 0)) + int(under_counts.get("Obsidian", 0))).override_failure_message(
			"Underworld retains vanilla Ash/Hellstone/Obsidian terrain, got %s" % str(under_counts)).is_greater(0)

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_normal_world_keeps_original_terrain_guide_and_water() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_false()
	assert_int(_npc_type_count("Guide")).is_equal(1)
	assert_int(_npc_type_count("Merchant")).override_failure_message(
		"Normal vanilla world starts with Guide only, not Merchant").is_equal(0)
	assert_int(int(world.FluidSystem.FluidVolumeType("SkyLake"))).is_equal(1)

	var surf := int(progress.GetSurfaceHeightAt(-20, 30))
	var surface_counts := _scan_counts(world, Vector3i(-30, surf - 24, 20), Vector3i(21, 27, 21))
	assert_int(int(surface_counts.get("Grass", 0))).is_greater(10)
	assert_int(int(surface_counts.get("Dirt", 0))).is_greater(20)
	assert_int(int(surface_counts.get("HiveBlock", 0))).is_equal(0)
	var rock_surf := int(progress.GetSurfaceHeightAt(50, -30))
	var rock_counts := _scan_counts(world, Vector3i(40, rock_surf - 90, -40), Vector3i(21, 36, 21))
	assert_int(int(rock_counts.get("Stone", 0))).is_greater(100)
	assert_int(int(rock_counts.get("HiveBlock", 0))).is_equal(0)

	await Helper.dispose_world(self, world)
	_cleanup_world_files()
