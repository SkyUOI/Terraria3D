extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-VULTURE-AI017-FLIGHT (NPC 61):
# grounded trigger box / damaged takeoff with +6 px/tick upward impulse, airborne
# horizontal/vertical acceleration, and custom Enemy._PhysicsProcess wiring.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_vulture_grounded_takeoff_and_flight() -> void:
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
	world.SpawnManager.SpawnMinion("Vulture", player.global_position + Vector3(6.0, 0.5, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var vulture: Node = _find_enemy(world, "Vulture")
	assert_object(vulture).is_not_null()
	if vulture == null:
		await Helper.dispose_world(self, world)
		return
	vulture.set_physics_process(false)
	assert_bool(bool(vulture.IsVulture)).is_true()
	assert_int(int(vulture.Health.MaxHealth)).is_equal(40)
	assert_int(int(vulture.Health.Defense)).is_equal(4)
	assert_int(int(vulture.ContactDamage)).is_equal(15)

	# Far away, grounded: stays grounded under gravity (no takeoff).
	player.global_position = vulture.global_position + Vector3(25.0, -0.25, 0.0)
	vulture.ResetVultureStateForTest()
	vulture.AdvanceVultureForTest(1)
	assert_bool(bool(vulture.VultureAirborne)).is_false()
	assert_float(float(vulture.VultureVelocityPxPerTick.y)).is_less_equal(0.0001)

	# Player enters the 100 px-expanded box: takeoff with +6 px/tick upward (Godot +Y).
	player.global_position = vulture.global_position + Vector3(2.0, -0.25, 0.0)
	vulture.ResetVultureStateForTest()
	vulture.AdvanceVultureForTest(1)
	assert_bool(bool(vulture.VultureAirborne)).override_failure_message(
		"Nearby player should trigger vulture takeoff").is_true()
	assert_float(float(vulture.VultureVelocityPxPerTick.y)).override_failure_message(
		"Takeoff impulse should be +6 px/tick upward").is_equal_approx(6.0, 0.0001)

	# Airborne horizontal/vertical flight: far right target accelerates +X 0.1, climbs 0.05.
	vulture.ResetVultureStateForTest()
	vulture.SetVultureAirborneForTest(true)
	player.global_position = vulture.global_position + Vector3(12.0, -0.25, 0.0)
	vulture.AdvanceVultureForTest(1)
	var velocity: Vector3 = vulture.VultureVelocityPxPerTick
	assert_float(float(velocity.x)).is_equal_approx(0.1, 0.0001)
	assert_float(float(velocity.y)).is_equal_approx(0.05, 0.0001)
	assert_float(float(velocity.z)).is_equal_approx(0.0, 0.0001)
	vulture.AdvanceVultureForTest(10)
	assert_float(float(vulture.VultureVelocityPxPerTick.x)).is_greater(0.5)

	# Damage while grounded triggers takeoff even when the player is far away.
	player.global_position = vulture.global_position + Vector3(25.0, -0.25, 0.0)
	vulture.ResetVultureStateForTest()
	vulture.OnDamage(1, Vector3(1.0, 0.0, 0.0), 0.0)
	vulture.AdvanceVultureForTest(1)
	assert_bool(bool(vulture.VultureAirborne)).override_failure_message(
		"Damage should wake/take off a grounded vulture").is_true()
	assert_float(float(vulture.VultureVelocityPxPerTick.y)).is_equal_approx(6.0, 0.0001)

	await Helper.dispose_world(self, world)
