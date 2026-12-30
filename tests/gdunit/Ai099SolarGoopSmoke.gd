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

func test_ai099_solar_goop_stats_arc_and_settle_expiry() -> void:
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
	world.SpawnManager.SpawnMinion("SolarGoop", arena)
	var goop: Node = _find_enemy("SolarGoop")
	assert_object(goop).override_failure_message("Failed to spawn SolarGoop").is_not_null()
	if goop == null:
		await Helper.dispose_world(self, world)
		return
	goop.set_physics_process(false)
	assert_bool(bool(goop.IsAi099SolarGoop)).is_true()
	assert_bool(bool(goop.IsFlying)).is_true()
	assert_int(int(goop.collision_mask)).override_failure_message(
		"SolarGoop noTileCollide=false must keep tile collision").is_not_equal(0)
	assert_int(int(goop.Health.MaxHealth)).is_equal(1)
	assert_int(int(goop.Health.Defense)).is_equal(0)
	assert_int(int(goop.ContactDamage)).is_equal(120)
	assert_float(float(goop.Health.KnockbackResistance)).is_equal_approx(0.0, 0.001)
	var sprite = goop.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_519")
		assert_int(int(sprite.TotalFrames)).is_equal(1)

	# Upward arc: 0.2 gravity per tick, runtime moves along velocity.
	goop.SetAi099StateForTest(0.0, 0.0, Vector3(2.0, 5.0, 0.0))
	var start: Vector3 = goop.global_position
	goop.AdvanceAi099ForTest(1)
	assert_float(float(goop.Ai099Ai0)).is_equal(0.0)
	assert_float(float(goop.Ai099VelocityPx.x)).is_equal_approx(2.0, 0.002)
	assert_float(float(goop.Ai099VelocityPx.y)).is_equal_approx(4.8, 0.002)
	assert_float(goop.global_position.x).is_greater(start.x)
	assert_float(goop.global_position.y).is_greater(start.y)
	assert_bool(bool(goop.Ai099Expired)).is_false()

	# Rest tick enters settle state without moving; 4 settle ticks wait, 5th queues free.
	goop.ResetAi099StateForTest()
	var rest_pos: Vector3 = goop.global_position
	goop.AdvanceAi099ForTest(1)
	assert_float(float(goop.Ai099Ai0)).override_failure_message(
		"Zero vertical velocity must enter ai[0]=1 settle state").is_equal(1.0)
	assert_float(float(goop.Ai099Ai1)).is_equal(0.0)
	assert_float(goop.global_position.distance_to(rest_pos)).is_less(0.0001)
	goop.AdvanceAi099ForTest(4)
	assert_float(float(goop.Ai099Ai1)).is_equal(4.0)
	assert_bool(bool(goop.Ai099Expired)).is_false()
	assert_bool(goop.is_queued_for_deletion()).is_false()
	goop.AdvanceAi099ForTest(1)
	assert_bool(bool(goop.Ai099Expired)).override_failure_message(
		"Fifth settle tick should expire SolarGoop").is_true()
	assert_bool(goop.is_queued_for_deletion()).is_true()

	await _free_enemies()
	await Helper.dispose_world(self, world)
