extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-MOON-EVENT-VANILLA-AI-LEGACY-CUES,
# AUDIO-MOON-EVENT-CORE-LEGACY-CUES and AUDIO-REMOVE-INVENTED-MOON-CUES:
# Vanilla attack sounds are preserved through LegacySoundPlayer rules:
# - Item_11 (legacy type 2 style 11) at the Projectile 180 spawn origin for Elf Copter
# - Item_5 (legacy type 2 style 5) at the Projectile 82 spawn origin for Elf Archer
# Both use 0 dB source volume with the catalog's vanilla pitch jitter and exact origin.
# Vanilla AI_022/025/026(type329/315)/062/063 have no standalone attack sounds for
# Present Mimic jumps, Poltergeist spectral shifts, Flocko spins, Hellhound leaps,
# Headless Horseman pumpkins or the Nutcracker 348->349 transform, so those events must
# not synthesize spatial cues or attack-sound counters.

func _spawn_world() -> Array:
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Godmode = true
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	# Silence ambient critters/loops so telemetry only observes the AI cue under test.
	sm.SetAmbientVolumeForTest(0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _clear_moon_enemies() -> void:
	for group in ["moon_event_enemy", "moon_projectile", "moon_enemy_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _wait_attack(enemy, max_frames: int) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if int(enemy.AttackCount) >= 1:
			return true
	return false

func _hazard_with_sprite(sprite: String) -> Node:
	for proj in get_tree().get_nodes_in_group("moon_projectile"):
		if is_instance_valid(proj) and not proj.is_queued_for_deletion() and str(proj.SpriteName) == sprite:
			return proj
	return null

func _assert_projectile_spawn_cue(sm, hazard, allowed: Array, jitter: float) -> void:
	assert_bool(bool(hazard.SpawnSoundPlayed)).override_failure_message(
		"Projectile first-tick spawn sound should play").is_true()
	assert_bool(str(hazard.SpawnSoundName) in allowed).override_failure_message(
		"Unexpected projectile spawn sound name %s" % str(hazard.SpawnSoundName)).is_true()
	assert_bool(str(sm.LastSpatialSound) in allowed).override_failure_message(
		"Unexpected cue %s (expected one of %s)" % [
			str(sm.LastSpatialSound), str(allowed)]).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).override_failure_message(
		"Cue %s should use 0 dB source volume" % str(sm.LastSpatialSound)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(jitter, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(hazard.SpawnSoundPosition))).override_failure_message(
		"Cue %s spatial position should match projectile first-tick origin" % str(sm.LastSpatialSound)).is_true()

func _assert_silent_attack(sm, enemy, spatial_before: int, label: String) -> void:
	assert_int(int(enemy.AttackSoundCount)).override_failure_message(
		label + " must not increment AttackSoundCount (no vanilla attack sound)").is_equal(0)
	assert_int(int(sm.SpatialPlayedCount)).override_failure_message(
		label + " must not play a synthesized spatial cue").is_equal(spatial_before)

func test_vanilla_ai_aux_cues_match_vanilla_sound_and_silence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position

	# Frost Moon: Present Mimic, Elf Copter, Flocko, Elf Archer, Nutcracker.
	events.StartFrostMoon()
	events.set_process(false)

	var mimic = events.SpawnMoonEventEnemyForTest(341, base + Vector3(1.8, 0.2, 0.0))
	assert_object(mimic).is_not_null()
	if mimic != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		assert_bool(await _wait_attack(mimic, 180)).override_failure_message(
			"Present Mimic did not perform its first jump").is_true()
		assert_str(str(mimic.LastAttackName)).is_equal("PresentMimicJump")
		_assert_silent_attack(sm, mimic, spatial_before, "Present Mimic jump")
		await _clear_moon_enemies()

	var copter = events.SpawnMoonEventEnemyForTest(347, base + Vector3(4.5, 3.0, -3.0))
	assert_object(copter).is_not_null()
	if copter != null:
		assert_bool(await _wait_attack(copter, 240)).override_failure_message(
			"Elf Copter did not fire its arrow").is_true()
		assert_str(str(copter.LastAttackName)).is_equal("Arrow")
		await get_tree().physics_frame
		var arrow = _hazard_with_sprite("Projectile_180")
		assert_object(arrow).override_failure_message(
			"Elf Copter should spawn Projectile_180").is_not_null()
		if arrow != null:
			_assert_projectile_spawn_cue(sm, arrow, ["Item_11"], 0.06)
		await _clear_moon_enemies()

	var flocko = events.SpawnMoonEventEnemyForTest(352, base + Vector3(1.3, 1.2, 0.0))
	assert_object(flocko).is_not_null()
	if flocko != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		assert_bool(await _wait_attack(flocko, 120)).override_failure_message(
			"Flocko did not enter its close-range spin").is_true()
		assert_str(str(flocko.LastAttackName)).is_equal("FlockoSpin")
		_assert_silent_attack(sm, flocko, spatial_before, "Flocko spin")
		await _clear_moon_enemies()

	var archer = events.SpawnMoonEventEnemyForTest(350, base + Vector3(3.5, 0.2, 0.0))
	assert_object(archer).is_not_null()
	if archer != null:
		assert_bool(await _wait_attack(archer, 240)).override_failure_message(
			"Elf Archer did not fire Projectile_82").is_true()
		assert_str(str(archer.LastAttackName)).is_equal("Arrow")
		await get_tree().physics_frame
		var arrow = _hazard_with_sprite("Projectile_82")
		assert_object(arrow).override_failure_message(
			"Elf Archer should spawn Projectile_82").is_not_null()
		if arrow != null:
			_assert_projectile_spawn_cue(sm, arrow, ["Item_5"], 0.06)
		await _clear_moon_enemies()

	var nut = events.SpawnMoonEventEnemyForTest(348, base + Vector3(2.0, 0.1, 0.0))
	assert_object(nut).is_not_null()
	if nut != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		nut.Health.CurrentHealth = int(nut.Health.MaxHealth * 0.54)
		for _i in range(10):
			await get_tree().physics_frame
			if bool(nut.IsNutcrackerTransformed):
				break
		assert_bool(bool(nut.IsNutcrackerTransformed)).override_failure_message(
			"Nutcracker should transform at <=55% life").is_true()
		assert_str(str(nut.LastAttackName)).is_equal("NutcrackerTransform")
		_assert_silent_attack(sm, nut, spatial_before, "Nutcracker transform")
		await _clear_moon_enemies()

	# Pumpkin Moon: Poltergeist phase shift, Hellhound leap and Headless Horseman pumpkin.
	events.ForceStopMoonEventForTest()
	events.StartPumpkinMoon()
	events.set_process(false)

	var ghost = events.SpawnMoonEventEnemyForTest(330, base + Vector3(2.8, 2.0, -1.0))
	assert_object(ghost).is_not_null()
	if ghost != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		assert_bool(await _wait_attack(ghost, 240)).override_failure_message(
			"Poltergeist did not perform SpectralShift").is_true()
		assert_str(str(ghost.LastAttackName)).is_equal("SpectralShift")
		_assert_silent_attack(sm, ghost, spatial_before, "Poltergeist spectral shift")
		await _clear_moon_enemies()

	var hound = events.SpawnMoonEventEnemyForTest(329, base + Vector3(2.2, 0.2, 0.0))
	assert_object(hound).is_not_null()
	if hound != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		assert_bool(await _wait_attack(hound, 180)).override_failure_message(
			"Hellhound did not execute its close leap").is_true()
		assert_str(str(hound.LastAttackName)).is_equal("HellhoundLeap")
		_assert_silent_attack(sm, hound, spatial_before, "Hellhound leap")
		await _clear_moon_enemies()

	var horseman = events.SpawnMoonEventEnemyForTest(315, base + Vector3(6.0, 2.4, -4.0))
	assert_object(horseman).is_not_null()
	if horseman != null:
		var spatial_before := int(sm.SpatialPlayedCount)
		assert_bool(await _wait_attack(horseman, 560)).override_failure_message(
			"Headless Horseman did not fire its Projectile_1001 pumpkin").is_true()
		assert_str(str(horseman.LastAttackName)).is_equal("HorsemanPumpkin")
		_assert_silent_attack(sm, horseman, spatial_before, "Headless Horseman pumpkin")
		await _clear_moon_enemies()

	events.ForceStopMoonEventForTest()
	await Helper.dispose_world(self, world)
