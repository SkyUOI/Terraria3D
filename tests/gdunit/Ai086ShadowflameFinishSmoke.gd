extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai086_shadowflame_intro_dust27_and_alpha_fade() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_enemies()

	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	world.SpawnManager.SpawnMinion("ShadowFlameApparition", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var shadow: Node = _find_enemy("ShadowFlameApparition")
	assert_object(shadow).override_failure_message(
		"ShadowFlameApparition failed to spawn").is_not_null()
	if shadow == null:
		await Helper.dispose_world(self, world)
		return
	shadow.set_physics_process(false)
	player.global_position = arena + Vector3(3.0, -0.8, 0.0)
	shadow.ResetAi086StateForTest()
	assert_float(float(shadow.Ai086Alpha)).is_equal(255.0)
	var quad = shadow.get_node_or_null("Hd2dSprite/Hd2dQuad")
	assert_object(quad).is_not_null()

	# Tick 1 always has first-burst 20 dust27 plus optional 1/5 rolls.
	shadow.AdvanceAi086ForTest(1)
	assert_float(float(shadow.Ai086Alpha)).is_equal(225.0)
	assert_int(int(shadow.Ai086Dust27SpawnedTotal)).override_failure_message(
		"First intro tick should burst 20 dust 27 minimum").is_greater_equal(20)
	assert_int(int(shadow.Ai086Dust27BurstTicks)).is_equal(1)
	if quad != null:
		assert_float(float(quad.transparency)).is_greater(0.5)

	# Ticks through 9 fade alpha to 0; dust 27 bursts continue each tick.
	shadow.AdvanceAi086ForTest(8)
	assert_float(float(shadow.Ai086Alpha)).is_equal(0.0)
	assert_int(int(shadow.Ai086Dust27BurstTicks)).override_failure_message(
		"Intro ticks should accumulate dust27 burst ticks").is_greater_equal(1)
	if quad != null:
		assert_float(float(quad.transparency)).is_equal_approx(0.0, 0.001)

	# Advance through entire intro to 120 ticks; last tick(s) taper attempts to 0
	# (total bursts can stop once deterministic/random attempts are zero).
	shadow.AdvanceAi086ForTest(120)
	assert_float(float(shadow.Ai086LocalAi0)).is_equal(120.0)
	assert_int(int(shadow.Ai086Dust228SpawnedTotal)).is_equal(0)

	await _free_enemies()
	await Helper.dispose_world(self, world)
