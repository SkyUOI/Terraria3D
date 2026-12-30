extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-VANILLA-SFX-CATALOG-ITEM-USESOUND-MUSIC-PARITY:
# - Complete 863-file vanilla sound catalog and LegacySoundPlayer-style resolution/telemetry.
# - Vanilla Item.UseSound metadata wired to SoundManager.PlayItemUse.
# - LegacyAudioSystem 0.005/tick music fade timing, audible-threshold handoff,
#   MorningRain (59 before 7:30 AM), Meteor-before-Graveyard and town windy-day routing.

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
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.AutoMusicRouting = false
	sm.AlternateMusicRollForTest = 0
	sm.ResetAlternateMusicStateForTest(1, 4)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, cycle, events, sm]

func test_legacy_sfx_and_item_use_sound_telemetry() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var sm = holder[3]
	var pos := Vector3(3.0, 4.0, -2.5)
	var missing_before := int(sm.SpatialMissingCount)

	# LegacySoundPlayer item style rules (53/55 quiet + fixed pitch, 37/52/157/158/210 volume).
	sm.PlayLegacy(2, 53, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_53")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_bool(float(sm.LastPlayedPitchOffset) < 0.0).is_true()
	assert_bool(float(sm.LastPlayedPitchJitter) > 0.08).is_true()
	sm.PlayLegacy(2, 55, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_55")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5625, 0.0001)
	assert_bool(float(sm.LastPlayedPitchOffset) > 0.0).is_true()
	sm.PlayLegacy(2, 52, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_52")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
	sm.PlayLegacy(2, 210, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_210")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
	sm.PlayLegacy(2, 1, pos)
	assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).override_failure_message(
		"Item style 1 must pick Item_1/18/19, got " + str(sm.LastSpatialSound)).is_true()

	# Dig/PlayerHit/NPC/Coin/Trackable catalog entries resolve newly imported files.
	sm.PlayLegacy(0, 1, pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Dig_")).is_true()
	sm.PlayLegacy(1, 1, pos)
	assert_bool(str(sm.LastSpatialSound) in ["Player_Hit_0", "Player_Hit_1", "Player_Hit_2"]).is_true()
	sm.PlayLegacy(3, 20, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_20")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	sm.PlayLegacy(4, 61, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_61")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.6, 0.0001)
	sm.PlayLegacy(19, 4, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_4")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	sm.PlayLegacy(42, 0, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("achievement_complete")
	assert_bool(sm.PlayLegacy(2, 999, pos) == null).is_true()
	assert_bool(sm.PlayLegacy(999, 1, pos) == null).is_true()

	# Vanilla Item.UseSound metadata -> PlayItemUse.
	assert_bool(sm.PlayItemUse("MagicMirror", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_6")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	assert_bool(sm.PlayItemUse("LeafBlower", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_34")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.13, 0.0001)
	assert_bool(sm.PlayItemUse("DD2SquireBetsySword", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_sonic_boom_blade_slash_")).override_failure_message(
		"Unexpected Betsy sword use sound: " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_bool(sm.PlayItemUse("MonkStaffT1", pos)).is_true()
	var monk := str(sm.LastSpatialSound)
	assert_bool(monk in ["dd2_monk_staff_swing_0", "dd2_monk_staff_swing_1", "dd2_monk_staff_swing_2", "dd2_monk_staff_swing_3"]).override_failure_message(
		"Unexpected Monk Staff use sound: " + monk).is_true()
	assert_bool(sm.PlayItemUse("PalworldPetChillet", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("pal_summon")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.15, 0.0001)

	# Items with UseSound=null / unknown IDs do not fabricate a sound.
	var before := int(sm.PlayedCount)
	assert_bool(sm.PlayItemUse("Zenith", pos)).is_false()
	assert_bool(sm.PlayItemUse("LastPrism", pos)).is_false()
	assert_bool(sm.PlayItemUse("__missing_item__", pos)).is_false()
	assert_int(int(sm.PlayedCount)).is_equal(before)

	# Semantic SoundManager helpers now use the legacy resolver.
	sm.PlaySwing(pos)
	assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).is_true()
	sm.PlayPlayerHit(pos)
	assert_bool(str(sm.LastSpatialSound) in ["Player_Hit_0", "Player_Hit_1", "Player_Hit_2"]).is_true()
	sm.PlaySplash(pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Splash_1")
	sm.PlayDoor(true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Door_Opened")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.2, 0.0001)

	assert_int(int(sm.SpatialMissingCount)).is_equal(missing_before)
	await Helper.dispose_world(self, world)

func test_music_routing_details_and_vanilla_fade_handoff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var cycle = holder[1]
	var events = holder[2]
	var sm = holder[3]
	sm.ResetMusicRouteCache()

	# Pure routing details from Main.UpdateAudio_DecideOnNewMusic.
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "town,windy", "", "", ""))).is_equal(44)
	assert_int(int(sm.SelectMusicCueForTest(true, "Forest", 0, "town,windy", "", "", ""))).is_equal(47)
	assert_int(int(sm.SelectMusicCueForTest(false, "Meteor", 0, "graveyard", "", "", ""))).is_equal(2)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "graveyard", "", "", ""))).is_equal(53)
	assert_int(int(sm.SelectMusicCueForTestAtTime(false, "Forest", 0, "rain", "", "", "", 300.0))).is_equal(59)
	assert_int(int(sm.SelectMusicCueForTestAtTime(false, "Forest", 0, "rain", "", "", "", 450.0))).is_equal(19)
	assert_int(int(sm.SelectMusicCueForTestAtTime(false, "Forest", 0, "rain", "", "", "", 600.0))).is_equal(19)
	assert_int(int(sm.SelectMusicCueForTestAtTime(false, "Forest", 0, "storm", "", "", "", 300.0))).is_equal(52)
	assert_int(int(sm.SelectMusicCueForTestAtTime(false, "Ocean", 0, "rain", "", "", "", 300.0))).is_equal(22)

	# Live scene: early-morning rain uses MorningRain (59), then Rain (19).
	cycle.SetMinutes(300.0)
	events.SetRain(true)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(59)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_59.ogg")
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)

	cycle.SetMinutes(600.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(19)
	assert_int(int(sm.OutgoingMusicCue)).is_equal(59)
	# Vanilla 0.005/tick = 0.3/s fade-in; outgoing waits until incoming > 0.25.
	sm.TickMusicForTest(0.5)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(0.153, 0.005)
	assert_float(float(sm.OutgoingMusicFade)).is_equal_approx(1.0, 0.001)
	sm.TickMusicForTest(0.5)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(0.303, 0.005)
	assert_bool(float(sm.OutgoingMusicFade) > 0.0 and float(sm.OutgoingMusicFade) < 1.0).is_true()
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.OutgoingMusicFade)).is_zero()
	assert_int(int(sm.OutgoingMusicCue)).is_equal(0)

	# Stop rain -> clear afternoon/day track resumes.
	events.SetRain(false)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("03 Overworld Day.ogg")
	await Helper.dispose_world(self, world)

func test_music_complete_catalog_and_alternate_rotation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var cycle = holder[1]
	var sm = holder[3]
	sm.ResetMusicRouteCache()
	sm.AutoMusicRouting = false

	# All 104 MusicID cues now resolve to imported OGG files (28/45/50/102 included).
	for cue in range(1, 105):
		var file := str(sm.ResolveMusicCueFile(cue))
		assert_bool(file != "").override_failure_message(
			"Music cue %d did not resolve" % cue).is_true()
		assert_bool(bool(sm.ContainsMusicFile(file))).override_failure_message(
			"Cue %d file missing: %s" % [cue, file]).is_true()
	assert_str(str(sm.ResolveMusicCueFile(28))).is_equal("Music_28.ogg")
	assert_str(str(sm.ResolveMusicCueFile(45))).is_equal("Music_45.ogg")
	assert_str(str(sm.ResolveMusicCueFile(50))).is_equal("Music_50.ogg")
	assert_str(str(sm.ResolveMusicCueFile(102))).is_equal("Music_102.ogg")

	# Enter night first so the next daytime route starts with no day track active.
	cycle.SetMinutes(60.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(3)

	# Vanilla dayMusic randomizes 1/18 when neither day track is playing.
	sm.AlternateMusicRollForTest = 1
	cycle.SetMinutes(600.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(18)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_18.ogg")
	# While 18 is already active the roll is not re-evaluated.
	sm.AlternateMusicRollForTest = 0
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(18)

	# Leaving and re-entering day with roll 0 selects the classic track 1.
	cycle.SetMinutes(60.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(3)
	cycle.SetMinutes(600.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)

	# Underground ugMusic rotation picks 31 or 4 the same way.
	sm.AlternateMusicRollForTest = 1
	cycle.CurrentDepth = 1
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(31)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_31.ogg")
	sm.AlternateMusicRollForTest = 0
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(31)
	cycle.CurrentDepth = 0
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	cycle.CurrentDepth = 1
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(4)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_4.ogg")

	await Helper.dispose_world(self, world)
