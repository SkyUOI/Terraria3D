extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai114_dragonflies_all_species_init_steering_avoidance_and_floor_scan() -> void:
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
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	var ground_player: Vector3 = player.global_position
	var floor_point: Vector3 = ground_player - Vector3.UP * float(player.FeetOffsetY)
	var sky: Vector3 = ground_player + Vector3(0.0, 20.0, 0.0)
	player.global_position = sky
	await get_tree().physics_frame

	# All seven dragonfly species spawn through the ambient catalog with
	# their own NPC_595..601 4-frame sheets and exact AI_114 runtime state.
	var species := [
		["BlackDragonfly", "NPC_595"], ["BlueDragonfly", "NPC_596"],
		["GreenDragonfly", "NPC_597"], ["OrangeDragonfly", "NPC_598"],
		["RedDragonfly", "NPC_599"], ["YellowDragonfly", "NPC_600"],
		["GoldDragonfly", "NPC_601"],
	]
	for entry in species:
		var type_id := str(entry[0])
		var bug = world.SpawnManager.SpawnAmbientCritterForTest(
			type_id, sky + Vector3(0.0, 1.0, 0.0))
		assert_object(bug).override_failure_message("Could not spawn " + type_id).is_not_null()
		if bug != null:
			bug.set_physics_process(false)
			assert_bool(bool(bug.IsAi114ForTest)).override_failure_message(type_id).is_true()
			assert_int(int(bug.Health.MaxHealth)).is_equal(5)
			var sp = bug.get_node_or_null("Hd2dSprite")
			assert_object(sp).is_not_null()
			if sp != null:
				assert_str(str(sp.SpriteName)).override_failure_message(type_id).is_equal(str(entry[1]))
				assert_int(int(sp.TotalFrames)).override_failure_message(type_id).is_equal(4)
			bug.queue_free()
			await get_tree().process_frame

	# Deterministic init: at sky+20m (outside player 150px avoidance) with
	# localAI1 high to skip perch rolling, first tick initializes home to
	# current pixel center, rolls circular+edge velocity and runs mode1.
	var far_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"BlackDragonfly", sky + Vector3(0.0, 20.0, 0.0))
	assert_object(far_bug).is_not_null()
	if far_bug != null:
		far_bug.set_physics_process(false)
		var px := 0.03125
		var p0: Vector3 = far_bug.global_position
		far_bug.SetAi114StateForTest(
			1.0, 0.0, 0.0, 0.0, 0, 15, 1, 0.0, 0.0, false)
		far_bug.AdvanceAi114ForTest(1)
		assert_int(int(far_bug.Ai114LocalAi0)).is_equal(1)
		assert_float(float(far_bug.Ai114Mode)).is_equal(1.0)
		assert_float(float(far_bug.Ai114HomeXPx)).is_equal_approx(p0.x / px, 0.5)
		assert_float(float(far_bug.Ai114HomeYPx)).is_equal_approx(-p0.y / px, 0.5)
		var init_vx: float = float(far_bug.Ai114VelocityXPx)
		var init_vy: float = float(far_bug.Ai114VelocityYPx)
		assert_bool(abs(init_vx) <= 4.01 and abs(init_vy) <= 2.41).is_true()
		assert_int(int(far_bug.Ai114LocalAi1)).is_equal(14)
		far_bug.queue_free()
		await get_tree().process_frame

	# Real AABB movement: mode1 with vx=1 vy=1 and timer 1->2 (4-tick
	# duration) moves +X and screen-down (-worldY) by 1px each.
	var mover = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldDragonfly", sky + Vector3(0.0, 20.0, 0.0))
	assert_object(mover).is_not_null()
	if mover != null:
		mover.set_physics_process(false)
		var m0: Vector3 = mover.global_position
		mover.SetAi114StateForTest(
			1.0, 1.0, m0.x / 0.03125, -m0.y / 0.03125,
			1, 15, 1, 1.0, 1.0, false)
		mover.AdvanceAi114ForTest(1)
		assert_float(float(mover.Ai114Timer)).is_equal(2.0)
		assert_float(float(mover.Ai114Mode)).is_equal(1.0)
		assert_float(mover.global_position.x).is_equal_approx(m0.x + 0.03125, 0.002)
		assert_float(mover.global_position.y).is_equal_approx(m0.y - 0.03125, 0.002)
		mover.queue_free()
		await get_tree().process_frame

	# Real avoidance: hostile DemonEyeOwl 1m right adds zero (-2,0), sets
	# timer ai1=-10, mode1, retargets home 10px to the left, speed cap ok.
	var shy = world.SpawnManager.SpawnAmbientCritterForTest(
		"RedDragonfly", sky + Vector3(0.0, 20.0, 0.0))
	assert_object(shy).is_not_null()
	if shy != null:
		shy.set_physics_process(false)
		world.SpawnManager.SpawnMinion("DemonEyeOwl",
			shy.global_position + Vector3(1.0, 0.0, 0.0))
		var enemy = _find_enemy("DemonEyeOwl")
		assert_object(enemy).override_failure_message(
			"Spawned DemonEyeOwl should exist for dragonfly avoidance").is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			var s0: Vector3 = enemy.global_position - Vector3(1.0, 0.0, 0.0)
			shy.global_position = s0
			var home_x0: float = s0.x / 0.03125
			shy.SetAi114StateForTest(
				1.0, 1.0, home_x0, -s0.y / 0.03125,
				1, 0, 1, 0.0, 0.0, false)
			shy.AdvanceAi114ForTest(1)
			assert_int(int(shy.Ai114LastAvoidCount)).is_equal(1)
			assert_float(float(shy.Ai114VelocityXPx)).is_equal_approx(-2.0, 0.001)
			assert_float(float(shy.Ai114Timer)).is_equal(-10.0)
			assert_float(float(shy.Ai114Mode)).is_equal(1.0)
			assert_float(float(shy.Ai114HomeXPx)).is_equal_approx(home_x0 - 20.0, 0.5)
			assert_int(int(shy.Ai114LocalAi1)).is_equal(15)
			enemy.queue_free()
		shy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# Real vertical 3-tile solid/liquid scan near surface: a downward-moving
	# dragonfly sees the floor within three tiles and lifts/damps velocity so
	# it never penetrates the real terrain.
	var floor_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"GreenDragonfly", floor_point + Vector3(2.0, 1.5, 0.0))
	assert_object(floor_bug).is_not_null()
	if floor_bug != null:
		floor_bug.set_physics_process(false)
		var fb: Vector3 = floor_bug.global_position
		floor_bug.SetAi114StateForTest(
			1.0, -190.0, fb.x / 0.03125 + 150.0, -fb.y / 0.03125,
			1, 15, 1, 0.0, 2.0, false)
		floor_bug.AdvanceAi114ForTest(90)
		assert_float(floor_bug.global_position.y).override_failure_message(
			"Dragonfly penetrated terrain y=%.2f floor=%.2f" % [
				floor_bug.global_position.y, floor_point.y]).is_greater(floor_point.y - 0.15)
		floor_bug.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto-smoothed dragonfly advances AI_114
	# ticks and moves +X in open sky from deterministic mode0 state.
	var auto_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"YellowDragonfly", sky + Vector3(0.0, 20.0, 0.0))
	assert_object(auto_bug).is_not_null()
	if auto_bug != null:
		var a0: Vector3 = auto_bug.global_position
		auto_bug.SetAi114StateForTest(
			0.0, 0.0, a0.x / 0.03125, -a0.y / 0.03125,
			1, 500, 1, 1.0, 0.0, false)
		for _i in range(10):
			await get_tree().physics_frame
		assert_int(int(auto_bug.Ai114TicksProcessed)).is_greater(0)
		assert_float(float(auto_bug.Ai114VelocityXPx)).is_greater(0.5)
		assert_float(auto_bug.global_position.x).is_greater(a0.x + 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)
