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

func _spawn_betsy(world: Node, player: CharacterBody3D, offset: Vector3) -> Node:
	var boss = world.SpawnManager.SpawnBossAt("Betsy", player.global_position + offset)
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
	return boss

func test_ai110_betsy_runtime_natural_cycle_flame_breath_and_fireball_volley() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "dd2_boss_dust", "dropped_item"])

	var spawn_pos: Vector3 = player.global_position + Vector3(-4.0, 6.0, -10.0)
	var boss = await _spawn_betsy(world, player, Vector3(-4.0, 6.0, -10.0))
	assert_object(boss).override_failure_message("Betsy 551 should spawn").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(boss.IsAi110Betsy)).is_true()
	assert_int(int(boss.BetsyState)).is_equal(0)
	# Natural intro: 10-tick idle + 30-tick reposition then slot 0 WindDash.
	var deadline: int = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.BetsyState) != 2:
		await get_tree().physics_frame
	assert_int(int(boss.BetsyState)).override_failure_message(
		"AI_110 should select state 2 WindDash after 10+30 ticks").is_equal(2)
	assert_str(str(boss.LastBetsyAttack)).is_equal("WindDash")
	assert_int(int(boss.BetsyAttackCycleIndex)).is_equal(1)
	assert_int(int(boss.Ai110TicksProcessed)).is_greater_equal(40)
	assert_float(absf(boss.global_position.z - spawn_pos.z)).is_less(0.001)
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "dd2_boss_dust"])

	# FlameBreath: windup to ai1==40 spawns exactly one Projectile_687.
	var flame_pos: Vector3 = player.global_position + Vector3(-6.0, 5.0, -2.0)
	boss = await _spawn_betsy(world, player, Vector3(-6.0, 5.0, -2.0))
	assert_object(boss).is_not_null()
	if boss != null:
		boss.ForceBetsyAttack("FlameBreath")
		assert_int(int(boss.BetsyState)).is_equal(3)
		var start_frames: int = Engine.get_physics_frames()
		deadline = start_frames + 100
		while Engine.get_physics_frames() < deadline and int(boss.BetsyFlameBreathsSpawned) < 1:
			await get_tree().physics_frame
		assert_int(int(boss.BetsyFlameBreathsSpawned)).override_failure_message(
			"FlameBreath should spawn Projectile_687 after 40-tick windup").is_equal(1)
		var elapsed: int = Engine.get_physics_frames() - start_frames
		assert_bool(elapsed >= 10 and elapsed <= 60).override_failure_message(
			"FlameBreath 687 spawn frame should be near ai1==40, got %d" % elapsed).is_true()
		var flame_found := false
		for proj in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(proj) and str(proj.get("Kind")) == "FlameBreath":
				flame_found = true
				assert_str(str(proj.get("SpriteName"))).is_equal("Projectile_687")
				assert_int(int(proj.get("Damage"))).is_equal(35)
				assert_int(int(proj.get("OwnerBoss").get_instance_id())).is_equal(boss.get_instance_id())
		assert_bool(flame_found).override_failure_message(
			"FlameBreath Projectile_687 missing").is_true()
		assert_float(absf(boss.global_position.z - flame_pos.z)).is_less(0.001)
		assert_bool(is_finite(float(boss.Ai110Rotation))).is_true()
		boss.queue_free()
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "dd2_boss_dust"])

	# FireballVolley: six exact Projectile_686 shots at ai1 69/79/89/99/109/119.
	boss = await _spawn_betsy(world, player, Vector3(-5.0, 5.0, -6.0))
	assert_object(boss).is_not_null()
	if boss != null:
		boss.ForceBetsyAttack("FireballVolley")
		assert_int(int(boss.BetsyState)).is_equal(4)
		deadline = Engine.get_physics_frames() + 150
		while Engine.get_physics_frames() < deadline and int(boss.BetsyFireballsSpawned) < 6:
			await get_tree().physics_frame
		assert_int(int(boss.BetsyFireballsSpawned)).override_failure_message(
			"FireballVolley should spawn 6 Projectile_686 fireballs").is_equal(6)
		var fireball_found := false
		for proj in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(proj) and str(proj.get("Kind")) == "Fireball":
				fireball_found = true
				assert_str(str(proj.get("SpriteName"))).is_equal("Projectile_686")
				assert_int(int(proj.get("Damage"))).is_equal(35)
		assert_bool(fireball_found).override_failure_message(
			"Projectile_686 fireball missing").is_true()
		boss.queue_free()
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "dd2_boss_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
