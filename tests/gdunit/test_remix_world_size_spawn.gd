extends GdUnitTestSuite

# Regression: Don't Dig Up / Remix Small and Large worlds must generate the Ash starting
# mound at RemixSpawnFloorY so entering the world places the player on solid ground.
# Previously WorldFeatures.GenerateUnderworldHousesAndAshForest skipped the mound for
# chunk y ranges outside the Medium-only [-480,-340] guard: Small Remix spawned the
# player above open caves/stone and Large Remix spawned them embedded in underworld
# terrain, where they could fall through the world on entry.

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _write_test_world(size: String, seed_value: int, remix: bool, get_good: bool = false, not_the_bees: bool = false) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": size,
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"RemixWorld": remix,
		"GetGoodWorld": get_good,
		"NotTheBeesWorld": not_the_bees,
	}))
	f.close()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)


func _assert_remix_spawn_lands_on_mound(size: String, seed_value: int, get_good: bool = false, not_the_bees: bool = false) -> void:
	_write_test_world(size, seed_value, true, get_good, not_the_bees)
	var world: Node = Helper.spawn_world(self)
	world.get_node("SpawnManager/SpawnTimer").stop()
	get_tree().current_scene = world
	await get_tree().process_frame
	var player: CharacterBody3D = world.get_node("Player")
	var terrain: VoxelTerrain = world.get_node("Terrarin")
	var floor_y := int(world.RemixSpawnFloorY)

	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Player %s Remix (seed %d) did not settle on the spawn mound" % [size, seed_value]).is_true()
	assert_bool(bool(player.Enable)).override_failure_message(
		"Player %s Remix (seed %d) stayed disabled at spawn" % [size, seed_value]).is_true()

	# Core of the Remix starting mound: solid AshBlock at y = RemixSpawnFloorY, clear air
	# above. The player rests on top (capsule half-height 1.45 voxels below the origin).
	var support_id := str(world.GetVoxelBlockId(Vector3i(0, floor_y, 0)))
	assert_str(support_id).override_failure_message(
		"%s Remix spawn support at (0,%d,0) should be mound AshBlock, got '%s'" % [size, floor_y, support_id]).is_equal("AshBlock")
	for dy in range(1, 4):
		var air_id := str(world.GetVoxelBlockId(Vector3i(0, floor_y + dy, 0)))
		assert_str(air_id).override_failure_message(
			"%s Remix spawn air cell (0,%d,0) should be clear, got '%s'" % [size, floor_y + dy, air_id]).is_equal("Air")

	var local: Vector3 = terrain.to_local(player.global_position)
	assert_float(local.y).override_failure_message(
		"%s Remix player fell off/through the spawn mound: local y %.2f (expected %.2f)" % [
			size, local.y, float(floor_y) + 2.45]).is_equal_approx(float(floor_y) + 2.45, 0.25)
	assert_float(local.x).is_equal_approx(0.5, 0.25)
	assert_float(local.z).is_equal_approx(0.5, 0.25)

	# The four Ash rim trees and perimeter lip are stamped across chunk seams: check an
	# outer rim tree trunk cell at (8, floor_y + 1, 4).
	assert_str(str(world.GetVoxelBlockId(Vector3i(8, floor_y + 1, 4)))).override_failure_message(
		"%s Remix mound rim tree missing at (8,%d,4)" % [size, floor_y + 1]).is_equal("AshTrunk")

	await Helper.dispose_world(self, world)


func test_remix_small_world_spawns_on_mound_and_does_not_fall() -> void:
	await _assert_remix_spawn_lands_on_mound("Small", 1)


func test_remix_medium_world_spawn_regression() -> void:
	await _assert_remix_spawn_lands_on_mound("Medium", 1)


func test_remix_large_world_spawns_on_mound_and_does_not_fall() -> void:
	await _assert_remix_spawn_lands_on_mound("Large", 1)


func test_get_fixed_boi_small_and_large_worlds_spawn_on_mound() -> void:
	await _assert_remix_spawn_lands_on_mound("Small", 12345, true, true)
	await _assert_remix_spawn_lands_on_mound("Large", 12345, true, true)
