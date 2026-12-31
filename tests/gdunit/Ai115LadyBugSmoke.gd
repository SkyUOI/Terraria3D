extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai115_ladybug_goldladybug_stinkbug_steering_scale_and_auto_physics() -> void:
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

	var sky: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = sky
	await get_tree().physics_frame

	# LadyBug 604: NPC_604 8-frame sheet; first tick rolls scale .7...9 and
	# localAI[0] 60..180; noGravity handled by AI_115 itself.
	var ladybug = world.SpawnManager.SpawnAmbientCritterForTest(
		"LadyBug", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(ladybug).is_not_null()
	if ladybug != null:
		ladybug.set_physics_process(false)
		assert_bool(bool(ladybug.IsAi115ForTest)).is_true()
		assert_int(int(ladybug.Health.MaxHealth)).is_equal(5)
		var sprite = ladybug.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_604")
			assert_int(int(sprite.TotalFrames)).is_equal(8)
		ladybug.AdvanceAi115ForTest(1)
		assert_float(float(ladybug.Ai115Scale)).is_greater_equal(0.7)
		assert_float(float(ladybug.Ai115Scale)).is_less(0.9)
		assert_int(int(ladybug.Ai115LocalAi0)).is_between(60, 180)
		assert_int(int(ladybug.Ai115Mode)).is_between(0, 1)
		assert_int(int(ladybug.Ai115TicksProcessed)).is_equal(1)
		# Zero-wind mode0 flight at angle 0: target velocity (1,0), 10 ticks
		# of Lerp .0125 -> vx = 1 - .9875^10 = .1183.
		world.WorldEvents.SetWindForTest(0.0, 0.0)
		ladybug.SetAi115StateForTest(100, 0, 0.0, 0.8, 1, 0.0, 0.0, false)
		var x0: float = ladybug.global_position.x
		ladybug.AdvanceAi115ForTest(10)
		assert_float(float(ladybug.Ai115VelocityXPx)).is_equal_approx(0.1183, 0.008)
		assert_float(float(ladybug.Ai115VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_int(int(ladybug.Ai115LocalAi0)).is_equal(90)
		assert_int(int(ladybug.Ai115Direction)).is_equal(1)
		assert_float(ladybug.global_position.x).is_greater(x0 + 0.01)
		assert_bool(bool(ladybug.IsAi115ForTest)).is_true()
		ladybug.queue_free()
		await get_tree().process_frame

	# GoldLadyBug 605 and Stinkbug 669 use the same exact AI_115 state with
	# their own vanilla sheets and scale/timer rolls.
	for entry in [["GoldLadyBug", "NPC_605"], ["Stinkbug", "NPC_669"]]:
		var type_id := str(entry[0])
		var critter = world.SpawnManager.SpawnAmbientCritterForTest(
			type_id, sky + Vector3(0.0, 1.0, 0.0))
		assert_object(critter).override_failure_message("Could not spawn " + type_id).is_not_null()
		if critter != null:
			critter.set_physics_process(false)
			assert_bool(bool(critter.IsAi115ForTest)).override_failure_message(type_id).is_true()
			var sp = critter.get_node_or_null("Hd2dSprite")
			assert_object(sp).is_not_null()
			if sp != null:
				assert_str(str(sp.SpriteName)).override_failure_message(type_id).is_equal(str(entry[1]))
				assert_int(int(sp.TotalFrames)).override_failure_message(type_id).is_equal(8)
			critter.AdvanceAi115ForTest(1)
			assert_float(float(critter.Ai115Scale)).override_failure_message(type_id).is_greater_equal(0.7)
			assert_float(float(critter.Ai115Scale)).override_failure_message(type_id).is_less(0.9)
			assert_int(int(critter.Ai115LocalAi0)).is_between(60, 180)
			critter.SetAi115StateForTest(100, 0, 0.0, 1.0, 1, 0.0, 0.0, false)
			var sx0: float = critter.global_position.x
			critter.AdvanceAi115ForTest(5)
			assert_float(critter.global_position.x).is_greater(sx0 + 0.002)
			critter.queue_free()
			await get_tree().process_frame

	# Mode1 airborne branch: X *= .98, Y Lerps toward 2 by .005; direction
	# follows velocity.X sign (0 -> -1).
	var mode1 = world.SpawnManager.SpawnAmbientCritterForTest(
		"LadyBug", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(mode1).is_not_null()
	if mode1 != null:
		mode1.set_physics_process(false)
		mode1.SetAi115StateForTest(100, 1, 0.0, 0.8, 1, 0.0, 1.0, false)
		mode1.AdvanceAi115ForTest(1)
		assert_int(int(mode1.Ai115Mode)).is_equal(1)
		assert_float(float(mode1.Ai115VelocityXPx)).is_equal_approx(0.0, 0.0001)
		assert_float(float(mode1.Ai115VelocityYPx)).is_equal_approx(1.005, 0.0001)
		assert_int(int(mode1.Ai115Direction)).is_equal(-1)
		mode1.AdvanceAi115ForTest(5)
		assert_float(float(mode1.Ai115VelocityYPx)).is_greater(1.005)
		assert_float(float(mode1.Ai115VelocityYPx)).is_less(1.1)
		assert_int(int(mode1.Ai115Mode)).is_equal(1)
		mode1.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto-simulated LadyBug advances AI_115 and
	# moves along +X from deterministic mode0 state.
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	var auto_bug = world.SpawnManager.SpawnAmbientCritterForTest(
		"LadyBug", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(auto_bug).is_not_null()
	if auto_bug != null:
		auto_bug.SetAi115StateForTest(500, 0, 0.0, 1.0, 1, 0.0, 0.0, false)
		var auto_x0: float = auto_bug.global_position.x
		for _i in range(15):
			await get_tree().physics_frame
		assert_int(int(auto_bug.Ai115TicksProcessed)).is_greater(0)
		assert_float(float(auto_bug.Ai115VelocityXPx)).is_greater(0.0)
		assert_float(auto_bug.global_position.x).is_greater(auto_x0 + 0.005)
		assert_int(int(auto_bug.Ai115Mode)).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)
