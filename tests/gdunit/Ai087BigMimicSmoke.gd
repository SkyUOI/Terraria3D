extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai087_biome_mimic_runtime_wake_jump_block_and_fade() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_combat()

	var start_pos: Vector3 = ground_pos + Vector3(3.0, 1.3, 0.0)
	world.SpawnManager.SpawnMinion("BigMimicCorruption", start_pos)
	await get_tree().process_frame
	var enemy = _find_enemy("BigMimicCorruption")
	assert_object(enemy).override_failure_message("Failed to spawn BigMimicCorruption").is_not_null()
	if enemy == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	enemy.global_position = start_pos
	enemy.velocity = Vector3.ZERO
	assert_bool(bool(enemy.IsFlying)).is_false()
	assert_bool(bool(enemy.IsAi087BigMimic)).is_true()
	assert_int(int(enemy.Health.MaxHealth)).is_equal(3500)
	assert_int(int(enemy.Health.Defense)).is_equal(34)
	assert_int(int(enemy.ContactDamage)).is_equal(90)
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_473")
		assert_int(int(sprite.TotalFrames)).is_equal(14)
	if ResourceLoader.exists("res://src/entities/enemies/models/BigMimicCorruption.scn"):
		assert_object(enemy.get_node_or_null("Enemy3dModel")).override_failure_message(
			"BigMimicCorruption should use its 3D model").is_not_null()

	# Dormant chest settles on floor and stays state 0 while player is far.
	player.global_position = ground_pos + Vector3(25.0, 0.0, 25.0)
	enemy.global_position = start_pos
	enemy.ResetAi087BigMimicForTest()
	enemy.AdvanceAi087BigMimicForTest(120)
	assert_float(float(enemy.Ai087Ai0)).override_failure_message(
		"Dormant Big Mimic should stay asleep after settling").is_equal(0.0)
	assert_bool(bool(enemy.Ai087OnFloor)).is_true()

	# Player inside 80 px wakes state 0 -> 1, then 36 ticks -> state 2.
	player.global_position = enemy.global_position + Vector3(1.2, -0.8, 0.0)
	enemy.SetAi087BigMimicStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, 1, Vector3.RIGHT, 0.0, true)
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_float(float(enemy.Ai087Ai0)).is_equal(1.0)
	enemy.AdvanceAi087BigMimicForTest(36)
	assert_float(float(enemy.Ai087Ai1)).is_equal(36.0)
	assert_float(float(enemy.Ai087Ai0)).is_equal(1.0)
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_float(float(enemy.Ai087Ai0)).is_equal(2.0)
	assert_float(float(enemy.Ai087Ai1)).is_equal(0.0)

	# Grounded state 2 jump moves upward and sets ai[3]/ai[2].
	enemy.SetAi087BigMimicStateForTest(2.0, 45.0, 0.0, 0.0, Vector3.ZERO, 1, Vector3.RIGHT, 0.0, true)
	var before_jump_y: float = enemy.global_position.y
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_float(float(enemy.Ai087Ai3)).is_equal(1.0)
	assert_float(float(enemy.Ai087Ai1)).is_equal(0.0)
	assert_float(float(enemy.Ai087Ai2)).is_equal(1.0)
	assert_float(float(enemy.Ai087VelocityPx.y)).is_greater(3.0)
	assert_float(enemy.global_position.y).is_greater(before_jump_y)

	# State 3 blocks damage; Expert enables the reflect flag too.
	enemy.SetAi087BigMimicStateForTest(3.0, 0.0, 0.0, 0.0, Vector3.ZERO, 1, Vector3.RIGHT, 0.0, true)
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_bool(bool(enemy.Ai087Invulnerable)).is_true()
	assert_bool(bool(enemy.DamageImmune)).is_true()
	assert_float(float(enemy.Ai087Ai1)).is_equal(1.0)
	world.SetWorldDifficulty("Expert")
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_bool(bool(enemy.Ai087ReflectsProjectiles)).is_true()
	world.SetWorldDifficulty("Classic")

	# State 5 within 200 px and out of solids returns to state 2.
	enemy.global_position = ground_pos + Vector3(2.0, 2.0, 0.0)
	player.global_position = enemy.global_position + Vector3(0.0, -0.5, 0.0)
	enemy.SetAi087BigMimicStateForTest(5.0, 0.0, 0.0, 0.0, Vector3.ZERO, 1, Vector3.RIGHT, 0.0, false)
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_float(float(enemy.Ai087Ai0)).is_equal(2.0)

	# Dead player enters state 7: fade, full life, 9999 defense, zero contact.
	player.Health = 0
	enemy.SetAi087BigMimicStateForTest(2.0, 0.0, 0.0, 0.0, Vector3.ZERO, 1, Vector3.RIGHT, 0.0, true)
	enemy.Health.CurrentHealth = 100
	enemy.AdvanceAi087BigMimicForTest(1)
	assert_float(float(enemy.Ai087Ai0)).is_equal(7.0)
	assert_int(int(enemy.ContactDamage)).is_equal(0)
	assert_int(int(enemy.Health.CurrentHealth)).is_equal(3500)
	assert_int(int(enemy.Health.Defense)).is_equal(9999)
	assert_bool(bool(enemy.Ai087NoTileCollide)).is_true()
	enemy.AdvanceAi087BigMimicForTest(10)
	assert_float(float(enemy.Ai087Alpha)).is_equal(77.0)
	player.Health = 1000000
	enemy.ResetAi087BigMimicForTest()
	assert_int(int(enemy.ContactDamage)).is_equal(90)
	assert_int(int(enemy.Health.Defense)).is_equal(34)
	assert_bool(bool(enemy.DamageImmune)).is_false()

	await _free_combat()
	await Helper.dispose_world(self, world)
