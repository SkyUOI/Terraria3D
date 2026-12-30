extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-CRATE-BANNER-DAMAGE runtime coverage:
# Placed crates (tile 376) and hanging banners (tile 91) use vanilla 100-point
# pickaxe damage accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw
# 210 one-hit) and clear stale HitTile state when removed by support loss.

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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _prepare_crate_stage(world: Node, tool, anchor: Vector3i) -> void:
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(2):
		for z in range(2):
			for y in range(0, 4):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _crate_at(world: Node, anchor: Vector3i, item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("fishing_crates"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == anchor:
			return node
	return null

func _place_crate(world: Node, player: CharacterBody3D, anchor: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(anchor):
		return null
	return _crate_at(world, anchor, item_id)

func _place_banner(world: Node, player: CharacterBody3D, top: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(top):
		return null
	for node in get_tree().get_nodes_in_group("hanging_banners"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == top:
			return node
	return null

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_crate_and_banner_pickaxe_accumulation_and_state_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var mining = world.MiningSystem
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, anchor, 4, -3, 6, 4)
	_prepare_crate_stage(world, tool, anchor)
	await _clear_drops()

	# 1. WoodenCrate (tile 376): CopperPickaxe 35 -> 35/70/105, break on third hit.
	var crate := _place_crate(world, player, anchor, "WoodenCrate")
	assert_object(crate).override_failure_message("WoodenCrate should place").is_not_null()
	if crate == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(anchor, "WoodenCrate"))).is_equal(59)
	assert_bool(not crate.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("WoodenCrate")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).is_equal(70)
	assert_bool(not crate.is_queued_for_deletion()).is_true()
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should break WoodenCrate").is_true()
	assert_bool(crate.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total("WoodenCrate")).is_equal(1)

	# 2. Picksaw 210 removes another crate in one hit.
	await _clear_drops()
	await get_tree().process_frame
	_prepare_crate_stage(world, tool, anchor)
	var fast := _place_crate(world, player, anchor, "IronCrate")
	assert_object(fast).is_not_null()
	if fast != null:
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("IronCrate")).is_equal(1)

	# 3. Support loss clears stale crate damage before a new crate is placed.
	await _clear_drops()
	await get_tree().process_frame
	_prepare_crate_stage(world, tool, anchor)
	var stale := _place_crate(world, player, anchor, "WoodenCrate")
	assert_object(stale).is_not_null()
	if stale != null:
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
		assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).is_equal(35)
		var support_cell := anchor + Vector3i(1, -1, 1)
		assert_bool(player.MineVoxelAt(support_cell, false)).override_failure_message(
			"support block under crate should be removable").is_true()
		assert_bool(stale.is_queued_for_deletion()).override_failure_message(
			"support loss should remove the crate").is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).override_failure_message(
			"support loss should clear stale crate damage").is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total("WoodenCrate")).is_equal(1)
		await _clear_drops()
		tool.set_voxel(support_cell, stone)
		var fresh_crate := _place_crate(world, player, anchor, "WoodenCrate")
		assert_object(fresh_crate).override_failure_message("fresh crate should place after restoring support").is_not_null()
		if fresh_crate != null:
			assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
			assert_int(int(mining.GetFurnitureDamage(anchor, "WoodenCrate"))).override_failure_message(
				"new crate must start from 0 damage").is_equal(35)

	# 4. Hanging banner (tile 91): CopperPickaxe 35 -> 35/70/105, break on hit 3.
	await _clear_drops()
	await get_tree().process_frame
	var top := anchor + Vector3i(8, 2, 0)
	var support := top + Vector3i.UP
	_clear_box(tool, top, 2, -2, 3, 2)
	tool.set_voxel(support, stone)
	var banner := _place_banner(world, player, top, "RedBanner")
	assert_object(banner).override_failure_message("RedBanner should hang from support").is_not_null()
	if banner != null:
		assert_bool(player.HitVoxelWithTool(top, "CopperPickaxe")).is_false()
		assert_int(int(mining.GetFurnitureDamage(top, "RedBanner"))).is_equal(35)
		assert_int(int(mining.GetFurnitureTimeToLive(top, "RedBanner"))).is_equal(59)
		assert_bool(not banner.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(top, "CopperPickaxe")).is_false()
		assert_int(int(mining.GetFurnitureDamage(top, "RedBanner"))).is_equal(70)
		assert_bool(player.HitVoxelWithTool(top, "CopperPickaxe")).override_failure_message(
			"third CopperPickaxe hit should break RedBanner").is_true()
		assert_bool(banner.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(top, "RedBanner"))).is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total("RedBanner")).is_equal(1)

	# 5. Picksaw one-hit banner removal.
	await _clear_drops()
	await get_tree().process_frame
	var fast_banner := _place_banner(world, player, top, "BlueBanner")
	assert_object(fast_banner).is_not_null()
	if fast_banner != null:
		assert_bool(player.HitVoxelWithTool(top, "Picksaw")).is_true()
		assert_bool(fast_banner.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("BlueBanner")).is_equal(1)

	# 6. Removing banner support clears stale damage before a new banner is placed.
	await _clear_drops()
	await get_tree().process_frame
	var stale_banner := _place_banner(world, player, top, "GreenBanner")
	assert_object(stale_banner).is_not_null()
	if stale_banner != null:
		assert_bool(player.HitVoxelWithTool(top, "CopperPickaxe")).is_false()
		assert_int(int(mining.GetFurnitureDamage(top, "GreenBanner"))).is_equal(35)
		assert_bool(player.MineVoxelAt(support, false)).override_failure_message(
			"banner support block should be removable").is_true()
		assert_bool(stale_banner.is_queued_for_deletion()).override_failure_message(
			"losing support should remove the banner").is_true()
		assert_int(int(mining.GetFurnitureDamage(top, "GreenBanner"))).override_failure_message(
			"support loss should clear stale banner damage").is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total("GreenBanner")).is_equal(1)
		await _clear_drops()
		tool.set_voxel(support, stone)
		var fresh_banner := _place_banner(world, player, top, "GreenBanner")
		assert_object(fresh_banner).override_failure_message("fresh banner should hang after restoring support").is_not_null()
		if fresh_banner != null:
			assert_bool(player.HitVoxelWithTool(top, "CopperPickaxe")).is_false()
			assert_int(int(mining.GetFurnitureDamage(top, "GreenBanner"))).override_failure_message(
				"new banner must start from 0 damage").is_equal(35)

	tool = null
	await Helper.dispose_world(self, world)
