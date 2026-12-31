extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

var _loop_condition_alive := true

func _is_loop_condition_alive() -> bool:
	return _loop_condition_alive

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
	assert_str(str(sm.LastSpatialBus)).is_equal("Effects")

	# Vanilla legacy type 43 (Thunder_0..5) scales with ambient volume and routes
	# through the Ambient bus; 63/64 (Research_1..3 / Research_0) stay on Effects.
	sm.PlayLegacy(43, 0, pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Thunder_")).is_true()
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.10, 0.0001)
	sm.PlayLegacy(63, 0, pos)
	assert_bool(str(sm.LastSpatialSound) in ["Research_1", "Research_2", "Research_3"]).is_true()
	assert_str(str(sm.LastSpatialBus)).is_equal("Effects")
	sm.PlayLegacy(64, 0, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Research_0")
	assert_str(str(sm.LastSpatialBus)).is_equal("Effects")
	sm.PlayLegacy(30, 0, pos)
	assert_bool(str(sm.LastSpatialSound) in ["Zombie_10", "Zombie_11", "Zombie_12"]).is_true()
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	sm.PlayLegacy(0, 1, pos)
	assert_str(str(sm.LastSpatialBus)).is_equal("Effects")

	# Direct named ambient playback (e.g. Weather's SoundManager.Play(Thunder_n))
	# routes to Ambient; ordinary 2D/spatial cues return to Effects.
	sm.Play("Thunder_3", -2.0, 0.0)
	assert_str(str(sm.LastPlayedSound)).is_equal("Thunder_3")
	assert_str(str(sm.LastSoundBus)).is_equal("Ambient")
	sm.Play("blizzard_strong_loop", -2.0, 0.0)
	assert_str(str(sm.LastSoundBus)).is_equal("Ambient")
	sm.Play("Dig_0", -5.0, 0.1)
	assert_str(str(sm.LastSoundBus)).is_equal("Effects")
	sm.PlaySound3D("Thunder_4", pos, -4.0, 0.08, 0.0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Thunder_4")
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	sm.PlaySound3D("Dig_0", pos, -4.0, 0.08, 0.0)
	assert_str(str(sm.LastSpatialBus)).is_equal("Effects")

	# Default legacy item styles stop/restart the previous instance; overlap-exception
	# styles and single-instance styles do not increment RestartPreviousCount.
	sm.AdvanceSfxTimersForTest(100.0)
	var restart_before := int(sm.RestartPreviousCount)
	var played_restart_before := int(sm.PlayedCount)
	sm.PlayLegacy(2, 5, pos)
	sm.PlayLegacy(2, 5, pos)
	assert_int(int(sm.PlayedCount)).is_equal(played_restart_before + 2)
	assert_int(int(sm.RestartPreviousCount)).is_equal(restart_before + 1)
	sm.PlayLegacy(2, 9, pos)
	sm.PlayLegacy(2, 9, pos)
	assert_int(int(sm.RestartPreviousCount)).is_equal(restart_before + 1)
	sm.AdvanceSfxTimersForTest(100.0)
	sm.PlayLegacy(2, 5, pos)
	assert_int(int(sm.RestartPreviousCount)).is_equal(restart_before + 1)
	# Types 47-52 share group Item_133_138: 48 restarts 47's instance.
	sm.AdvanceSfxTimersForTest(100.0)
	sm.PlayLegacy(47, 0, pos)
	sm.PlayLegacy(48, 0, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_134")
	assert_int(int(sm.RestartPreviousCount)).is_equal(restart_before + 2)

	# Single-instance legacy styles (e.g. Item 53/55) suppress repeats while the
	# previous stream is active, then accept playback after its duration elapses.
	sm.AdvanceSingleInstanceTimersForTest(100.0)
	var single_before := int(sm.PlayedCount)
	var suppressed_before := int(sm.SingleInstanceSuppressedCount)
	sm.PlayLegacy(2, 53, pos)
	assert_int(int(sm.PlayedCount)).is_equal(single_before + 1)
	sm.PlayLegacy(2, 53, pos)
	assert_int(int(sm.PlayedCount)).is_equal(single_before + 1)
	assert_int(int(sm.SingleInstanceSuppressedCount)).is_equal(suppressed_before + 1)
	sm.PlayLegacy(2, 55, pos)
	sm.PlayLegacy(2, 55, pos)
	assert_int(int(sm.PlayedCount)).is_equal(single_before + 2)
	assert_int(int(sm.SingleInstanceSuppressedCount)).is_equal(suppressed_before + 2)
	# Non-single item style 1 still starts each call.
	sm.PlayLegacy(2, 1, pos)
	sm.PlayLegacy(2, 1, pos)
	assert_int(int(sm.PlayedCount)).is_equal(single_before + 4)
	sm.AdvanceSingleInstanceTimersForTest(10.0)
	sm.PlayLegacy(2, 53, pos)
	assert_int(int(sm.PlayedCount)).is_equal(single_before + 5)

	# Vanilla LegacySoundPlayer non-item types that stop/restart the previous
	# logical instance (PlayerKilled, Grab, Door/Menu, Shatter, DoubleJump, Run,
	# Unlock, Drown, Camera, Research_0).
	sm.AdvanceSfxTimersForTest(100.0)
	var type_restart_before := int(sm.RestartPreviousCount)
	for legacy_type in [5, 7, 8, 9, 10, 11, 12, 13, 16, 17, 22, 23, 40, 64]:
		sm.PlayLegacy(legacy_type, 1, pos)
		sm.PlayLegacy(legacy_type, 1, pos)
	assert_int(int(sm.RestartPreviousCount)).is_equal(type_restart_before + 14)
	# Types that overwrite a SoundInstance field without stopping it (Coins,
	# Chat, MaxMana, type 36 Roar branch, trackable sound) do not restart.
	var overwrite_restart_before := int(sm.RestartPreviousCount)
	for _i in range(2):
		sm.PlayLegacy(18, 1, pos)
		sm.PlayLegacy(24, 1, pos)
		sm.PlayLegacy(25, 1, pos)
		sm.PlayLegacy(36, 0, pos)
		sm.PlayLegacy(42, 0, pos)
	assert_int(int(sm.RestartPreviousCount)).is_equal(overwrite_restart_before)

	# Splash (type 19) suppresses repeats per style and styles 4/5 share their
	# mutual-exclusion group while playing.
	sm.AdvanceSfxTimersForTest(100.0)
	var splash_played_before := int(sm.PlayedCount)
	var splash_suppressed_before := int(sm.SingleInstanceSuppressedCount)
	sm.PlayLegacy(19, 4, pos)
	sm.PlayLegacy(19, 5, pos)
	assert_int(int(sm.PlayedCount)).is_equal(splash_played_before + 1)
	assert_int(int(sm.SingleInstanceSuppressedCount)).is_equal(splash_suppressed_before + 1)
	sm.PlayLegacy(19, 1, pos)
	sm.PlayLegacy(19, 1, pos)
	assert_int(int(sm.PlayedCount)).is_equal(splash_played_before + 2)
	assert_int(int(sm.SingleInstanceSuppressedCount)).is_equal(splash_suppressed_before + 2)
	sm.AdvanceSingleInstanceTimersForTest(100.0)
	sm.PlayLegacy(19, 5, pos)
	assert_int(int(sm.PlayedCount)).is_equal(splash_played_before + 3)

	# Dynamic Main.musicPitch drives item styles 26/35/47 (no random jitter).
	sm.MusicPitch = 0.33
	for legacy_item_style in [26, 35, 47]:
		sm.PlayLegacy(2, legacy_item_style, pos)
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_%d" % legacy_item_style)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
		assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(0.33, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.MusicPitch = 0.0

	# Dynamic Projectile.kiteSoundPitch drives item style 192 (no random jitter).
	sm.KiteSoundPitch = -0.06
	sm.PlayLegacy(2, 192, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_192")
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(-0.06, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.KiteSoundPitch = 0.0

	# Main.starGame type 37/38 volume branches.
	sm.StarGame = true
	sm.PlayLegacy(37, 1, pos)
	assert_bool(str(sm.LastSpatialSound) in ["Item_57", "Item_58"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.15, 0.0001)
	sm.PlayLegacy(38, 1, pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Coin_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.15, 0.0001)
	sm.StarGame = false
	sm.PlayLegacy(37, 1, pos)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.05, 0.0001)

	# Type 41 NPC_Killed_10 volume = 1/(1 + vanilla 2D top-left pixel distance).
	# Player hitbox is 20x42; top-left is 10 px left and 21 px above capsule center.
	var player = world.get_node("Player")
	var player_top_left_2d: Vector3 = player.global_position + Vector3(-10.0 / 32.0, 21.0 / 32.0, 0.0)
	sm.PlayLegacy(41, 1, player_top_left_2d)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_10")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	var far_sound_position: Vector3 = player_top_left_2d + Vector3(100.0 / 32.0, 0.0, 0.0)
	sm.PlayLegacy(41, 1, far_sound_position)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0 / 101.0, 0.0001)
	# Depth Z is ignored in the vanilla 2D distance calculation.
	sm.PlayLegacy(41, 1, player_top_left_2d + Vector3(0.0, 0.0, 100.0 / 32.0))
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	# A source at the capsule center is sqrt(10^2 + 21^2) px from top-left.
	sm.PlayLegacy(41, 1, player.global_position)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0 / (1.0 + sqrt(541.0)), 0.0001)

	# FocusHelper.AllowInputProcessing gates legacy Menu_Tick (type 12).
	sm.AllowInputProcessing = false
	var gated_played_before := int(sm.PlayedCount)
	assert_bool(sm.PlayLegacy(12, 1, pos) == null).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(gated_played_before)
	sm.AllowInputProcessing = true
	sm.PlayLegacy(12, 1, pos)
	assert_int(int(sm.PlayedCount)).is_equal(gated_played_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Menu_Tick")

	# Application focus notifications drive FocusHelper.AllowInputProcessing.
	sm.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	assert_bool(bool(sm.AllowInputProcessing)).override_failure_message(
		"Focus out must disable legacy input sounds").is_false()
	var focus_played_before := int(sm.PlayedCount)
	assert_bool(sm.PlayLegacy(12, 1, pos) == null).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(focus_played_before)
	# FocusHelper.QuietAmbientSounds: ambient-scaled types 43..46/67..69 are dropped;
	# liquid-like ambient types 30..35/39 still account as silent zero-volume plays.
	assert_bool(sm.PlayLegacy(43, 0, pos) == null).override_failure_message(
		"Thunder (type 43) must be silent while unfocused").is_true()
	assert_int(int(sm.PlayedCount)).is_equal(focus_played_before)
	sm.PlayLegacy(30, 0, pos)
	assert_int(int(sm.PlayedCount)).is_equal(focus_played_before + 1)
	assert_float(float(sm.LastPlayedVolumeScale)).is_zero()
	sm.PlayLegacy(39, 1, pos)
	assert_float(float(sm.LastPlayedVolumeScale)).is_zero()
	var quiet_played_before := int(sm.PlayedCount)
	sm.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	assert_bool(bool(sm.AllowInputProcessing)).override_failure_message(
		"Focus in must restore legacy input sounds").is_true()
	sm.PlayLegacy(12, 1, pos)
	assert_int(int(sm.PlayedCount)).is_equal(quiet_played_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Menu_Tick")
	sm.PlayLegacy(43, 0, pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Thunder_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_greater(0.0)

	# Main.ambientVolume scales ambient legacy resolutions/plays per sound; the
	# Ambient routing bus remains unity gain (no AudioServer double attenuation).
	var ambient_audio = sm.AmbientAudioForTest
	assert_object(ambient_audio).is_not_null()
	if ambient_audio != null:
		ambient_audio.SetAmbientVolumeForTest(0.25)
		var ambient_bus := AudioServer.get_bus_index("Ambient")
		assert_int(ambient_bus).is_greater_equal(0)
		assert_float(float(AudioServer.get_bus_volume_db(ambient_bus))).is_equal_approx(0.0, 0.1)
		sm.PlayLegacy(43, 0, pos)
		assert_bool(str(sm.LastSpatialSound).begins_with("Thunder_")).is_true()
		assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.25, 0.0001)
		sm.PlayLegacy(31, 0, pos)
		assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_13")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35 * 0.25, 0.0001)
		sm.PlayLegacy(2, 53, pos)
		assert_str(str(sm.LastSpatialSound)).is_equal("Item_53")
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
		sm.Play("Thunder_3", -2.0, 0.0)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.25, 0.0001)
		sm.PlaySound3D("Thunder_4", pos, -4.0, 0.08, 0.0)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.25, 0.0001)
		ambient_audio.SetAmbientVolumeForTest(0.0)
		var muted_played_before := int(sm.PlayedCount)
		assert_bool(sm.PlayLegacy(43, 0, pos) == null).override_failure_message(
			"ambientVolume 0 must drop thunder type 43 like vanilla PlaySound").is_true()
		assert_int(int(sm.PlayedCount)).is_equal(muted_played_before)
		sm.PlayLegacy(30, 0, pos)
		assert_float(float(sm.LastPlayedVolumeScale)).is_zero()
		ambient_audio.SetAmbientVolumeForTest(1.0)

	# Main.soundVolume scales non-ambient legacy resolutions and Item.UseSound;
	# Effects bus is routing-only unity, ambient types ignore soundVolume, and
	# type41 Moon Lord cry keeps its distance override.
	sm.SetSoundVolumeForTest(0.5)
	var effects_bus := AudioServer.get_bus_index("Effects")
	assert_int(effects_bus).is_greater_equal(0)
	assert_float(float(AudioServer.get_bus_volume_db(effects_bus))).is_equal_approx(0.0, 0.1)
	sm.PlayLegacy(2, 52, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_52")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.35 * 0.5, 0.0001)
	sm.PlayLegacy(43, 0, pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Thunder_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_bool(sm.PlayItemUse("MagicMirror", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_6")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	sm.Play("Dig_0", -5.0, 0.1)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	sm.PlaySound3D("Dig_1", pos, -4.0, 0.08, 0.0)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	sm.PlayLegacy(41, 1, player_top_left_2d)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	sm.SetSoundVolumeForTest(0.0)
	var sound_muted_played_before := int(sm.PlayedCount)
	assert_bool(sm.PlayLegacy(2, 53, pos) == null).is_true()
	assert_bool(sm.PlayLegacy(39, 1, pos) == null).override_failure_message(
		"soundVolume 0 must drop legacy types outside 30..35 like vanilla PlaySound").is_true()
	assert_int(int(sm.PlayedCount)).is_equal(sound_muted_played_before)
	sm.PlayLegacy(30, 0, pos)
	assert_int(int(sm.PlayedCount)).is_equal(sound_muted_played_before + 1)
	assert_float(float(sm.LastPlayedVolumeScale)).is_greater(0.0)
	var item_muted_before := int(sm.PlayedCount)
	assert_bool(sm.PlayItemUse("MagicMirror", pos)).is_true()
	assert_int(int(sm.PlayedCount)).override_failure_message(
		"Item.UseSound at soundVolume 0 resolves silently without playback").is_equal(item_muted_before)
	sm.SetSoundVolumeForTest(1.0)

	# Legacy Liquid_0/Liquid_1 (types 34/35) scale by (1 - Main.shimmerAlpha)
	# and use vanilla's persistent SoundInstanceLiquid update semantics.
	var events = world.WorldEvents
	events.SetShimmerAlphaForTest(0.5)
	var liquid_played_before := int(sm.PlayedCount)
	var liquid_start_before := int(sm.LiquidLoopStartCount)
	var liquid_cursor_before := int(sm.SpatialVoiceCursor)
	sm.PlayLegacy(34, 50, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Liquid_0")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.2 * 0.5, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(-0.2, 0.0001)
	assert_bool(sm.IsLiquidLoopActive(0)).is_true()
	assert_bool(sm.IsLiquidLoopActive(1)).is_false()
	assert_str(str(sm.GetLiquidLoopSound(0))).is_equal("Liquid_0")
	assert_float(float(sm.GetLiquidLoopVolumeScale(0))).is_equal_approx(0.1, 0.0001)
	assert_float(float(sm.GetLiquidLoopPitchOffset(0))).is_equal_approx(-0.2, 0.0001)
	assert_bool(sm.GetLiquidLoopPosition(0).is_equal_approx(pos)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 1)
	assert_int(int(sm.LiquidLoopStartCount)).is_equal(liquid_start_before + 1)
	assert_int(int(sm.SpatialVoiceCursor)).is_equal(liquid_cursor_before)

	# While playing, a repeated call updates volume/position/pitch in place:
	# no new Play, no PlayedCount increment, and no pooled voice consumed.
	events.SetShimmerAlphaForTest(0.0)
	var liquid_update_before := int(sm.LiquidLoopUpdateCount)
	var liquid_pos2 := pos + Vector3(1.0, 0.5, -0.25)
	sm.PlayLegacy(34, 50, liquid_pos2)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.2, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(-0.2, 0.0001)
	assert_float(float(sm.GetLiquidLoopVolumeScale(0))).is_equal_approx(0.2, 0.0001)
	assert_bool(sm.GetLiquidLoopPosition(0).is_equal_approx(liquid_pos2)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 1)
	assert_int(int(sm.LiquidLoopUpdateCount)).is_equal(liquid_update_before + 1)
	assert_int(int(sm.SpatialVoiceCursor)).is_equal(liquid_cursor_before)

	# Liquid_1 is an independent persistent instance with pitch 0.
	sm.PlayLegacy(35, 50, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Liquid_1")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.65, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_zero()
	assert_bool(sm.IsLiquidLoopActive(0)).is_true()
	assert_bool(sm.IsLiquidLoopActive(1)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 2)
	assert_int(int(sm.SpatialVoiceCursor)).is_equal(liquid_cursor_before)

	# Style 0 / zero volume stops only the addressed channel with no new play.
	var liquid_stop_before := int(sm.LiquidLoopStopCount)
	assert_bool(sm.PlayLegacy(34, 0, liquid_pos2) == null).is_true()
	assert_bool(sm.IsLiquidLoopActive(0)).is_false()
	assert_bool(sm.IsLiquidLoopActive(1)).is_true()
	assert_int(int(sm.LiquidLoopStopCount)).is_equal(liquid_stop_before + 1)
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 2)
	sm.PlayLegacy(34, 50, pos)
	assert_bool(sm.IsLiquidLoopActive(0)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 3)

	# After the stream duration elapses the logical instance stops and a later
	# call starts a fresh voice (vanilla non-looped SoundEffectInstance lifecycle).
	sm.AdvanceSingleInstanceTimersForTest(60.0)
	assert_bool(sm.IsLiquidLoopActive(0)).is_false()
	assert_bool(sm.IsLiquidLoopActive(1)).is_false()
	sm.PlayLegacy(35, 50, pos)
	assert_bool(sm.IsLiquidLoopActive(1)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 4)
	sm.PlayLegacy(34, 50, pos)
	assert_bool(sm.IsLiquidLoopActive(0)).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(liquid_played_before + 5)

	# shimmerAlpha 1 stops active channels and drops the play call.
	events.SetShimmerAlphaForTest(1.0)
	var shimmer_played_before := int(sm.PlayedCount)
	assert_bool(sm.PlayLegacy(34, 50, pos) == null).override_failure_message(
		"Liquid_0 must drop at shimmerAlpha 1").is_true()
	assert_bool(sm.PlayLegacy(35, 50, pos) == null).is_true()
	assert_int(int(sm.PlayedCount)).is_equal(shimmer_played_before)
	assert_bool(sm.IsLiquidLoopActive(0)).is_false()
	assert_bool(sm.IsLiquidLoopActive(1)).is_false()
	events.SetShimmerAlphaForTest(0.0)

	# Vanilla StopAmbientSounds (focus loss / music disable) stops liquid loops.
	sm.PlayLegacy(34, 50, pos)
	assert_bool(sm.IsLiquidLoopActive(0)).is_true()
	sm.StopLegacyLiquidLoops()
	assert_bool(sm.IsLiquidLoopActive(0)).is_false()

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
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.13), 0.0001)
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

	# Vanilla linear volume maps to exact Godot dB with unity 0 dB defaults
	# (no arbitrary -4 dB legacy attenuation).
	sm.PlayLegacy(2, 53, pos)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.75), 0.0001)
	assert_float(float(sm.LastPlayedVolumeDb)).is_equal_approx(linear_to_db(0.75), 0.0001)
	sm.PlayLegacy(31, 1, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_13")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.35), 0.0001)
	sm.PlayLegacy(0, 1, pos)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	sm.PlaySwing(pos)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	sm.PlayNpcHit(pos)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	sm.PlayBossRoar(pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Roar_0")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.PlayItemUse("LeafBlower", pos)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.13), 0.0001)

	# KillTile_PlaySounds/KillWall_PlaySounds play through the legacy resolver:
	# exact source-type volume multipliers, pitch jitter and deterministic variants.
	sm.PlayTileImpact(1, false, pos, 0)
	assert_str(str(sm.LastSpatialSound)).is_equal("Tink_0")
	assert_float(float(sm.LastPlayedVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.PlayTileImpact(518, false, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Grass")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.3, 0.0001)
	sm.PlayTileImpact(147, false, pos, 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_49")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	sm.PlayTileImpact(314, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_52")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.35), 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	sm.PlayTileImpact(739, false, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_25")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.5), 0.0001)
	sm.PlayTileImpact(330, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Coins")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	sm.PlayTileImpact(485, false, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_11")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	sm.PlayTileImpact(231, true, pos)
	assert_str(str(sm.PreviousSpatialSound)).is_equal("NPC_Killed_1")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_173")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	sm.PlayTileImpact(326, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Shatter")
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	var silent_impact_before := int(sm.PlayedCount)
	sm.PlayTileImpact(138, false, pos)
	assert_int(int(sm.PlayedCount)).is_equal(silent_impact_before)
	sm.PlayWallImpact(4, true, pos, 2)
	assert_str(str(sm.LastSpatialSound)).is_equal("Dig_2")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	sm.PlayWallImpact(63, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Grass")
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.3, 0.0001)
	sm.PlayWallImpact(357, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_25")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.5), 0.0001)
	sm.PlayWallImpact(21, true, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("Shatter")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)

	# SoundID LegacySoundStyle metadata wrapper (SoundEngine.PlaySound(LegacySoundStyle)).
	assert_bool(sm.PlaySoundIdStyle("DeerclopsScream", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound).begins_with("deerclops_scream_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_zero()
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_bool(sm.PlaySoundIdStyle("DeerclopsIceAttack", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound).begins_with("deerclops_ice_attack_")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.1, 0.0001)
	assert_bool(sm.PlaySoundIdStyle("DeerclopsRubbleAttack", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("deerclops_rubble_attack")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_bool(sm.PlaySoundIdStyle("DeerclopsDeath", pos)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_bool(sm.PlaySoundIdStyle("StatueMimicScare", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("statuemimic_scare")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.8, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_bool(absf(float(sm.LastPlayedPitchOffset)) <= 0.05 + 0.0001).override_failure_message(
		"StatueMimicScare GetRandomPitch must stay within +/-0.05").is_true()
	assert_bool(sm.PlaySoundIdStyle("StatueMimicJump", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("statuemimic_jump")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.3, 0.0001)
	assert_bool(absf(float(sm.LastPlayedPitchOffset)) <= 0.05 + 0.0001).is_true()
	assert_bool(sm.PlaySoundIdStyle("StatueMimicLaugh", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound) in ["statuemimic_laugh_0", "statuemimic_laugh_1", "statuemimic_laugh_2"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.8, 0.0001)
	assert_bool(sm.PlaySoundIdStyle("ChesterOpen", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound) in ["chester_open_0", "chester_open_1"]).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_bool(sm.PlaySoundIdStyle("ChesterClose", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound) in ["chester_close_0", "chester_close_1"]).is_true()
	assert_bool(sm.PlaySoundIdStyle("PalFoxparksAttack", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("pal_foxparks_attack")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.18, 0.0001)
	# Wrapper still applies per-resolution SoundVolume like LegacySoundPlayer.
	sm.SetSoundVolumeForTest(0.5)
	assert_bool(sm.PlaySoundIdStyle("DeerclopsIceAttack", pos)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.05, 0.0001)
	sm.SetSoundVolumeForTest(1.0)
	# Unknown SoundID field is ignored without fabricating playback.
	var style_played_before := int(sm.PlayedCount)
	assert_bool(sm.PlaySoundIdStyle("__missing_soundid__", pos)).is_false()
	assert_int(int(sm.PlayedCount)).is_equal(style_played_before)

	# SoundEngine.PlayTrackedSound/SoundPlayer ActiveSound wrapper: active style
	# lifetimes, maxInstances suppression, SoundType scaling and metadata pitch.
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	var tracked_suppressed_before := int(sm.TrackedSoundSuppressedCount)
	var tracked_start_before := int(sm.TrackedSoundStartCount)
	# DD2_FlameburstTowerShot is the only vanilla trackable style with MaxTrackedInstances=6.
	for i in range(6):
		assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot", pos)).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_equal(6)
	assert_int(int(sm.TrackedSoundActiveCount)).is_equal(6)
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot", pos)).is_false()
	assert_int(int(sm.TrackedSoundSuppressedCount)).is_equal(tracked_suppressed_before + 1)
	assert_bool(sm.TryPlayTrackedSoundBySoundName("dd2_flameburst_tower_shot", pos)).is_true()
	assert_int(int(sm.TrackedSoundSuppressedCount)).is_equal(tracked_suppressed_before + 2)
	# Distinct trackable field identity is not blocked by another style's max count.
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_BallistaTowerShot", pos)).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BallistaTowerShot"))).is_equal(1)
	# Vanilla PlayTrackedSound(Style) global overload does not check maxInstances,
	# but still registers an active tracked instance.
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot")).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_equal(7)
	assert_int(int(sm.TrackedSoundStartCount)).is_equal(tracked_start_before + 8)
	# ActiveSound lifetimes expire after stream length.
	sm.AdvanceSfxTimersForTest(120.0)
	assert_int(int(sm.TrackedSoundActiveCount)).is_zero()
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot", pos)).is_true()
	# Unique sound-base lookup rolls metadata variations; non-trackables return false.
	assert_bool(sm.TryPlayTrackedSoundBySoundName("dd2_betsy_wind_attack", pos)).is_true()
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_betsy_wind_attack_")).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BetsyWindAttack"))).is_equal(1)
	assert_bool(sm.TryPlayTrackedSoundBySoundName("NPC_Hit_18", pos)).is_false()
	# SoundEngine.PlayTrackedSound applies style Volume * SoundType volume.
	sm.SetSoundVolumeForTest(0.5)
	sm.SetAmbientVolumeForTest(0.25)
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_BallistaTowerShot", pos)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_bool(sm.PlayTrackedSoundIdStyle("BlizzardStrongLoop", pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("blizzard_strong_loop")
	assert_str(str(sm.LastSpatialBus)).is_equal("Ambient")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.125, 0.0001)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	# DD2_SonicBoomBladeSlash: volume 0.5, PitchVariance 0.06 -> GetRandomPitch +/-0.03.
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_SonicBoomBladeSlash")).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_bool(absf(float(sm.LastPlayedPitchOffset)) <= 0.03 + 0.0001).is_true()
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	# Tracked one-shot ActiveSound handle: updates handle position/volume and StopTrackedSound
	# stops/removes it; StopTrackedSounds stops all pooled one-shot tracked instances too.
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	var one_shot_handle := int(sm.PlayTrackedSoundIdStyleHandle(
		"DD2_BookStaffTwisterLoop", pos))
	assert_int(one_shot_handle).is_greater(0)
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BookStaffTwisterLoop"))).is_equal(1)
	assert_bool(bool(sm.IsTrackedSoundActive(one_shot_handle))).is_true()
	assert_float(float(sm.GetTrackedSoundVolumeScale(one_shot_handle))).is_equal_approx(1.0, 0.0001)
	assert_bool(sm.GetTrackedSoundPosition(one_shot_handle).is_equal_approx(pos)).is_true()
	var one_shot_pos2 := pos + Vector3(2.0, 1.0, -1.5)
	assert_bool(bool(sm.SetTrackedSoundPosition(one_shot_handle, one_shot_pos2))).is_true()
	assert_bool(sm.GetTrackedSoundPosition(one_shot_handle).is_equal_approx(one_shot_pos2)).is_true()
	assert_bool(bool(sm.SetTrackedSoundVolumeScale(one_shot_handle, 0.2))).is_true()
	assert_float(float(sm.GetTrackedSoundVolumeScale(one_shot_handle))).is_equal_approx(0.2, 0.0001)
	assert_bool(bool(sm.StopTrackedSound(one_shot_handle))).is_true()
	assert_bool(bool(sm.IsTrackedSoundActive(one_shot_handle))).is_false()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BookStaffTwisterLoop"))).is_zero()
	assert_bool(bool(sm.StopTrackedSound(one_shot_handle))).is_false()
	var pooled_handle := int(sm.PlayTrackedSoundIdStyleHandle("DD2_FlameburstTowerShot", pos))
	assert_bool(bool(sm.IsTrackedSoundActive(pooled_handle))).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_equal(1)
	sm.StopTrackedSounds()
	assert_bool(bool(sm.IsTrackedSoundActive(pooled_handle))).is_false()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_zero()
	assert_int(int(sm.TrackedSoundActiveCount)).is_zero()

	# SoundEngine.PlayTrackedLoopedSound wrapper: condition lifecycle, live volume
	# re-evaluation, explicit stop and shared style active-count/maxInstances.
	sm.StopTrackedSounds()
	sm.SetSoundVolumeForTest(1.0)
	_loop_condition_alive = true
	var loop_stop_before := int(sm.TrackedLoopStopCount)
	var loop_handle := int(sm.PlayTrackedLoopedSoundIdStyle(
		"DD2_BookStaffTwisterLoop", pos, Callable(self, "_is_loop_condition_alive")))
	assert_int(loop_handle).is_greater(0)
	assert_int(int(sm.TrackedLoopActiveCount)).is_equal(1)
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BookStaffTwisterLoop"))).is_equal(1)
	assert_bool(bool(sm.IsTrackedLoopedSoundActive(loop_handle))).is_true()
	assert_bool(sm.GetTrackedLoopedSoundPosition(loop_handle).is_equal_approx(pos)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("dd2_book_staff_twister_loop")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.GetTrackedLoopedSoundVolumeScale(loop_handle))).is_equal_approx(1.0, 0.0001)
	# ActiveSound.Update re-evaluates style volume * SoundVolume every tick.
	sm.SetSoundVolumeForTest(0.25)
	sm.AdvanceSfxTimersForTest(0.016)
	assert_float(float(sm.GetTrackedLoopedSoundVolumeScale(loop_handle))).is_equal_approx(0.25, 0.0001)
	# Condition false stops the loop and removes it from tracked active counts.
	_loop_condition_alive = false
	sm.AdvanceSfxTimersForTest(0.016)
	assert_bool(bool(sm.IsTrackedLoopedSoundActive(loop_handle))).is_false()
	assert_int(int(sm.TrackedLoopActiveCount)).is_zero()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_BookStaffTwisterLoop"))).is_zero()
	assert_int(int(sm.TrackedLoopStopCount)).is_equal(loop_stop_before + 1)
	# Unconditioned loop is stopped by SoundEngine.StopTrackedSounds.
	var loop_handle2 := int(sm.PlayTrackedLoopedSoundIdStyle("DD2_BookStaffTwisterLoop", pos))
	assert_bool(bool(sm.IsTrackedLoopedSoundActive(loop_handle2))).is_true()
	sm.StopTrackedSounds()
	assert_bool(bool(sm.IsTrackedLoopedSoundActive(loop_handle2))).is_false()
	assert_int(int(sm.TrackedLoopActiveCount)).is_zero()
	assert_int(int(sm.TrackedSoundActiveCount)).is_zero()
	# Looped and one-shot ActiveSounds share style maxInstances counting.
	sm.SetSoundVolumeForTest(1.0)
	var loop_flame := int(sm.PlayTrackedLoopedSoundIdStyle("DD2_FlameburstTowerShot", pos))
	assert_int(loop_flame).is_greater(0)
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_equal(1)
	for i in range(5):
		assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot", pos)).is_true()
	assert_int(int(sm.GetActiveTrackedSoundCount("DD2_FlameburstTowerShot"))).is_equal(6)
	var suppress_before_loop := int(sm.TrackedSoundSuppressedCount)
	assert_bool(sm.PlayTrackedSoundIdStyle("DD2_FlameburstTowerShot", pos)).is_false()
	assert_int(int(sm.TrackedSoundSuppressedCount)).is_equal(suppress_before_loop + 1)
	sm.StopTrackedSounds()
	assert_int(int(sm.TrackedSoundActiveCount)).is_zero()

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

func test_moon_lord_countdown_ducks_and_silences_music() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var cycle = holder[1]
	var sm = holder[3]
	var spawn = world.get_node("SpawnManager")
	spawn.set_process(false)
	sm.ResetMusicRouteCache()
	cycle.SetMinutes(600.0)
	cycle.CurrentDepth = 0
	spawn.ClearPendingBossSpawn()

	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45, 0.001)
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(1.0, 0.0001)

	# 60 s (3600 ticks) countdown starts at full vanilla gain.
	spawn.ScheduleBossSpawn("MoonLord", 60.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_equal(3600)
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(1.0, 0.0001)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45, 0.0001)

	# 30 s remaining (1800 ticks): (1800/3600)^2 = 0.25.
	spawn.ScheduleBossSpawn("MoonLord", 30.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_equal(1800)
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(0.25, 0.0001)
	assert_float(float(sm.CurrentMusicGain)).is_equal_approx(0.25, 0.0001)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45 * 0.25, 0.0002)

	# 13 s remaining (780 ticks > 720): (780/3600)^2 = 0.0469444.
	spawn.ScheduleBossSpawn("MoonLord", 13.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_equal(780)
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(0.04694444, 0.0001)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45 * 0.04694444, 0.0002)

	# Final 20% (12 s / 720 ticks): gain 0 and curMusic/route cue becomes 0.
	spawn.ScheduleBossSpawn("MoonLord", 12.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_equal(720)
	assert_float(float(sm.MoonLordCountdownGain)).is_zero()
	assert_float(float(sm.CurrentMusicGain)).is_zero()
	assert_int(int(sm.ActiveMusicCue)).is_zero()
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_zero()

	# Cancelling the countdown restores normal routing and fades track 1 back in.
	spawn.ClearPendingBossSpawn()
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_zero()
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(1.0, 0.0001)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_bool(float(sm.ActiveMusicFade) > 0.0 and float(sm.ActiveMusicFade) < 0.25).is_true()
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45, 0.001)

	# A non-Moon-Lord pending boss does not duck music.
	spawn.ScheduleBossSpawn("Plantera", 30.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.MoonLordCountdownTicks)).is_zero()
	assert_float(float(sm.MoonLordCountdownGain)).is_equal_approx(1.0, 0.0001)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.45, 0.001)
	spawn.ClearPendingBossSpawn()
	await Helper.dispose_world(self, world)

func test_party_girl_swap_ducks_during_moon_lord_countdown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var spawn = world.get_node("SpawnManager")
	spawn.set_process(false)
	spawn.ClearPendingBossSpawn()
	assert_bool(world.TogglePartyGirlMusicSwapForTest()).is_true()
	var swap = world.DayCycleNode.get_node("MusicSwapController")
	swap.set_process(false)
	# Let the swap controller fade in daytime Music_63 (cue 63, 0.9 volume correction).
	for _i in range(40):
		swap._process(0.1)
	assert_bool(bool(swap.SwapActive)).is_true()
	assert_str(str(swap.SelectedSwapTrack)).is_equal("Music_63.ogg")
	assert_float(float(swap.MoonLordDuckGain)).is_equal_approx(1.0, 0.0001)
	var swap_day: AudioStreamPlayer = swap.get_node("SwapDay")
	assert_float(float(swap_day.volume_linear)).is_equal_approx(0.45 * 0.9, 0.001)

	# 30 s remaining Moon Lord countdown -> gain 0.25 applied to swap tracks.
	spawn.ScheduleBossSpawn("MoonLord", 30.0)
	swap._process(0.1)
	assert_float(float(swap.MoonLordDuckGain)).is_equal_approx(0.25, 0.0001)
	assert_float(float(swap_day.volume_linear)).is_equal_approx(0.45 * 0.9 * 0.25, 0.0005)

	# Final 20% (12 s / 720 ticks) -> gain 0.
	spawn.ScheduleBossSpawn("MoonLord", 12.0)
	swap._process(0.1)
	assert_float(float(swap.MoonLordDuckGain)).is_zero()
	assert_float(float(swap_day.volume_linear)).is_zero()

	# Clearing pending countdown restores full swap volume.
	spawn.ClearPendingBossSpawn()
	swap._process(0.1)
	assert_float(float(swap.MoonLordDuckGain)).is_equal_approx(1.0, 0.0001)
	assert_float(float(swap_day.volume_linear)).is_equal_approx(0.45 * 0.9, 0.001)
	world.TogglePartyGirlMusicSwapForTest()
	await Helper.dispose_world(self, world)

func test_music_box_track_ducks_during_moon_lord_countdown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var cycle = holder[1]
	var spawn = world.get_node("SpawnManager")
	spawn.set_process(false)
	spawn.ClearPendingBossSpawn()
	var player: CharacterBody3D = world.get_node("Player")
	var tool = world.Terrain.get_voxel_tool()
	var cell := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 2, -3)
	tool.set_voxel(cell, 0)
	tool.set_voxel(cell + Vector3i(0, -1, 0), int(world.GetBlockModel("Stone")))
	player.ClearMainInventory()
	player.GiveItem("MusicBoxUnderground", 1)
	assert_bool(player.SelectItemById("MusicBoxUnderground")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	var box = get_tree().get_nodes_in_group("placed_furniture").back()
	assert_int(int(box.MusicCue)).is_equal(4)
	box.ToggleFixture()
	cycle._process(4.0)
	assert_int(int(cycle.ActiveBoxCue)).is_equal(4)
	var box_player: AudioStreamPlayer = null
	for child in cycle.get_children():
		if child is AudioStreamPlayer and child.stream != null and str(child.stream.resource_path).ends_with("Music_4.ogg"):
			box_player = child
			break
	assert_object(box_player).override_failure_message("DayCycle missing Music_4 box voice").is_not_null()
	if box_player == null:
		box.free()
		await Helper.dispose_world(self, world)
		return
	assert_float(float(cycle.MoonLordDuckGain)).is_equal_approx(1.0, 0.0001)
	assert_float(float(box_player.volume_linear)).is_equal_approx(0.45, 0.001)

	# 30 s remaining Moon Lord countdown -> gain 0.25 applied to DayCycle music-box track.
	spawn.ScheduleBossSpawn("MoonLord", 30.0)
	cycle._process(0.1)
	assert_float(float(cycle.MoonLordDuckGain)).is_equal_approx(0.25, 0.0001)
	assert_float(float(box_player.volume_linear)).is_equal_approx(0.45 * 0.25, 0.0005)

	# Final 20% (12 s / 720 ticks) -> gain 0; the music box voice is silent.
	spawn.ScheduleBossSpawn("MoonLord", 12.0)
	cycle._process(0.1)
	assert_float(float(cycle.MoonLordDuckGain)).is_zero()
	assert_float(float(box_player.volume_linear)).is_zero()

	# Clearing the countdown restores full music-box volume.
	spawn.ClearPendingBossSpawn()
	cycle._process(0.1)
	assert_float(float(cycle.MoonLordDuckGain)).is_equal_approx(1.0, 0.0001)
	assert_float(float(box_player.volume_linear)).is_equal_approx(0.45, 0.001)
	box.free()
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
