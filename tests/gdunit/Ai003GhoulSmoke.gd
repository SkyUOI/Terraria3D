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

func test_desert_ghoul_family_ai003_lunge_and_runtime_chase() -> void:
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
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	var rows := [
		["DesertGhoul", 180, 26, 50],
		["DesertGhoulCorruption", 250, 30, 60],
		["DesertGhoulCrimson", 220, 32, 64],
		["DesertGhoulHallow", 300, 32, 54],
	]
	var status: Array = []
	var spawn_x := -4.5
	for row in rows:
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(spawn_x, 0.0, 0.0))
		var enemy: Node = _find_enemy(str(row[0]))
		if enemy != null:
			enemy.set_physics_process(false)
		await get_tree().process_frame
		status.append(enemy)
		spawn_x += 3.0
	await get_tree().process_frame
	await get_tree().process_frame
	for i in range(rows.size()):
		var row: Array = rows[i]
		var enemy: Node = status[i] if is_instance_valid(status[i]) else _find_enemy(str(row[0]))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy == null:
			continue
		status[i] = enemy
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsAi003Ghoul)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_false()
		assert_int(int(enemy.Health.MaxHealth)).is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
	if status.size() < 4 or status[0] == null:
		await Helper.dispose_world(self, world)
		return
	var ghoul: Node = status[0]

	# 64 px horizontal, same center height, speed 1.2 -> lunge x2 and +4 up hop.
	player.global_position = ghoul.global_position + Vector3(2.0, -0.8, 0.0)
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3(1.2, 0.0, 0.0))
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	var v: Vector3 = ghoul.Ai003GhoulVelocityPx
	assert_float(v.y).override_failure_message(
		"Desert Ghoul within 100x50 px moving >=1 should hop +4 px/tick").is_equal_approx(4.0, 0.01)
	assert_float(v.x).override_failure_message(
		"Desert Ghoul lunge should double speed (1.27 -> 2.54)").is_equal_approx(2.54, 0.03)

	# Vertical 64 px outside the 50 px window: no lunge hop.
	player.global_position = ghoul.global_position + Vector3(2.0, 1.2, 0.0)
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3(1.2, 0.0, 0.0))
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	var v_high: Vector3 = ghoul.Ai003GhoulVelocityPx
	assert_float(v_high.y).override_failure_message(
		"Desert Ghoul outside 50 px vertical window must not lunge").is_equal_approx(0.0, 0.01)

	# Real physics runtime branch: ghoul chases horizontally toward nearby player.
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	player.global_position = ghoul.global_position + Vector3(4.0, 0.0, 0.0)
	var x0: float = ghoul.global_position.x
	ghoul.set_physics_process(true)
	for _i in range(15):
		await get_tree().physics_frame
	ghoul.set_physics_process(false)
	assert_float(ghoul.global_position.x).override_failure_message(
		"Desert Ghoul runtime AI_003 physics should accelerate/chase toward player X").is_greater(x0 + 0.02)

	await _free_enemies()
	await Helper.dispose_world(self, world)
