extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai016_ambient_fish_critters_use_vanilla_swim_and_puffer_puff() -> void:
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
	await _clear_groups(["ambient_critters", "enemy"])

	var spawner = world.SpawnManager
	assert_str(str(spawner.CritterCatchItemForTest("Pupfish"))).is_equal("Pupfish")
	assert_str(str(spawner.CritterCatchItemForTest("Pufferfish"))).is_equal("Pufferfish")
	assert_bool(bool(spawner.CritterCatchableForTest("Pupfish"))).is_true()
	assert_bool(bool(spawner.CritterCatchableForTest("Pufferfish"))).is_true()
	assert_bool(bool(spawner.CritterCatchableForTest("Dolphin"))).is_false()
	assert_str(str(spawner.CritterCatchItemForTest("Dolphin"))).is_equal("")

	var ground_player: Vector3 = player.global_position
	var floor_point: Vector3 = ground_player - Vector3.UP * float(player.FeetOffsetY)
	var floor_y: float = floor_point.y
	var water_center: Vector3 = ground_player + Vector3(0.0, 8.0, 0.0)
	world.FluidSystem.AddFluidBox("TestAi016Fish", 1, water_center,
		Vector3(12.0, 4.0, 12.0))
	await get_tree().physics_frame

	# All five ambient fish types initialize the AI_016 runtime, not generic wander.
	var types := ["Goldfish", "GoldGoldfish", "Pupfish", "Dolphin", "Pufferfish"]
	var nodes := {}
	for type_id in types:
		var critter = spawner.SpawnAmbientCritterForTest(
			str(type_id), water_center + Vector3(0.0, 0.0, float(types.find(type_id)) * 1.2))
		assert_object(critter).override_failure_message(
			"Failed to spawn ambient %s" % type_id).is_not_null()
		if critter == null:
			continue
		nodes[str(type_id)] = critter
		assert_bool(bool(critter.IsAi016Critter)).override_failure_message(
			"%s must use AmbientCritter AI_016" % type_id).is_true()
		assert_bool(bool(critter.IsAi007CritterForTest)).override_failure_message(
			"%s must not use generic/AI_007 wander" % type_id).is_false()
		var expected_kind := "NoChase"
		if str(type_id) == "Dolphin":
			expected_kind = "Dolphin"
		elif str(type_id) == "Pufferfish":
			expected_kind = "Pufferfish"
		assert_str(str(critter.Ai016KindName)).override_failure_message(
			"%s kind" % type_id).is_equal(expected_kind)
		var sprite = critter.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message("%s sprite" % type_id).is_not_null()
		if sprite != null:
			var sheet_id := 55
			var frames := 6
			if str(type_id) == "GoldGoldfish":
				sheet_id = 592
			elif str(type_id) == "Pupfish":
				sheet_id = 607
			elif str(type_id) == "Dolphin":
				sheet_id = 615
				frames = 5
			elif str(type_id) == "Pufferfish":
				sheet_id = 688
			assert_str(str(sprite.SpriteName)).is_equal("NPC_%d" % sheet_id)
			assert_int(int(sprite.TotalFrames)).is_equal(frames)

	var goldfish = nodes.get("Goldfish")
	var pupfish = nodes.get("Pupfish")
	var dolphin = nodes.get("Dolphin")
	var puffer = nodes.get("Pufferfish")
	assert_object(goldfish).is_not_null()
	assert_object(pupfish).is_not_null()
	assert_object(dolphin).is_not_null()
	assert_object(puffer).is_not_null()
	if goldfish == null or pupfish == null or dolphin == null or puffer == null:
		await Helper.dispose_world(self, world)
		return

	# Water moves the ambient fish through the shared AI_016 state machine.
	goldfish.SetAi016StateForTest(Vector3(1.0, 0.0, 0.0), 1, 0.0, 0.0, 0.0, 0.0)
	dolphin.SetAi016StateForTest(Vector3(1.0, 0.0, 0.0), 1, 0.0, 0.0, 0.0, 0.0)
	pupfish.SetAi016StateForTest(Vector3(1.0, 0.0, 0.0), -1, 0.0, 0.0, 0.0, 0.0)
	var g0: Vector3 = goldfish.global_position
	var p0: Vector3 = pupfish.global_position
	var d0: Vector3 = dolphin.global_position
	for _i in range(20):
		await get_tree().physics_frame
	assert_int(int(goldfish.Ai016TicksProcessed)).override_failure_message(
		"Ambient Goldfish AI_016 did not tick").is_greater(0)
	assert_int(int(dolphin.Ai016TicksProcessed)).is_greater(0)
	assert_int(int(pupfish.Ai016TicksProcessed)).is_greater(0)
	assert_float(goldfish.global_position.distance_to(g0)).override_failure_message(
		"Ambient Goldfish should swim in water").is_greater(0.05)
	assert_float(dolphin.global_position.distance_to(d0)).override_failure_message(
		"Ambient Dolphin should swim in water").is_greater(0.02)
	assert_float(pupfish.global_position.distance_to(p0)).override_failure_message(
		"Ambient Pupfish should swim in water").is_greater(0.05)
	assert_bool(goldfish.Ai016VelocityPx.length() > 0.05).is_true()

	# Pufferfish 688 hit puff: ai[2]=1, localAI[0]=180, velocity damped and wet lift.
	puffer.SetAi016StateForTest(Vector3(10.0, 0.0, 0.0), 1, 0.0, 0.0, 0.0, 0.0)
	puffer.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	assert_int(int(puffer.Health.CurrentHealth)).is_equal(4)
	await get_tree().physics_frame
	assert_float(float(puffer.Ai016Ai2)).override_failure_message(
		"Pufferfish hit should set ai[2]=1").is_equal(1.0)
	assert_float(float(puffer.Ai016LocalAi0)).override_failure_message(
		"Pufferfish hit should arm localAI[0]=180").is_between(175.0, 180.0)
	assert_float(float(puffer.Ai016VelocityPx.x)).is_less(10.0)
	assert_float(float(puffer.Ai016VelocityPx.length())).is_greater(0.1)

	# Dry Pufferfish puff still decays and does not fall through terrain.
	await _clear_groups(["ambient_critters"])
	var dry_puffer = spawner.SpawnAmbientCritterForTest(
		"Pufferfish", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(dry_puffer).is_not_null()
	if dry_puffer != null:
		dry_puffer.SetAi016StateForTest(Vector3.ZERO, 1, 0.0, 0.0, 0.0, 0.0)
		dry_puffer.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		for _i in range(6):
			await get_tree().physics_frame
		assert_int(int(dry_puffer.Ai016TicksProcessed)).is_greater(0)
		assert_float(float(dry_puffer.Ai016Ai2)).is_equal(1.0)
		assert_float(dry_puffer.global_position.y).override_failure_message(
			"Dry Pufferfish fell through terrain").is_greater(floor_y - 0.2)

	# Dry Goldfish flops instead of using generic wander; remains above floor.
	await _clear_groups(["ambient_critters"])
	var dry_goldfish = spawner.SpawnAmbientCritterForTest(
		"Goldfish", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(dry_goldfish).is_not_null()
	if dry_goldfish != null:
		for _i in range(12):
			await get_tree().physics_frame
		assert_bool(bool(dry_goldfish.IsAi016Critter)).is_true()
		assert_int(int(dry_goldfish.Ai016TicksProcessed)).is_greater(0)
		assert_float(dry_goldfish.global_position.y).override_failure_message(
			"Dry Goldfish fell through terrain").is_greater(floor_y - 0.2)

	await _clear_groups(["ambient_critters", "enemy"])
	await Helper.dispose_world(self, world)
