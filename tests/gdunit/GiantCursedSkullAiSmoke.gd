extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-GIANT-CURSED-SKULL-AI010-CHARGE (NPC 289):
# vanilla AI_010 flight plus type==289 charge timer (500 px range, 120 idle / 40 charge,
# Projectile 299 Shadowflames at ai[2] == 20) and justHit reset.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_giant_cursed_skull_charge_timer_and_shadowflames() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("GiantCursedSkull",
		player.global_position + Vector3(6.0, 0.5, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var skull: Node = _find_enemy(world, "GiantCursedSkull")
	assert_object(skull).is_not_null()
	if skull == null:
		await Helper.dispose_world(self, world)
		return
	skull.set_physics_process(false)
	assert_bool(bool(skull.IsCursedSkull)).is_true()
	assert_bool(bool(skull.IsGiantCursedSkull)).is_true()
	assert_int(int(skull.Health.MaxHealth)).is_equal(400)
	assert_int(int(skull.Health.Defense)).is_equal(20)
	assert_int(int(skull.ContactDamage)).is_equal(60)

	# Stay within 500 px (target 64 px away).
	player.global_position = skull.global_position + Vector3(2.0, -0.2, 0.0)
	skull.ResetCursedSkullStateForTest()
	skull.SetGiantCursedSkullChargeForTest(120.0, 0.0)
	skull.AdvanceCursedSkullForTest(1)
	assert_float(float(skull.GiantCursedSkullChargeTimer)).is_equal_approx(0.0, 0.0001)
	assert_float(float(skull.GiantCursedSkullChargeMode)).is_equal_approx(1.0, 0.0001)
	assert_int(int(skull.GiantCursedSkullShadowflamesSpawned)).is_equal(0)

	skull.AdvanceCursedSkullForTest(19)
	assert_int(int(skull.GiantCursedSkullShadowflamesSpawned)).is_equal(0)
	skull.AdvanceCursedSkullForTest(1)
	assert_float(float(skull.GiantCursedSkullChargeTimer)).is_equal_approx(20.0, 0.0001)
	assert_int(int(skull.GiantCursedSkullShadowflamesSpawned)).is_equal(1)
	await get_tree().process_frame
	var projectiles := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(projectiles.size()).override_failure_message(
		"Charge shot should spawn a hostile BossHazardProjectile").is_equal(1)
	if projectiles.size() == 1:
		var shot = projectiles[0]
		var shot_velocity: Vector3 = shot.Velocity
		assert_float(shot_velocity.length()).override_failure_message(
			"Projectile 299 extraUpdates=2 must move 18 px/tick => 33.75 wu/s").is_equal_approx(33.75, 0.05)
		assert_float(float(shot.LifeSeconds)).override_failure_message(
			"Projectile 299 default timeLeft 3600 should live 60 seconds").is_equal_approx(60.0, 0.001)

	# Charge ends at >40 without resetting ai[2].
	skull.AdvanceCursedSkullForTest(21)
	assert_float(float(skull.GiantCursedSkullChargeTimer)).is_equal_approx(41.0, 0.0001)
	assert_float(float(skull.GiantCursedSkullChargeMode)).is_equal_approx(0.0, 0.0001)
	assert_int(int(skull.GiantCursedSkullShadowflamesSpawned)).is_equal(1)

	# Beyond 500 px resets both charge fields.
	player.global_position = skull.global_position + Vector3(20.0, -0.2, 0.0)
	skull.SetGiantCursedSkullChargeForTest(50.0, 1.0)
	skull.AdvanceCursedSkullForTest(1)
	assert_float(float(skull.GiantCursedSkullChargeTimer)).is_equal_approx(0.0, 0.0001)
	assert_float(float(skull.GiantCursedSkullChargeMode)).is_equal_approx(0.0, 0.0001)
	assert_int(int(skull.GiantCursedSkullShadowflamesSpawned)).is_equal(1)

	# justHit clears charge state.
	player.global_position = skull.global_position + Vector3(2.0, -0.2, 0.0)
	skull.SetGiantCursedSkullChargeForTest(50.0, 1.0)
	skull.OnDamage(1, Vector3(1.0, 0.0, 0.0), 0.0)
	assert_float(float(skull.GiantCursedSkullChargeTimer)).is_equal_approx(0.0, 0.0001)
	assert_float(float(skull.GiantCursedSkullChargeMode)).is_equal_approx(0.0, 0.0001)

	await Helper.dispose_world(self, world)
