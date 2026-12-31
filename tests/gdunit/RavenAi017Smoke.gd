extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_ai017_raven_stats_trigger_box_and_shared_flight() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("Raven", player.global_position + Vector3(6.0, 0.5, 0.0))
	world.SpawnManager.SpawnMinion("Vulture", player.global_position + Vector3(6.0, 0.5, 3.0))
	for _i in range(4):
		await get_tree().physics_frame
	var raven: Node = _find_enemy(world, "Raven")
	var vulture: Node = _find_enemy(world, "Vulture")
	assert_object(raven).is_not_null()
	assert_object(vulture).is_not_null()
	if raven == null or vulture == null:
		await Helper.dispose_world(self, world)
		return
	raven.set_physics_process(false)
	vulture.set_physics_process(false)
	# Move both birds high above terrain so MoveAndCollide does not bounce off trees.
	raven.global_position = Vector3(player.global_position.x, player.global_position.y + 30.0, 0.0)
	vulture.global_position = Vector3(player.global_position.x, player.global_position.y + 30.0, 3.0)

	assert_bool(bool(raven.IsVulture)).is_true()
	assert_int(int(raven.Health.MaxHealth)).is_equal(35)
	assert_int(int(raven.Health.Defense)).is_equal(2)
	assert_int(int(raven.ContactDamage)).is_equal(12)
	assert_float(float(raven.VultureTriggerHalfHeight)).is_equal_approx(134.0, 0.001)
	assert_float(float(vulture.VultureTriggerHalfHeight)).is_equal_approx(139.0, 0.001)
	var sprite = raven.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_301")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	# Vertical trigger box boundary: 136 px is outside Raven's 134 px box but
	# inside Vulture's 139 px box (both centers use +0.55/+0.8 offsets; placing
	# player +4.0 world Y yields deltaY=(4.0+0.25)/0.03125=136 px).
	player.global_position = raven.global_position + Vector3(2.0, 4.0, 0.0)
	raven.ResetVultureStateForTest()
	raven.AdvanceVultureForTest(1)
	assert_bool(bool(raven.VultureAirborne)).override_failure_message(
		"Raven must not take off at deltaY 136 px").is_false()
	player.global_position = vulture.global_position + Vector3(2.0, 4.0, 0.0)
	vulture.ResetVultureStateForTest()
	vulture.AdvanceVultureForTest(1)
	assert_bool(bool(vulture.VultureAirborne)).override_failure_message(
		"Vulture should take off at deltaY 136 px").is_true()
	assert_float(float(vulture.VultureVelocityPxPerTick.y)).is_equal_approx(6.0, 0.0001)

	# Raven triggers at deltaY 132 px (<= 134): +6 px/tick upward takeoff.
	player.global_position = raven.global_position + Vector3(2.0, 3.875, 0.0)
	raven.ResetVultureStateForTest()
	raven.AdvanceVultureForTest(1)
	assert_bool(bool(raven.VultureAirborne)).override_failure_message(
		"Raven should take off inside its 134 px trigger box").is_true()
	assert_float(float(raven.VultureVelocityPxPerTick.y)).is_equal_approx(6.0, 0.0001)

	# Shared airborne steering: far right target accelerates +X 0.1 and climbs 0.05.
	raven.ResetVultureStateForTest()
	raven.SetVultureAirborneForTest(true)
	player.global_position = raven.global_position + Vector3(12.0, -0.25, 0.0)
	raven.AdvanceVultureForTest(1)
	var velocity: Vector3 = raven.VultureVelocityPxPerTick
	assert_float(float(velocity.x)).is_equal_approx(0.1, 0.0001)
	assert_float(float(velocity.y)).is_equal_approx(0.05, 0.0001)
	assert_float(float(velocity.z)).is_equal_approx(0.0, 0.0001)
	raven.AdvanceVultureForTest(10)
	assert_float(float(raven.VultureVelocityPxPerTick.x)).is_greater(0.5)

	# Damage while grounded triggers takeoff even with player far away.
	player.global_position = raven.global_position + Vector3(25.0, -0.25, 0.0)
	raven.ResetVultureStateForTest()
	raven.OnDamage(1, Vector3(1.0, 0.0, 0.0), 0.0)
	raven.AdvanceVultureForTest(1)
	assert_bool(bool(raven.VultureAirborne)).is_true()
	assert_float(float(raven.VultureVelocityPxPerTick.y)).is_equal_approx(6.0, 0.0001)

	await Helper.dispose_world(self, world)
