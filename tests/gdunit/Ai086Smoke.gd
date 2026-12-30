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

func test_ai086_shadowflame_and_ancient_vision_intro_flight_and_separation() -> void:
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
	var rows := [
		["ShadowFlameApparition", "NPC_472", 6, 180, 18, 50],
		["AncientCultistSquidhead", "NPC_521", 4, 2000, 30, 90],
	]
	for i in range(rows.size()):
		var row: Array = rows[i]
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(i * 2.0, 0.0, 0.0))
		await get_tree().process_frame
		await get_tree().process_frame
		var enemy: Node = _find_enemy(str(row[0]))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsAi086)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_true()
		assert_int(int(enemy.collision_mask)).override_failure_message(
			str(row[0]) + " is noTileCollide").is_equal(0)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			str(row[0]) + " HP").is_equal(int(row[3]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[4]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[5]))
		assert_float(float(enemy.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row[1]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(row[2]))

	var shadow: Node = _find_enemy("ShadowFlameApparition")
	var vision: Node = _find_enemy("AncientCultistSquidhead")
	assert_object(shadow).override_failure_message("ShadowFlameApparition missing").is_not_null()
	assert_object(vision).override_failure_message("AncientCultistSquidhead missing").is_not_null()
	if shadow == null or vision == null:
		await Helper.dispose_world(self, world)
		return

	# Shadowflame Apparition tick 1: Item_8 intro sound + 2 px/tick boost, state 0 -> 1.
	player.global_position = shadow.global_position + Vector3(3.0, -0.8, 0.0)
	shadow.ResetAi086StateForTest()
	var sx0: float = shadow.global_position.x
	shadow.AdvanceAi086ForTest(1)
	assert_int(int(shadow.Ai086IntroSoundsPlayed)).override_failure_message(
		"Intro should play Item_8 once").is_equal(1)
	assert_float(float(shadow.Ai086LocalAi0)).is_equal(1.0)
	assert_float(float(shadow.Ai086Ai0)).is_equal(1.0)
	assert_float(float(shadow.Ai086Ai1)).is_equal(1.0)
	assert_float(float(shadow.Ai086VelocityPx.x)).is_equal_approx(2.0, 0.001)
	assert_float(float(shadow.Ai086VelocityPx.z)).is_equal_approx(0.0, 0.001)
	assert_float(shadow.global_position.x).override_failure_message(
		"Runtime should integrate velocity after Step").is_greater(sx0)
	shadow.AdvanceAi086ForTest(1)
	assert_int(int(shadow.Ai086IntroSoundsPlayed)).is_equal(1)
	assert_float(float(shadow.Ai086LocalAi0)).is_equal(2.0)
	assert_float(float(shadow.Ai086VelocityPx.x)).is_equal_approx(2.3, 0.002)

	# Ancient Vision tick 1 intro also boosts 2 px/tick and switches state 0 -> 1.
	player.global_position = vision.global_position + Vector3(3.0, -0.8, 0.0)
	vision.ResetAi086StateForTest()
	vision.AdvanceAi086ForTest(1)
	assert_int(int(vision.Ai086IntroSoundsPlayed)).is_equal(1)
	assert_float(float(vision.Ai086LocalAi0)).is_equal(1.0)
	assert_float(float(vision.Ai086Ai0)).is_equal(1.0)
	assert_float(float(vision.Ai086VelocityPx.x)).is_equal_approx(2.0, 0.001)

	# Same-type separation within 50 px: each pair pushes 0.4 px/tick, and both
	# actors iterate so A gets -0.8 and B gets +0.8 after both tick once.
	var sepA: Vector3 = arena + Vector3(0.0, 20.0, 0.0)
	world.SpawnManager.SpawnMinion("ShadowFlameApparition", sepA + Vector3(0.5, 0.0, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var second: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and node != shadow and str(node.TypeId) == "ShadowFlameApparition":
			second = node
			break
	assert_object(second).override_failure_message("Second ShadowFlameApparition missing").is_not_null()
	if second != null:
		second.set_physics_process(false)
		shadow.global_position = sepA
		second.global_position = sepA + Vector3(0.5, 0.0, 0.0)
		shadow.SetAi086StateForTest(0.0, 0.0, 120.0, Vector3.ZERO, Vector3(1.0, 0.0, 0.0))
		second.SetAi086StateForTest(0.0, 0.0, 120.0, Vector3.ZERO, Vector3(1.0, 0.0, 0.0))
		shadow.AdvanceAi086ForTest(1)
		second.AdvanceAi086ForTest(1)
		assert_float(float(shadow.Ai086VelocityPx.x)).override_failure_message(
			"Left Shadowflame should net -0.8 px/tick separation").is_equal_approx(-0.8, 0.01)
		assert_float(float(second.Ai086VelocityPx.x)).override_failure_message(
			"Right Shadowflame should net +0.8 px/tick separation").is_equal_approx(0.8, 0.01)

	await _free_enemies()
	await Helper.dispose_world(self, world)
