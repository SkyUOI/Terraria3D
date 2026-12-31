extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-NAMED-SFX-LEGACY-MIGRATION:
# Canonical legacy asset names used by former negative-dB SoundManager.Play/PlayAt
# call sites resolve through LegacySoundPlayer type/style rules with exact vanilla
# source volume, pitch jitter, restart/single-instance and focus gating semantics.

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
	return [world, sm]

func test_named_legacy_cues_resolve_type_style_volume_and_pitch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var sm = holder[1]
	var pos := Vector3(3.0, 4.0, -2.5)

	sm.PlayLegacyNamedCue("Menu_Tick", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Menu_Tick")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	# Legacy type 12 is gated by FocusHelper.AllowInputProcessing.
	sm.AllowInputProcessing = false
	var gated_before := int(sm.PlayedCount)
	sm.PlayLegacyNamedCue("Menu_Tick", pos)
	assert_int(int(sm.PlayedCount)).is_equal(gated_before)
	sm.AllowInputProcessing = true

	sm.PlayLegacyNamedCue("Mech_0", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Mech_0")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayLegacyNamedCue("Tink_0", pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Tink_")).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	sm.PlayLegacyNamedCue("Dig_1", pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayLegacyNamedCue("Double_Jump", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Double_Jump")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayLegacyNamedCue("Menu_Close", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Menu_Close")
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	# Item style source multipliers/jitter (132 special +/-0.02, 53 quiet + fixed pitch).
	sm.PlayLegacyNamedCue("Item_132", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_132")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.02, 0.0001)
	sm.PlayLegacyNamedCue("Item_53", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_53")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.75), 0.0001)
	assert_bool(float(sm.LastPlayedPitchOffset) < 0.0).is_true()
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.09, 0.0001)

	sm.PlayLegacyNamedCue("Item_166", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_166")
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()

	sm.PlayLegacyNamedCue("Splash_4", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_4")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.75), 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayLegacyNamedCue("rainbow_boulder", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("rainbow_boulder")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)

	sm.PlayLegacyNamedCue("Coin_0", pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Coin_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.08, 0.0001)
	sm.PlayLegacyNamedCue("Drip_1", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Drip_1")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.5), 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.3, 0.0001)

	sm.PlayLegacyNamedCue("Unlock", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Unlock")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.PlayLegacyNamedCue("Roar_0", pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Roar_0")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	var unknown_before := int(sm.PlayedCount)
	assert_bool(bool(sm.TryPlayLegacyNamedCue("__not_a_legacy_cue__", pos))).is_false()
	assert_int(int(sm.PlayedCount)).is_equal(unknown_before)

	await Helper.dispose_world(self, world)
