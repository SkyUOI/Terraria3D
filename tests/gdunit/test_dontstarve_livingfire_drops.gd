extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DROPS-FEATHER-DONTSTARVE-LIVINGFIRE:
# - Harpy Feather 1/2.
# - Bat Bat 1/300 (DontStarveIsNotUp branch) on bat enemies.
# - Tentacle Spike 1/525 (DontStarveIsNotUp branch) on evil enemies.
# - Living Fire Block global 1/50 20-50 Hardmode Underworld positive-value NPC drop.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.SetHardmodeForTest(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id and not node.is_queued_for_deletion():
			total += int(node.Amount)
	return total


func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null


func _kill_spawn_at(world: Node, type_id: String, pos: Vector3, roll: float, living_roll: int = 1) -> bool:
	await _clear_group("enemy")
	await _clear_group("dropped_item")
	world.SpawnManager.SpawnMinion(type_id, pos)
	await get_tree().process_frame
	var enemy := _find_enemy(type_id)
	if enemy == null:
		return false
	enemy.set_physics_process(false)
	enemy.set_process(false)
	enemy.global_position = pos
	enemy.LivingFireRollOverride = living_roll
	if enemy.Loot == null:
		return false
	enemy.Loot.RollOverrideForTest = roll
	enemy.Health.Kill()
	await get_tree().process_frame
	await get_tree().physics_frame
	return true


func test_feather_batbat_tentaclespike_chances() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pos: Vector3 = player.global_position + Vector3(5.0, 1.0, 5.0)

	# Harpy Feather 1/2 (NotScalingWithLuck(320, 2)).
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "Harpy", pos, 0.49)).override_failure_message(
		"Harpy failed to spawn").is_true()
	assert_int(_count_dropped("Feather")).override_failure_message(
		"Harpy must drop Feather at roll 0.49 (1/2)").is_equal(1)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "Harpy", pos, 0.51)).is_true()
	assert_int(_count_dropped("Feather")).override_failure_message(
		"Harpy must not drop Feather at roll 0.51 (1/2)").is_equal(0)

	# Bat Bat 1/300 (0.003333).
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "JungleBat", pos, 0.0032)).is_true()
	assert_int(_count_dropped("BatBat")).override_failure_message(
		"JungleBat must drop BatBat at roll 0.0032 (1/300)").is_equal(1)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "JungleBat", pos, 0.0034)).is_true()
	assert_int(_count_dropped("BatBat")).override_failure_message(
		"JungleBat must not drop BatBat at roll 0.0034 (1/300)").is_equal(0)

	# Tentacle Spike 1/525 (0.00190476).
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "EaterOfSouls", pos, 0.0018)).is_true()
	assert_int(_count_dropped("TentacleSpike")).override_failure_message(
		"EaterOfSouls must drop TentacleSpike at roll 0.0018 (1/525)").is_equal(1)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "EaterOfSouls", pos, 0.0020)).is_true()
	assert_int(_count_dropped("TentacleSpike")).override_failure_message(
		"EaterOfSouls must not drop TentacleSpike at roll 0.0020 (1/525)").is_equal(0)


func test_living_fire_global_rule_conditions_and_amount() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	var surface: int = int(progress.GetSurfaceHeightAt(0, 0))
	var deep_pos: Vector3 = world.Terrain.to_global(Vector3(0.5, surface - 430.0, 0.5))
	var surface_pos: Vector3 = world.Terrain.to_global(Vector3(0.5, surface + 2.0, 0.5))

	# Not hardmode: no Living Fire Block even in Underworld with forced roll 0.
	world.SetHardmodeForTest(false)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0.0, 0)).is_true()
	assert_int(_count_dropped("LivingFireBlock")).override_failure_message(
		"LivingFireBlock requires Hardmode").is_equal(0)

	# Hardmode but not Underworld.
	world.SetHardmodeForTest(true)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", surface_pos, 0.0, 0)).is_true()
	assert_int(_count_dropped("LivingFireBlock")).override_failure_message(
		"LivingFireBlock requires Underworld depth").is_equal(0)

	# Hardmode Underworld but failed forced roll.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0.0, 1)).is_true()
	assert_int(_count_dropped("LivingFireBlock")).override_failure_message(
		"LivingFireBlock failed 1/50 roll must not drop").is_equal(0)

	# Hardmode Underworld forced roll 0: drops 20-50 Living Fire Blocks.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0.0, 0)).is_true()
	var amount := _count_dropped("LivingFireBlock")
	assert_bool(amount >= 20 and amount <= 50).override_failure_message(
		"LivingFireBlock amount %d must be 20-50" % amount).is_true()
	world.SetHardmodeForTest(false)
