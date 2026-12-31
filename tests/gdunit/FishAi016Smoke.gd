extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_fish_ai016_stats_swim_chase_caps_bounce_and_dry_flop() -> void:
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
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	var rows := [
		["Piranha", 30, 2, 25, true, "NPC_58", 6],
		["Shark", 300, 2, 40, true, "NPC_65", 4],
		["AnglerFish", 90, 22, 80, true, "NPC_102", 6],
		["Arapaima", 200, 30, 75, true, "NPC_157", 6],
		["BloodFeeder", 150, 20, 50, true, "NPC_241", 6],
		["CorruptGoldfish", 100, 6, 30, false, "NPC_57", 6],
		["CrimsonGoldfish", 110, 7, 31, false, "NPC_465", 6],
	]
	var nodes := {}
	for row in rows:
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(0.0, 0.0, rows.find(row) * 2.0))
		var enemy: Node = _find_enemy(str(row[0]))
		if enemy != null:
			enemy.set_physics_process(false)
		nodes[str(row[0])] = enemy
	await get_tree().process_frame
	await get_tree().process_frame
	for row in rows:
		var id: String = str(row[0])
		var enemy: Node = nodes[id] if is_instance_valid(nodes[id]) else _find_enemy(id)
		assert_object(enemy).override_failure_message("Failed to spawn " + id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsFishAi016)).is_true()
		assert_bool(bool(enemy.IsFlying)).override_failure_message(id + " IsFlying").is_equal(bool(row[4]))
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(id + " HP").is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row[5]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(row[6]))
		nodes[id] = enemy

	var piranha: Node = nodes.get("Piranha")
	var shark: Node = nodes.get("Shark")
	var arapaima: Node = nodes.get("Arapaima")
	if piranha == null or shark == null or arapaima == null:
		await Helper.dispose_world(self, world)
		return

	# Target 128 px along +X at same center height; wet chase accelerates 0.1 toward target.
	player.global_position = piranha.global_position + Vector3(4.0, -0.8, 0.0)
	piranha.ResetFish016StateForTest(Vector3.ZERO)
	piranha.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(piranha.Fish016VelocityPx.x).override_failure_message(
		"Piranha wet chase should accelerate +0.1 toward player").is_equal_approx(0.1, 0.005)
	assert_float(piranha.Fish016VelocityPx.y).is_equal_approx(-0.1, 0.005)

	# Shark chase caps horizontal speed at 5 px/tick.
	player.global_position = shark.global_position + Vector3(4.0, -0.8, 0.0)
	shark.ResetFish016StateForTest(Vector3(10.0, 0.0, 0.0))
	shark.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(shark.Fish016VelocityPx.x).override_failure_message(
		"Shark horizontal cap should be 5 px/tick").is_equal_approx(5.0, 0.005)
	assert_float(shark.Fish016VelocityPx.y).is_equal_approx(-0.15, 0.005)

	# Arapaima chase caps >8 to 7 horizontally.
	player.global_position = arapaima.global_position + Vector3(4.0, -0.8, 0.0)
	arapaima.ResetFish016StateForTest(Vector3(10.0, 0.0, 0.0))
	arapaima.AdvanceFish016ForTest(1, true, true, true, false, false)
	assert_float(arapaima.Fish016VelocityPx.x).override_failure_message(
		"Arapaima >8 speed should clamp to 7 px/tick").is_equal_approx(7.0, 0.01)
	assert_float(arapaima.Fish016VelocityPx.y).is_equal_approx(-0.2, 0.005)

	# Can't chase (player not wet): horizontal collision reverses velocity and
	# direction, then swim accel adds -0.1 and 0.95 damp -> -1.995.
	player.global_position = piranha.global_position + Vector3(4.0, -0.8, 0.0)
	piranha.ResetFish016StateForTest(Vector3(2.0, 0.0, 0.0))
	piranha.AdvanceFish016ForTest(1, true, false, true, true, false)
	assert_float(piranha.Fish016VelocityPx.x).override_failure_message(
		"Wet wall bounce should reverse velocity/direction then add -0.1 and 0.95 damp").is_equal_approx(-1.995, 0.01)
	assert_float(piranha.Fish016Ai0).is_equal(1.0)

	# Dry land: from rest the fish flops up 2..5 then gravity -0.3 -> 1.7..4.7.
	player.global_position = arena + Vector3(20.0, 0.0, 0.0)
	piranha.ResetFish016StateForTest(Vector3.ZERO)
	piranha.AdvanceFish016ForTest(1, false, false, false, false, false)
	var dry_v: Vector3 = piranha.Fish016VelocityPx
	assert_float(dry_v.y).override_failure_message(
		"Dry flop upward velocity should be 1.7..4.7 px/tick, got %f" % dry_v.y).is_between(1.65, 4.75)
	assert_float(absf(dry_v.x)).is_less_equal(2.0)
	var y_before_gravity: float = dry_v.y
	piranha.AdvanceFish016ForTest(1, false, false, false, false, false)
	assert_float(piranha.Fish016VelocityPx.y).is_equal_approx(y_before_gravity - 0.3, 0.001)

	# Real runtime physics branch: dry falling fish moves downward via AI_016 gravity.
	piranha.global_position = arena
	piranha.ResetFish016StateForTest(Vector3(0.0, -5.0, 0.0))
	var y0: float = piranha.global_position.y
	piranha.set_physics_process(true)
	for _i in range(5):
		await get_tree().physics_frame
	piranha.set_physics_process(false)
	assert_float(piranha.global_position.y).override_failure_message(
		"Dry AI_016 runtime fish should fall under gravity").is_less(y0 - 0.2)

	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
