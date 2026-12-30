extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _write_world(get_good: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": get_good,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"NoTrapsWorld": false,
		"TenthAnniversaryWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(get_good: bool = false) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(get_good)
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


func _rolls(zero_index: int, extra: Array = []) -> Array:
	var rolls := []
	for _i in range(zero_index):
		rolls.append(1)
	rolls.append(0)
	for value in extra:
		rolls.append(int(value))
	return rolls


func _place_leafy_tree(world: Node, tool, base: Vector3i, ground_id: String,
		trunk_id: String) -> void:
	tool.set_voxel(base + Vector3i(0, -2, 0), int(world.GetBlockModel("Stone")))
	tool.set_voxel(base + Vector3i(0, -1, 0), int(world.GetBlockModel(ground_id)))
	for dy in range(0, 3):
		tool.set_voxel(base + Vector3i(0, dy, 0), int(world.GetBlockModel(trunk_id)))
	tool.set_voxel(base + Vector3i(0, 3, 0), int(world.GetBlockModel("Leaves")))


func _clear_box(tool, min_cell: Vector3i, max_cell: Vector3i, model: int) -> void:
	for x in range(min_cell.x, max_cell.x + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for z in range(min_cell.z, max_cell.z + 1):
				tool.set_voxel(Vector3i(x, y, z), model)


func _prepare_lane(tool, anchor: Vector3i) -> void:
	# Clear an arena and build a flat 25x9 stone floor with anchor directly above it.
	_clear_box(tool, anchor + Vector3i(-12, -1, -4), anchor + Vector3i(12, 14, 4), 0)


func _find_tree_shake_projectile(id: int) -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and int(node.TreeShakeProjectileId) == id:
			return node
	return null


func _enemy_count_of(types: Array) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and types.has(str(node.TypeId)):
			count += 1
	return count


func _hive_drop_total() -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.ItemId) == "Hive":
			total += int(node.Amount)
	return total


func test_tree_shake_projectiles_physics_fuse_hive_and_jungle_outcome() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var arena := base + Vector3i(-8, 22, 4)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(arena.x - 26, arena.y - 8, arena.z - 24), Vector3(58, 36, 42))):
			break
		await get_tree().physics_frame
	# Large clear volume above the surrounding terrain.
	_clear_box(tool, arena + Vector3i(-18, -8, -20), arena + Vector3i(18, 18, 20), 0)

	# 1. Real Jungletree partial-axe shake (roll index 23 -> BeeHive 655).
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	var tree_base := arena + Vector3i(0, 6, 0)
	_place_leafy_tree(world, tool, tree_base, "JungleGrass", "MahoganyTrunk")
	player.SetTreeShakeRollQueueForTest(_rolls(23))
	assert_bool(player.HitVoxelWithTool(tree_base, "CopperAxe")).is_false()
	var hive_tree: Variant = _find_tree_shake_projectile(655)
	assert_object(hive_tree).override_failure_message(
		"Jungle Tree Shake must spawn projectile 655 BeeHive").is_not_null()
	if hive_tree != null:
		assert_str(str(hive_tree.SpriteName)).is_equal("Projectile_655")
		assert_int(int(hive_tree.TreeShakeTimeLeftTicks)).is_equal(3600)
		assert_int(int(hive_tree.TreeShakeProjectileId)).is_equal(655)
		hive_tree.queue_free()
	await get_tree().process_frame

	# 2. Direct TrapBomb 1136 physics, fuse, explosion, player damage and 4-tile tile break.
	var lane1 := arena + Vector3i(0, 0, -12)
	_prepare_lane(tool, lane1)
	var floor_y := lane1.y - 1
	for x in range(lane1.x - 12, lane1.x + 13):
		for z in range(lane1.z - 4, lane1.z + 5):
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	var ax := lane1.x
	while ax % 2 != 0:
		ax += 1
	var az := lane1.z
	var anchor1 := Vector3i(ax, floor_y + 1, az)
	var near_mark := Vector3i(ax + 2, floor_y + 1, az)
	var far_mark := Vector3i(ax + 7, floor_y + 1, az)
	var stone := int(world.GetBlockModel("Stone"))
	tool.set_voxel(near_mark, stone)
	tool.set_voxel(far_mark, stone)
	player.global_position = world.Terrain.to_global(
		Vector3(ax + 1.1, floor_y + 1.1, az + 0.5))
	player.InvincibilityTime = 0.0
	player.Godmode = false
	var health_before := int(player.Health)
	var bomb: Variant = player.SpawnTreeShakeProjectileForTest(1136, anchor1)
	assert_object(bomb).is_not_null()
	if bomb != null:
		assert_int(int(bomb.TreeShakeProjectileId)).is_equal(1136)
		assert_str(str(bomb.SpriteName)).is_equal("Projectile_1136")
		assert_int(int(bomb.TreeShakeTimeLeftTicks)).is_equal(180)
		bomb.AdvanceTreeShakeForTest(170)
		assert_bool(bool(bomb.TreeShakeExploded)).override_failure_message(
			"TrapBomb fuse must not explode before 180 ticks").is_false()
		assert_int(int(bomb.TreeShakeTimeLeftTicks)).is_between(4, 10)
		assert_int(int(tool.get_voxel(near_mark))).override_failure_message(
			"Unexploded TrapBomb must not remove blocks").is_equal(stone)
		bomb.AdvanceTreeShakeForTest(20)
		assert_bool(bool(bomb.TreeShakeExploded)).override_failure_message(
			"TrapBomb must explode at fuse expiry").is_true()
		assert_int(int(bomb.TreeShakeLastExplosionBaseDamage)).is_equal(100)
		assert_int(int(bomb.TreeShakeLastExplosionRadiusTiles)).is_equal(4)
		var delta := health_before - int(player.Health)
		assert_int(delta).override_failure_message(
			"TrapBomb explosion must deal 100 base damage (85..115 variation)").is_between(85, 115)
		assert_int(int(tool.get_voxel(near_mark))).override_failure_message(
			"TrapBomb explosion must break blocks within 4 tiles").is_equal(0)
		assert_int(int(tool.get_voxel(far_mark))).override_failure_message(
			"TrapBomb explosion must leave blocks outside 4 tiles").is_equal(stone)
	await get_tree().process_frame

	# 3. Direct HappyBomb 75: 60 damage, no terrain destruction.
	var lane2 := arena + Vector3i(0, 0, 0)
	_prepare_lane(tool, lane2)
	var floor_y2 := lane2.y - 1
	for x in range(lane2.x - 12, lane2.x + 13):
		for z in range(lane2.z - 4, lane2.z + 5):
			tool.set_voxel(Vector3i(x, floor_y2, z), stone)
	var anchor2 := Vector3i(ax, floor_y2 + 1, lane2.z)
	var happy_mark := Vector3i(ax + 2, floor_y2 + 1, lane2.z)
	tool.set_voxel(happy_mark, stone)
	player.global_position = world.Terrain.to_global(
		Vector3(ax + 1.0, floor_y2 + 1.1, lane2.z + 0.5))
	player.InvincibilityTime = 0.0
	var health_before_happy := int(player.Health)
	var happy: Variant = player.SpawnTreeShakeProjectileForTest(75, anchor2)
	assert_object(happy).is_not_null()
	if happy != null:
		happy.AdvanceTreeShakeForTest(190)
		assert_bool(bool(happy.TreeShakeExploded)).is_true()
		assert_int(int(happy.TreeShakeLastExplosionBaseDamage)).is_equal(60)
		assert_int(int(happy.TreeShakeLastExplosionRadiusTiles)).is_equal(0)
		var happy_delta := health_before_happy - int(player.Health)
		assert_int(happy_delta).override_failure_message(
			"HappyBomb explosion must deal 60 base damage (51..69 variation)").is_between(51, 69)
		assert_int(int(tool.get_voxel(happy_mark))).override_failure_message(
			"HappyBomb must not destroy terrain").is_equal(stone)
	await get_tree().process_frame

	# 4. Direct BeeHive 655: gravity/roll on flat ground, then wall collision spawns bees.
	var lane3 := arena + Vector3i(0, 0, 12)
	_prepare_lane(tool, lane3)
	var floor_y3 := lane3.y - 1
	for x in range(lane3.x - 12, lane3.x + 13):
		for z in range(lane3.z - 4, lane3.z + 5):
			tool.set_voxel(Vector3i(x, floor_y3, z), stone)
	var anchor3 := Vector3i(ax, floor_y3 + 1, lane3.z)
	var hive: Variant = player.SpawnTreeShakeProjectileForTest(655, anchor3)
	assert_object(hive).is_not_null()
	if hive != null:
		var start_pos: Vector3 = hive.global_position
		hive.AdvanceTreeShakeForTest(30)
		assert_bool(bool(hive.TreeShakeHiveBroken)).override_failure_message(
			"Unobstructed BeeHive should keep rolling").is_false()
		assert_bool(bool(hive.TreeShakeHiveGrounded)).override_failure_message(
			"BeeHive should settle on the floor").is_true()
		assert_float(float(hive.global_position.x)).override_failure_message(
			"Even-armor BeeHive rolls +X").is_greater(start_pos.x + 0.1)
		hive.queue_free()
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	# Wall 4 cells +X is outside the direction probe range and gets hit while rolling.
	tool.set_voxel(Vector3i(ax + 4, floor_y3 + 1, lane3.z), stone)
	tool.set_voxel(Vector3i(ax + 4, floor_y3 + 2, lane3.z), stone)
	var hive2: Variant = player.SpawnTreeShakeProjectileForTest(655, anchor3)
	assert_object(hive2).is_not_null()
	if hive2 != null:
		hive2.AdvanceTreeShakeForTest(200)
		assert_bool(bool(hive2.TreeShakeHiveBroken)).override_failure_message(
			"BeeHive must break on horizontal wall collision").is_true()
		assert_int(int(hive2.TreeShakeSpawnedBees)).override_failure_message(
			"Broken BeeHive must spawn 2..5 bees").is_between(2, 5)
		assert_int(_enemy_count_of(["Bee", "BeeSmall"])).override_failure_message(
			"Broken BeeHive bees must exist in the enemy group").is_equal(
				int(hive2.TreeShakeSpawnedBees))
	await get_tree().process_frame

	# 5. Wet BeeHive death drops 2..5 Hive items (vanilla item 1124).
	var world_center: Vector3 = world.Terrain.to_global(Vector3(ax, floor_y + 1.5, az))
	var drop_count := int(player.BreakTreeShakeHive(world_center, true))
	assert_int(drop_count).is_equal(0)
	assert_int(int(player.LastTreeShakeHiveDropCount)).is_between(2, 5)
	await get_tree().process_frame
	assert_int(_hive_drop_total()).override_failure_message(
		"Wet BeeHive must drop 2..5 Hive items").is_between(2, 5)

	tool = null
	await Helper.dispose_world(self, world)


func test_for_the_worthy_tree_shake_spawns_trap_bomb_1136() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(world.GetGoodWorldActiveForTest)).is_true()
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 18, 4)
	for x in range(origin.x - 8, origin.x + 9):
		for y in range(origin.y - 4, origin.y + 8):
			for z in range(origin.z - 3, origin.z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	var tree_base := origin
	_place_leafy_tree(world, tool, tree_base, "Grass", "Trunk")
	player.SetTreeShakeRollQueueForTest([0])
	assert_bool(player.HitVoxelWithTool(tree_base, "CopperAxe")).is_false()
	var bomb: Variant = _find_tree_shake_projectile(1136)
	assert_object(bomb).override_failure_message(
		"For the Worthy Tree Shake must spawn TrapBomb 1136").is_not_null()
	if bomb != null:
		assert_str(str(bomb.SpriteName)).is_equal("Projectile_1136")
		assert_int(int(bomb.TreeShakeTimeLeftTicks)).is_equal(180)
	assert_object(_find_tree_shake_projectile(655)).is_null()

	tool = null
	await Helper.dispose_world(self, world)
