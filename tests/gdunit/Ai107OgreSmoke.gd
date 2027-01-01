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

func test_ai107_ogre_runtime_fade_attack_projectile_and_fixed_plane() -> void:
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
	await _clear_groups(["boss", "boss_projectile", "dd2_projectile", "dd2_enemy_dust", "dropped_item"])

	var spawn_pos: Vector3 = player.global_position + Vector3(3.0, 0.5, 0.0)
	var ogre = world.SpawnManager.SpawnBossAt("Ogre", spawn_pos)
	assert_object(ogre).override_failure_message("Ogre 576 should spawn").is_not_null()
	if ogre == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	assert_bool(bool(ogre.IsAi107Ogre)).is_true()
	assert_int(int(ogre.Ai107OgreAi1)).is_greater_equal(0)
	var start_alpha: float = float(ogre.Ai107OgreAlpha)
	assert_bool(start_alpha > 0.0).is_true()
	for _i in range(45):
		await get_tree().physics_frame
	assert_int(int(ogre.Ai107OgreTicksProcessed)).override_failure_message(
		"Ogre AI_107 fixed 60 Hz runtime should process ticks").is_greater_equal(30)
	# Fixed-Z mapping keeps spawn plane Z.
	assert_float(absf(ogre.global_position.z - spawn_pos.z)).is_less(0.001)
	# AI_107 Ogre attacks naturally within the first few seconds.
	var deadline: int = Engine.get_physics_frames() + 420
	while Engine.get_physics_frames() < deadline and int(ogre.Ai107OgreProjectilesFired) < 1:
		await get_tree().physics_frame
	assert_int(int(ogre.Ai107OgreProjectilesFired)).override_failure_message(
		"Ogre should fire Projectile 683 ground pound or 676 rock spit").is_greater_equal(1)
	assert_int(int(ogre.Dd2BossAttacks)).is_greater_equal(1)
	var last_attack: String = str(ogre.LastDd2BossAttack)
	assert_bool(last_attack == "OgreGroundPound" or last_attack == "OgreRockSpit").override_failure_message(
		"Unexpected Ogre attack name: " + last_attack).is_true()
	var last_id: int = int(ogre.Ai107OgreLastProjectileId)
	assert_bool(last_id == 683 or last_id == 676).override_failure_message(
		"Unexpected Ogre projectile id: %d" % last_id).is_true()
	var expected_damage: int = 60 if last_id == 683 else 40
	assert_int(int(ogre.Ai107OgreLastProjectileDamage)).is_equal(expected_damage)
	var sprite := "Projectile_683" if last_id == 683 else "Projectile_676"
	var found := false
	for proj in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(proj) and str(proj.SpriteName) == sprite:
			found = true
			assert_int(int(proj.Damage)).is_equal(expected_damage)
	assert_bool(found).override_failure_message(
		"Expected spawned DD2 projectile sprite " + sprite).is_true()
	assert_float(absf(ogre.global_position.z - spawn_pos.z)).is_less(0.001)
	assert_bool(is_finite(float(ogre.Ai107OgreVelocityXPx)) and
		is_finite(float(ogre.Ai107OgreVelocityYPx))).is_true()
	# Hurt plays dd2_ogre_hurt through existing OnDamage path.
	ogre.TakeDamage(5, Vector3.ZERO, 0.0, 0)
	assert_int(int(ogre.Dd2BossHurtSoundCount)).is_greater_equal(1)
	assert_bool(bool(ogre.Health != null and ogre.Health.MaxHealth == 5000)).is_true()
	await _clear_groups(["boss", "boss_projectile", "dd2_projectile", "dd2_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
