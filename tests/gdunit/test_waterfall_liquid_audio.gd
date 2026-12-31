extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-WATERFALL-LIQUID-AMBIENCE:
# Vanilla Main.Ambience every 15 frames feeds falling Water/Lava streams into
# LegacySoundPlayer types 34 (Liquid_0) / 35 (Liquid_1). The 3D runtime caller
# derives strengths from unsupported vertical simulated-liquid runs, ignores
# supported pools, updates active loops in place and stops them when the stream
# disappears.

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
	world.WorldEvents.SetShimmerAlphaForTest(0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.FluidSystem, world.SoundManagerNode]

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y, cell.z + 0.5))

func test_waterfall_and_lavafall_ambience_follow_stream_lifecycle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	var sm = holder[3]
	var amb = sm.LiquidAmbienceForTest
	assert_object(amb).override_failure_message(
		"SoundManager must own VanillaLiquidAmbience").is_not_null()
	if amb == null:
		await Helper.dispose_world(self, world)
		return
	amb.set_process(false)
	sm.set_process(false)
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	fluids.ClearSimulation()
	amb.ResetForTest()

	# 15-frame vanilla Main.Ambience cadence (reset counter on evaluation).
	var eval_before := int(amb.EvaluateCount)
	amb.TickFramesForTest(14)
	assert_int(int(amb.EvaluateCount)).is_equal(eval_before)
	amb.TickFramesForTest(1)
	assert_int(int(amb.EvaluateCount)).is_equal(eval_before + 1)

	# Open air column near the player for synthetic falling streams.
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	for dx in range(-1, 2):
		for dy in range(-2, 12):
			for dz in range(-1, 2):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
	await get_tree().process_frame
	var top := base + Vector3i(0, 8, 0)
	var listener := _cell_world(world, top) + Vector3(0.0, -0.5, 0.0)

	# 4-cell supported-by-air water run -> Liquid_0 on Ambient bus.
	for i in range(4):
		fluids.SetSimulationCell(top + Vector3i(0, -i, 0), 1, 8)
	amb.EvaluateNowForTest(listener)
	assert_float(float(amb.LastWaterfallStrength)).is_greater(0.0)
	assert_int(int(amb.LastWaterfallStreams)).is_equal(1)
	assert_int(int(amb.LastWaterfallCells)).is_equal(4)
	assert_str(str(sm.LastSpatialSound)).is_equal("Liquid_0")
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	assert_bool(bool(sm.IsLiquidLoopActive(0))).is_true()
	assert_bool(bool(amb.WaterfallLoopRequested)).is_true()
	assert_bool(sm.GetLiquidLoopPosition(0).is_equal_approx(amb.LastWaterfallPosition)).is_true()
	assert_float(float(sm.GetLiquidLoopPitchOffset(0))).is_equal_approx(-0.2, 0.0001)
	var style0 := int(floor(float(amb.LastWaterfallStrength)))
	var expected_volume0 := clampf(style0 / 50.0, 0.0, 1.0) * 0.2
	assert_float(float(sm.GetLiquidLoopVolumeScale(0))).is_equal_approx(expected_volume0, 0.0001)

	# AmbientVolume (Main.ambientVolume) scales the resolved liquid loop volume.
	sm.SetAmbientVolumeForTest(0.5)
	amb.EvaluateNowForTest(listener)
	assert_float(float(sm.GetLiquidLoopVolumeScale(0))).is_equal_approx(expected_volume0 * 0.5, 0.0001)
	sm.SetAmbientVolumeForTest(1.0)
	amb.EvaluateNowForTest(listener)

	# Longer falling stream updates the existing Liquid_0 instance in place.
	var strength_before := float(amb.LastWaterfallStrength)
	var update_before := int(sm.LiquidLoopUpdateCount)
	var played_before := int(sm.PlayedCount)
	for i in range(4, 8):
		fluids.SetSimulationCell(top + Vector3i(0, -i, 0), 1, 8)
	amb.EvaluateNowForTest(listener)
	assert_float(float(amb.LastWaterfallStrength)).is_greater(strength_before)
	assert_int(int(sm.LiquidLoopUpdateCount)).is_equal(update_before + 1)
	assert_int(int(sm.PlayedCount)).is_equal(played_before)
	assert_bool(bool(sm.IsLiquidLoopActive(0))).is_true()

	# A supported pool cell is not a waterfall and stops the previous loop.
	fluids.ClearSimulation()
	var pool_cell := top
	tool.set_voxel(pool_cell + Vector3i.DOWN, world.GetBlockModel("Stone"))
	fluids.SetSimulationCell(pool_cell, 1, 1)
	amb.EvaluateNowForTest(listener)
	assert_float(float(amb.LastWaterfallStrength)).is_zero()
	assert_int(int(amb.LastWaterfallStreams)).is_zero()
	assert_bool(bool(sm.IsLiquidLoopActive(0))).is_false()
	assert_bool(bool(amb.WaterfallLoopRequested)).is_false()

	# Lava falling run -> Liquid_1; supported floor removed first. Vanilla adds
	# ambientLavaStrength (visible lava cells) to ambientLavafallStrength for Style.
	tool.set_voxel(pool_cell + Vector3i.DOWN, 0)
	fluids.ClearSimulation()
	for i in range(3):
		fluids.SetSimulationCell(top + Vector3i(0, -i, 0), 2, 8)
	amb.EvaluateNowForTest(listener)
	assert_float(float(amb.LastLavafallStrength)).is_greater(0.0)
	assert_float(float(amb.LastAmbientLavaStrength)).is_greater(0.0)
	assert_int(int(amb.LastLavafallStreams)).is_equal(1)
	assert_int(int(amb.LastLavafallCells)).is_equal(3)
	assert_int(int(amb.LastAmbientLavaCells)).is_equal(3)
	assert_str(str(sm.LastSpatialSound)).is_equal("Liquid_1")
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	assert_bool(bool(sm.IsLiquidLoopActive(1))).is_true()
	assert_bool(bool(amb.LavafallLoopRequested)).is_true()
	assert_float(float(sm.GetLiquidLoopPitchOffset(1))).is_zero()
	var combined1 := float(amb.LastLavafallStrength) + float(amb.LastAmbientLavaStrength)
	var style1 := int(floor(combined1))
	var expected_volume1 := clampf(style1 / 50.0, 0.0, 1.0) * 0.65
	assert_float(float(sm.GetLiquidLoopVolumeScale(1))).is_equal_approx(expected_volume1, 0.0001)

	# Removing falling cells stops Liquid_1 with no new playback.
	fluids.ClearSimulation()
	var played_stop_before := int(sm.PlayedCount)
	amb.EvaluateNowForTest(listener)
	assert_float(float(amb.LastLavafallStrength)).is_zero()
	assert_float(float(amb.LastAmbientLavaStrength)).is_zero()
	assert_bool(bool(sm.IsLiquidLoopActive(1))).is_false()
	assert_bool(bool(amb.LavafallLoopRequested)).is_false()
	assert_int(int(sm.PlayedCount)).is_equal(played_stop_before)

	# Supported lava pool alone contributes ambientLavaStrength but does not start
	# a type 35 loop (vanilla requires ambientLavafallStrength > 0).
	var pool_only := top + Vector3i(1, 0, 0)
	tool.set_voxel(pool_only + Vector3i.DOWN, world.GetBlockModel("Stone"))
	fluids.SetSimulationCell(pool_only, 2, 8)
	amb.EvaluateNowForTest(_cell_world(world, pool_only))
	assert_float(float(amb.LastLavafallStrength)).is_zero()
	assert_float(float(amb.LastAmbientLavaStrength)).is_greater(0.0)
	assert_int(int(amb.LastAmbientLavaCells)).is_equal(1)
	assert_bool(bool(sm.IsLiquidLoopActive(1))).is_false()
	assert_bool(bool(amb.LavafallLoopRequested)).is_false()

	# With both a lava pool and a lavafall, combined strength is used for Style and
	# the loop position prefers the lava pool when it is closer to the listener.
	for i in range(3):
		fluids.SetSimulationCell(top + Vector3i(0, -i, 0), 2, 8)
	var pool_listener := _cell_world(world, pool_only)
	amb.EvaluateNowForTest(pool_listener)
	assert_float(float(amb.LastLavafallStrength)).is_greater(0.0)
	assert_float(float(amb.LastAmbientLavaStrength)).is_greater(0.0)
	assert_int(int(amb.LastAmbientLavaCells)).is_equal(4)
	var combined2 := float(amb.LastLavafallStrength) + float(amb.LastAmbientLavaStrength)
	var style2 := int(floor(combined2))
	var expected_volume2 := clampf(style2 / 50.0, 0.0, 1.0) * 0.65
	assert_float(float(sm.GetLiquidLoopVolumeScale(1))).is_equal_approx(expected_volume2, 0.0001)
	assert_bool(sm.GetLiquidLoopPosition(1).is_equal_approx(amb.LastAmbientLavaPosition)).is_true()

	await Helper.dispose_world(self, world)
