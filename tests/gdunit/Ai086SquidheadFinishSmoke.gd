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

func test_ai086_squidhead_alpha_fade_dust_228_and_visual_opacity() -> void:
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

	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	world.SpawnManager.SpawnMinion("AncientCultistSquidhead", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var vision: Node = _find_enemy("AncientCultistSquidhead")
	assert_object(vision).override_failure_message(
		"AncientCultistSquidhead failed to spawn").is_not_null()
	if vision == null:
		await Helper.dispose_world(self, world)
		return
	vision.set_physics_process(false)
	player.global_position = arena + Vector3(3.0, -0.8, 0.0)
	vision.ResetAi086StateForTest()
	assert_float(float(vision.Ai086Alpha)).is_equal(255.0)
	var quad = vision.get_node_or_null("Hd2dSprite/Hd2dQuad")
	assert_object(quad).is_not_null()

	# Tick 1: alpha 225, intro dust 2 + per-tick dust 1 = 3; opacity rises.
	vision.AdvanceAi086ForTest(1)
	assert_float(float(vision.Ai086Alpha)).override_failure_message(
		"AI_086 alpha should fade 30/tick from 255").is_equal(225.0)
	assert_int(int(vision.Ai086Dust228SpawnedTotal)).override_failure_message(
		"521 intro tick 1 should emit 2 intro + 1 ambient dust228").is_equal(3)
	assert_int(int(vision.Ai086DustBurstTicks)).is_equal(1)
	if quad != null:
		assert_float(float(quad.transparency)).override_failure_message(
			"Sprite/visual alpha should follow AI_086 Alpha").is_greater(0.5)

	# Ticks 2..9 reach alpha 0 (total 9 intro ticks => 27 dust228).
	vision.AdvanceAi086ForTest(8)
	assert_float(float(vision.Ai086Alpha)).is_equal(0.0)
	assert_int(int(vision.Ai086Dust228SpawnedTotal)).is_equal(27)
	assert_int(int(vision.Ai086DustBurstTicks)).is_equal(9)
	if quad != null:
		assert_float(float(quad.transparency)).override_failure_message(
			"Alpha 0 should restore fully opaque visual opacity").is_equal_approx(0.0, 0.001)

	# Next tick only the 1 per-tick dust remains after alpha is gone.
	vision.AdvanceAi086ForTest(1)
	assert_int(int(vision.Ai086Dust228SpawnedTotal)).is_equal(30)

	await _free_enemies()
	await Helper.dispose_world(self, world)
