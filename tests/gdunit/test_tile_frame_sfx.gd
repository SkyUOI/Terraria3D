extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-TILE-FRAME-AND-NAMED-CLEANUP:
# - KillTile_PlaySounds frameX conditions for tiles 530, 26/695 and 165 are modeled;
#   PlayTileImpact resolves frameX from terrain cell + VoxelFrameStore automatically.
# - Remaining named Grab / AchievementComplete cues resolve through legacy/tracked rules.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func test_tile_frame_conditions_and_auto_frame_lookup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var cell := Vector3i((world.Terrain.to_local(player.global_position) as Vector3).floor())
	var center: Vector3 = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.5, 0.5))

	# Tile 530: frameX < 270 Grass, otherwise default Dig.
	world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 269, 0)
	sm.PlayTileImpact(530, false, center, 0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Grass")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.3, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 270, 0)
	sm.PlayTileImpact(530, false, center, 0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Dig_0")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	# Tiles 26/695: frameX >= 54 plays NPC_Killed_1; below uses default Dig.
	for tile_id in [26, 695]:
		world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 53, 0)
		sm.PlayTileImpact(int(tile_id), false, center, 0)
		assert_str(str(sm.LastSpatialSound)).is_equal("Dig_0")
		world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 54, 0)
		sm.PlayTileImpact(int(tile_id), false, center, 0)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_1")
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	# Tile 165: broken Item_27 only when frameX < 54; otherwise Dig (even on break).
	world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 53, 0)
	sm.PlayTileImpact(165, true, center, 0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_27")
	world.WorldEvents.SetVoxelFrameForTest(cell.x, cell.y, cell.z, 54, 0)
	sm.PlayTileImpact(165, true, center, 0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Dig_0")

	# Non-frame legacy cues.
	var pos := Vector3(3.0, 4.0, -2.5)
	sm.PlayLegacyNamedCue("Grab", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Grab")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	assert_bool(bool(sm.PlayTrackedSoundIdStyle("AchievementComplete"))).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("achievement_complete")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_int(int(sm.GetActiveTrackedSoundCount("AchievementComplete"))).is_equal(1)

	await Helper.dispose_world(self, world)
