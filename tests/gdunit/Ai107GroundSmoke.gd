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

func test_ai107_ground_runtime_bomber_kobold_javelin_and_skeleton() -> void:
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
	await _clear_groups(["dd2_enemy", "dd2_projectile", "dd2_enemy_dust", "dropped_item"])

	var events = world.WorldEvents
	var base: Vector3 = player.global_position

	# Goblin Bomber 555: 60-tick fade, then Projectile 681 with arc gravity.
	var bomber_pos: Vector3 = base + Vector3(6.0, 0.8, 0.0)
	var bomber = events.SpawnDd2EnemyForTest(555, bomber_pos)
	assert_object(bomber).override_failure_message("Bomber 555 should spawn").is_not_null()
	if bomber == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(bomber.IsAi107Ground)).is_true()
	assert_float(absf(float(bomber.Ai107VelocityXPx))).is_equal_approx(0.0, 1.0)
	var deadline: int = Engine.get_physics_frames() + 260
	while Engine.get_physics_frames() < deadline and int(bomber.ProjectilesFired) < 1:
		await get_tree().physics_frame
	assert_int(int(bomber.Ai107TicksProcessed)).is_greater_equal(30)
	assert_float(float(bomber.Ai107LocalAi3)).override_failure_message(
		"Bomber spawn fade should complete").is_equal_approx(60.0, 0.001)
	assert_int(int(bomber.Ai107PortalSoundCount)).is_greater_equal(1)
	assert_int(int(bomber.ProjectilesFired)).override_failure_message(
		"Bomber AI_107 flag12 should fire Projectile 681").is_greater_equal(1)
	assert_str(str(bomber.LastAttackName)).is_equal("BombeThrow")
	assert_int(int(bomber.LastProjectileDamage)).is_equal(20)
	assert_int(int(bomber.Ai107LastProjectileId)).is_equal(681)
	assert_int(int(bomber.Ai107LastProjectileDamage)).is_equal(20)
	assert_int(int(bomber.AttackSoundCount)).is_greater_equal(1)
	assert_int(int(bomber.DustBurstsSpawned)).is_greater_equal(1)
	assert_float(absf(bomber.global_position.z - bomber_pos.z)).is_less(0.001)
	var bomb_found := false
	for proj in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(proj) and str(proj.get("SpriteName")) == "Projectile_681":
			bomb_found = true
			assert_int(int(proj.get("Damage"))).is_equal(20)
			assert_bool(float(proj.get("ArcGravity")) > 0.0).is_true()
			assert_float(absf(proj.global_position.z - bomber_pos.z)).is_less(0.001)
	assert_bool(bomb_found).override_failure_message(
		"Bomber should spawn Projectile_681 on the fixed-Z plane").is_true()
	bomber.queue_free()
	await _clear_groups(["dd2_enemy", "dd2_projectile", "dd2_enemy_dust"])

	# Javelin Thrower 563: fires Projectile 685 damage 45 after fade/aim.
	var jav_pos: Vector3 = base + Vector3(6.0, 0.8, 0.0)
	var jav = events.SpawnDd2EnemyForTest(563, jav_pos)
	assert_object(jav).override_failure_message("Javelin 563 should spawn").is_not_null()
	if jav != null:
		deadline = Engine.get_physics_frames() + 260
		while Engine.get_physics_frames() < deadline and int(jav.ProjectilesFired) < 1:
			await get_tree().physics_frame
		assert_int(int(jav.ProjectilesFired)).override_failure_message(
			"Javelin AI_107 flag12 should fire Projectile 685").is_greater_equal(1)
		assert_str(str(jav.LastAttackName)).is_equal("JavelinThrow")
		assert_int(int(jav.LastProjectileDamage)).is_equal(45)
		assert_int(int(jav.Ai107LastProjectileId)).is_equal(685)
		assert_int(int(jav.AttackSoundCount)).is_greater_equal(1)
		assert_float(absf(jav.global_position.z - jav_pos.z)).is_less(0.001)
		jav.queue_free()
	await _clear_groups(["dd2_enemy", "dd2_projectile", "dd2_enemy_dust"])

	# Kobold Walker 573: ignite sound -> charge -> 3-tick explosion self destruct.
	var kobold_pos: Vector3 = base + Vector3(4.0, 0.8, 0.0)
	var kobold = events.SpawnDd2EnemyForTest(573, kobold_pos)
	assert_object(kobold).override_failure_message("Kobold 573 should spawn").is_not_null()
	if kobold != null:
		deadline = Engine.get_physics_frames() + 180
		while Engine.get_physics_frames() < deadline and int(kobold.IgniteCount) < 1:
			await get_tree().physics_frame
		assert_int(int(kobold.IgniteCount)).is_greater_equal(1)
		assert_bool(bool(kobold.IsIgniting)).is_true()
		deadline = Engine.get_physics_frames() + 150
		while Engine.get_physics_frames() < deadline and is_instance_valid(kobold) \
				and not kobold.is_queued_for_deletion() and int(kobold.ExplosionCount) < 1:
			await get_tree().physics_frame
		assert_bool(not is_instance_valid(kobold) or kobold.is_queued_for_deletion() or
			int(kobold.ExplosionCount) >= 1).override_failure_message(
			"AI_107 Kobold should explode after charge").is_true()
		if is_instance_valid(kobold):
			assert_int(int(kobold.ExplosionCount)).is_greater_equal(1)
			assert_str(str(kobold.LastAttackName)).is_equal("KoboldExplosion")
	await _clear_groups(["dd2_enemy", "dd2_projectile", "dd2_enemy_dust"])

	# DD2 Skeleton 566: invulnerable 120-tick summon, alpha fade then walker.
	var skel_pos: Vector3 = base + Vector3(3.0, 0.8, 0.0)
	var skel = events.SpawnDd2EnemyForTest(566, skel_pos)
	assert_object(skel).override_failure_message("Skeleton 566 should spawn").is_not_null()
	if skel != null:
		var hp0: int = int(skel.Health.CurrentHealth)
		skel.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_int(int(skel.Health.CurrentHealth)).is_equal(hp0)
		assert_bool(bool(skel.DamageImmune)).is_true()
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(skel.IsAi107Ground)).is_true()
		assert_int(int(skel.Ai107TicksProcessed)).is_greater_equal(1)
		assert_float(absf(skel.global_position.z - skel_pos.z)).is_less(0.001)
		deadline = Engine.get_physics_frames() + 180
		while Engine.get_physics_frames() < deadline and float(skel.Ai107LocalAi3) < 120.0:
			await get_tree().physics_frame
		assert_float(float(skel.Ai107LocalAi3)).is_equal_approx(120.0, 0.001)
		assert_float(float(skel.Ai107Alpha)).is_equal_approx(0.0, 0.001)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(skel.DamageImmune)).override_failure_message(
			"Skeleton should become vulnerable after 120-tick summon").is_false()
		var hp1: int = int(skel.Health.CurrentHealth)
		skel.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_bool(int(skel.Health.CurrentHealth) < hp1 or skel.IsDead).is_true()
		skel.queue_free()
	await _clear_groups(["dd2_enemy", "dd2_projectile", "dd2_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
