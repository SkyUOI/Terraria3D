extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-TREE-SHAKE-PARTIAL-AXE runtime coverage:
# Non-breaking axe hits on leafy tree trunks call vanilla WorldGen.ShakeTree outcomes
# (acorns, generic wood, coins, fruit, critters/enemies) with deterministic roll queue;
# bare trunks do not shake.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _place_leafy_tree(world: Node, tool, base: Vector3i, with_leaves: bool = true) -> void:
	tool.set_voxel(base + Vector3i(0, -2, 0), int(world.GetBlockModel("Stone")))
	tool.set_voxel(base + Vector3i(0, -1, 0), int(world.GetBlockModel("Grass")))
	for dy in range(0, 3):
		tool.set_voxel(base + Vector3i(0, dy, 0), int(world.GetBlockModel("Trunk")))
	if with_leaves:
		tool.set_voxel(base + Vector3i(0, 3, 0), int(world.GetBlockModel("Leaves")))

func _clear_drops_and_spawns() -> void:
	for group in ["dropped_item", "ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _rolls(zero_index: int, extra: Array = []) -> Array:
	var rolls := []
	for _i in range(zero_index):
		rolls.append(1)
	rolls.append(0)
	for value in extra:
		rolls.append(int(value))
	return rolls

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _enemy_count(type_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			count += 1
	return count

func test_partial_axe_hit_shakes_leafy_tree_and_requires_leaves() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-8, 18, 4)
	for x in range(origin.x - 8, origin.x + 9):
		for y in range(origin.y - 3, origin.y + 8):
			for z in range(origin.z - 3, origin.z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	player.TreeShakeGoldCritterRollOverrideForTest = 1

	# 12. Acorn branch (index 7): 1/2 -> 2 acorns (Next(1,3) forced 2).
	var acorn_base := origin + Vector3i(0, 0, 0)
	_place_leafy_tree(world, tool, acorn_base)
	player.SetTreeShakeRollQueueForTest(_rolls(7, [2]))
	assert_bool(player.HitVoxelWithTool(acorn_base, "CopperAxe")).is_false()
	assert_int(_drop_total("Acorn")).override_failure_message(
		"Acorn shake branch should drop 2 Acorns").is_equal(2)
	assert_int(int(tool.get_voxel(acorn_base))).is_greater(0)

	# 13. Generic tree-drop branch (index 10): 1/12 -> Wood x3.
	await _clear_drops_and_spawns()
	var wood_base := origin + Vector3i(3, 0, 0)
	_place_leafy_tree(world, tool, wood_base)
	player.SetTreeShakeRollQueueForTest(_rolls(10, [3]))
	assert_bool(player.HitVoxelWithTool(wood_base, "CopperAxe")).is_false()
	assert_int(_drop_total("Wood")).override_failure_message(
		"Generic tree shake branch should drop 3 Wood").is_equal(3)

	# 14. Coin branch (index 11): 1/20 -> CopperCoin 75.
	await _clear_drops_and_spawns()
	var coin_base := origin + Vector3i(0, 0, 2)
	_place_leafy_tree(world, tool, coin_base)
	player.SetTreeShakeRollQueueForTest(_rolls(11, [75]))
	assert_bool(player.HitVoxelWithTool(coin_base, "CopperAxe")).is_false()
	assert_int(_drop_total("CopperCoin")).override_failure_message(
		"Coin shake branch should drop 75 copper coins").is_equal(75)

	# 15. Fruit branch (index 26): 1/12 Forest -> Grapefruit.
	await _clear_drops_and_spawns()
	var fruit_base := origin + Vector3i(3, 0, 2)
	_place_leafy_tree(world, tool, fruit_base)
	player.SetTreeShakeRollQueueForTest(_rolls(26, [3]))
	assert_bool(player.HitVoxelWithTool(fruit_base, "CopperAxe")).is_false()
	assert_int(_drop_total("Grapefruit")).override_failure_message(
		"Forest fruit shake branch should drop Grapefruit").is_equal(1)

	# 16. Critter branch (index 12): Forest 1/15 -> Bird (available vanilla critter).
	await _clear_drops_and_spawns()
	var critter_base := origin + Vector3i(-3, 0, 0)
	_place_leafy_tree(world, tool, critter_base)
	player.SetTreeShakeRollQueueForTest(_rolls(12, [0]))
	assert_bool(player.HitVoxelWithTool(critter_base, "CopperAxe")).is_false()
	assert_str(str(world.SpawnManager.LastAmbientCritterTypeId)).override_failure_message(
		"Forest critter shake should spawn Bird").is_equal("Bird")

	# 17. Night Halloween Raven branch (index 16) -> enemy spawn.
	await _clear_drops_and_spawns()
	world.HalloweenSeasonOverrideForTest = 1
	world.DayCycleNode.SetMinutes(1200.0)
	var raven_base := origin + Vector3i(-3, 0, 2)
	_place_leafy_tree(world, tool, raven_base)
	player.SetTreeShakeRollQueueForTest(_rolls(16))
	assert_bool(player.HitVoxelWithTool(raven_base, "CopperAxe")).is_false()
	assert_int(_enemy_count("Raven")).override_failure_message(
		"Night Halloween forest shake should spawn Raven").is_equal(1)
	world.HalloweenSeasonOverrideForTest = 0
	world.DayCycleNode.SetMinutes(600.0)

	# 18. Bare trunk (no leaves) never shakes even when the roll would match.
	await _clear_drops_and_spawns()
	var bare_base := origin + Vector3i(-6, 0, 1)
	_place_leafy_tree(world, tool, bare_base, false)
	player.SetTreeShakeRollQueueForTest(_rolls(7, [2]))
	assert_bool(player.HitVoxelWithTool(bare_base, "CopperAxe")).is_false()
	assert_int(_drop_total("Acorn")).override_failure_message(
		"Bare trunk without leafy top must not shake").is_equal(0)

	# 19. High sentinel fallback suppresses all outcomes.
	await _clear_drops_and_spawns()
	var sentinel_base := origin + Vector3i(-6, 0, 3)
	_place_leafy_tree(world, tool, sentinel_base)
	player.SetTreeShakeRollQueueForTest([])
	assert_bool(player.HitVoxelWithTool(sentinel_base, "CopperAxe")).is_false()
	assert_int(_drop_total("Acorn") + _drop_total("Wood") + _drop_total("CopperCoin")).is_equal(0)

	player.SetTreeShakeRollQueueForTest([])
	player.TreeShakeRollOverrideForTest = -1
	player.TreeShakeGoldCritterRollOverrideForTest = -1
	tool = null
	await Helper.dispose_world(self, world)
