extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const JUMP_SPEED := 5.01 * 0.03125 * 60.0  # 9.39375 m/s

# Regression for AUDIO-PLAYER-SPLASH-ROCKET-CUES:
# - Vanilla Player.Update splash styles on enter/exit: Water 0 -> 0, Honey 1 -> 1,
#   Shimmer 2 -> 3; lava never plays a splash cue.
# - Rocket Boots use SoundID.Item13 (types 1/5) or Item24 (types 2/3/4/6) through
#   LegacySoundPlayer with exact source volume/pitch/restart rules.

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
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.FluidSystem.set_physics_process(false)
	world.FluidSystem.ClearSimulation()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _equip_boots(player: CharacterBody3D, item_id: String) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()

func test_player_splash_styles_and_rocket_boot_item_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var fluids = world.FluidSystem
	player.Health = 100000
	player.HealthMax = 100000

	var water_center := Vector3(200.0, 100.0, 200.0)
	var lava_center := Vector3(240.0, 100.0, 200.0)
	var honey_center := Vector3(260.0, 100.0, 200.0)
	var shimmer_center := Vector3(280.0, 100.0, 200.0)
	var dry_pos := water_center + Vector3(0.0, 20.0, 0.0)
	fluids.AddFluidBox("SplashWater", 1, water_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("SplashLava", 2, lava_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("SplashHoney", 3, honey_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("SplashShimmer", 4, shimmer_center, Vector3(4.0, 4.0, 4.0))

	# Sync dry state.
	player.global_position = dry_pos
	fluids.ProcessPlayerFluid(player, 0.016)

	# Water enter/exit: styles 0 -> 0, volume 1, jitter 0.1.
	sm.AdvanceSfxTimersForTest(5.0)
	var before := int(sm.SpatialPlayedCount)
	player.global_position = water_center
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_0")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	sm.AdvanceSfxTimersForTest(5.0)
	before = int(sm.SpatialPlayedCount)
	player.global_position = dry_pos
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_0")

	# Honey enter/exit: styles 1 -> 1.
	sm.AdvanceSfxTimersForTest(5.0)
	player.global_position = honey_center
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_1")
	sm.AdvanceSfxTimersForTest(5.0)
	player.global_position = dry_pos
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_1")

	# Shimmer enter/exit: styles 2 -> 3, both volume 0.75.
	sm.AdvanceSfxTimersForTest(5.0)
	player.global_position = shimmer_center
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_2")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.75), 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	sm.AdvanceSfxTimersForTest(5.0)
	player.global_position = dry_pos
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_3")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)

	# Lava never plays any splash cue on enter or exit.
	player.Godmode = true
	sm.AdvanceSfxTimersForTest(5.0)
	before = int(sm.SpatialPlayedCount)
	var last_sound := str(sm.LastSpatialSound)
	player.global_position = lava_center
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(before)
	assert_str(str(sm.LastSpatialSound)).is_equal(last_sound)
	player.global_position = dry_pos
	fluids.ProcessPlayerFluid(player, 0.016)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(before)
	assert_str(str(sm.LastSpatialSound)).is_equal(last_sound)
	player.Godmode = false

	# Rocket Boots type 1 -> Item_13 (type2 style13, volume 1, jitter 0.06).
	_equip_boots(player, "RocketBoots")
	player.ResetBootsStateForTest()
	sm.AdvanceSfxTimersForTest(5.0)
	player.ApplyRocketBootsFlightForTest(Vector3.ZERO, false, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, JUMP_SPEED, 0.0), true, true, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, JUMP_SPEED - 0.75, 0.0), true, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, 7.0, 0.0), false, false, JUMP_SPEED)
	before = int(sm.SpatialPlayedCount)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, 7.0, 0.0), true, false, JUMP_SPEED)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_13")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player.global_position))).is_true()

	# Spectre/Lightning type 2 -> Item_24.
	_equip_boots(player, "SpectreBoots")
	player.ResetBootsStateForTest()
	sm.AdvanceSfxTimersForTest(5.0)
	player.ApplyRocketBootsFlightForTest(Vector3.ZERO, false, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, JUMP_SPEED, 0.0), true, true, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, JUMP_SPEED - 0.75, 0.0), true, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, 7.0, 0.0), false, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0.0, 7.0, 0.0), true, false, JUMP_SPEED)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_24")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)

	await Helper.dispose_world(self, world)
