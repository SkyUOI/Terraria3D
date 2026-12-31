extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-PROJECTILE-FIRST-TICK-SPAWN-SOUNDS:
# Vanilla Projectile.AI plays these legacy sounds on the first active tick:
# - Projectile 82 -> SoundID.Item5 (Item_5)
# - Projectile 180 -> SoundID.Item11 (Item_11)
# - Projectile 325 / 350 -> SoundID.Item42 (Item_42)
# - Projectile 345 / 346 -> SoundID.Item1 (Item_1 rolls Item_1/18/19)
# - Projectile 348 -> SoundID.Item8 (Item_8)
# Other Moon Event projectiles (326/329/349/351/352) are silent on spawn.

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

func test_first_tick_projectile_spawn_sounds_and_silent_variants() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var pos: Vector3 = player.global_position + Vector3(5.0, 4.0, -4.0)

	var cases := [
		["Projectile_82", "Item_5", ["Item_5"]],
		["Projectile_180", "Item_11", ["Item_11"]],
		["Projectile_325", "Item_42", ["Item_42"]],
		["Projectile_350", "Item_42", ["Item_42"]],
		["Projectile_345", "Item_1", ["Item_1", "Item_18", "Item_19"]],
		["Projectile_346", "Item_1", ["Item_1", "Item_18", "Item_19"]],
		["Projectile_348", "Item_8", ["Item_8"]],
	]
	for row in cases:
		var sprite := str(row[0])
		var expected_name := str(row[1])
		var allowed: Array = row[2]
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
		assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
		assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
		assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.06, 0.0001)
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).override_failure_message(
			sprite + " first-tick cue should use its spawn position").is_true()
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(hazard.SpawnSoundPosition))).is_true()
		hazard.queue_free()
		await get_tree().process_frame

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

	await Helper.dispose_world(self, world)
