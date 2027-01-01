class_name TestInfernoForkSkyFracture
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Inferno Fork (1445) lingering Projectile 296 and Sky Fracture
# (3787) Projectile 660 spawn/LOS/first-update mechanics.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"magic_projectile", "inferno_fork_field", "inferno_fork_field_dust",
		"sky_fracture_spawn", "magic_hazard", "vanilla_dust", "moon_event_enemy",
		"dropped_item"
	]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn weapon test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _single_magic(item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			return node
	return null

func _field() -> Node:
	for node in get_tree().get_nodes_in_group("inferno_fork_field"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null

func _assert_close(actual: float, expected: float, message: String, eps: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f got %.4f" % [message, expected, actual]).is_true()


func test_inferno_fork_spawns_296_field_with_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.Mana = 500
	player.ResetUseCooldownForTest()
	assert_bool(player.CastCatalogMagicWeaponForTest("InfernoFork", 70)).is_true()
	var bolt = _single_magic("InfernoFork")
	assert_object(bolt).override_failure_message("Inferno Fork 295 missing").is_not_null()
	if bolt == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bolt.ExplodeOnDeath).is_true()
	assert_int(int(bolt.ExplosionDamage)).override_failure_message(
		"Inferno Fork explosion = (int)(70 * 0.75)").is_equal(52)
	_assert_close(float(bolt.ExplosionRadius), 150.0 * 0.5 * 0.5 / 16.0, "150x150 px radius")
	assert_bool(bolt.HasExploded).is_false()
	assert_int(int(bolt.InfernoFieldsSpawned)).is_equal(0)
	bolt.set_physics_process(false)
	bolt.global_position = player.global_position + Vector3(0.0, 2.0, -4.0)
	bolt.FinishProjectile()
	assert_int(int(bolt.InfernoFieldsSpawned)).override_failure_message(
		"Inferno Fork 295 death should spawn one Projectile 296 field").is_equal(1)
	assert_bool(bolt.HasExploded).override_failure_message(
		"295 must spawn the lingering 296 field instead of the immediate generic blast").is_false()
	assert_int(int(bolt.ExplosionHits)).is_equal(0)
	var field = _field()
	assert_object(field).override_failure_message("Projectile 296 field missing").is_not_null()
	if field != null:
		field.set_physics_process(false)
		await get_tree().process_frame
		assert_int(int(field.Damage)).is_equal(52)
		_assert_close(float(field.Radius), 150.0 * 0.5 * 0.5 / 16.0, "field 150x150 hitbox radius")
		_assert_close(float(field.Knockback), 5.0, "field knockback")
		assert_str(str(field.BuffId)).is_equal("OnFire3")
		_assert_close(float(field.BuffSecondsMin), 8.0, "OnFire3 min seconds")
		_assert_close(float(field.BuffSecondsMax), 16.0, "OnFire3 max seconds")
		assert_bool(field.Finished).is_false()
		assert_int(int(field.TicksProcessed)).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_inferno_fork_field_lifetime_sound_dust_and_repeat_hits() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.Mana = 500
	player.ResetUseCooldownForTest()
	assert_bool(player.CastCatalogMagicWeaponForTest("InfernoFork", 70)).is_true()
	var bolt = _single_magic("InfernoFork")
	assert_object(bolt).is_not_null()
	if bolt == null:
		await Helper.dispose_world(self, world)
		return
	bolt.set_physics_process(false)
	var field_center: Vector3 = player.global_position + Vector3(0.0, 3.0, -3.0)
	bolt.global_position = field_center
	bolt.FinishProjectile()
	var field = _field()
	assert_object(field).is_not_null()
	if field == null:
		await Helper.dispose_world(self, world)
		return
	field.set_physics_process(false)
	await get_tree().process_frame
	var inside = _spawn_dummy(world, field_center - Vector3.UP * 0.7 + Vector3(1.0, 0.0, 0.0))
	var outside = _spawn_dummy(world, field_center - Vector3.UP * 0.7 + Vector3(7.0, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var inside_before := int(inside.Health.CurrentHealth)
	var outside_before := int(outside.Health.CurrentHealth)
	field.StepTicksForTest(1)
	assert_bool(bool(field.SoundPlayed)).override_failure_message(
		"Projectile 296 should play Item74 on first update").is_true()
	assert_int(int(field.SoundCount)).is_equal(1)
	assert_int(int(field.DustBurstsSpawned)).is_equal(1)
	_assert_close(float(field.Ai0), 4.0, "ai[0] gains 1 + 3 (type 296) = 4 per tick")
	var lost := inside_before - int(inside.Health.CurrentHealth)
	var valid_hit := (lost >= 44 and lost <= 60) or (lost >= 88 and lost <= 120)
	assert_bool(valid_hit).override_failure_message(
		"Field should deal 52 +-15%% (or crit 104) once, got %d" % lost).is_true()
	assert_int(int(outside.Health.CurrentHealth)).override_failure_message(
		"Field must not hit targets outside its 150x150 field").is_equal(outside_before)
	assert_bool(inside.HasDebuff("OnFire3")).override_failure_message(
		"Field hit should apply OnFire3 8-16s").is_true()
	assert_float(float(inside.GetDebuffRemaining("OnFire3"))).is_between(7.9, 16.0)
	assert_int(int(field.HitsApplied)).is_equal(1)
	assert_str(str(field.LastHitTypeId)).is_equal("MoonEnemy_305")

	# Global i-frames block the next ticks, then allow a repeat hit after 0.66s.
	var hp_after_first := int(inside.Health.CurrentHealth)
	field.StepTicksForTest(5)
	assert_int(int(inside.Health.CurrentHealth)).override_failure_message(
		"Field must respect target invincibility frames").is_equal(hp_after_first)
	assert_int(int(field.HitsApplied)).is_equal(1)
	await get_tree().create_timer(0.75).timeout
	field.StepTicksForTest(1)
	assert_int(int(field.HitsApplied)).override_failure_message(
		"Stationary field should re-hit after i-frames expire").is_equal(2)
	assert_int(int(inside.Health.CurrentHealth)).is_less(hp_after_first)

	# Kill at ai[0] > 540: 136 ticks at +4/tick, with dust on ticks 1..135.
	field.StepTicksForTest(140)
	assert_bool(bool(field.Finished)).override_failure_message(
		"Projectile 296 should die when ai[0] exceeds 540").is_true()
	assert_int(int(field.TicksProcessed)).is_equal(136)
	_assert_close(float(field.Ai0), 544.0, "ai[0] at kill", 0.001)
	assert_int(int(field.DustBurstsSpawned)).override_failure_message(
		"Dust should spawn on the 135 active ticks before the kill tick").is_equal(135)
	assert_int(int(field.SoundCount)).is_equal(1)
	inside.queue_free()
	outside.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)


func test_sky_fracture_spawn_los_retry_and_first_update_effects() -> void:
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_660.png")).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	player.SkyFractureInitialAngleOverrideForTest = 0.0
	player.SkyFractureRadiusPxOverrideForTest = 32.0
	player.Mana = 500
	player.ResetUseCooldownForTest()
	assert_bool(player.CastCatalogMagicWeaponForTest("SkyFracture", 38)).is_true()
	assert_int(int(player.Mana)).is_equal(483)
	assert_int(int(player.SkyFractureSpawnAttemptsForTest)).override_failure_message(
		"Open-sky Sky Fracture spawn should succeed on the first attempt").is_equal(1)
	var proj = _single_magic("SkyFracture")
	assert_object(proj).is_not_null()
	if proj != null:
		var player_center: Vector3 = player.global_position + Vector3.UP * 1.2
		_assert_close(proj.global_position.distance_to(player_center), 32.0 * 0.5 / 16.0,
			"Sky Fracture 32px spawn radius", 0.03)
		_assert_close(float(proj.Velocity.length()), 8.75 * 2.0 * 0.5 / 16.0 * 60.0,
			"Projectile 660 shootSpeed 8.75 x extraUpdates 1", 0.05)
		assert_str(str(proj.SpriteName)).is_equal("Projectile_660")
		assert_int(int(proj.SpriteFrames)).is_equal(14)
		assert_int(int(proj.SpriteColumns)).is_equal(14)
		assert_int(int(proj.SpriteRows)).is_equal(1)
		assert_bool(int(proj.StaticSpriteFrame) >= 0 and int(proj.StaticSpriteFrame) < 14).override_failure_message(
			"Sky Fracture should pick a random static frame 0..13").is_true()
		await get_tree().physics_frame
		assert_bool(bool(proj.SpawnSoundPlayed)).override_failure_message(
			"Projectile 660 first update should play Item9").is_true()
		assert_int(int(proj.FirstUpdateSoundCount)).is_equal(1)
		assert_int(int(proj.SkyFractureBurstDustParticlesSpawned)).override_failure_message(
			"Projectile 660 first update should emit 16 Dust180 particles").is_equal(16)
		_assert_close(float(proj.CurrentScale), 1.1, "first update scale 1.1", 0.001)
		assert_int(get_tree().get_nodes_in_group("sky_fracture_spawn").size()).is_greater_equal(1)
	await _clear_combat()

	# Place a Stone voxel at the first 40px candidate and verify LOS retry.
	player.global_position = player.global_position + Vector3(0.0, 3.0, 0.0)
	for _i in range(3):
		await get_tree().physics_frame
	var player_center2: Vector3 = player.global_position + Vector3.UP * 1.2
	var right: Vector3 = cam.global_basis.x.normalized()
	var candidate: Vector3 = player_center2 + right * (40.0 * 0.5 / 16.0)
	var local: Vector3 = world.Terrain.to_local(candidate)
	var blocked_cell := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	world.SetVoxelForTest(blocked_cell, "Stone")
	player.SkyFractureInitialAngleOverrideForTest = 0.0
	player.SkyFractureRadiusPxOverrideForTest = 40.0
	player.Mana = 500
	player.ResetUseCooldownForTest()
	assert_bool(player.CastCatalogMagicWeaponForTest("SkyFracture", 38)).is_true()
	assert_bool(int(player.SkyFractureSpawnAttemptsForTest) >= 2 and
		int(player.SkyFractureSpawnAttemptsForTest) <= 50).override_failure_message(
		"Blocked Sky Fracture candidate should retry (attempts=%d)" % int(player.SkyFractureSpawnAttemptsForTest)).is_true()
	var retried = _single_magic("SkyFracture")
	assert_object(retried).is_not_null()
	if retried != null:
		var spawn_distance: float = retried.global_position.distance_to(player_center2)
		assert_bool(spawn_distance >= 20.0 * 0.5 / 16.0 - 0.02 and
			spawn_distance <= 60.0 * 0.5 / 16.0 + 0.02).override_failure_message(
			"Retried Sky Fracture spawn distance %.3f outside 20-60px" % spawn_distance).is_true()
		var spawned_local: Vector3 = world.Terrain.to_local(retried.global_position)
		var spawned_cell := Vector3i(int(floor(spawned_local.x)), int(floor(spawned_local.y)), int(floor(spawned_local.z)))
		assert_bool(spawned_cell != blocked_cell).override_failure_message(
			"Retried spawn must not occupy the blocking Stone voxel").is_true()
	world.SetVoxelForTest(blocked_cell, "Air")
	player.SkyFractureInitialAngleOverrideForTest = -9999.0
	player.SkyFractureRadiusPxOverrideForTest = -1.0
	await _clear_combat()
	await Helper.dispose_world(self, world)
