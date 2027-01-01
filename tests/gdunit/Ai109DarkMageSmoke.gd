extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _find_projectile(sprite: String) -> Node:
	for node in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.get("SpriteName")) == sprite:
			return node
	return null

func test_ai109_dark_mage_spawn_fade_bolt_cast_and_fixed_plane() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1300.0)
	world.WorldEvents.set_process(false)
	await _clear_groups(["boss", "dd2_enemy", "dd2_projectile", "dd2_boss_dust", "dropped_item"])

	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 2.5, 0.0)
	var boss = world.SpawnManager.SpawnBossAt("DarkMage", spawn_pos)
	assert_object(boss).override_failure_message("DarkMage 564 should spawn").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(boss.IsAi109DarkMage)).is_true()
	assert_float(float(boss.Ai109Alpha)).is_equal(255.0)
	assert_float(float(boss.Ai109LocalAi3)).is_equal(0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(int(boss.Ai109TicksProcessed) >= 1).is_true()
	assert_bool(float(boss.Ai109LocalAi3) >= 1.0).is_true()
	assert_float(float(boss.Ai109Alpha)).is_less(255.0)
	# Fixed-Z side plane keeps spawn Z.
	assert_float(absf(boss.global_position.z - spawn_pos.z)).is_less(0.001)

	# First vanilla AI_109 cast is bolt (ai0=97 -> 32 after 65 ticks), firing
	# Projectile_675 and incrementing attack/sound/projectile/dust telemetry.
	var dust_before := int(boss.Dd2BossDustBurstsSpawned)
	var saw_bolt := false
	for _i in range(190):
		await get_tree().physics_frame
		if int(boss.Dd2BossAttacks) >= 1:
			saw_bolt = true
			break
	assert_bool(saw_bolt).override_failure_message(
		"AI_109 should cast first bolt within 190 fixed ticks").is_true()
	assert_str(str(boss.LastDd2BossAttack)).is_equal("DarkMageBolt")
	assert_int(int(boss.Dd2BossAttackSoundCount)).is_greater_equal(1)
	assert_int(int(boss.Dd2BossProjectilesSpawned)).is_greater_equal(1)
	assert_bool(int(boss.Dd2BossDustBurstsSpawned) > dust_before).is_true()
	var bolt = _find_projectile("Projectile_675")
	assert_object(bolt).override_failure_message(
		"DarkMage bolt should spawn Projectile_675").is_not_null()
	if bolt != null:
		assert_int(int(bolt.Damage)).is_greater(0)
		assert_float(absf(bolt.global_position.z - spawn_pos.z)).is_less(0.001)
	assert_bool(int(boss.Ai109CastType) == 0 or int(boss.Ai109CastType) == 1 or
		int(boss.Ai109CastType) == 2).is_true()

	# Hurt/death audio still through DD2 boss hooks.
	boss.TakeDamage(5, Vector3.ZERO, 0.0, 0)
	assert_int(int(boss.Dd2BossHurtSoundCount)).is_greater_equal(1)
	boss.Health.Kill()
	assert_int(int(boss.Dd2BossDeathSoundCount)).is_greater_equal(1)
	await _clear_groups(["boss", "dd2_enemy", "dd2_projectile", "dd2_boss_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
