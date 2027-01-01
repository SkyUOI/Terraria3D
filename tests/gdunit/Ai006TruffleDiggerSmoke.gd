extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.95

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _freeze(enemy: Node) -> void:
	if enemy == null or not is_instance_valid(enemy):
		return
	enemy.set_physics_process(false)
	var ai_node = enemy.get_node_or_null("Ai")
	if ai_node != null:
		ai_node.set_physics_process(false)
		ai_node.set_process(false)

func _place_on_floor(enemy: Node, x: float, z: float, floor_y: float) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO

func test_ai006_truffle_digger_flee_steering_and_ai104_dd2_attacker_deactivate() -> void:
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
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 24.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 8), Vector3i(cx + 12, fy, cz + 8), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 8), Vector3i(cx + 12, fy + 7, cz + 8), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	player.global_position = Vector3(base_x + 2.0, floor_y + 1.2, base_z)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

	# TruffleWormDigger 375: vanilla stats/sprite and AI_006 runtime.
	world.SpawnManager.SpawnMinion("TruffleWormDigger",
		Vector3(base_x, floor_y + 2.0, base_z))
	var digger: Node = _find_enemy("TruffleWormDigger")
	assert_object(digger).override_failure_message("Failed to spawn TruffleWormDigger").is_not_null()
	if digger == null:
		await Helper.dispose_world(self, world)
		return
	_freeze(digger)
	assert_bool(bool(digger.IsAi006TruffleDigger)).is_true()
	assert_int(int(digger.Health.MaxHealth)).is_equal(5)
	assert_int(int(digger.Health.Defense)).is_equal(0)
	assert_int(int(digger.ContactDamage)).is_equal(0)
	assert_bool(bool(digger.IsFlying)).is_true()
	var dig_sprite = digger.get_node_or_null("Hd2dSprite")
	assert_object(dig_sprite).is_not_null()
	if dig_sprite != null:
		assert_str(str(dig_sprite.SpriteName)).is_equal("NPC_375")
		assert_int(int(dig_sprite.TotalFrames)).is_equal(4)

	# Open air + nearby player (flag3 false): vanilla gravity .11 and air
	# acceleration .165 on the first tick.
	digger.global_position = Vector3(base_x, floor_y + 2.0, base_z)
	digger.SetAi006DiggerStateForTest(0.0, 0.0)
	var pos_before: Vector3 = digger.global_position
	digger.AdvanceAi006DiggerForTest(1)
	assert_int(int(digger.Ai006DiggerTicksProcessed)).is_equal(1)
	assert_float(float(digger.Ai006DiggerVelocityYPx)).override_failure_message(
		"Open-air digger gravity should be 0.11").is_equal_approx(0.11, 0.01)
	assert_float(float(digger.Ai006DiggerVelocityXPx)).override_failure_message(
		"Open-air digger air acceleration should be 0.165").is_equal_approx(0.165, 0.01)
	assert_float(digger.global_position.distance_to(pos_before)).is_greater(0.0)

	# Inside solid voxel (flag3 true): 16px snapped inverted flee vector drives
	# steering with .15/.165 acceleration toward speed 6.
	digger.global_position = Vector3(base_x + 0.02, floor_y + 0.05, base_z)
	digger.SetAi006DiggerStateForTest(0.0, 0.0)
	digger.AdvanceAi006DiggerForTest(1)
	var speed: float = sqrt(
		float(digger.Ai006DiggerVelocityXPx) * float(digger.Ai006DiggerVelocityXPx) +
		float(digger.Ai006DiggerVelocityYPx) * float(digger.Ai006DiggerVelocityYPx))
	assert_float(speed).override_failure_message(
		"Buried digger should steer away from player").is_greater(0.05)
	assert_int(int(digger.Ai006DiggerTicksProcessed)).is_equal(2)
	# Flee direction moves away from nearby player (delta snaps to 16px grid).
	var before_adv: Vector3 = digger.global_position
	digger.AdvanceAi006DiggerForTest(10)
	assert_float(digger.global_position.distance_to(before_adv)).is_greater(0.02)

	# Far player (>1000 px) forces flag3 even outside solid voxels.
	player.global_position = Vector3(base_x + 40.0, floor_y + 1.2, base_z)
	digger.global_position = Vector3(base_x, floor_y + 2.0, base_z)
	digger.SetAi006DiggerStateForTest(0.0, 0.0)
	digger.AdvanceAi006DiggerForTest(1)
	assert_float(absf(float(digger.Ai006DiggerVelocityXPx)) +
		absf(float(digger.Ai006DiggerVelocityYPx))).override_failure_message(
		"Digger with player >1000px should enter flag3 steering").is_greater(0.05)

	# DD2AttackerTest 547: stats/sprite survive while frozen; AI_104 sets
	# active=false on its first AI tick and despawns without death.
	player.global_position = Vector3(base_x, floor_y + 1.2, base_z + 5.0)
	world.SpawnManager.SpawnMinion("DD2AttackerTest",
		Vector3(base_x - 3.0, floor_y + 1.2, base_z))
	var attacker: Node = _find_enemy("DD2AttackerTest")
	assert_object(attacker).override_failure_message("Failed to spawn DD2AttackerTest").is_not_null()
	if attacker != null:
		_freeze(attacker)
		_place_on_floor(attacker, base_x - 3.0, base_z, floor_y)
		assert_bool(bool(attacker.IsAi104Active)).is_true()
		assert_int(int(attacker.Health.MaxHealth)).is_equal(10)
		assert_int(int(attacker.Health.Defense)).is_equal(10)
		assert_int(int(attacker.ContactDamage)).is_equal(0)
		assert_bool(bool(attacker.IsFlying)).is_true()
		var atk_sprite = attacker.get_node_or_null("Hd2dSprite")
		assert_object(atk_sprite).is_not_null()
		if atk_sprite != null:
			assert_str(str(atk_sprite.SpriteName)).is_equal("NPC_547")
			assert_int(int(atk_sprite.TotalFrames)).is_equal(1)
		attacker.AdvanceAi104ForTest()
		assert_bool(bool(attacker.IsAi104Active)).is_false()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(is_instance_valid(attacker) and not attacker.is_queued_for_deletion()).override_failure_message(
			"DD2AttackerTest should despawn on AI_104 first tick").is_false()

	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
