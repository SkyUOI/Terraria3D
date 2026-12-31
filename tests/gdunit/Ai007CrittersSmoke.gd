extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(critter: Node) -> float:
	var collider = critter.get_node_or_null("HitCollider")
	if collider != null and collider.shape is BoxShape3D:
		return collider.shape.size.y * 0.5
	return 0.25

func test_ai007_ground_critters_walk_climb_convert_and_transform_runtime() -> void:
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

	# Flat stone arena above the surface so terrain probes and stepping are deterministic.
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

	var types := [
		"Bunny", "Squirrel", "Mouse", "Penguin", "Frog", "Scorpion",
		"Duck", "Seagull", "Grebe", "Turtle", "SeaTurtle",
		"GoldfishWalker", "GoldGoldfishWalker",
	]
	for type_id in types:
		var spawn_pos := Vector3(base_x - 2.0, floor_y + 1.0, base_z)
		var critter = world.SpawnManager.SpawnAmbientCritterForTest(type_id, spawn_pos)
		assert_object(critter).override_failure_message(
			"Could not spawn " + type_id).is_not_null()
		if critter == null:
			continue
		critter.set_physics_process(false)
		assert_bool(bool(critter.IsAi007CritterForTest)).override_failure_message(
			type_id + " should run AI_007 ground critter runtime").is_true()
		assert_bool(bool(critter.IsAi068ForTest)).is_false()
		assert_int(int(critter.Health.MaxHealth)).is_equal(5)
		var half := _half_height(critter)
		critter.global_position = Vector3(base_x - 2.0, floor_y + half + 0.02, base_z)
		critter.velocity = Vector3.ZERO
		critter.ResetAi007CritterForTest(1)
		critter.SetAi007CritterStateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
		assert_bool(bool(critter.Ai007CritterHasHome)).override_failure_message(
			type_id + " home floor should resolve").is_true()
		var ticks0 := int(critter.Ai007CritterTicksProcessed)
		critter.AdvanceAi007CritterForTest(1)
		assert_int(int(critter.Ai007CritterAi0)).override_failure_message(
			type_id + " should start walking from idle").is_equal(1)
		assert_int(int(critter.Ai007CritterTicksProcessed)).is_equal(ticks0 + 1)
		var x0: float = critter.global_position.x
		critter.AdvanceAi007CritterForTest(30)
		assert_bool(absf(critter.global_position.x - x0) > 0.015).override_failure_message(
			type_id + " should move along X, dx=%.4f" % (critter.global_position.x - x0)).is_true()
		assert_bool(bool(critter.Ai007CritterOnFloor)).override_failure_message(
			type_id + " should stay on arena floor").is_true()
		assert_bool(absf(critter.global_position.y - (floor_y + half + 0.02)) < 0.25).override_failure_message(
			type_id + " should not fall through floor").is_true()
		critter.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame

	# One-tile step: place a single stone block in front of a walking Bunny and
	# verify the runtime StepUp lifts it over the block without falling.
	var stepper = world.SpawnManager.SpawnAmbientCritterForTest(
		"Bunny", Vector3(base_x, floor_y + 1.0, base_z))
	assert_object(stepper).is_not_null()
	if stepper != null:
		stepper.set_physics_process(false)
		# Wall block one cell above arena floor at local cx+2, fy+1.
		tool = terrain.get_voxel_tool()
		tool.set_voxel(Vector3i(cx + 2, fy + 1, cz), stone)
		for _f in range(4):
			await get_tree().physics_frame
		var half := _half_height(stepper)
		stepper.global_position = Vector3(base_x + 0.35, floor_y + half + 0.02, base_z)
		stepper.velocity = Vector3.ZERO
		stepper.ResetAi007CritterForTest(1)
		stepper.SetAi007CritterStateForTest(1.0, 500.0, 0.0, 0.0, 1, 1.0, 0.0)
		var y0: float = stepper.global_position.y
		stepper.AdvanceAi007CritterForTest(90)
		assert_bool(stepper.global_position.y > y0 + 0.25).override_failure_message(
			"Bunny should StepUp onto the one-tile block, y %.2f -> %.2f" % [y0, stepper.global_position.y]).is_true()
		stepper.queue_free()
		await get_tree().process_frame
		tool = terrain.get_voxel_tool()
		tool.set_voxel(Vector3i(cx + 2, fy + 1, cz), 0)
		for _f in range(4):
			await get_tree().physics_frame

	# Ground Duck AI_007 <-> AI_068 flight form switching keeps exactly one runtime active.
	var duck = world.SpawnManager.SpawnAmbientCritterForTest(
		"Duck", Vector3(base_x, floor_y + 1.0, base_z))
	assert_object(duck).is_not_null()
	if duck != null:
		duck.set_physics_process(false)
		assert_bool(bool(duck.IsAi007CritterForTest)).is_true()
		assert_bool(bool(duck.TryTransformForWaterOrFall(true, false))).is_true()
		assert_str(str(duck.TypeId)).is_equal("Duck2")
		assert_bool(bool(duck.IsAi068ForTest)).is_true()
		assert_bool(bool(duck.IsAi007CritterForTest)).is_false()
		assert_bool(bool(duck.TryTransformForWaterOrFall(false, false))).is_true()
		assert_str(str(duck.TypeId)).is_equal("Duck")
		assert_bool(bool(duck.IsAi068ForTest)).is_false()
		assert_bool(bool(duck.IsAi007CritterForTest)).is_true()
		duck.queue_free()
		await get_tree().process_frame

	# Fish walker remains AI_007 when dry and has no false weather transform.
	var walker = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldfishWalker", Vector3(base_x, floor_y + 1.0, base_z))
	assert_object(walker).is_not_null()
	if walker != null:
		walker.set_physics_process(false)
		assert_bool(bool(walker.IsAi007CritterForTest)).is_true()
		assert_bool(bool(walker.TryTransformForWeatherAndWater())).is_false()
		walker.queue_free()
		await get_tree().process_frame

	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
