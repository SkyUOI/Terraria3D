extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_combat() -> void:
	for group in ["lunar_enemy", "enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai085_star_cell_headcrab_and_deadly_sphere_runtime() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	await _free_combat()
	var arena: Vector3 = ground_pos + Vector3(0.0, 60.0, -12.0)

	var cell = world.SpawnManager.SpawnLunarEnemy("StardustCellBig", arena, "StardustPillar")
	var crab = world.SpawnManager.SpawnLunarEnemy(
		"NebulaHeadcrab", arena + Vector3(0.0, 0.0, 4.0), "NebulaPillar")
	world.SpawnManager.SpawnMinion("DeadlySphere", arena + Vector3(0.0, 0.0, 8.0))
	await get_tree().process_frame
	var sphere = _find_enemy("DeadlySphere")
	assert_object(cell).override_failure_message("Failed to spawn StardustCellBig").is_not_null()
	assert_object(crab).override_failure_message("Failed to spawn NebulaHeadcrab").is_not_null()
	assert_object(sphere).override_failure_message("Failed to spawn DeadlySphere").is_not_null()
	if cell == null or crab == null or sphere == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	for enemy in [cell, crab, sphere]:
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsFlying)).is_true()
	assert_bool(bool(cell.IsLunarAi085)).is_true()
	assert_bool(bool(cell.IsAi085StardustCellBig)).is_true()
	assert_bool(bool(cell.IsAi085NebulaHeadcrab)).is_false()
	assert_int(int(cell.Health.MaxHealth)).is_equal(300)
	assert_int(int(cell.Health.Defense)).is_equal(50)
	assert_int(int(cell.ContactDamage)).is_equal(120)
	assert_bool(bool(crab.IsLunarAi085)).is_true()
	assert_bool(bool(crab.IsAi085NebulaHeadcrab)).is_true()
	assert_int(int(crab.Health.MaxHealth)).is_equal(330)
	assert_int(int(crab.Health.Defense)).is_equal(34)
	assert_int(int(crab.ContactDamage)).is_equal(70)
	assert_bool(bool(sphere.IsAi085)).is_true()
	assert_bool(bool(sphere.IsAi085DeadlySphere)).is_true()
	assert_int(int(sphere.Health.MaxHealth)).is_equal(350)
	assert_int(int(sphere.Health.Defense)).is_equal(80)
	assert_int(int(sphere.ContactDamage)).is_equal(100)
	for pair in [[cell, "NPC_405", 4], [crab, "NPC_421", 6], [sphere, "NPC_467", 13]]:
		var sprite = pair[0].get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(pair[1])
			assert_int(int(sprite.TotalFrames)).is_equal(pair[2])

	# Star Cell state 0 -> 1 on LOS, then state 1 chase accumulates toward target.
	cell.global_position = arena
	player.global_position = cell.global_position + Vector3(3.0, -0.8, 0.0)
	cell.ResetLunarAi085StateForTest()
	cell.SetLunarAi085StateForTest(0.0, 0.0, 0.0, Vector3.ZERO, Vector3.ZERO, 1)
	cell.AdvanceLunarAi085ForTest(1)
	assert_float(float(cell.Ai085Ai0)).override_failure_message(
		"Star Cell with LOS should enter state 1").is_equal(1.0)
	var cell_x0: float = cell.global_position.x
	cell.AdvanceLunarAi085ForTest(1)
	assert_float(float(cell.Ai085VelocityPx.x)).is_equal_approx(0.1792, 0.004)
	assert_float(float(cell.Ai085RotationRadians)).is_equal(0.0)
	assert_float(cell.global_position.x).is_greater(cell_x0)

	# DeadlySphere state 1 speed 5.5 + dist/100 and direction spin +0.3/tick.
	sphere.global_position = arena + Vector3(0.0, 0.0, 8.0)
	player.global_position = sphere.global_position + Vector3(3.0, -0.8, 0.0)
	sphere.ResetAi085StateForTest()
	sphere.SetAi085StateForTest(0.0, 0.0, 0.0, Vector3.ZERO, Vector3.ZERO, 1)
	sphere.AdvanceAi085ForTest(1)
	assert_float(float(sphere.Ai085Ai0)).is_equal(1.0)
	sphere.AdvanceAi085ForTest(1)
	assert_float(float(sphere.Ai085VelocityPx.x)).is_equal_approx(0.1292, 0.004)
	assert_float(float(sphere.Ai085RotationRadians)).is_equal_approx(0.3, 0.01)

	# State 2 is noTileCollide direct movement and stays 2 while target >600 px.
	cell.global_position = arena
	player.global_position = arena + Vector3(0.0, 50.0, 0.0)
	cell.ResetLunarAi085StateForTest()
	cell.SetLunarAi085StateForTest(2.0, 0.0, 0.0, Vector3(6.0, 0.0, 0.0), Vector3.ZERO, 1)
	var state2_x0: float = cell.global_position.x
	cell.AdvanceLunarAi085ForTest(1)
	assert_float(float(cell.Ai085Ai0)).is_equal(2.0)
	assert_float(cell.global_position.x).is_equal_approx(state2_x0 + 4.0 * 0.03125, 0.01)
	await _free_combat()

	# NebulaHeadcrab attaches to player top, hides, and snaps its position.
	world.SpawnManager.SpawnLunarEnemy("NebulaHeadcrab", arena, "NebulaPillar")
	await get_tree().process_frame
	crab = _find_lunar("NebulaHeadcrab")
	assert_object(crab).is_not_null()
	if crab != null:
		crab.set_physics_process(false)
		crab.global_position = arena
		player.global_position = crab.global_position + Vector3(0.8, -0.8, 0.0)
		crab.ResetLunarAi085StateForTest()
		crab.SetLunarAi085StateForTest(1.0, 0.0, 0.0, Vector3.ZERO, Vector3.ZERO, 1)
		crab.AdvanceLunarAi085ForTest(1)
		assert_float(float(crab.Ai085Ai0)).override_failure_message(
			"NebulaHeadcrab within 40 px should attach").is_equal(5.0)
		assert_bool(bool(crab.Ai085Attached)).is_true()
		assert_bool(bool(crab.Ai085Hide)).is_true()
		assert_int(int(crab.Ai085AttachSnapCount)).is_equal(1)
		var expected_top: Vector3 = player.global_position + Vector3(0.0, 1.525, 0.0)
		assert_float(crab.global_position.distance_to(expected_top)).is_less(0.05)
		var crab_sprite = crab.get_node_or_null("Hd2dSprite")
		if crab_sprite != null:
			assert_bool(bool(crab_sprite.visible)).is_false()

		# A second headcrab cannot attach while the first is attached.
		world.SpawnManager.SpawnLunarEnemy("NebulaHeadcrab", arena, "NebulaPillar")
		await get_tree().process_frame
		var second: Node = null
		for node in get_tree().get_nodes_in_group("lunar_enemy"):
			if is_instance_valid(node) and node != crab and str(node.TypeId) == "NebulaHeadcrab":
				second = node
				break
		assert_object(second).is_not_null()
		if second != null:
			second.set_physics_process(false)
			second.global_position = player.global_position + Vector3(0.8, -0.8, 0.0)
			second.ResetLunarAi085StateForTest()
			second.SetLunarAi085StateForTest(1.0, 0.0, 0.0, Vector3.ZERO, Vector3.ZERO, 1)
			second.AdvanceLunarAi085ForTest(1)
			assert_float(float(second.Ai085Ai0)).override_failure_message(
				"Second headcrab should not attach while one is attached").is_equal(1.0)
			assert_bool(bool(second.Ai085Hide)).is_false()
	await _free_combat()

	# Two Star Cells within 44 px push apart by 0.05 px/tick on each axis.
	var cell_a = world.SpawnManager.SpawnLunarEnemy(
		"StardustCellBig", arena, "StardustPillar")
	var cell_b = world.SpawnManager.SpawnLunarEnemy(
		"StardustCellBig", arena + Vector3(0.5, 0.0, 0.0), "StardustPillar")
	await get_tree().process_frame
	assert_object(cell_a).is_not_null()
	assert_object(cell_b).is_not_null()
	if cell_a != null and cell_b != null:
		cell_a.set_physics_process(false)
		cell_b.set_physics_process(false)
		cell_a.global_position = arena
		cell_b.global_position = arena + Vector3(0.5, 0.0, 0.0)
		player.global_position = arena + Vector3(3.0, -0.8, 0.0)
		cell_a.ResetLunarAi085StateForTest()
		cell_a.SetLunarAi085StateForTest(0.0, 0.0, 0.0, Vector3.ZERO, Vector3.ZERO, 1)
		cell_a.AdvanceLunarAi085ForTest(1)
		assert_float(float(cell_a.Ai085Ai0)).is_equal(1.0)
		assert_float(float(cell_a.Ai085VelocityPx.x)).is_equal_approx(-0.05, 0.002)

	await _free_combat()
	await Helper.dispose_world(self, world)
