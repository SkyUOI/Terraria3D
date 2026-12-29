extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-REMIX-COMBINATION-TERRAIN:
# Remix+Not the Bees (Get Fixed Boi / Zenith) applies the Not the Bees compressed
# terrain conversion in central relocated surface/underground/mushroom bands
# (depthNormal 220..394), while skipping inverted roof/headroom, Underworld and the
# outer 1/7 evil strips |x|>=129 (FinishRemixWorld preserves Ebonstone/CorruptGrass).

func _write_remix_not_bees_world() -> void:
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
		"RemixWorld": true,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_remix_not_bees_world()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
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

func test_remix_not_bees_central_bands_convert_and_outer_strip_preserves_evil() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_true()

	# Central relocated surface ground (depth 220): JungleGrass + Mud, no normal Grass/Dirt/Stone.
	var central_surface := int(progress.GetSurfaceHeightAt(30, 30)) - 220
	var surface_counts := _scan_counts(world, Vector3i(20, central_surface - 6, 20), Vector3i(21, 11, 21))
	assert_int(int(surface_counts.get("JungleGrass", 0))).override_failure_message(
		"Remix Not the Bees central surface must become JungleGrass, got %s" % str(surface_counts)).is_greater(10)
	assert_int(int(surface_counts.get("Mud", 0))).override_failure_message(
		"Remix Not the Bees central soil must become Mud").is_greater(10)
	assert_int(int(surface_counts.get("Grass", 0))).is_equal(0)
	assert_int(int(surface_counts.get("Dirt", 0))).is_equal(0)
	assert_int(int(surface_counts.get("Stone", 0))).is_equal(0)

	# Central underground surface band (depths ~225..300): Stone->HiveBlock, no Stone/Dirt.
	var central_normal := int(progress.GetSurfaceHeightAt(30, 30))
	var underground_counts := _scan_counts(world, Vector3i(20, central_normal - 300, 20), Vector3i(21, 75, 21))
	assert_int(int(underground_counts.get("HiveBlock", 0))).override_failure_message(
		"Remix Not the Bees central underground band must become HiveBlock, got %s" % str(underground_counts)).is_greater(50)
	# Vanilla WorldGen.FinalSeedCleanup runs after FinishNotTheBees and hardens unsupported
	# Silt (TileID 123) into Stone (TileID 1); a few post-cleanup Stone cells are expected.
	assert_int(int(underground_counts.get("Stone", 0))).override_failure_message(
		"Only FinalSeedCleanup Silt->Stone remnants may remain, got %s" % str(underground_counts)).is_less_equal(20)
	assert_int(int(underground_counts.get("Dirt", 0))).is_equal(0)

	# Outer 1/7 strip |x|>=129 keeps FinishRemixWorld evil terrain (Ebonstone), no Hive conversion.
	var outer_normal := int(progress.GetSurfaceHeightAt(138, 0))
	var outer_counts := _scan_counts(world, Vector3i(132, outer_normal - 300, -20), Vector3i(12, 75, 41))
	assert_int(int(outer_counts.get("Ebonstone", 0))).override_failure_message(
		"Remix outer strip evil Ebonstone must be preserved, got %s" % str(outer_counts)).is_greater(50)
	assert_int(int(outer_counts.get("HiveBlock", 0))).override_failure_message(
		"Remix outer strip must not receive Not the Bees HiveBlock conversion").is_equal(0)
	assert_int(int(outer_counts.get("Mud", 0))).is_equal(0)

	# Remix inverted roof above the surface (depth<192) stays non-NotBees terrain.
	var roof_counts := _scan_counts(world, Vector3i(-20, int(progress.GetSurfaceHeightAt(-20, 20)) - 120, 20), Vector3i(21, 40, 21))
	assert_int(int(roof_counts.get("HiveBlock", 0))).override_failure_message(
		"Remix inverted roof/headroom must stay outside Not the Bees conversion").is_equal(0)
	assert_int(int(roof_counts.get("JungleGrass", 0))).is_equal(0)

	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
