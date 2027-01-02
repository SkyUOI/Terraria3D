extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_solar_sroller_ai039_walk_windup_roll_stats_and_runtime() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	var ground_pos: Vector3 = player.global_position
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.SpawnManager.MaxSpawns = 200

	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
	var sroller = world.SpawnManager.SpawnLunarEnemy("SolarSroller", arena, "SolarPillar")
	assert_object(sroller).override_failure_message("Failed to spawn SolarSroller").is_not_null()
	if sroller == null:
		await Helper.dispose_world(self, world)
		return
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(sroller.IsLunarAi039)).override_failure_message(
		"SolarSroller should use AI_039 runtime").is_true()
	assert_bool(bool(sroller.IsFlying)).is_false()
	assert_bool(float(sroller.LunarAi039Timer) > 0.0).override_failure_message(
		"LunarEnemy._PhysicsProcess should tick SolarSroller AI_039").is_true()
	assert_int(int(sroller.Health.MaxHealth)).is_equal(700)
	assert_int(int(sroller.Health.Defense)).is_equal(34)
	assert_int(int(sroller.ContactDamage)).is_equal(80)
	var sprite = sroller.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_417")
		assert_int(int(sprite.TotalFrames)).is_equal(15)

	sroller.set_physics_process(false)
	sroller.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	sroller.ResetLunarAi039StateForTest()
	sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
	sroller.AdvanceLunarAi039ForTest(1)
	assert_float(float(sroller.LunarAi039StateNumber)).is_equal(0.0)
	assert_float(float(sroller.LunarAi039Timer)).is_equal_approx(1.0, 0.01)
	assert_float(float(sroller.Health.KnockbackResistance)).override_failure_message(
		"SolarSroller state0 applies vanilla 0.3 knockback resist (0.7 inverted)").is_equal_approx(0.7, 0.001)
	var start_x: float = sroller.global_position.x
	var start_dist := absf(player.global_position.x - sroller.global_position.x)
	sroller.AdvanceLunarAi039ForTest(20)
	var walk_vel: Vector3 = sroller.LunarAi039VelocityPx
	assert_float(walk_vel.x).override_failure_message(
		"AI_039 SolarSroller walk should accelerate toward +X, got %.3f" % walk_vel.x).is_between(0.8, 1.05)
	assert_float(sroller.global_position.x).is_greater(start_x + 0.1)
	assert_bool(absf(player.global_position.x - sroller.global_position.x) < start_dist).is_true()
	assert_int(int(sroller.LunarAi039FacingSign)).is_equal(1)

	# Windup (state 1) timer 29 -> state 6 rolling with ai[2] 2..4.
	sroller.SetLunarAi039StateForTest(1.0, 29.0, 0.0)
	sroller.SetLunarAi039VelocityForTest(Vector3(2.0, 0.0, 0.0))
	sroller.AdvanceLunarAi039ForTest(1)
	assert_float(float(sroller.LunarAi039StateNumber)).is_equal(6.0)
	assert_float(float(sroller.LunarAi039Timer)).is_equal(0.0)
	assert_float(float(sroller.LunarAi039Spin)).is_between(2.0, 4.0)
	assert_float(float(sroller.LunarAi039VelocityPx.x)).is_equal_approx(1.0, 0.01)

	# First roll tick: Classic 1.8x contact damage (80*1.8=144), 2x defense (68).
	sroller.SetLunarAi039StateForTest(6.0, 0.0, 3.0)
	sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
	sroller.SetLunarAi039HeadingForTest(1.0, 0.0)
	sroller.AdvanceLunarAi039ForTest(1)
	assert_float(float(sroller.LunarAi039StateNumber)).is_equal(6.0)
	assert_float(float(sroller.LunarAi039Timer)).is_equal(1.0)
	assert_int(int(sroller.Health.Defense)).is_equal(68)
	assert_int(int(sroller.ContactDamage)).is_equal(144)
	assert_float(Vector3(sroller.LunarAi039VelocityPx).length()).is_greater(10.0)
	assert_float(float(sroller.LunarAi039RotationRadians)).is_equal_approx(PI / 10.0, 0.001)
	assert_float(float(sroller.Health.KnockbackResistance)).override_failure_message(
		"SolarSroller state6 sets vanilla knockBackResist 0").is_equal_approx(1.0, 0.001)
	var sroller_model = sroller.get_node_or_null("Enemy3dModel")
	assert_object(sroller_model).override_failure_message(
		"SolarSroller model missing for roll").is_not_null()
	if sroller_model != null:
		assert_float(sroller_model.rotation.z).is_equal_approx(-PI / 10.0, 0.001)

	# Expert roll uses 1.4x base damage (80*1.4=112), defense remains 68.
	world.SetWorldDifficulty("Expert")
	sroller.SetLunarAi039StateForTest(6.0, 0.0, 3.0)
	sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
	sroller.AdvanceLunarAi039ForTest(1)
	assert_int(int(sroller.ContactDamage)).is_equal(112)
	assert_int(int(sroller.Health.Defense)).is_equal(68)
	world.SetWorldDifficulty("Classic")

	# Returning to walk restores base stats; 1200-tick roll exits to state 5.
	sroller.SetLunarAi039StateForTest(0.0, 0.0, 0.0)
	sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
	sroller.AdvanceLunarAi039ForTest(1)
	assert_int(int(sroller.ContactDamage)).is_equal(80)
	assert_int(int(sroller.Health.Defense)).is_equal(34)
	assert_float(float(sroller.Health.KnockbackResistance)).is_equal_approx(0.7, 0.001)
	if sroller_model != null:
		assert_float(sroller_model.rotation.z).is_equal_approx(0.0, 0.001)
	sroller.SetLunarAi039StateForTest(6.0, 1199.0, 3.0)
	sroller.AdvanceLunarAi039ForTest(1)
	assert_float(float(sroller.LunarAi039StateNumber)).is_equal(5.0)
	assert_float(float(sroller.LunarAi039Timer)).is_equal(0.0)

	# Fresh Expert spawn still uses unscaled defDamage/defDefense and applies
	# Expert knockback scaling (0.3*0.9=0.27 -> inverted 0.73).
	world.SetWorldDifficulty("Expert")
	var expert_sroller = world.SpawnManager.SpawnLunarEnemy("SolarSroller",
		arena + Vector3(8.0, 0.0, 0.0), "SolarPillar")
	assert_object(expert_sroller).override_failure_message(
		"Failed to spawn Expert SolarSroller").is_not_null()
	if expert_sroller != null:
		expert_sroller.set_physics_process(false)
		expert_sroller.global_position = arena + Vector3(8.0, 0.0, 0.0)
		player.global_position = expert_sroller.global_position + Vector3(4.0, 0.0, 0.0)
		expert_sroller.ResetLunarAi039StateForTest()
		expert_sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
		expert_sroller.AdvanceLunarAi039ForTest(1)
		assert_int(int(expert_sroller.ContactDamage)).override_failure_message(
			"Expert SolarSroller state0 must use unscaled defDamage 80").is_equal(80)
		assert_int(int(expert_sroller.Health.Defense)).is_equal(34)
		assert_float(float(expert_sroller.Health.KnockbackResistance)).is_equal_approx(0.73, 0.001)
		expert_sroller.SetLunarAi039StateForTest(6.0, 0.0, 3.0)
		expert_sroller.SetLunarAi039VelocityForTest(Vector3.ZERO)
		expert_sroller.SetLunarAi039HeadingForTest(1.0, 0.0)
		expert_sroller.AdvanceLunarAi039ForTest(1)
		assert_int(int(expert_sroller.ContactDamage)).is_equal(112)
		assert_int(int(expert_sroller.Health.Defense)).is_equal(68)

	await Helper.dispose_world(self, world)
