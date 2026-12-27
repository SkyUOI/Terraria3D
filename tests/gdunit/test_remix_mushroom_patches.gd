extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-MUSHROOM-PATCHES-AND-GLOW-FLORA:
# Vanilla WorldGen GlowingMushroomPatches places seeded ShroomPatch clusters in the
# Remix mushroom band (remixMushroomLayerLow..remixMushroomLayerHigh) and the glow
# flora pass grows MushroomGrass/GlowingMushroomBlock mushrooms. Compressed 3D mapping:
# deterministic 40-block grid clusters (main + 2-3 satellites) carve Mud/MushroomGrass
# shelled air caves and stamp giant GlowingMushroomBlock mushrooms.

func _write_world_file(remix: bool) -> void:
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
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(remix)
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

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var buf := _gen(world, origin, size)
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				var id := "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _find_cluster(world: Node) -> Vector3i:
	for gz in range(-4, 5):
		for gx in range(-4, 5):
			if world.RemixMushroomPatchClusterExistsForTest(gx, gz):
				return world.RemixMushroomPatchClusterCenterForTest(gx, gz)
	return Vector3i(999999, 999999, 999999)

func test_remix_mushroom_patch_clusters_caves_glow_flora_and_seams() -> void:
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var center := _find_cluster(world)
	assert_int(center.x).override_failure_message("No Remix mushroom patch cluster found in grid -4..4").is_not_equal(999999)
	var normal_top := int(progress.GetSurfaceHeightAt(center.x, center.z))
	var depth := normal_top - center.y
	assert_int(depth).override_failure_message(
		"Cluster center must lie inside Remix mushroom band depth 330..394, got %d" % depth).is_between(330, 394)

	var origin := Vector3i(center.x - 24, center.y - 10, center.z - 24)
	var size := Vector3i(48, 24, 48)
	var counts := _counts(world, origin, size)
	assert_int(int(counts.get("GlowingMushroomBlock", 0))).override_failure_message(
		"Remix mushroom patch must stamp giant GlowingMushroomBlock mushrooms").is_greater_equal(4)
	assert_int(int(counts.get("MushroomGrass", 0))).override_failure_message(
		"Remix mushroom patch shell lining must use MushroomGrass").is_greater(50)
	assert_int(int(counts.get("Mud", 0))).override_failure_message(
		"Remix mushroom patch must contain Mud shell").is_greater(100)
	assert_int(int(counts.get("Air", 0))).override_failure_message(
		"Remix mushroom patch must carve open air caves").is_greater(100)

	# Deterministic seam check: sub-buffer equals same cells in full region.
	var full := _gen(world, origin, size)
	var off := Vector3i(8, 4, 8)
	var sub_size := Vector3i(16, 16, 16)
	var sub := _gen(world, origin + off, sub_size)
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					mismatches += 1
	assert_int(mismatches).override_failure_message(
		"Remix mushroom patch cluster seam overlap mismatch").is_equal(0)

	# Fixed Glowing Mushroom biome still exists and more than one grid cluster exists.
	assert_int(int(world.MushroomCenterY)).is_between(-345, -280)
	var cluster_count := 0
	for gz in range(-4, 5):
		for gx in range(-4, 5):
			if world.RemixMushroomPatchClusterExistsForTest(gx, gz):
				cluster_count += 1
	assert_int(cluster_count).override_failure_message(
		"Seeded Remix mushroom patch grid should contain multiple clusters").is_greater_equal(40)
	print("Remix mushroom patch test: center=%s depth=%d counts=%s" % [str(center), depth, str(counts)])
	await Helper.dispose_world(self, world)

func test_normal_world_has_no_remix_mushroom_patch_clusters() -> void:
	# Compute seed/coordinates independent of Remix flag by using the same seed 2026.
	var remix_holder: Array = await _spawn_world(true, true)
	var remix_world: Node = remix_holder[0]
	var center := _find_cluster(remix_world)
	await Helper.dispose_world(self, remix_world)

	var holder: Array = await _spawn_world(true, false)
	var world: Node = holder[0]
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_false()
	var counts := _counts(world, Vector3i(center.x - 24, center.y - 10, center.z - 24), Vector3i(48, 24, 48))
	assert_int(int(counts.get("GlowingMushroomBlock", 0))).override_failure_message(
		"Normal worlds must not stamp Remix mushroom patch glow mushrooms").is_equal(0)
	assert_int(int(counts.get("MushroomGrass", 0))).is_equal(0)
	await Helper.dispose_world(self, world)
