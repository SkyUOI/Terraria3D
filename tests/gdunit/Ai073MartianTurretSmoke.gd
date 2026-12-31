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

func _first_projectile() -> Node:
	for node in get_tree().get_nodes_in_group("martian_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null

func test_ai073_martian_turret_deploy_fade_invulnerability_and_exact_spread_fire() -> void:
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
	await _clear_groups(["martian_enemy", "martian_projectile", "martian_enemy_dust"])

	var events = world.WorldEvents
	var turret_pos: Vector3 = player.global_position + Vector3(8.0, 0.0, 0.0)
	var turret = events.SpawnMartianEnemyForTest(387, turret_pos)
	assert_object(turret).override_failure_message(
		"Martian Turret 387 should spawn via SpawnMartianEnemyForTest").is_not_null()
	if turret != null:
		turret.set_physics_process(false)
		assert_bool(bool(turret.IsAi073ForTest)).is_true()
		assert_int(int(turret.Health.MaxHealth)).is_equal(200)
		assert_int(int(turret.Health.Defense)).is_equal(40)
		assert_int(int(turret.ContactDamage)).is_equal(10)
		var sprite = turret.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_387")
			assert_int(int(sprite.TotalFrames)).is_equal(2)
		assert_bool(bool(turret.DamageImmune)).is_true()
		var hp0: int = int(turret.Health.CurrentHealth)
		turret.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_int(int(turret.Health.CurrentHealth)).is_equal(hp0)
		assert_int(int(turret.Ai073ShotsFired)).is_equal(0)

		# Tick 1 and 60: full alpha, invulnerable, light/spin progress 1/60..1.
		turret.AdvanceAi073ForTest(1)
		assert_float(float(turret.Ai073Ai1)).is_equal_approx(1.0, 0.001)
		assert_float(float(turret.Ai073Alpha)).is_equal(255.0)
		assert_bool(bool(turret.Ai073Invulnerable)).is_true()
		assert_bool(bool(turret.DamageImmune)).is_true()
		assert_float(float(turret.Ai073LightFactor)).is_equal_approx(1.0 / 60.0, 0.001)
		assert_float(float(turret.Ai073ChargeProgress)).is_equal_approx(1.0 / 60.0, 0.001)
		assert_bool(bool(turret.Ai073LightVisible)).is_true()
		turret.AdvanceAi073ForTest(59)
		assert_float(float(turret.Ai073Ai1)).is_equal_approx(60.0, 0.001)
		assert_float(float(turret.Ai073Alpha)).is_equal(255.0)
		assert_float(float(turret.Ai073LightFactor)).is_equal_approx(1.0, 0.001)
		assert_int(int(turret.Ai073ShotsFired)).is_equal(0)

		# Tick 61 alpha 250, tick 120 alpha 0/light 2/invulnerable.
		turret.AdvanceAi073ForTest(1)
		assert_float(float(turret.Ai073Ai1)).is_equal_approx(61.0, 0.001)
		assert_float(float(turret.Ai073Alpha)).is_equal(250.0)
		assert_float(float(turret.Ai073LightFactor)).is_equal_approx(61.0 / 60.0, 0.001)
		assert_bool(bool(turret.Ai073Invulnerable)).is_true()
		turret.AdvanceAi073ForTest(59)
		assert_float(float(turret.Ai073Ai1)).is_equal_approx(120.0, 0.001)
		assert_float(float(turret.Ai073Alpha)).is_equal(0.0)
		assert_float(float(turret.Ai073LightFactor)).is_equal_approx(2.0, 0.001)
		assert_bool(bool(turret.Ai073Invulnerable)).is_true()
		assert_bool(bool(turret.DamageImmune)).is_true()
		assert_int(int(turret.Ai073ShotsFired)).is_equal(0)

		# Tick 121 exits deploy: vulnerable, attack timer 1; 59 more ticks
		# (180 total) fire exactly one spread Projectile 435.
		turret.AdvanceAi073ForTest(1)
		assert_float(float(turret.Ai073Ai1)).is_equal_approx(121.0, 0.001)
		assert_bool(bool(turret.Ai073Invulnerable)).is_false()
		assert_bool(bool(turret.DamageImmune)).is_false()
		assert_float(float(turret.Ai073LightFactor)).is_equal_approx(1.0, 0.001)
		assert_float(float(turret.Ai073Ai0)).is_equal_approx(1.0, 0.001)
		assert_int(int(turret.Ai073ShotsFired)).is_equal(0)
		turret.AdvanceAi073ForTest(59)
		assert_float(float(turret.Ai073Ai0)).is_equal_approx(-120.0, 0.001)
		assert_int(int(turret.Ai073ShotsFired)).is_equal(1)
		assert_int(int(turret.AttackCount)).is_equal(1)
		assert_float(float(turret.Ai073LastShotDirXPx)).is_less(-0.5)
		assert_float(float(turret.Ai073LastShotDirYPx)).is_greater(-1.01)
		assert_float(float(turret.Ai073LastShotDirYPx)).is_less(1.01)
		var proj = _first_projectile()
		assert_object(proj).override_failure_message(
			"Turret ai0==60 should spawn Projectile 435").is_not_null()
		if proj != null:
			proj.set_physics_process(false)
			assert_str(str(proj.SpriteName)).is_equal("Projectile_435")
			assert_int(int(proj.SpriteFrames)).is_equal(2)
			assert_int(int(proj.Damage)).is_equal(35)
			assert_float(float(proj.Velocity.length())).is_equal_approx(14.0 * 0.03125 * 60.0, 0.02)
			assert_float(float(proj.Velocity.x)).is_less(0.0)
			assert_str(str(proj.HitBuffId)).is_equal("Electrified")
			proj.queue_free()
		await get_tree().process_frame

		# Just-hit reset: TakeDamage sets pending justHit; next tick 10->11
		# is then overridden to ai0=-30 and no shot fires.
		turret.SetAi073StateForTest(10.0, 121.0, 1, 0.0, false)
		turret.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		turret.AdvanceAi073ForTest(1)
		assert_float(float(turret.Ai073Ai0)).is_equal_approx(-30.0, 0.001)
		assert_int(int(turret.Ai073ShotsFired)).is_equal(1)
		await _clear_groups(["martian_enemy", "martian_projectile"])

	# Expert damage remap: shot damage 35*0.8=28 then hostile x2 = 56.
	world.SetWorldDifficulty("Expert")
	var expert = events.SpawnMartianEnemyForTest(387, turret_pos)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(int(expert.ShotDamage)).is_equal(56)
		expert.SetAi073StateForTest(59.0, 121.0, 1, 0.0, false)
		expert.AdvanceAi073ForTest(1)
		assert_int(int(expert.Ai073ShotsFired)).is_equal(1)
		var shot = _first_projectile()
		assert_object(shot).is_not_null()
		if shot != null:
			assert_int(int(shot.Damage)).is_equal(56)
			shot.queue_free()
		expert.queue_free()
	world.SetWorldDifficulty("Classic")
	await _clear_groups(["martian_enemy", "martian_projectile"])

	# Real runtime physics loop: deployed turret advances AI_073 ticks.
	var auto_turret = events.SpawnMartianEnemyForTest(387, turret_pos)
	assert_object(auto_turret).is_not_null()
	if auto_turret != null:
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(int(auto_turret.Ai073TicksProcessed)).is_greater(0)
		assert_bool(bool(auto_turret.DamageImmune)).is_true()
	await _clear_groups(["martian_enemy", "martian_projectile", "martian_enemy_dust"])
	await Helper.dispose_world(self, world)
