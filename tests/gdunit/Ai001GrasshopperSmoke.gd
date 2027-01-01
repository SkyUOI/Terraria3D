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

func test_grasshopper_ai001_real_scene() -> void:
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
	player.Health = 100000
	player.HealthMax = 100000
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

	var ground: Vector3 = player.global_position
	player.global_position = ground

	# Grasshopper 377: catalog natural critter, AI_001 runtime.
	var hopper = world.SpawnManager.SpawnAmbientCritterForTest(
		"Grasshopper", ground + Vector3(0.0, 0.05, 0.0))
	assert_object(hopper).override_failure_message("Failed to spawn Grasshopper").is_not_null()
	if hopper == null:
		await Helper.dispose_world(self, world)
		return
	hopper.set_physics_process(false)
	assert_str(str(hopper.TypeId)).is_equal("Grasshopper")
	assert_str(str(hopper.CatchItemId)).is_equal("Grasshopper")
	assert_bool(bool(hopper.IsGrasshopperForTest)).is_true()
	assert_int(int(hopper.Health.MaxHealth)).is_equal(5)
	var sprite = hopper.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_377")
		assert_int(int(sprite.TotalFrames)).is_equal(2)

	# Settle onto the floor; day/full-life surface grasshopper is grounded.
	# Settle onto the floor without hopping (far-negative charge), then verify
	# the grounded probe reports floor contact.
	hopper.global_position = ground + Vector3(0.0, 0.25, 0.0)
	hopper.ResetGrasshopperRuntimeForTest()
	hopper.SetGrasshopperAi0ForTest(-100000.0)
	hopper.SetGrasshopperAi2ForTest(1.0)
	hopper.AdvanceGrasshopperForTest(40)
	assert_bool(bool(hopper.GrasshopperOnFloor)).override_failure_message(
		"Grasshopper should land on the world surface").is_true()
	var hop_start: Vector3 = hopper.global_position

	# Player within 200 px (6.25 world) and dry forces flag3 chase; low hop
	# scales vy 6*0.9-0.3=5.1, vx 2*0.6=1.2 and reverses direction to face away.
	player.global_position = hop_start + Vector3(2.0, 0.0, 0.0)
	hopper.SetGrasshopperAi0ForTest(-4.0)
	hopper.SetGrasshopperAi2ForTest(1.0)
	hopper.SetGrasshopperVelocityForTest(Vector3.ZERO)
	hopper.SetGrasshopperHeadingForTest(1.0, 0.0)
	hopper.AdvanceGrasshopperForTest(1)
	assert_bool(int(hopper.GrasshopperJumps) >= 1).override_failure_message(
		"Grasshopper low hop should trigger").is_true()
	assert_float(float(hopper.GrasshopperAi0)).is_equal(-1120.0)
	assert_float(float(hopper.GrasshopperVelocityPx.y)).is_equal_approx(5.1, 0.001)
	assert_float(float(hopper.GrasshopperVelocityPx.x)).is_equal_approx(-1.2, 0.001)
	assert_int(int(hopper.GrasshopperFacingSign)).is_equal(-1)
	assert_float(float(hopper.GrasshopperHeading.x)).is_equal(-1.0)
	assert_float(hopper.global_position.y).is_greater(hop_start.y)
	hopper.queue_free()
	await get_tree().process_frame

	# GoldGrasshopper 446: bait-only catalog critter with same AI_001 runtime.
	var gold = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldGrasshopper", ground + Vector3(0.0, 0.05, 0.0))
	assert_object(gold).override_failure_message("Failed to spawn GoldGrasshopper").is_not_null()
	if gold != null:
		gold.set_physics_process(false)
		assert_str(str(gold.TypeId)).is_equal("GoldGrasshopper")
		assert_str(str(gold.CatchItemId)).is_equal("GoldGrasshopper")
		assert_bool(bool(gold.IsGrasshopperForTest)).is_true()
		var gsprite = gold.get_node_or_null("Hd2dSprite")
		assert_object(gsprite).is_not_null()
		if gsprite != null:
			assert_str(str(gsprite.SpriteName)).is_equal("NPC_446")
			assert_int(int(gsprite.TotalFrames)).is_equal(2)
		gold.global_position = ground + Vector3(0.0, 0.25, 0.0)
		gold.ResetGrasshopperRuntimeForTest()
		gold.AdvanceGrasshopperForTest(10)
		assert_int(int(gold.GrasshopperTicks)).is_equal(10)
		gold.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
