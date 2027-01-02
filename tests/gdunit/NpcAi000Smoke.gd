extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_ai000_unconscious_and_bound_town_rules() -> void:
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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	# 1) BartenderUnconscious dry: x0.93 damp, 0.1 stop, no wet lift.
	var bart_pos: Vector3 = player.global_position + Vector3(3.0, 0.0, 0.0)
	var bart: Node = world.SpawnManager.SpawnNpcAtPosition("BartenderUnconscious", bart_pos)
	assert_object(bart).override_failure_message("Failed to spawn BartenderUnconscious").is_not_null()
	if bart == null:
		await Helper.dispose_world(self, world)
		return
	bart.set_physics_process(false)
	bart.global_position = bart_pos
	assert_bool(bool(bart.IsAi000Active)).is_true()
	assert_bool(bool(bart.IsAi007Active)).is_false()
	bart.SetAi000VelocityPxForTest(1.0, 0.0)
	bart.AdvanceAi000ForTest(1)
	assert_float(float(bart.Ai000VelocityXPx)).override_failure_message(
		"Dry unconscious bartender should damp x by 0.93").is_equal_approx(0.93, 0.0001)
	assert_bool(bool(bart.Ai000WetLiftApplied)).is_false()
	bart.SetAi000VelocityPxForTest(0.05, 0.0)
	bart.AdvanceAi000ForTest(1)
	assert_float(float(bart.Ai000VelocityXPx)).is_equal_approx(0.0, 0.0001)

	# 2) Wet 579: velocity.Y=-0.4 screen, forced solid damp x0.99, 0.01 stop.
	world.FluidSystem.AddFluidBox("Ai000TestWater", 1,
		bart.global_position + Vector3(0.0, 0.5, 0.0), Vector3(6.0, 6.0, 6.0))
	bart.SetAi000VelocityPxForTest(1.0, 0.0)
	bart.AdvanceAi000ForTest(1)
	assert_bool(bool(bart.Ai000WetLiftApplied)).override_failure_message(
		"579 wet should set water lift").is_true()
	assert_int(int(bart.Ai000WetTicks)).is_equal(1)
	assert_float(float(bart.Ai000VelocityXPx)).is_equal_approx(0.99, 0.0001)
	assert_float(float(bart.Ai000VelocityYScreenPx)).is_equal_approx(-0.4, 0.0001)
	assert_float(bart.velocity.y).is_greater(0.0)
	bart.SetAi000VelocityPxForTest(0.005, 0.0)
	bart.AdvanceAi000ForTest(1)
	assert_float(float(bart.Ai000VelocityXPx)).override_failure_message(
		"579 forced solid flag should clamp |vx|<0.01 to 0").is_equal_approx(0.0, 0.0001)

	# 2b) Talking to the unconscious Tavernkeep transforms 579 -> 550 via AI_000.
	bart.Talking = true
	bart.AdvanceAi000ForTest(1)
	assert_str(str(bart.TypeId)).override_failure_message(
		"Talking to BartenderUnconscious should wake Tavernkeep 550").is_equal("Tavernkeep")
	assert_bool(bool(bart.IsAi000Active)).is_false()
	assert_bool(bool(world.BartenderRescued)).is_true()
	bart.Talking = false

	# 3) SleepingAngler 376 high in air: no solid scan -> drift +-0.01.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	var sky_pos: Vector3 = player.global_position + Vector3(0.0, 40.0, 0.0)
	var angler: Node = world.SpawnManager.SpawnNpcAtPosition("SleepingAngler", sky_pos)
	assert_object(angler).override_failure_message("Failed to spawn SleepingAngler").is_not_null()
	if angler != null:
		angler.set_physics_process(false)
		angler.global_position = sky_pos
		assert_bool(bool(angler.IsAi000Active)).is_true()
		world.FluidSystem.AddFluidBox("Ai000TestSkyWater", 1,
			sky_pos + Vector3(0.0, 0.5, 0.0), Vector3(8.0, 8.0, 8.0))
		var local_ang: Vector3 = terrain.to_local(sky_pos)
		var drift_dir: int = -1 if local_ang.x > 0.0 else 1
		angler.SetAi000VelocityPxForTest(0.0, 0.0)
		angler.AdvanceAi000ForTest(1)
		assert_bool(bool(angler.Ai000WetLiftApplied)).is_true()
		assert_int(int(angler.Ai000SolidScanHits)).is_equal(0)
		assert_float(float(angler.Ai000VelocityXPx)).override_failure_message(
			"376 clear water should drift +dir*0.01").is_equal_approx(0.01 * drift_dir, 0.0001)

		# Put a solid block 3 tiles away on the center row in drift direction:
		# scan hits -> x damp 0.99 (starting 0.5) and no drift.
		var cell_x := floori(local_ang.x)
		var cell_y := floori(local_ang.y)
		var cell_z := floori(local_ang.z)
		var block_cell := Vector3i(cell_x + drift_dir * 3, cell_y, cell_z)
		tool.set_voxel(block_cell, stone)
		await get_tree().process_frame
		angler.SetAi000VelocityPxForTest(0.5, 0.0)
		angler.AdvanceAi000ForTest(1)
		assert_int(int(angler.Ai000SolidScanHits)).override_failure_message(
			"376 wet scan should detect solid within 12 tiles").is_equal(1)
		assert_float(float(angler.Ai000VelocityXPx)).is_equal_approx(0.495, 0.0001)
		tool.set_voxel(block_cell, 0)
		await get_tree().process_frame
		angler.queue_free()

	# 4) Bound NPC facing + dry damp + talk transform.
	var bound_pos: Vector3 = player.global_position + Vector3(-3.0, 0.0, 0.0)
	var bound: Node = world.SpawnManager.SpawnNpcAtPosition("BoundGoblin", bound_pos)
	assert_object(bound).override_failure_message("Failed to spawn BoundGoblin").is_not_null()
	if bound != null:
		bound.set_physics_process(false)
		bound.global_position = bound_pos
		assert_bool(bool(bound.IsAi000Active)).is_true()
		player.global_position = bound.global_position + Vector3(2.0, 0.0, 0.0)
		bound.SetAi000VelocityPxForTest(1.0, 0.0)
		bound.AdvanceAi000ForTest(1)
		assert_int(int(bound.Ai000Direction)).override_failure_message(
			"Bound NPC TargetClosest should face right").is_equal(1)
		assert_float(float(bound.Ai000VelocityXPx)).is_equal_approx(0.93, 0.0001)
		player.global_position = bound.global_position + Vector3(-2.0, 0.0, 0.0)
		bound.AdvanceAi000ForTest(1)
		assert_int(int(bound.Ai000Direction)).is_equal(-1)

		bound.Talking = true
		bound.AdvanceAi000ForTest(1)
		assert_str(str(bound.TypeId)).override_failure_message(
			"Talking BoundGoblin should transform to GoblinTinkerer").is_equal("GoblinTinkerer")
		assert_bool(bool(bound.IsAi000Active)).is_false()
		bound.queue_free()

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
