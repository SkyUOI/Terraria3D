extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_solar_corite_418_ai074_runtime_approach_dash_state4_and_knockback() -> void:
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
	await _clear_enemies()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	# Open-air arena 30m above terrain so the LoS ray stays clear.
	var arena: Vector3 = player.global_position + Vector3(0.0, 30.0, 0.0)
	player.global_position = arena
	await get_tree().physics_frame
	await get_tree().physics_frame

	var corite = world.SpawnManager.SpawnLunarEnemy(
		"SolarCorite", arena + Vector3(0.0, 5.0, 0.0), "SolarPillar")
	assert_object(corite).override_failure_message(
		"Failed to spawn SolarCorite 418").is_not_null()
	if corite == null:
		await Helper.dispose_world(self, world)
		return

	assert_bool(bool(corite.IsLunarAi074)).is_true()
	assert_bool(bool(corite.IsFlying)).is_true()
	assert_int(int(corite.LunarAi074Ai0)).is_equal(0)
	assert_int(int(corite.Health.MaxHealth)).is_equal(600)
	assert_int(int(corite.Health.Defense)).is_equal(26)
	assert_int(int(corite.ContactDamage)).is_equal(70)
	assert_float(float(corite.Health.KnockbackResistance)).is_equal_approx(0.8, 0.001)
	var sprite = corite.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_418")
		assert_int(int(sprite.TotalFrames)).is_equal(8)

	# Real _PhysicsProcess: state0 sees player below in cone -> state1.
	var entered_scan := false
	for _i in range(12):
		await get_tree().physics_frame
		if int(corite.LunarAi074Ai0) == 1:
			entered_scan = true
			break
	assert_bool(entered_scan).override_failure_message(
		"SolarCorite should transition from state0 approach to state1 brake").is_true()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(corite.LunarAi074Ai0)).is_equal(1)
	assert_float(float(corite.Health.KnockbackResistance)).override_failure_message(
		"State1 knockBackResist=0 maps to repo resistance 1").is_equal_approx(1.0, 0.001)
	assert_float(Vector3(corite.LunarAi074VelocityPx).length()).is_greater(0.005)
	assert_int(int(corite.LunarAi074TicksProcessed)).is_greater_equal(3)

	# State1 20 ticks -> state2 dash at 9 px/tick, contact damage unchanged.
	var entered_dash := false
	for _i in range(60):
		await get_tree().physics_frame
		if int(corite.LunarAi074Ai0) == 2:
			entered_dash = true
			break
	assert_bool(entered_dash).override_failure_message(
		"SolarCorite should enter state2 dash after 20 brake ticks").is_true()
	assert_float(Vector3(corite.LunarAi074VelocityPx).length()).is_greater(8.0)
	assert_int(int(corite.ContactDamage)).is_equal(70)

	# Dash passes player then aborts at 30 ticks -> state4 recovery (45 ticks).
	var entered_recovery := false
	for _i in range(80):
		await get_tree().physics_frame
		if int(corite.LunarAi074Ai0) == 4:
			entered_recovery = true
			break
	assert_bool(entered_recovery).override_failure_message(
		"SolarCorite should abort state2 into state4 recovery").is_true()
	assert_float(float(corite.LunarAi074Ai1)).is_between(30.0, 45.0)
	assert_float(Vector3(corite.LunarAi074VelocityPx).length()).is_between(0.2, 6.0)
	assert_float(float(corite.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)

	var returned_patrol := false
	for _i in range(40):
		await get_tree().physics_frame
		if int(corite.LunarAi074Ai0) == 0:
			returned_patrol = true
			break
	assert_bool(returned_patrol).override_failure_message(
		"State4 45-tick recovery should return SolarCorite to state0").is_true()
	await get_tree().physics_frame
	assert_float(float(corite.Health.KnockbackResistance)).override_failure_message(
		"State0 Classic knockBackResist=.3 maps to resistance .7").is_equal_approx(0.7, 0.001)

	# Deterministic runtime checks through AdvanceLunarAi074ForTest.
	corite.set_physics_process(false)
	corite.ResetLunarAi074StateForTest()
	corite.global_position = arena
	player.global_position = arena + Vector3(0.0, 6.0, 0.0)
	corite.SetLunarAi074StateForTest(2, 29.0, 0.0, 0.0,
		Vector3(8.0, 0.0, 0.0), Vector3.RIGHT)
	var x_before: float = corite.global_position.x
	corite.AdvanceLunarAi074ForTest(1)
	assert_int(int(corite.LunarAi074Ai0)).is_equal(4)
	assert_float(float(corite.LunarAi074Ai1)).is_equal_approx(45.0, 0.001)
	assert_float(Vector3(corite.LunarAi074VelocityPx).x).is_equal_approx(4.0, 0.001)
	assert_float(corite.global_position.x - x_before).is_equal_approx(4.0 * 0.03125, 0.001)
	assert_float(float(corite.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)

	corite.AdvanceLunarAi074ForTest(15)
	assert_int(int(corite.LunarAi074Ai0)).is_equal(0)
	assert_float(float(corite.LunarAi074Ai1)).is_equal_approx(0.0, 0.001)
	assert_float(Vector3(corite.LunarAi074VelocityPx).x).is_equal_approx(
		4.0 * pow(0.95, 15.0), 0.001)

	# State1 19 -> dash aim reconstruction (0, -9, 0) and 9px movement.
	corite.ResetLunarAi074StateForTest()
	corite.global_position = arena
	player.global_position = arena + Vector3(0.0, -6.0, 0.0)
	corite.SetLunarAi074StateForTest(1, 19.0, 0.0, 8.0,
		Vector3.ZERO, Vector3.RIGHT)
	var y_before: float = corite.global_position.y
	corite.AdvanceLunarAi074ForTest(1)
	assert_int(int(corite.LunarAi074Ai0)).is_equal(2)
	assert_float(Vector3(corite.LunarAi074VelocityPx).y).is_equal_approx(-9.0, 0.001)
	assert_float(corite.global_position.y - y_before).is_equal_approx(
		-9.0 * 0.03125, 0.001)

	# OnDamage folds knockback into AI state using dynamic resistance .7.
	corite.ResetLunarAi074StateForTest()
	corite.global_position = arena
	player.global_position = arena + Vector3(0.0, 6.0, 0.0)
	corite.SetLunarAi074StateForTest(0, 0.0, 0.0, 0.0,
		Vector3.ZERO, Vector3.RIGHT)
	corite.AdvanceLunarAi074ForTest(1)
	assert_int(int(corite.LunarAi074Ai0)).is_equal(0)
	assert_float(float(corite.Health.KnockbackResistance)).is_equal_approx(0.7, 0.001)
	var vx_before_hit: float = Vector3(corite.LunarAi074VelocityPx).x
	corite.TakeDamage(50, Vector3.RIGHT, 10.0, 0)
	var vx_after_hit: float = Vector3(corite.LunarAi074VelocityPx).x
	assert_float(vx_after_hit - vx_before_hit).override_failure_message(
		"Knockback 10 * (1-.7) = 3 world/s should fold to +1.6 px/tick").is_equal_approx(
		1.6, 0.01)

	await _clear_enemies()
	await Helper.dispose_world(self, world)
