extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _wait_drone_detonation(drone: Node, player: Node) -> Dictionary:
	var seen := {}
	var detonation_damage := 0
	var detonation_ticks := 0
	var dust_at_detonation := 0
	var freed := false
	var health_before := int(player.Health)
	for _i in range(240):
		await get_tree().physics_frame
		if not is_instance_valid(drone) or drone.is_queued_for_deletion():
			freed = true
			break
		var ai0 := int(drone.MartianDroneAi0)
		seen[ai0] = true
		if ai0 == 3:
			detonation_damage = int(drone.MartianDroneLastDetonationDamage)
			detonation_ticks = maxi(detonation_ticks, int(drone.MartianDroneDetonationTicks))
			dust_at_detonation = maxi(dust_at_detonation, int(drone.DustBurstsSpawned))
		if bool(drone.MartianDroneExploded):
			freed = not is_instance_valid(drone) or drone.is_queued_for_deletion()
			break
	return {
		"seen": seen,
		"damage": detonation_damage,
		"ticks": detonation_ticks,
		"dust": dust_at_detonation,
		"freed": freed,
		"player_damaged": int(player.Health) < health_before,
	}

func test_martian_drone_388_ai074_approach_dash_detonate() -> void:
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
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop):
			drop.queue_free()
	await get_tree().process_frame
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	var events = world.WorldEvents
	events.StartMartianMadness()
	events.set_process(false)
	var base: Vector3 = player.global_position

	var drone = events.SpawnMartianEnemyForTest(388, base + Vector3(0.0, 3.5, 0.0))
	assert_object(drone).override_failure_message("Failed to spawn Martian Drone 388").is_not_null()
	if drone != null:
		assert_bool(bool(drone.IsAi074MartianDrone)).is_true()
		assert_int(int(drone.MartianDroneAi0)).is_equal(0)
		var result: Dictionary = await _wait_drone_detonation(drone, player)
		var seen: Dictionary = result["seen"]
		assert_bool(seen.has(1)).override_failure_message(
			"AI_074 should enter brake state 1").is_true()
		assert_bool(seen.has(2)).override_failure_message(
			"AI_074 should enter dash state 2").is_true()
		assert_bool(seen.has(3)).override_failure_message(
			"AI_074 should enter detonation state 3").is_true()
		assert_int(int(result["damage"])).is_equal(80)
		assert_int(int(result["ticks"])).is_greater_equal(1)
		assert_int(int(result["dust"])).is_greater_equal(1)
		assert_bool(bool(result["player_damaged"])).override_failure_message(
			"Drone state 3 explosion should damage overlapping player").is_true()
		assert_bool(bool(result["freed"])).override_failure_message(
			"Drone should self-destruct after 3 detonation ticks").is_true()

	# Expert difficulty: GetAttackDamage_ScaledByDifficulty(80) = 160.
	world.SetWorldDifficulty("Expert")
	player.Health = 1000000
	player.HealthMax = 1000000
	var expert = events.SpawnMartianEnemyForTest(388, base + Vector3(0.0, 3.5, 0.0))
	assert_object(expert).override_failure_message(
		"Failed to spawn Expert Martian Drone 388").is_not_null()
	if expert != null:
		var expert_result: Dictionary = await _wait_drone_detonation(expert, player)
		assert_int(int(expert_result["damage"])).is_equal(160)
		assert_bool(bool(expert_result["freed"])).is_true()

	await Helper.dispose_world(self, world)
