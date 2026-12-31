extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_dd2() -> void:
	for group in ["dd2_enemy", "dd2_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai111_lightning_bug_fade_sound_and_projectile_682_fire() -> void:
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
	await _clear_dd2()

	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 8.0, 0.0)
	var bug = world.WorldEvents.SpawnDd2EnemyForTest(578, spawn_pos)
	assert_object(bug).override_failure_message(
		"Etherian Lightning Bug 578 should spawn").is_not_null()
	if bug == null:
		await Helper.dispose_world(self, world)
		return
	bug.set_physics_process(false)
	await get_tree().process_frame
	assert_int(int(bug.NpcId)).is_equal(578)
	assert_int(int(bug.Health.MaxHealth)).is_equal(500)
	assert_int(int(bug.Health.Defense)).is_equal(36)
	assert_int(int(bug.ContactDamage)).is_equal(80)
	assert_bool(bool(bug.IsFlying)).is_true()
	assert_bool(bool(bug.IsAi111LightningBug)).is_true()
	assert_int(int(bug.DustBurstsSpawned)).is_equal(0)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(0)
	var sprite = bug.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_578")
		assert_int(int(sprite.TotalFrames)).is_equal(4)
	assert_object(bug.get_node_or_null("Enemy3dModel")).is_not_null()

	# Spawn fade: localAI[1] increments 0..60, alpha 255-5/tick, and the portal
	# spawn sound fires exactly at localAI[1]==30 (tick 31).
	var fade_pos: Vector3 = player.global_position + Vector3(0.0, 12.0, 0.0)
	bug.PlaceAi111ForTest(fade_pos, 1, 0.0, 0.0, true, true)
	bug.AdvanceAi111ForTest(1)
	assert_float(float(bug.Ai111LocalAi1)).is_equal_approx(1.0, 0.001)
	assert_int(int(bug.Ai111Alpha)).is_equal(250)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(0)
	bug.AdvanceAi111ForTest(29)
	assert_float(float(bug.Ai111LocalAi1)).is_equal_approx(30.0, 0.001)
	assert_int(int(bug.Ai111Alpha)).is_equal(105)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(0)
	bug.AdvanceAi111ForTest(1)
	assert_float(float(bug.Ai111LocalAi1)).is_equal_approx(31.0, 0.001)
	assert_int(int(bug.Ai111Alpha)).is_equal(100)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(1)
	bug.AdvanceAi111ForTest(29)
	assert_float(float(bug.Ai111LocalAi1)).is_equal_approx(60.0, 0.001)
	assert_int(int(bug.Ai111Alpha)).is_equal(0)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(1)
	bug.AdvanceAi111ForTest(1)
	assert_float(float(bug.Ai111LocalAi1)).is_equal_approx(60.0, 0.001)
	assert_int(int(bug.Ai111SpawnSoundCount)).is_equal(1)

	# Place 2.0m above and 1.5m right of the player center: aim center is
	# 20px left/10px down, so target vector4=(negative X, +54 Y) satisfies
	# Y>=50, CanHit=true, dist<200 and fires Projectile 682 on the 5th tick.
	var fire_pos: Vector3 = player.global_position + Vector3(0.0, 0.85, 0.0) + \
		Vector3(1.5, 2.0, 0.0)
	bug.PlaceAi111ForTest(fire_pos, 1, 0.0, 0.0, true, false)
	bug.AdvanceAi111ForTest(4)
	assert_int(int(bug.Ai111FireCount)).is_equal(0)
	assert_float(float(bug.Ai111LocalAi0)).is_equal_approx(4.0, 0.001)
	bug.AdvanceAi111ForTest(1)
	assert_int(int(bug.Ai111FireCount)).is_equal(1)
	assert_float(float(bug.Ai111LocalAi0)).is_equal_approx(-30.0, 0.001)
	assert_int(int(bug.Ai111Direction)).is_equal(-1)
	assert_int(int(bug.Ai111SpriteDirection)).is_equal(-1)
	assert_int(int(bug.Ai111ZapSoundCount)).is_equal(1)
	assert_int(int(bug.ProjectilesFired)).is_equal(1)
	assert_int(int(bug.LastProjectileDamage)).is_equal(50)
	assert_str(str(bug.LastAttackName)).is_equal("LightningZap")
	assert_float(float(bug.Ai111LastShotVelocityXPx)).is_less(0.0)
	assert_float(float(bug.Ai111LastShotVelocityYPx)).is_greater(0.0)
	var proj = null
	for node in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(node) and str(node.get("SpriteName")) == "Projectile_682":
			proj = node
			break
	assert_object(proj).override_failure_message(
		"Lightning Bug zap should spawn Projectile 682").is_not_null()
	if proj != null:
		assert_int(int(proj.get("Damage"))).is_equal(50)
		assert_float(float(proj.get("LifeSeconds"))).is_equal_approx(0.5, 0.001)
		assert_str(str(proj.get("HitBuffId"))).is_equal("WitheredWeapon")
		assert_bool(bool(proj.get("DisableTerrainCollision"))).is_false()
		var vel: Vector3 = proj.get("Velocity")
		assert_float(vel.length()).is_greater(5.0)
		assert_float(vel.length()).is_less(40.0)

	# Next tick in cooldown increments localAI[0] -30 -> -29 and cannot fire.
	bug.AdvanceAi111ForTest(1)
	assert_float(float(bug.Ai111LocalAi0)).is_equal_approx(-29.0, 0.001)
	assert_int(int(bug.Ai111FireCount)).is_equal(1)

	await _clear_dd2()
	await Helper.dispose_world(self, world)
