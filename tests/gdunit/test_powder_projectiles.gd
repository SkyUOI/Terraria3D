extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 thrown conversion powders:
# - PurificationPowder (66) -> Projectile 10, WorldGen.Convert type 11, DustID 20
# - VilePowder (67) -> Projectile 11, WorldGen.Convert type 1 (Corruption), DustID 21
# - ViciousPowder (2886) -> Projectile 463, WorldGen.Convert type 4 (Crimson), DustID 231
# All: useStyle 1, shootSpeed 4, useTime/useAnimation 15, consumable, UseSound Item_1,
# noMelee; AI style 6 invisible 64x64 px box, velocity *= 0.95/tick, ai[0] == 180 kill,
# tileCollide false, ignoreWater; 30 dust on first tick; 3x3 WorldGen.Convert size=1
# expansion mapped to a 7x7x7 voxel cube around the projectile.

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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.HealthMax = 1000
	player.Health = 1000
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.ResetPowdersForTest()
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

func _clear_powder_entities() -> void:
	for node in get_tree().get_nodes_in_group("powder_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("powder_dust"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 2) -> void:
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func _projectiles_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("powder_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _dust_burst_with_id(dust_id: int) -> Node:
	for node in get_tree().get_nodes_in_group("powder_dust"):
		if is_instance_valid(node) and int(node.DustId) == dust_id:
			return node
	return null

func _clear_box(tool, min_cell: Vector3i, max_cell: Vector3i) -> void:
	for x in range(min_cell.x, max_cell.x + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for z in range(min_cell.z, max_cell.z + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _put(world: Node, tool, center: Vector3i, offset: Vector3i, block_id: String) -> void:
	tool.set_voxel(center + offset, int(world.GetBlockModel(block_id)))

func _expect(world: Node, center: Vector3i, offset: Vector3i, expected_id: String, label: String) -> void:
	var actual := str(world.GetVoxelBlockId(center + offset))
	assert_str(actual).override_failure_message(
		label + " expected " + expected_id + " got " + actual).is_equal(expected_id)

func test_powder_items_throw_ai_style_6_projectiles_dust_and_180_tick_life() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var specs := [
		["PurificationPowder", 66, 10, 20],
		["VilePowder", 67, 11, 21],
		["ViciousPowder", 2886, 463, 231],
	]
	var expected_throws := 0
	for raw in specs:
		var item_id := str(raw[0])
		var icon_id := int(raw[1])
		var proj_type := int(raw[2])
		var dust_id := int(raw[3])
		await _clear_powder_entities()
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Missing icon for " + item_id).is_true()
		_select(player, item_id, 2)
		assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
			item_id + " must be Consumable (4)").is_equal(4)
		assert_bool(bool(player.SelectedItemIsConsumableForTest)).override_failure_message(
			item_id + " must set isConsumable").is_true()
		assert_int(int(player.SelectedItemMaxStackForTest)).override_failure_message(
			item_id + " maxStack").is_equal(999)
		var played_before := int(sm.SpatialPlayedCount)
		var camera := get_tree().root.get_camera_3d()
		var forward := -camera.global_basis.z.normalized()
		player.UseSelectedItem()
		expected_throws += 1
		var list := _projectiles_for(item_id)
		assert_int(list.size()).override_failure_message(
			"No powder projectile for " + item_id).is_equal(1)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			item_id + " should consume one item").is_equal(1)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			item_id + " useTime cooldown").is_equal_approx(15.0 / 60.0, 0.002)
		assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).override_failure_message(
			item_id + " UseSound Item_1 variant was " + str(sm.LastSpatialSound)).is_true()
		assert_int(int(sm.SpatialPlayedCount)).is_greater(played_before)
		assert_int(int(player.PowderThrowsForTest)).is_equal(expected_throws)
		if list.is_empty():
			continue
		var p = list[0]
		p.set_physics_process(false)
		assert_str(str(p.SourceItemId)).is_equal(item_id)
		assert_int(int(p.ProjectileType)).is_equal(proj_type)
		assert_int(int(p.AgeTicks)).is_equal(0)
		assert_int(int(p.DustBurstsSpawned)).is_equal(0)
		assert_float(p.VelocityPxPerTick.length()).override_failure_message(
			item_id + " shootSpeed 4 px/tick").is_equal_approx(4.0, 0.001)
		assert_bool(p.VelocityPxPerTick.normalized().dot(forward) > 0.99).is_true()
		var start_pos: Vector3 = p.global_position
		p.AdvanceForTest(1)
		assert_int(int(p.AgeTicks)).is_equal(1)
		assert_float(p.VelocityPxPerTick.length()).is_equal_approx(4.0 * 0.95, 0.002)
		assert_int(int(p.DustBurstsSpawned)).is_equal(1)
		var burst := _dust_burst_with_id(dust_id)
		assert_object(burst).override_failure_message(
			item_id + " expected powder dust ID %d" % dust_id).is_not_null()
		if burst != null:
			assert_int(int(burst.PuffCount)).override_failure_message(
				item_id + " first tick must spawn 30 dust").is_equal(30)
		assert_bool(p.global_position.distance_to(start_pos) > 0.05).is_true()
		assert_bool(bool(p.Finished)).is_false()
		# Powders have no velocity<0.5 kill (unlike fertilizer 1019/1051) and
		# remain active until ai[0] == 180.
		p.AdvanceForTest(100)
		assert_int(int(p.AgeTicks)).is_equal(101)
		assert_bool(bool(p.Finished)).override_failure_message(
			item_id + " must not die below 0.5 px/tick").is_false()
		assert_bool(p.VelocityPxPerTick.length() < 0.5).is_true()
		p.AdvanceForTest(79)
		assert_int(int(p.AgeTicks)).override_failure_message(
			item_id + " must die at ai[0]==180").is_equal(180)
		assert_bool(bool(p.Finished)).is_true()
		await get_tree().process_frame
	await _clear_powder_entities()
	await Helper.dispose_world(self, world)

func test_powders_convert_vanilla_sets_and_leave_outside_cube_unchanged() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var min_cell := base + Vector3i(-10, -8, -10)
	var max_cell := base + Vector3i(10, 10, 10)
	for _i in range(600):
		if tool.is_area_editable(AABB(Vector3(min_cell), Vector3(max_cell - min_cell + Vector3i.ONE))):
			break
		await get_tree().physics_frame
	var center := base + Vector3i(0, 4, 0)
	var proj_pos: Vector3 = terrain.to_global(Vector3(center) + Vector3.ONE * 0.5)

	# VilePowder: Corruption (WorldGen.Convert type 1).
	await _clear_powder_entities()
	_clear_box(tool, min_cell, max_cell)
	_put(world, tool, center, Vector3i(-3, 0, 0), "Grass")
	_put(world, tool, center, Vector3i(-2, 0, 1), "Stone")
	_put(world, tool, center, Vector3i(-1, 0, -1), "Ice")
	_put(world, tool, center, Vector3i(0, 1, 2), "Sand")
	_put(world, tool, center, Vector3i(1, -1, 3), "HardenedSand")
	_put(world, tool, center, Vector3i(3, 0, 0), "Sandstone")
	_put(world, tool, center, Vector3i(4, 0, 0), "Grass")
	_put(world, tool, center, Vector3i(0, 0, 0), "Dirt")
	var vile = player.SpawnPowderProjectileForTest("VilePowder", proj_pos, Vector3.ZERO)
	assert_object(vile).is_not_null()
	if vile != null:
		vile.set_physics_process(false)
		vile.AdvanceForTest(1)
		assert_int(int(vile.ConvertedCells)).override_failure_message(
			"VilePowder converted cell count").is_equal(6)
		assert_int(int(vile.TouchedCells)).is_greater(6)
		_expect(world, center, Vector3i(-3, 0, 0), "CorruptGrass", "Vile Grass")
		_expect(world, center, Vector3i(-2, 0, 1), "Ebonstone", "Vile Stone")
		_expect(world, center, Vector3i(-1, 0, -1), "PurpleIceBlock", "Vile Ice")
		_expect(world, center, Vector3i(0, 1, 2), "EbonsandBlock", "Vile Sand")
		_expect(world, center, Vector3i(1, -1, 3), "CorruptHardenedSand", "Vile HardenedSand")
		_expect(world, center, Vector3i(3, 0, 0), "CorruptSandstone", "Vile Sandstone")
		_expect(world, center, Vector3i(4, 0, 0), "Grass", "Vile outside cube")
		_expect(world, center, Vector3i(0, 0, 0), "Dirt", "Vile Dirt unchanged")
		vile.queue_free()
		await get_tree().process_frame

	# ViciousPowder: Crimson (WorldGen.Convert type 4).
	await _clear_powder_entities()
	_clear_box(tool, min_cell, max_cell)
	_put(world, tool, center, Vector3i(-3, 0, 0), "Grass")
	_put(world, tool, center, Vector3i(-2, 0, 1), "Stone")
	_put(world, tool, center, Vector3i(-1, 0, -1), "Ice")
	_put(world, tool, center, Vector3i(0, 1, 2), "Sand")
	_put(world, tool, center, Vector3i(1, -1, 3), "HardenedSand")
	_put(world, tool, center, Vector3i(3, 0, 0), "Sandstone")
	_put(world, tool, center, Vector3i(4, 0, 0), "Grass")
	_put(world, tool, center, Vector3i(0, 0, 0), "Dirt")
	var vicious = player.SpawnPowderProjectileForTest("ViciousPowder", proj_pos, Vector3.ZERO)
	assert_object(vicious).is_not_null()
	if vicious != null:
		vicious.set_physics_process(false)
		vicious.AdvanceForTest(1)
		assert_int(int(vicious.ConvertedCells)).override_failure_message(
			"ViciousPowder converted cell count").is_equal(6)
		_expect(world, center, Vector3i(-3, 0, 0), "CrimsonGrass", "Vicious Grass")
		_expect(world, center, Vector3i(-2, 0, 1), "Crimstone", "Vicious Stone")
		_expect(world, center, Vector3i(-1, 0, -1), "RedIceBlock", "Vicious Ice")
		_expect(world, center, Vector3i(0, 1, 2), "CrimsandBlock", "Vicious Sand")
		_expect(world, center, Vector3i(1, -1, 3), "CrimsonHardenedSand", "Vicious HardenedSand")
		_expect(world, center, Vector3i(3, 0, 0), "CrimsonSandstone", "Vicious Sandstone")
		_expect(world, center, Vector3i(4, 0, 0), "Grass", "Vicious outside cube")
		_expect(world, center, Vector3i(0, 0, 0), "Dirt", "Vicious Dirt unchanged")
		vicious.queue_free()
		await get_tree().process_frame

	# PurificationPowder: vanilla case 11. Does not kill thorns or convert
	# MushroomGrass (unlike Green Solution case 0).
	await _clear_powder_entities()
	_clear_box(tool, min_cell, max_cell)
	_put(world, tool, center, Vector3i(-3, 0, 0), "CorruptGrass")
	_put(world, tool, center, Vector3i(-2, 0, 0), "CrimsonGrass")
	_put(world, tool, center, Vector3i(-1, 0, 0), "HallowedGrass")
	_put(world, tool, center, Vector3i(0, 0, 0), "Ebonstone")
	_put(world, tool, center, Vector3i(1, 0, 0), "Crimstone")
	_put(world, tool, center, Vector3i(2, 0, 0), "Pearlstone")
	_put(world, tool, center, Vector3i(3, 0, 0), "PurpleIceBlock")
	_put(world, tool, center, Vector3i(0, 1, 0), "PinkIceBlock")
	_put(world, tool, center, Vector3i(0, -1, 0), "RedIceBlock")
	_put(world, tool, center, Vector3i(0, 0, 1), "EbonsandBlock")
	_put(world, tool, center, Vector3i(0, 0, -1), "CrimsandBlock")
	_put(world, tool, center, Vector3i(1, 1, 0), "CorruptSandstone")
	_put(world, tool, center, Vector3i(-1, -1, 0), "CrimsonHardenedSand")
	_put(world, tool, center, Vector3i(2, 2, 0), "MushroomGrass")
	_put(world, tool, center, Vector3i(2, -2, 0), "CorruptThorns")
	_put(world, tool, center, Vector3i(4, 0, 0), "Dirt")
	_put(world, tool, center, Vector3i(-4, 0, 0), "Grass")
	var purify = player.SpawnPowderProjectileForTest("PurificationPowder", proj_pos, Vector3.ZERO)
	assert_object(purify).is_not_null()
	if purify != null:
		purify.set_physics_process(false)
		purify.AdvanceForTest(1)
		assert_int(int(purify.ConvertedCells)).override_failure_message(
			"PurificationPowder converted cell count").is_equal(13)
		_expect(world, center, Vector3i(-3, 0, 0), "Grass", "Purify CorruptGrass")
		_expect(world, center, Vector3i(-2, 0, 0), "Grass", "Purify CrimsonGrass")
		_expect(world, center, Vector3i(-1, 0, 0), "Grass", "Purify HallowedGrass")
		_expect(world, center, Vector3i(0, 0, 0), "Stone", "Purify Ebonstone")
		_expect(world, center, Vector3i(1, 0, 0), "Stone", "Purify Crimstone")
		_expect(world, center, Vector3i(2, 0, 0), "Stone", "Purify Pearlstone")
		_expect(world, center, Vector3i(3, 0, 0), "Ice", "Purify PurpleIceBlock")
		_expect(world, center, Vector3i(0, 1, 0), "Ice", "Purify PinkIceBlock")
		_expect(world, center, Vector3i(0, -1, 0), "Ice", "Purify RedIceBlock")
		_expect(world, center, Vector3i(0, 0, 1), "Sand", "Purify EbonsandBlock")
		_expect(world, center, Vector3i(0, 0, -1), "Sand", "Purify CrimsandBlock")
		_expect(world, center, Vector3i(1, 1, 0), "Sandstone", "Purify CorruptSandstone")
		_expect(world, center, Vector3i(-1, -1, 0), "HardenedSand", "Purify CrimsonHardenedSand")
		_expect(world, center, Vector3i(2, 2, 0), "MushroomGrass", "Purify keeps MushroomGrass")
		_expect(world, center, Vector3i(2, -2, 0), "CorruptThorns", "Purify keeps thorns")
		_expect(world, center, Vector3i(4, 0, 0), "Dirt", "Purify outside cube")
		_expect(world, center, Vector3i(-4, 0, 0), "Grass", "Purify outside cube 2")
		# Subsequent ticks do not re-count already-visited cells.
		purify.AdvanceForTest(5)
		assert_int(int(purify.ConvertedCells)).is_equal(13)
		purify.queue_free()
		await get_tree().process_frame

	await _clear_powder_entities()
	await Helper.dispose_world(self, world)
