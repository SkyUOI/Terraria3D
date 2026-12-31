extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for custom (non-BossHazardProjectile) hostile projectile cues:
# - PhantasmalDeathray (Projectile 455) first tick plays legacy type 29 style 104
#   Zombie_104 at volume 0.55 with 0.10 pitch jitter.
# - Betsy Fireball (Projectile 686) Kill_Inner plays tracked DD2_BetsyFireballImpact;
#   FlameBreath (Projectile 687) is silent on removal.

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

func test_phantasmal_deathray_and_betsy_fireball_impact_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var pos: Vector3 = player.global_position + Vector3(5.0, 4.0, -4.0)

	# Projectile 455: Phantasmal Deathray first tick plays Zombie_104.
	var beam_before := int(sm.SpatialPlayedCount)
	var beam = load("res://src/items/PhantasmalDeathray.cs").new()
	beam.IsHeadBeam = true
	beam.Damage = 0
	beam.VisualOnly = true
	world.add_child(beam)
	beam.global_position = pos
	assert_bool(bool(beam.SpawnSoundPlayed)).is_false()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(beam.SpawnSoundPlayed)).override_failure_message(
		"PhantasmalDeathray should play its first-tick Zombie_104 cue").is_true()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(beam_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Zombie_104")
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(linear_to_db(0.55), 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.55, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.10, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	assert_bool(bool(beam.SpawnSoundPosition.is_equal_approx(pos))).is_true()
	beam.queue_free()
	await get_tree().process_frame

	# Projectile 686: Betsy Fireball expiry plays tracked DD2_BetsyFireballImpact.
	var fireball = load("res://src/items/BetsyBossProjectile.cs").new()
	fireball.Kind = "Fireball"
	fireball.Damage = 0
	fireball.Radius = 0.45
	fireball.LifeSeconds = 0.03
	fireball.Velocity = Vector3.ZERO
	fireball.TargetPlayer = player
	var impact_before := int(sm.SpatialPlayedCount)
	world.add_child(fireball)
	fireball.global_position = pos
	for _i in range(12):
		await get_tree().physics_frame
		if int(sm.SpatialPlayedCount) >= impact_before + 1:
			break
	assert_int(int(sm.SpatialPlayedCount)).override_failure_message(
		"Betsy Fireball should play DD2_BetsyFireballImpact on expiry").is_equal(impact_before + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_betsy_fireball_impact_")).override_failure_message(
		"Unexpected Betsy fireball impact cue: " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	await get_tree().process_frame

	# Projectile 687: FlameBreath removal must stay silent.
	var flame_before := int(sm.SpatialPlayedCount)
	var flame = load("res://src/items/BetsyBossProjectile.cs").new()
	flame.Kind = "FlameBreath"
	flame.Damage = 0
	flame.LifeSeconds = 0.03
	flame.FixedOrigin = pos
	flame.FixedDirection = Vector3(0.0, 0.0, 1.0)
	flame.TargetPlayer = player
	world.add_child(flame)
	flame.global_position = pos
	for _i in range(12):
		await get_tree().physics_frame
		if not is_instance_valid(flame) or flame.is_queued_for_deletion():
			break
	if is_instance_valid(flame):
		assert_bool(bool(flame.ImpactCuePlayed)).override_failure_message(
			"Betsy FlameBreath must not play Fireball impact cue").is_false()
		flame.queue_free()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(flame_before)
	await get_tree().process_frame

	await Helper.dispose_world(self, world)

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

func test_dd2_projectile_tracked_spawn_cues() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var pos_a: Vector3 = player.global_position + Vector3(4.0, 3.0, -3.0)
	var pos_b: Vector3 = player.global_position + Vector3(-3.0, 2.0, 4.0)

	# Projectile 675: first tick plays tracked DD2_DarkMageAttack at projectile center.
	var play_before := int(sm.SpatialPlayedCount)
	var tracked_before := int(sm.TrackedSoundStartCount)
	var bolt = _spawn_hazard(world, "Projectile_675", pos_a)
	assert_str(str(bolt.SpawnTrackedSoundName)).is_equal("DD2_DarkMageAttack")
	assert_str(str(bolt.SpawnSoundName)).is_equal("")
	assert_bool(bool(bolt.SpawnSoundPlayed)).is_false()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(bolt.SpawnSoundPlayed)).override_failure_message(
		"Projectile 675 should mark first-tick cue played").is_true()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(play_before + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_dark_mage_attack_")).override_failure_message(
		"Unexpected 675 spawn cue: " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.0, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos_a))).is_true()
	assert_bool(bool(bolt.SpawnSoundPosition.is_equal_approx(pos_a))).is_true()
	assert_int(int(sm.TrackedSoundStartCount)).is_equal(tracked_before + 1)
	bolt.queue_free()
	await get_tree().process_frame

	# Projectile 682: first tick plays legacy SoundID.DD2_LightningBugZap at projectile center.
	var zap_before := int(sm.SpatialPlayedCount)
	var zap_tracked_before := int(sm.TrackedSoundStartCount)
	var zap = _spawn_hazard(world, "Projectile_682", pos_b)
	assert_str(str(zap.SpawnSoundName)).is_equal("DD2_LightningBugZap")
	assert_str(str(zap.SpawnTrackedSoundName)).is_equal("")
	assert_bool(bool(zap.SpawnSoundPlayed)).is_false()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(zap.SpawnSoundPlayed)).override_failure_message(
		"Projectile 682 should mark first-tick cue played").is_true()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(zap_before + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("dd2_lightning_bug_zap_")).override_failure_message(
		"Unexpected 682 spawn cue: " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.0, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos_b))).is_true()
	assert_bool(bool(zap.SpawnSoundPosition.is_equal_approx(pos_b))).is_true()
	assert_int(int(sm.TrackedSoundStartCount)).is_equal(zap_tracked_before)
	zap.queue_free()
	await get_tree().process_frame

	await Helper.dispose_world(self, world)
