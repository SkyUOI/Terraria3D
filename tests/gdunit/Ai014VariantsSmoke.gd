extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_ai014_flying_snake_and_queen_slime_purple_minion_variants() -> void:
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
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	world.SpawnManager.SpawnMinion("FlyingSnake", arena)
	world.SpawnManager.SpawnMinion("QueenSlimeMinionPurple", arena + Vector3(0.0, 0.0, 3.0))
	await get_tree().process_frame
	var snake = _find_enemy(world, "FlyingSnake")
	var queen = _find_enemy(world, "QueenSlimeMinionPurple")
	assert_object(snake).is_not_null()
	assert_object(queen).is_not_null()
	if snake == null or queen == null:
		await Helper.dispose_world(self, world)
		return
	snake.set_physics_process(false)
	queen.set_physics_process(false)

	assert_bool(bool(snake.IsDemon)).is_true()
	assert_bool(bool(snake.Ai014IsFlyingSnake)).is_true()
	assert_bool(bool(snake.Ai014IsQueenSlimeMinion)).is_false()
	assert_bool(bool(snake.Ai014UsesWater)).is_false()
	assert_int(int(snake.DemonVolleyKind)).is_equal(0)
	assert_int(int(snake.Health.MaxHealth)).is_equal(260)
	assert_int(int(snake.Health.Defense)).is_equal(28)
	assert_int(int(snake.ContactDamage)).is_equal(85)
	assert_bool(bool(snake.IsFlying)).is_true()

	assert_bool(bool(queen.IsDemon)).is_true()
	assert_bool(bool(queen.Ai014IsQueenSlimeMinion)).is_true()
	assert_bool(bool(queen.Ai014IsFlyingSnake)).is_false()
	assert_bool(bool(queen.Ai014UsesWater)).is_false()
	assert_int(int(queen.DemonVolleyKind)).is_equal(0)
	assert_int(int(queen.Health.MaxHealth)).is_equal(120)
	assert_int(int(queen.Health.Defense)).is_equal(30)
	assert_int(int(queen.ContactDamage)).is_equal(50)

	# Flying Snake toward right/up: one tick adds 0.2 horizontal and 0.1 upward.
	snake.global_position = arena + Vector3(0.0, 0.0, 0.0)
	player.global_position = snake.global_position + Vector3(4.0, 0.8, 0.0)
	snake.ResetDemonStateForTest()
	snake.SetDemonStateForTest(0, Vector3.ZERO)
	snake.AdvanceDemonForTest(1)
	assert_float(float(snake.DemonVelocityPxPerTick.x)).is_equal_approx(0.2, 0.001)
	assert_float(float(snake.DemonVelocityPxPerTick.y)).is_equal_approx(0.1, 0.001)

	# Driving 120 ticks near the player emits no projectiles for either variant.
	snake.SetDemonStateForTest(0, Vector3(3.95, 2.45, 0.0))
	snake.AdvanceDemonForTest(1)
	assert_float(float(snake.DemonVelocityPxPerTick.x)).is_equal_approx(4.0, 0.001)
	assert_float(float(snake.DemonVelocityPxPerTick.y)).is_equal_approx(2.5, 0.001)
	snake.ResetDemonStateForTest()
	for _i in range(120):
		snake.AdvanceDemonForTest(1)
		player.global_position = snake.global_position + Vector3(4.0, 1.0, 0.0)
	assert_int(get_tree().get_nodes_in_group("boss_projectile").size()).is_equal(0)

	# Queen Slime Purple minion: 0.35/0.3 acceleration, caps 6/5, no volley.
	queen.global_position = arena + Vector3(0.0, 0.0, 3.0)
	player.global_position = queen.global_position + Vector3(4.0, 2.0, 0.0)
	queen.ResetDemonStateForTest()
	queen.SetDemonStateForTest(0, Vector3.ZERO)
	queen.AdvanceDemonForTest(1)
	assert_float(float(queen.DemonVelocityPxPerTick.x)).is_equal_approx(0.35, 0.001)
	assert_float(float(queen.DemonVelocityPxPerTick.y)).is_equal_approx(0.3, 0.001)
	queen.SetDemonStateForTest(0, Vector3(5.95, 4.95, 0.0))
	queen.AdvanceDemonForTest(1)
	assert_float(float(queen.DemonVelocityPxPerTick.x)).is_equal_approx(6.0, 0.001)
	assert_float(float(queen.DemonVelocityPxPerTick.y)).is_equal_approx(5.0, 0.001)
	queen.ResetDemonStateForTest()
	for _i in range(120):
		queen.AdvanceDemonForTest(1)
		player.global_position = queen.global_position + Vector3(4.0, 2.0, 0.0)
	assert_int(get_tree().get_nodes_in_group("boss_projectile").size()).is_equal(0)

	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
