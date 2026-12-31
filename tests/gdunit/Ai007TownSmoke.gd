extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func test_ai007_town_core_walk_rest_night_teleport_and_player_block() -> void:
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
	var guide = _find_npc("Guide")
	assert_object(guide).override_failure_message("Missing Guide NPC").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	var guide_ai = guide.get_node_or_null("Ai")
	player.Health = 1000000
	player.HealthMax = 1000000
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	player.set_physics_process(false)

	# Build a flat stone arena above the surface so tile probes and walking are deterministic.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 7), Vector3i(cx + 12, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 7), Vector3i(cx + 12, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var stand_y := floor_y + 0.96

	# Guide active, AI_007 profile resolved, legacy AiController disabled, home tile found.
	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x - 3.0, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)
	assert_bool(bool(guide.IsAi007Active)).override_failure_message(
		"Guide should run AI_007 core").is_true()
	assert_bool(bool(guide.Ai007HasHomeFloor)).override_failure_message(
		"Guide home floor should resolve from terrain").is_true()
	var expected_home_local: Vector3 = terrain.to_local(guide.global_position)
	assert_int(int(guide.Ai007HomeFloorX)).is_equal(floori(expected_home_local.x))
	assert_int(int(guide.Ai007HomeFloorY)).is_equal(-fy - 1)
	assert_bool(guide_ai.is_physics_processing()).override_failure_message(
		"Legacy AiController must be disabled for AI_007 town NPC").is_false()

	# Day idle -> walk start, then real capsule movement along X on the flat floor.
	player.global_position = Vector3(base_x + 8.0, floor_y + 2.0, base_z + 8.0)
	guide.SetAi007StateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
	var ticks_before := int(guide.Ai007TicksProcessed)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007Ai0)).override_failure_message(
		"Idle town NPC with clear ground ahead should start walking").is_equal(1)
	assert_int(int(guide.Ai007WalkStarts)).is_greater_equal(1)
	assert_int(int(guide.Ai007TicksProcessed)).is_equal(ticks_before + 1)
	var x0: float = guide.global_position.x
	guide.AdvanceAi007ForTest(30)
	assert_bool(absf(guide.global_position.x - x0) > 0.02).override_failure_message(
		"Walking Guide should move along X").is_true()
	assert_bool(bool(guide.Ai007OnFloor)).override_failure_message(
		"Walking Guide should stay on arena floor").is_true()
	assert_bool(absf(guide.global_position.y - stand_y) < 0.25).override_failure_message(
		"Walking Guide should not fall through arena: y=%.2f stand=%.2f" % [guide.global_position.y, stand_y]).is_true()
	assert_bool(float(guide.Ai007VelocityXPx) != 0.0 or absf(float(guide.Ai007VelocityYPx)) < 1.0).is_true()
	assert_int(int(guide.Ai007TeleportHomeCount)).is_equal(0)

	# Night away from home with player far: teleport home once, then rest at home.
	world.DayCycleNode.SetMinutes(60.0)
	guide.global_position = Vector3(base_x + 2.5, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.SetAi007StateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007TeleportHomeCount)).override_failure_message(
		"Night town NPC outside its resting spot should teleport home").is_equal(1)
	var home_x := base_x - 3.0
	# Home resolves to tile center, so allow up to half a block of X rounding.
	assert_bool(absf(guide.global_position.x - home_x) < 0.4).override_failure_message(
		"Teleported Guide should be at home x=%.2f got %.2f" % [home_x, guide.global_position.x]).is_true()
	assert_bool(absf(guide.global_position.y - stand_y) < 0.2).override_failure_message(
		"Teleported Guide should stand on home floor").is_true()
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007Ai0)).is_equal(0)
	var home_pos: Vector3 = guide.global_position
	guide.AdvanceAi007ForTest(20)
	assert_bool(guide.global_position.distance_to(home_pos) < 0.4).override_failure_message(
		"Night resting Guide should remain at home").is_true()
	assert_int(int(guide.Ai007TeleportHomeCount)).is_equal(1)

	# Player standing near home blocks teleport-home until they leave.
	guide.global_position = Vector3(base_x + 2.5, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.SetAi007StateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
	player.global_position = home_pos + Vector3(1.0, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007TeleportHomeCount)).override_failure_message(
		"Player near home should block teleport").is_equal(1)
	assert_bool(guide.global_position.x > base_x + 1.5).is_true()
	player.global_position = Vector3(base_x + 8.0, floor_y + 2.0, base_z + 8.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007TeleportHomeCount)).override_failure_message(
		"Teleport should resume after player leaves home safe area").is_equal(2)

	# Daytime stays near home without teleport-home even when far away.
	world.DayCycleNode.SetMinutes(600.0)
	guide.global_position = Vector3(base_x + 2.5, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	var count_before_day := int(guide.Ai007TeleportHomeCount)
	guide.SetAi007StateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007TeleportHomeCount)).is_equal(count_before_day)

	guide.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
