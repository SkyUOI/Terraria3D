extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-NPC-HIT-LEGACY-DEDUP:
# - Legacy SoundID.NPCHit/NPCDeath names route through LegacySoundPlayer types 3/4
#   with vanilla source volume multipliers, pitch jitter and restart semantics.
# - Subclasses with custom vanilla HitSound/DeathSound cues suppress Entity's generic
#   NPC_Hit_1 cue so each hit/death plays exactly one vanilla sound.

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

func _clear_enemies() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not enemy.is_queued_for_deletion():
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_npc_legacy_cue_parser_and_volume_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var sm = holder[2]
	var pos := Vector3(3.0, 4.0, -2.5)

	sm.PlayNpcHit(4, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_4")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayNpcHit(43, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_43")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.5), 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayNpcKill(14, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_14")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)

	sm.PlayNpcKill(45, pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_45")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.5, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.5), 0.0001)

	var before := int(sm.PlayedCount)
	assert_bool(bool(sm.TryPlayNpcLegacySoundName("Item_1", pos))).is_false()
	assert_int(int(sm.PlayedCount)).is_equal(before)
	assert_bool(bool(sm.TryPlayNpcLegacySoundName("NPC_Hit_11", pos))).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_11")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	assert_bool(bool(sm.TryPlayNpcLegacySoundName("NPC_Killed_63", pos))).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_63")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)

	await Helper.dispose_world(self, world)

func test_custom_npc_hit_and_death_cues_do_not_duplicate_generic_sound() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var sm = holder[2]
	var base: Vector3 = holder[1].global_position + Vector3(4.0, 6.0, -2.0)

	# Plain enemy keeps the generic Entity NPC_Hit_1 cue exactly once.
	world.SpawnManager.SpawnMinion("Wolf", base)
	await get_tree().process_frame
	await get_tree().process_frame
	var wolf: Node = null
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "Wolf":
			wolf = enemy
			break
	assert_object(wolf).is_not_null()
	if wolf != null:
		wolf.set_physics_process(false)
		var before_wolf := int(sm.PlayedCount)
		wolf.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(sm.PlayedCount)).is_equal(before_wolf + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_1")
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
		# Unlock First Blood here so its achievement_complete cue does not pollute
		# the later per-death sound-count assertions.
		wolf.Health.Kill()
		await get_tree().process_frame
	await _clear_enemies()

	# Martian Probe has vanilla HitSound NPCHit4 and DeathSound NPCDeath14;
	# only the custom cue plays, not generic NPC_Hit_1 first.
	var probe = world.WorldEvents.SpawnMartianProbeForTest(base + Vector3(0.0, 4.0, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(probe).is_not_null()
	if probe != null:
		probe.set_physics_process(false)
		var before_hit := int(sm.PlayedCount)
		probe.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(sm.PlayedCount)).is_equal(before_hit + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_4")
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
		var before_kill := int(sm.PlayedCount)
		probe.Health.Kill()
		assert_int(int(sm.PlayedCount)).is_equal(before_kill + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_14")
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	await _clear_enemies()

	# Moon event enemies resolve Data.HitSound/DeathSound NPC_* strings through
	# the legacy parser (NPC 326 Splinterling: NPCHit7 / NPCDeath6).
	var moon_enemy = world.WorldEvents.SpawnMoonEventEnemyForTest(326, base + Vector3(2.0, 4.0, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(moon_enemy).is_not_null()
	if moon_enemy != null:
		moon_enemy.set_physics_process(false)
		var before_moon_hit := int(sm.PlayedCount)
		moon_enemy.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(sm.PlayedCount)).is_equal(before_moon_hit + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_7")
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
		var before_moon_kill := int(sm.PlayedCount)
		moon_enemy.Health.Kill()
		assert_int(int(sm.PlayedCount)).is_equal(before_moon_kill + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_6")
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	await _clear_enemies()

	await Helper.dispose_world(self, world)
