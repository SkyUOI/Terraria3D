extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for hostile projectile spawn/kill legacy cues modeled on plain
# BossHazardProjectile instances from vanilla Projectile.cs 1.4.6.2:
# - AI first-tick cues across shared aiStyle branches and per-type blocks.
# - Kill_Inner / bomb-explosion cues (Item_10/14/27, Dig_0..2, Shatter, NPC_Killed, Zombie_103).
# - Exact legacy volume/jitter/position rules and silent projectile variants.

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
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _spawn_hazard(world: Node, sprite: String, pos: Vector3) -> Node:
	var hazard = load("res://src/items/BossHazardProjectile.cs").new()
	hazard.SpriteName = sprite
	hazard.SpriteFrames = 1
	hazard.Damage = 0
	hazard.LifeSeconds = 1.0
	hazard.Velocity = Vector3.ZERO
	hazard.DisableTerrainCollision = true
	world.add_child(hazard)
	hazard.global_position = pos
	return hazard

func test_classic_hostile_projectile_spawn_and_kill_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var pos: Vector3 = player.global_position + Vector3(5.0, 4.0, -4.0)

	# Exhaustive resolver table: spawn / kill cue names for all modeled sprite ids.
	var resolutions := [
		["Projectile_1", "", "Dig_0"],
		["Projectile_31", "", "Dig_0"],
		["Projectile_38", "", ""],
		["Projectile_44", "Item_8", "Item_10"],
		["Projectile_81", "Item_5", "Dig_0"],
		["Projectile_82", "Item_5", "Dig_0"],
		["Projectile_83", "Item_33", "Item_10"],
		["Projectile_84", "Item_12", "Item_10"],
		["Projectile_96", "Item_20", "Item_10"],
		["Projectile_100", "Item_33", "Item_10"],
		["Projectile_102", "Item_10", "Item_14"],
		["Projectile_115", "Item_8", "Item_10"],
		["Projectile_128", "Item_28", "Item_27"],
		["Projectile_129", "Item_28", ""],
		["Projectile_174", "Item_17", ""],
		["Projectile_176", "Item_17", ""],
		["Projectile_177", "Item_28", ""],
		["Projectile_180", "Item_11", "Item_10"],
		["Projectile_240", "Item_14", "Item_14"],
		["Projectile_257", "Item_12", "Item_10"],
		["Projectile_258", "Item_20", ""],
		["Projectile_259", "Item_33", "Item_10"],
		["Projectile_270", "Item_8", "Dig_0"],
		["Projectile_275", "Item_17", "Dig_0"],
		["Projectile_276", "Item_17", "Dig_0"],
		["Projectile_288", "Item_17", ""],
		["Projectile_300", "Item_1", ""],
		["Projectile_302", "Item_11", "Item_10"],
		["Projectile_303", "", "Item_14"],
		["Projectile_325", "Item_42", ""],
		["Projectile_326", "", ""],
		["Projectile_329", "", ""],
		["Projectile_345", "Item_1", ""],
		["Projectile_346", "Item_1", "Item_27"],
		["Projectile_348", "Item_8", ""],
		["Projectile_349", "", "Item_27"],
		["Projectile_350", "Item_42", ""],
		["Projectile_351", "", ""],
		["Projectile_352", "", ""],
		["Projectile_385", "", "NPC_Killed_19"],
		["Projectile_448", "", "Item_14"],
		["Projectile_450", "Item_13", ""],
		["Projectile_452", "", "Zombie_103"],
		["Projectile_454", "", "NPC_Killed_6"],
		["Projectile_464", "Item_120", ""],
		["Projectile_465", "Item_121", ""],
		["Projectile_467", "Item_34", "Item_14"],
		["Projectile_468", "Item_34", "Item_14"],
		["Projectile_471", "", "Dig_0"],
		["Projectile_472", "Item_17", ""],
		["Projectile_498", "Item_17", ""],
		["Projectile_501", "", "Shatter"],
		["Projectile_508", "", "Dig_0"],
		["Projectile_538", "NPC_Killed_7", ""],
		["Projectile_539", "", "NPC_Killed_7"],
		["Projectile_572", "Item_17", ""],
		["Projectile_596", "", "Item_14"],
		["Projectile_605", "Item_154", ""],
		["Projectile_662", "", "Dig_0"],
		["Projectile_676", "Item_17", ""],
		["Projectile_681", "", "DD2_GoblinBomb"],
		["Projectile_685", "", "Dig_0"],
		["Projectile_811", "Item_17", ""],
		["Projectile_814", "Item_171", ""],
		["Projectile_920", "Item_154", ""],
		["Projectile_921", "Item_154", ""],
		["Projectile_926", "Item_155", ""],
	]
	for row in resolutions:
		var sprite := str(row[0])
		var hazard = _spawn_hazard(world, sprite, pos)
		assert_str(str(hazard.SpawnSoundName)).override_failure_message(
			sprite + " spawn cue resolver mismatch").is_equal(str(row[1]))
		assert_str(str(hazard.KillCueName)).override_failure_message(
			sprite + " kill cue resolver mismatch").is_equal(str(row[2]))
		hazard.free()

	# 462 Phantasmal Bolt rolls 50/50 Item_124/Item_125 on first tick and is silent on kill.
	for _attempt in range(6):
		var phantom = _spawn_hazard(world, "Projectile_462", pos)
		assert_bool(str(phantom.SpawnSoundName) in ["Item_124", "Item_125"]).override_failure_message(
			"Unexpected 462 spawn cue: " + str(phantom.SpawnSoundName)).is_true()
		assert_str(str(phantom.KillCueName)).is_equal("")
		phantom.free()

	# Representative physical spawn playback for each unique modeled cue.
	var spawn_cases := [
		["Projectile_81", "Item_5", ["Item_5"], 0.06, 1.0],
		["Projectile_115", "Item_8", ["Item_8"], 0.06, 1.0],
		["Projectile_83", "Item_33", ["Item_33"], 0.06, 1.0],
		["Projectile_84", "Item_12", ["Item_12"], 0.06, 1.0],
		["Projectile_96", "Item_20", ["Item_20"], 0.06, 1.0],
		["Projectile_102", "Item_10", ["Item_10"], 0.06, 1.0],
		["Projectile_128", "Item_28", ["Item_28"], 0.06, 1.0],
		["Projectile_174", "Item_17", ["Item_17"], 0.06, 1.0],
		["Projectile_180", "Item_11", ["Item_11"], 0.06, 1.0],
		["Projectile_240", "Item_14", ["Item_14"], 0.06, 1.0],
		["Projectile_300", "Item_1", ["Item_1", "Item_18", "Item_19"], 0.06, 1.0],
		["Projectile_325", "Item_42", ["Item_42"], 0.06, 1.0],
		["Projectile_450", "Item_13", ["Item_13"], 0.06, 1.0],
		["Projectile_467", "Item_34", ["Item_34"], 0.06, 1.0],
		["Projectile_464", "Item_120", ["Item_120"], 0.06, 1.0],
		["Projectile_465", "Item_121", ["Item_121"], 0.06, 1.0],
		["Projectile_605", "Item_154", ["Item_154"], 0.06, 1.0],
		["Projectile_926", "Item_155", ["Item_155"], 0.06, 1.0],
		["Projectile_538", "NPC_Killed_7", ["NPC_Killed_7"], 0.10, 1.0],
		["Projectile_814", "Item_171", ["Item_171"], 0.06, 1.0],
	]
	for row in spawn_cases:
		var sprite := str(row[0])
		var expected_name := str(row[1])
		var allowed: Array = row[2]
		var jitter := float(row[3])
		var volume_scale := float(row[4])
		var hazard = _spawn_hazard(world, sprite, pos)
		assert_str(str(hazard.SpawnSoundName)).override_failure_message(
			sprite + " should resolve vanilla first-tick cue").is_equal(expected_name)
		assert_bool(bool(hazard.SpawnSoundPlayed)).is_false()
		# Two physics_frame awaits guarantee one full physics update for the new node.
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(hazard.SpawnSoundPlayed)).override_failure_message(
			sprite + " first-tick sound did not play").is_true()
		assert_bool(str(sm.LastSpatialSound) in allowed).override_failure_message(
			"Unexpected cue %s for %s (expected %s)" % [
				str(sm.LastSpatialSound), sprite, str(allowed)]).is_true()
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(volume_scale), 0.0001)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(volume_scale, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(jitter, 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).override_failure_message(
			sprite + " first-tick cue should use its spawn position").is_true()
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(hazard.SpawnSoundPosition))).is_true()
		hazard.queue_free()
		await get_tree().process_frame

	# 462 Phantasmal Bolt first-tick random cue uses Item_124/Item_125 legacy volume 0.65.
	var phantom = _spawn_hazard(world, "Projectile_462", pos)
	var phantom_cue := str(phantom.SpawnSoundName)
	assert_bool(phantom_cue in ["Item_124", "Item_125"]).is_true()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(phantom.SpawnSoundPlayed)).is_true()
	assert_str(str(sm.LastSpatialSound)).is_equal(phantom_cue)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.65), 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.65, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	phantom.queue_free()
	await get_tree().process_frame

	# Silent first-tick variants (Moon Event projectiles 326/329/349/351/352).
	for sprite in ["Projectile_326", "Projectile_329", "Projectile_349", "Projectile_351", "Projectile_352"]:
		var silent_count := int(sm.SpatialPlayedCount)
		var silent = _spawn_hazard(world, str(sprite), pos)
		assert_str(str(silent.SpawnSoundName)).is_equal("")
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(silent.SpawnSoundPlayed)).override_failure_message(
			str(sprite) + " should have no vanilla first-tick spawn sound").is_false()
		assert_int(int(sm.SpatialPlayedCount)).is_equal(silent_count)
		silent.queue_free()
		await get_tree().process_frame

	# Representative physical Kill_Inner / bomb-explosion cues.
	# Row: sprite, expected cue name, allowed sounds, jitter, volume scale, spawn plays.
	var kill_cases := [
		["Projectile_31", "Dig_0", ["Dig_0", "Dig_1", "Dig_2"], 0.10, 1.0, 0],
		["Projectile_44", "Item_10", ["Item_10"], 0.06, 1.0, 1],
		["Projectile_102", "Item_14", ["Item_14"], 0.06, 1.0, 1],
		["Projectile_303", "Item_14", ["Item_14"], 0.06, 1.0, 0],
		["Projectile_385", "NPC_Killed_19", ["NPC_Killed_19"], 0.10, 1.0, 0],
		["Projectile_448", "Item_14", ["Item_14"], 0.06, 1.0, 0],
		["Projectile_681", "DD2_GoblinBomb", ["Item_14"], 0.06, 0.5, 0],
		["Projectile_349", "Item_27", ["Item_27"], 0.06, 1.0, 0],
		["Projectile_452", "Zombie_103", ["Zombie_103"], 0.10, 0.4, 0],
		["Projectile_454", "NPC_Killed_6", ["NPC_Killed_6"], 0.10, 1.0, 0],
		["Projectile_501", "Shatter", ["Shatter"], 0.0, 1.0, 0],
		["Projectile_539", "NPC_Killed_7", ["NPC_Killed_7"], 0.10, 1.0, 0],
	]
	for row in kill_cases:
		var sprite := str(row[0])
		var kill_name := str(row[1])
		var allowed: Array = row[2]
		var jitter := float(row[3])
		var volume_scale := float(row[4])
		var spawn_plays := int(row[5])
		var expected_increment := spawn_plays + 1
		var before := int(sm.SpatialPlayedCount)
		var hazard = _spawn_hazard(world, sprite, pos)
		assert_str(str(hazard.KillCueName)).override_failure_message(
			sprite + " should resolve vanilla Kill_Inner cue").is_equal(kill_name)
		hazard.LifeSeconds = 0.03
		var kill_played := false
		for _i in range(12):
			await get_tree().physics_frame
			if int(sm.SpatialPlayedCount) >= before + expected_increment:
				kill_played = true
				break
		assert_bool(kill_played).override_failure_message(
			sprite + " should play its kill sound on expiry").is_true()
		assert_bool(str(sm.LastSpatialSound) in allowed).override_failure_message(
			"Unexpected kill cue %s for %s (expected %s)" % [
				str(sm.LastSpatialSound), sprite, str(allowed)]).is_true()
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(volume_scale), 0.0001)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(volume_scale, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(jitter, 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).override_failure_message(
			sprite + " kill cue should use expiry position").is_true()
		await get_tree().process_frame

	# Projectile 325 has only a spawn sound and must stay silent on kill.
	var spawn_only_before := int(sm.SpatialPlayedCount)
	var spawn_only = _spawn_hazard(world, "Projectile_325", pos)
	assert_str(str(spawn_only.KillCueName)).is_equal("")
	spawn_only.LifeSeconds = 0.03
	for _i in range(12):
		await get_tree().physics_frame
		if int(sm.SpatialPlayedCount) >= spawn_only_before + 1:
			break
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(int(sm.SpatialPlayedCount)).override_failure_message(
		"Projectile_325 should play only its spawn sound").is_equal(spawn_only_before + 1)

	await Helper.dispose_world(self, world)
