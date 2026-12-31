extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0017 Staff of Regrowth / Acorn Axe vanilla moss cultivation:
# - direct aim at Stone/GrayBrick runs the 50x50x50 (2D 50x50 mapped to 3D) scan over all
#   11 moss + 11 moss-brick tiles and picks the most common type, mapping it to the target
#   family (Stone -> moss, GrayBrick -> moss brick)
# - ties follow Actions.TileScanner list order; empty-count fallback uses SelectRandom
#   [BlueMoss, BrownMoss, GreenMoss, PurpleMoss, RedMoss] (+ brick derivatives)
# - Stone/GrayBrick shapes are preserved, Dirt -> Grass resets to a full cube, item count
#   is not consumed, and invalid blocks are untouched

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
			npc.velocity = Vector3.ZERO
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
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(world: Node, tool, cell: Vector3i, block_id: String, shape: int = 0) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id, shape)) if shape > 0 else int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).is_true()

func test_staff_moss_scan_counts_ties_and_shape_mapping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-6, 14, 4)
	_clear_box(tool, origin, 5, -2, 4, 4)
	_select(player, "StaffofRegrowth")

	# Dominant nearby moss brick (3 GreenMossBrick) wins over 2 BlueMoss + 1 RedMoss.
	# On Stone the brick family maps to base GreenMoss; a hammer shape is preserved.
	var target := origin
	_place(world, tool, target, "Stone", 2)
	_place(world, tool, origin + Vector3i(-3, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-3, 1, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-2, 1, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-1, 1, 1), "RedMoss")
	assert_int(int(world.GetVoxelShape(target))).is_equal(2)
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).override_failure_message(
		"GreenMossBrick majority must turn Stone into GreenMoss").is_equal("GreenMoss")
	assert_int(int(world.GetVoxelShape(target))).is_equal(2)
	assert_int(int(player.CountInventoryItem("StaffofRegrowth"))).is_equal(1)

	# Same majority on GrayBrick turns it into GreenMossBrick.
	_clear_box(tool, origin, 4, -1, 2, 3)
	target = origin
	_place(world, tool, target, "GrayBrick")
	_place(world, tool, origin + Vector3i(-3, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "GreenMossBrick")
	_place(world, tool, origin + Vector3i(-3, 1, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-2, 1, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-1, 1, 1), "RedMoss")
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).is_equal("GreenMossBrick")

	# Count, not list order, decides first: 2 BlueMoss beats 1 BrownMossBrick.
	_clear_box(tool, origin, 4, -1, 2, 3)
	_place(world, tool, target, "Stone")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "BlueMoss")
	_place(world, tool, origin + Vector3i(-2, 1, 1), "BrownMossBrick")
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).is_equal("BlueMoss")

	# Ties use vanilla TileScanner list order:
	# [182 BlueMoss, 515 BlueMossBrick, 180 BrownMoss, 513 BrownMossBrick, 179 GreenMoss, ...].
	_clear_box(tool, origin, 4, -1, 2, 3)
	_place(world, tool, target, "Stone")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "BrownMoss")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "BlueMoss")
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).is_equal("BlueMoss")

	_clear_box(tool, origin, 4, -1, 2, 3)
	_place(world, tool, target, "Stone")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "BrownMoss")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "BlueMossBrick")
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).override_failure_message(
		"TileScanner order puts BlueMossBrick (515) before BrownMoss (180) on a 1-1 tie").is_equal("BlueMoss")

	_clear_box(tool, origin, 4, -1, 2, 3)
	_place(world, tool, target, "GrayBrick")
	_place(world, tool, origin + Vector3i(-2, 0, 1), "GreenMoss")
	_place(world, tool, origin + Vector3i(-1, 0, 1), "BrownMoss")
	assert_bool(player.UseStaffOfRegrowthAtForTest(target)).is_true()
	assert_str(_id_at(world, tool, target)).override_failure_message(
		"TileScanner order puts BrownMoss (180) before GreenMoss (179) on a 1-1 tie").is_equal("BrownMossBrick")

	# 50x50 square bounds mapped to 3D cube: +24 / -25 inclusive, +25 / -26 excluded.
	# Remove every moss fixture placed above so the boundary counts are isolated.
	_clear_box(tool, origin, 12, -2, 8, 12)
	var center := _base(world, player) + Vector3i(0, 20, 0)
	var ms = world.MossSystem
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(24, 0, 0), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).is_equal("GreenMoss")
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(-25, 0, 0), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).is_equal("GreenMoss")
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(25, 0, 0), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).override_failure_message(
		"moss at +25 must fall outside the 50x50 vanilla scan rectangle").is_equal("BlueMoss")
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(-26, 0, 0), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).is_equal("BlueMoss")
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(0, 24, 0), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).is_equal("GreenMoss")
	_clear_box(tool, center, 26, -1, 1, 1)
	_place(world, tool, center + Vector3i(0, 0, 24), "GreenMoss")
	assert_str(str(ms.ResolveStaffOfRegrowthMossForTest("Stone", center, 0))).is_equal("GreenMoss")

	await Helper.dispose_world(self, world)

func test_staff_fallback_rolls_dirt_and_invalid_targets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-4, 14, 4)
	_clear_box(tool, origin, 4, -2, 3, 4)
	_select(player, "StaffofRegrowth")

	var stone_fallback := ["BlueMoss", "BrownMoss", "GreenMoss", "PurpleMoss", "RedMoss"]
	for i in range(stone_fallback.size()):
		_place(world, tool, origin, "Stone")
		player.StaffOfRegrowthMossRollOverrideForTest = i
		assert_bool(player.UseStaffOfRegrowthAtForTest(origin)).is_true()
		assert_str(_id_at(world, tool, origin)).override_failure_message(
			"Stone fallback roll %d" % i).is_equal(str(stone_fallback[i]))
	assert_int(int(player.CountInventoryItem("StaffofRegrowth"))).is_equal(1)

	var brick_fallback := [
		"BlueMossBrick", "BrownMossBrick", "GreenMossBrick", "PurpleMossBrick", "RedMossBrick",
	]
	for i in range(brick_fallback.size()):
		_place(world, tool, origin, "GrayBrick")
		player.StaffOfRegrowthMossRollOverrideForTest = i
		assert_bool(player.UseStaffOfRegrowthAtForTest(origin)).is_true()
		assert_str(_id_at(world, tool, origin)).override_failure_message(
			"GrayBrick fallback roll %d" % i).is_equal(str(brick_fallback[i]))
	player.StaffOfRegrowthMossRollOverrideForTest = -1

	# Dirt -> Grass resets to a full cube; invalid targets are untouched.
	_place(world, tool, origin, "Dirt", 1)
	assert_bool(player.UseStaffOfRegrowthAtForTest(origin)).is_true()
	assert_str(_id_at(world, tool, origin)).is_equal("Grass")
	assert_int(int(world.GetVoxelShape(origin))).is_equal(0)
	_place(world, tool, origin, "Sand")
	assert_bool(player.UseStaffOfRegrowthAtForTest(origin)).is_false()
	assert_str(_id_at(world, tool, origin)).is_equal("Sand")
	_place(world, tool, origin, "GreenMoss")
	assert_bool(player.UseStaffOfRegrowthAtForTest(origin)).is_false()
	assert_str(_id_at(world, tool, origin)).is_equal("GreenMoss")

	await Helper.dispose_world(self, world)

func test_staff_direct_aim_use_selected_item() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var cell := _base(world, player) + Vector3i(-8, 16, 4)
	# Clear a corridor from a free camera position six voxels in front of the target.
	_clear_box(tool, cell + Vector3i(0, 0, 3), 3, -2, 2, 6)
	player.set_process(false)

	var cam: Camera3D = player.get_node("FollowPlayer")
	var target_center: Vector3 = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.5, 0.5))
	player.global_position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.5, 3.5))
	cam.global_position = world.Terrain.to_global(Vector3(cell) + Vector3(0.5, 0.5, 5.5))
	cam.look_at(target_center, Vector3.UP)
	_select(player, "StaffofRegrowth")
	player.StaffOfRegrowthMossRollOverrideForTest = 2

	_place(world, tool, cell, "Stone")
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, cell)).override_failure_message(
		"Direct-aim Staff of Regrowth should convert Stone to GreenMoss").is_equal("GreenMoss")
	assert_int(int(player.CountInventoryItem("StaffofRegrowth"))).is_equal(1)

	_place(world, tool, cell, "GrayBrick")
	player.StaffOfRegrowthMossRollOverrideForTest = 0
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, cell)).is_equal("BlueMossBrick")

	_place(world, tool, cell, "Dirt")
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, cell)).is_equal("Grass")

	_place(world, tool, cell, "Sand")
	player.StaffOfRegrowthMossRollOverrideForTest = 2
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, cell)).is_equal("Sand")

	# Acorn Axe (ItemID 5295) shares the same staffOfRegrowthBonus conversion path.
	_select(player, "AcornAxe")
	_place(world, tool, cell, "Stone")
	player.StaffOfRegrowthMossRollOverrideForTest = 3
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, cell)).is_equal("PurpleMoss")
	player.StaffOfRegrowthMossRollOverrideForTest = -1

	await Helper.dispose_world(self, world)
