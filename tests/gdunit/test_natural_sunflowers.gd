extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-NATURAL-SUNFLOWERS:
# Vanilla natural surface Sunflowers (TileID 27):
# - WorldGen.SunflowersPart2 places grass-column patches in normal worlds.
# - SpreadingGrass's Remix block places sunflowers on exposed relocated-surface Grass.
# The 3D world seeds deterministic placed Sunflower floor models via NaturalSunflowersSeeded,
# saves them as ordinary placed_furniture, and never respawns player-broken flowers.

const STATE_PATH := "user://Worlds/Test/world_state.json"
const WLD_PATH := "user://Worlds/Test.wld"


func _write_world_file(remix: bool) -> void:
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
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _reset_world(remix: bool) -> void:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world_file(remix)


func _spawn_world() -> Array:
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


func _sunflowers(world: Node) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.FurnitureId) == "Sunflower" and node.get_parent() == world:
			out.append(node)
	return out


func _validate_natural_sunflowers(world: Node, label: String) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var nodes := _sunflowers(world)
	assert_int(nodes.size()).override_failure_message(
		"%s expected at least one natural Sunflower" % label).is_greater(0)
	var seen := {}
	var validated_terrain := 0
	for node in nodes:
		var anchor: Vector3i = node.VoxelPos
		assert_bool(seen.has(anchor)).override_failure_message(
			"%s duplicate Sunflower at %s" % [label, str(anchor)]).is_false()
		seen[anchor] = true
		var expected_ground := int(progress.GetPlayableSurfaceHeightAt(anchor.x, anchor.z))
		assert_int(anchor.y).override_failure_message(
			"%s Sunflower anchor %s not above playable surface %d" % [label, str(anchor), expected_ground]
			).is_equal(expected_ground + 1)
		assert_bool(bool(node.IsNetworkProxy)).is_false()
		# Verify the generated LOD0 slice under each natural flower: two Grass support
		# columns and four clear air cells above (2x4 model footprint).
		if validated_terrain < 24:
			var buf := VoxelBuffer.new()
			buf.create(2, 6, 1)
			world.Terrain.generator.generate_block(buf, Vector3i(anchor.x, anchor.y - 2, anchor.z), 0)
			for lx in 2:
				var support := str(progress.GetBlockIdForModel(int(buf.get_voxel(lx, 1, 0, 0))))
				assert_str(support).override_failure_message(
					"%s Sunflower %s support column %d must be Grass" % [label, str(anchor), lx]
					).is_equal("Grass")
				for ly in range(2, 6):
					assert_int(int(buf.get_voxel(lx, ly, 0, 0))).override_failure_message(
						"%s Sunflower %s footprint cell %d,%d must be air" % [label, str(anchor), lx, ly]
						).is_equal(0)
			validated_terrain += 1
	return {"count": nodes.size(), "positions": seen}


func _test_normal_natural_sunflowers_and_persistence() -> void:
	_reset_world(false)
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_false()
	assert_bool(bool(world.NaturalSunflowersSeededForTest)).override_failure_message(
		"Normal world must mark NaturalSunflowersSeeded").is_true()
	var info := _validate_natural_sunflowers(world, "Normal world")
	var original_count := int(info["count"])
	var removed: Node = _sunflowers(world)[0]
	var removed_pos: Vector3i = removed.VoxelPos
	removed.queue_free()
	await get_tree().process_frame
	world.SaveAllState()
	await Helper.dispose_world(self, world)

	# Reload the saved world: the broken flower stays gone and the persisted flag
	# stops EnsureNaturalSunflowers from reseeding natural flowers.
	var holder2: Array = await _spawn_world()
	var world2: Node = holder2[0]
	assert_bool(bool(world2.NaturalSunflowersSeededForTest)).is_true()
	var reloaded := _sunflowers(world2)
	assert_int(reloaded.size()).override_failure_message(
		"Broken natural sunflower must not respawn on reload").is_equal(original_count - 1)
	for node in reloaded:
		assert_bool(node.VoxelPos == removed_pos).override_failure_message(
			"Removed natural sunflower %s respawned after reload" % str(removed_pos)).is_false()
	await Helper.dispose_world(self, world2)


func _test_remix_natural_sunflowers() -> void:
	_reset_world(true)
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	assert_bool(bool(world.RemixTerrainActiveForTest)).override_failure_message(
		"Remix terrain must be active").is_true()
	assert_bool(bool(world.NaturalSunflowersSeededForTest)).override_failure_message(
		"Remix world must mark NaturalSunflowersSeeded").is_true()
	var info := _validate_natural_sunflowers(world, "Remix world")
	var progress = world.get_node("WorldProgress")
	for node in _sunflowers(world):
		var anchor: Vector3i = node.VoxelPos
		assert_int(anchor.y).is_less(-100).override_failure_message(
			"Remix sunflowers must sit on the relocated surface band")
		assert_int(anchor.y).is_equal(int(progress.GetPlayableSurfaceHeightAt(anchor.x, anchor.z)) + 1)
	await Helper.dispose_world(self, world)


func test_natural_sunflowers_normal_and_remix() -> void:
	await _test_normal_natural_sunflowers_and_persistence()
	await _test_remix_natural_sunflowers()
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
