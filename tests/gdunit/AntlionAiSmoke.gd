extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _projectiles_31() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_31":
			result.append(node)
	return result

func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_antlion_ai019_above_aim_sandball_and_below_rejection() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_31.png")).override_failure_message(
		"missing vanilla Projectile_31.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	world.SpawnManager.SpawnMinion("Antlion", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var antlion: Node = _find_enemy("Antlion")
	assert_object(antlion).override_failure_message("Failed to spawn Antlion").is_not_null()
	if antlion == null:
		await Helper.dispose_world(self, world)
		return
	antlion.set_physics_process(false)
	assert_bool(bool(antlion.IsAntlion)).is_true()
	assert_bool(bool(antlion.IsFlying)).is_false()
	assert_int(int(antlion.Health.MaxHealth)).is_equal(45)
	assert_int(int(antlion.Health.Defense)).is_equal(6)
	assert_int(int(antlion.ContactDamage)).is_equal(10)
	var sprite = antlion.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_69")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	# Player above-right: aim is inside cone, fires Projectile 31 instantly at ai0=0.
	player.global_position = arena + Vector3(1.0, 0.5, 0.0)
	antlion.ResetAi019StateForTest()
	antlion.AdvanceAi019ForTest(1)
	assert_bool(bool(antlion.AntlionAimInCone)).override_failure_message(
		"Target above Antlion should be inside firing cone").is_true()
	assert_int(int(antlion.AntlionShotsFired)).override_failure_message(
		"Antlion should fire sand ball when ai[0]==0").is_equal(1)
	assert_float(float(antlion.AntlionAi0)).is_equal_approx(200.0, 0.001)
	var balls: Array = _projectiles_31()
	assert_int(balls.size()).override_failure_message(
		"Expected one Projectile_31 sand ball, got %d" % balls.size()).is_equal(1)
	if balls.size() > 0:
		var ball: Node = balls[0]
		assert_int(int(ball.Damage)).is_equal(10)
		assert_int(int(ball.SpriteFrames)).is_equal(1)
		assert_float(ball.Velocity.length()).override_failure_message(
			"Sand ball speed should be 12 px/tick = 22.5 m/s").is_equal_approx(22.5, 0.05)
		assert_float(ball.Velocity.x).is_greater(0.0)
		assert_float(ball.Velocity.y).override_failure_message(
			"Sand ball aimed above must have upward Y velocity").is_greater(0.0)
		assert_float(float(ball.ArcGravity)).is_greater(0.0)
	# Next tick plays Item_5 and decrements cooldown to 199.
	antlion.AdvanceAi019ForTest(1)
	assert_int(int(antlion.AntlionSoundCount)).override_failure_message(
		"ai[0]==200 should play Item_5 once").is_equal(1)
	assert_float(float(antlion.AntlionAi0)).is_equal_approx(199.0, 0.001)
	assert_int(int(antlion.AntlionShotsFired)).is_equal(1)

	# Target below: not in cone, no shot even after many ticks.
	await _clear_projectiles()
	antlion.ResetAi019StateForTest()
	player.global_position = arena + Vector3(1.0, -3.0, 0.0)
	antlion.AdvanceAi019ForTest(50)
	assert_bool(bool(antlion.AntlionAimInCone)).is_false()
	assert_int(int(antlion.AntlionShotsFired)).is_equal(0)
	assert_int(_projectiles_31().size()).is_equal(0)

	# Runtime physics branch does not error in air gravity mode.
	var y0: float = antlion.global_position.y
	antlion.set_physics_process(true)
	for _i in range(4):
		await get_tree().physics_frame
	antlion.set_physics_process(false)
	assert_float(antlion.global_position.y).is_less(y0)

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
