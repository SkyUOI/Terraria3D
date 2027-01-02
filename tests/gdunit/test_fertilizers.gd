extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 fertilizers:
# - Fertilizer (5438) -> Projectile 1019, Super Fertilizer/Infused Fertilizer (5518) -> 1051.
# - Both: useTime/useAnimation 15, shootSpeed 3 px/tick, consumable, noMelee, Item_1.
# - aiStyle 6: velocity *= 0.95 per tick, invisible; scans 64x64 px (4x4 tile) box each tick
#   for common saplings and calls AttemptToGrowTreeFromSapling(ignoreWalls:true).
#   Super Fertilizer passes treeHeightAddon 15; dies below 0.5 px/tick or ai[0]==180.
# - Dust: 40 dirt dust (regular), 50 with 1/3 ShimmerSpark/golden (super).

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetFertilizersForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.Trees.SimulationEnabled = false
	world.Trees.GrowthRollZeroForTest = true
	await get_tree().process_frame
	await get_tree().process_frame
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	return [world, player, sm]

func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("fertilizer_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("fertilizer_dust"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("fertilizer_leaf_dust"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 2) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _projectiles_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("fertilizer_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _clear_box(tool, min_cell: Vector3i, max_cell: Vector3i) -> void:
	for x in range(min_cell.x, max_cell.x + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for z in range(min_cell.z, max_cell.z + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _count_column(tool, start: Vector3i, model: int) -> int:
	var count := 0
	for dy in range(0, 80):
		if int(tool.get_voxel(start + Vector3i(0, dy, 0))) != model:
			break
		count += 1
	return count

func _count_block_near(world: Node, tool, origin: Vector3i, radius: int, block_id: String) -> int:
	var model := int(world.GetBlockModel(block_id))
	var count := 0
	for dx in range(-radius, radius + 1):
		for dy in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if int(tool.get_voxel(origin + Vector3i(dx, dy, dz))) == model:
					count += 1
	return count

func test_fertilizer_item_use_projectile_physics_dust_and_finish() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	for icon in [5438, 5518]:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon)).is_true()
	var specs := [
		["Fertilizer", 1019, false, 1, 40],
		["SuperFertilizer", 1051, true, 2, 50],
	]
	for raw in specs:
		var item_id := str(raw[0])
		var proj_type := int(raw[1])
		var is_super := bool(raw[2])
		var burst_count := int(raw[3])
		var total_dust := int(raw[4])
		await _clear_projectiles()
		_select(player, item_id, 2)
		player.ResetFertilizersForTest()
		var played_before := int(sm.PlayedCount)
		var camera := get_tree().root.get_camera_3d()
		var forward := -camera.global_basis.z.normalized()
		player.UseSelectedItem()
		var list := _projectiles_for(item_id)
		assert_int(list.size()).override_failure_message("No projectile for " + item_id).is_equal(1)
		if list.size() != 1:
			continue
		var p = list[0]
		p.set_physics_process(false)
		assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(15.0 / 60.0, 0.002)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " should consume one per throw").is_equal(1)
		assert_int(int(player.FertilizerThrowsForTest)).is_equal(1)
		assert_int(int(sm.PlayedCount)).is_greater(played_before)
		assert_str(str(p.SourceItemId)).is_equal(item_id)
		assert_int(int(p.ProjectileType)).is_equal(proj_type)
		assert_bool(bool(p.IsSuperFertilizer)).is_equal(is_super)
		assert_int(int(p.TreeHeightAddon)).is_equal(15 if is_super else 0)
		assert_int(int(p.AgeTicks)).is_equal(0)
		assert_int(int(p.GrownSaplings)).is_equal(0)
		assert_int(int(p.DustBurstsSpawned)).is_equal(0)
		assert_float(p.VelocityPxPerTick.length()).is_equal_approx(3.0, 0.001)
		assert_bool(p.VelocityPxPerTick.normalized().dot(forward) > 0.99).is_true()
		var start_pos: Vector3 = p.global_position
		p.AdvanceForTest(1)
		assert_int(int(p.AgeTicks)).is_equal(1)
		assert_float(p.VelocityPxPerTick.length()).is_equal_approx(3.0 * 0.95, 0.002)
		assert_int(int(p.DustBurstsSpawned)).is_equal(burst_count)
		var puffs := get_tree().get_nodes_in_group("fertilizer_dust")
		var puff_total := 0
		for burst in puffs:
			if is_instance_valid(burst):
				puff_total += int(burst.PuffCount)
		assert_int(puff_total).override_failure_message(
			item_id + " initial dust puff count").is_equal(total_dust)
		assert_bool(p.global_position.distance_to(start_pos) > 0.05).is_true()
		assert_bool(bool(p.Finished)).is_false()
		# Velocity decays *0.95 per tick; below 0.5 px/tick it finishes (before 180 ticks).
		p.AdvanceForTest(100)
		assert_bool(bool(p.Finished)).override_failure_message(
			item_id + " projectile should finish once speed < 0.5 px/tick").is_true()
		assert_int(int(p.AgeTicks)).is_between(34, 36)
		assert_bool(p.VelocityPxPerTick.length() < 0.5).is_true()
		await get_tree().process_frame
	await _clear_projectiles()
	await Helper.dispose_world(self, world)

func test_fertilizers_instantly_grow_saplings_regular_vs_super_height_and_clearance() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var min_cell := base + Vector3i(-12, -2, -6)
	var max_cell := base + Vector3i(12, 46, 6)
	for _i in range(600):
		if tool.is_area_editable(AABB(Vector3(min_cell), Vector3(max_cell - min_cell + Vector3i.ONE))):
			break
		await get_tree().physics_frame
	_clear_box(tool, min_cell, max_cell)
	var ground_y := base.y + 4
	var grass := int(world.GetBlockModel("Grass"))
	for x in range(base.x - 9, base.x + 10):
		for z in range(base.z - 2, base.z + 3):
			tool.set_voxel(Vector3i(x, ground_y, z), grass)
	var forest_sapling := int(world.GetBlockModel("ForestSapling"))
	var trunk_model := int(world.GetBlockModel("Trunk"))
	var regular_cell := Vector3i(base.x - 5, ground_y + 1, base.z)
	var super_cell := Vector3i(base.x + 5, ground_y + 1, base.z)
	var blocked_cell := Vector3i(base.x, ground_y + 1, base.z)
	for cell in [regular_cell, super_cell, blocked_cell]:
		tool.set_voxel(cell, forest_sapling)
		world.Trees.NotifyBlockChanged(cell, forest_sapling)
	tool.set_voxel(blocked_cell + Vector3i(0, 3, 0), int(world.GetBlockModel("Stone")))
	await get_tree().process_frame

	# Regular Fertilizer: addon 0 -> deterministic base tree height (5..16 for Forest).
	var regular = player.SpawnFertilizerProjectileForTest("Fertilizer",
		terrain.to_global(Vector3(regular_cell) + Vector3.ONE * 0.5), Vector3.ZERO)
	assert_object(regular).is_not_null()
	var regular_height := 0
	if regular != null:
		regular.set_physics_process(false)
		regular.AdvanceForTest(1)
		assert_int(int(regular.GrownSaplings)).override_failure_message(
			"Fertilizer should grow a sapling in its 4x4-tile scan box").is_equal(1)
		regular_height = int(world.Trees.LastGrownHeight)
		assert_int(regular_height).is_between(5, 16)
		assert_str(str(world.Trees.LastGrownTrunkId)).is_equal("Trunk")
		assert_str(str(world.GetVoxelBlockId(regular_cell))).is_equal("Trunk")
		assert_int(_count_column(tool, regular_cell, trunk_model)).is_equal(regular_height)
		assert_int(_count_block_near(world, tool, regular_cell + Vector3i(0, regular_height - 1, 0), 2, "Leaves")).is_greater(0)
		assert_int(int(regular.GrowthDustBurstsSpawned)).is_equal(1)
		regular.queue_free()
		await get_tree().process_frame

	# Super Fertilizer: treeHeightAddon 15 -> 20..31 height (taller than regular max 16).
	var super_p = player.SpawnFertilizerProjectileForTest("SuperFertilizer",
		terrain.to_global(Vector3(super_cell) + Vector3.ONE * 0.5), Vector3.ZERO)
	assert_object(super_p).is_not_null()
	if super_p != null:
		super_p.set_physics_process(false)
		super_p.AdvanceForTest(1)
		assert_int(int(super_p.GrownSaplings)).is_equal(1)
		var super_height: int = int(world.Trees.LastGrownHeight)
		assert_int(super_height).override_failure_message(
			"Super Fertilizer must add treeHeightAddon 15").is_between(20, 31)
		assert_bool(super_height > regular_height).is_true()
		assert_str(str(world.Trees.LastGrownTrunkId)).is_equal("Trunk")
		assert_str(str(world.GetVoxelBlockId(super_cell))).is_equal("Trunk")
		assert_int(_count_column(tool, super_cell, trunk_model)).is_equal(super_height)
		assert_int(_count_block_near(world, tool, super_cell + Vector3i(0, super_height - 1, 0), 2, "Leaves")).is_greater(0)
		assert_int(int(super_p.GrowthDustBurstsSpawned)).is_equal(1)
		super_p.queue_free()
		await get_tree().process_frame

	# Clearance obstruction prevents instant growth (vanilla EmptyTileCheck) and leaves the sapling.
	var blocked = player.SpawnFertilizerProjectileForTest("Fertilizer",
		terrain.to_global(Vector3(blocked_cell) + Vector3.ONE * 0.5), Vector3.ZERO)
	assert_object(blocked).is_not_null()
	if blocked != null:
		blocked.set_physics_process(false)
		blocked.AdvanceForTest(1)
		assert_int(int(blocked.GrownSaplings)).is_equal(0)
		assert_str(str(world.GetVoxelBlockId(blocked_cell))).is_equal("ForestSapling")
		assert_bool(str(world.Trees.LastGrowthFailureReason).begins_with("clearance")).is_true()
		blocked.queue_free()
		await get_tree().process_frame

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
