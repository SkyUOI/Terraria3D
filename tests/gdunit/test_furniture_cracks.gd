extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-FURNITURE-CRACK-FEEDBACK runtime coverage:
# Partial strikes on placed furniture/special placeables create TileCracks
# overlays at vanilla 20/40/60/80 damage stages (stage 0 at 35, stage 2 at 70,
# stage 3 at 80) and clear them on break/clear-all.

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

func _pad(world: Node, tool, cell: Vector3i, width: int, height: int) -> void:
	var left := -int((width - 1) / 2.0)
	for dx in range(left, left + width):
		tool.set_voxel(cell + Vector3i(dx, -2, 0), int(world.GetBlockModel("Stone")))
		tool.set_voxel(cell + Vector3i(dx, -1, 0), int(world.GetBlockModel("Stone")))
		for dy in range(0, height):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), 0)

func _place_floor(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and str(node.FurnitureId) == item_id \
				and node.VoxelPos == cell:
			return node
	return null

func _place_chest(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for group in ["storage_chests", "trapped_chests"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion() \
					and node.get_parent() == world and str(node.ChestKey) == item_id \
					and node.VoxelPos == cell:
				return node
	return null

func _place_station(world: Node, player: CharacterBody3D, cell: Vector3i, station_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(station_id, 1)
	if not player.SelectItemById(station_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and str(node.StationId) == station_id \
				and node.VoxelPos == cell:
			return node
	return null

func test_furniture_crack_overlay_stages_and_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 18, 4)
	_clear_box(tool, origin, 14, -4, 7, 5)
	var base_overlays := int(mining.FurnitureCrackOverlayCount)

	# 1. Floor furniture: 35 damage -> stage 0; 70 -> stage 2; break -> cleared.
	var vase_cell := origin
	_pad(world, tool, vase_cell, 2, 3)
	var vase := _place_floor(world, player, vase_cell, "ObsidianVase")
	assert_object(vase).is_not_null()
	if vase != null:
		assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetFurnitureDamage(vase_cell, "ObsidianVase"))).is_equal(35)
		assert_bool(bool(mining.HasFurnitureCrackOverlay(vase_cell, "ObsidianVase"))).is_true()
		assert_int(int(mining.GetFurnitureCrackStage(vase_cell, "ObsidianVase"))).is_equal(0)
		assert_int(int(mining.FurnitureCrackOverlayCount)).is_equal(base_overlays + 1)
		assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetFurnitureDamage(vase_cell, "ObsidianVase"))).is_equal(70)
		assert_bool(bool(mining.HasFurnitureCrackOverlay(vase_cell, "ObsidianVase"))).is_true()
		assert_int(int(mining.GetFurnitureCrackStage(vase_cell, "ObsidianVase"))).is_equal(2)
		assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).is_true()
		assert_bool(bool(mining.HasFurnitureCrackOverlay(vase_cell, "ObsidianVase"))).is_false()
		assert_int(int(mining.GetFurnitureCrackStage(vase_cell, "ObsidianVase"))).is_equal(-1)
		assert_int(int(mining.FurnitureCrackOverlayCount)).is_equal(base_overlays)

	# 2. Hammer replica: Pwnhammer 80 -> stage 3; second hit breaks/clears.
	var replica_cell := origin + Vector3i(5, 0, 0)
	_pad(world, tool, replica_cell, 3, 2)
	var replica := _place_floor(world, player, replica_cell, "DemonAltarReplica")
	assert_object(replica).is_not_null()
	if replica != null:
		assert_bool(player.HitVoxelWithTool(replica_cell, "Pwnhammer")).is_true()
		assert_int(int(mining.GetFurnitureDamage(replica_cell, "DemonAltarReplica"))).is_equal(80)
		assert_bool(bool(mining.HasFurnitureCrackOverlay(replica_cell, "DemonAltarReplica"))).is_true()
		assert_int(int(mining.GetFurnitureCrackStage(replica_cell, "DemonAltarReplica"))).is_equal(3)
		assert_bool(player.HitVoxelWithTool(replica_cell, "Pwnhammer")).is_true()
		assert_bool(bool(mining.HasFurnitureCrackOverlay(replica_cell, "DemonAltarReplica"))).is_false()
		assert_int(int(mining.FurnitureCrackOverlayCount)).is_equal(base_overlays)

	# 3. Chest: CopperPickaxe partial hit shows stage 0 overlay and clear-all resets it.
	var chest_cell := origin + Vector3i(10, 0, 0)
	for x in range(2):
		for z in range(2):
			tool.set_voxel(chest_cell + Vector3i(x, -1, z), int(world.GetBlockModel("Stone")))
			tool.set_voxel(chest_cell + Vector3i(x, 0, z), 0)
			tool.set_voxel(chest_cell + Vector3i(x, 1, z), 0)
	var chest := _place_chest(world, player, chest_cell, "IceChest")
	assert_object(chest).is_not_null()
	if chest != null:
		assert_bool(player.HitVoxelWithTool(chest_cell, "CopperPickaxe")).is_false()
		assert_bool(bool(mining.HasFurnitureCrackOverlay(chest_cell, "IceChest"))).is_true()
		assert_int(int(mining.GetFurnitureCrackStage(chest_cell, "IceChest"))).is_equal(0)
		mining.ClearAllTransientHits()
		assert_bool(bool(mining.HasFurnitureCrackOverlay(chest_cell, "IceChest"))).is_false()
		assert_int(int(mining.GetFurnitureDamage(chest_cell, "IceChest"))).is_equal(0)
		assert_int(int(mining.FurnitureCrackOverlayCount)).is_equal(0)

	# 4. Station: WorkBench uses the same crack stages and overlay cleanup.
	var station_cell := origin + Vector3i(0, 0, 3)
	_pad(world, tool, station_cell, 2, 1)
	var station := _place_station(world, player, station_cell, "WorkBench")
	assert_object(station).is_not_null()
	if station != null:
		assert_bool(player.HitVoxelWithTool(station_cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetStationDamage(station_cell, "WorkBench"))).is_equal(35)
		assert_bool(bool(mining.HasStationCrackOverlay(station_cell, "WorkBench"))).is_true()
		assert_int(int(mining.GetStationCrackStage(station_cell, "WorkBench"))).is_equal(0)
		assert_bool(player.HitVoxelWithTool(station_cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetStationDamage(station_cell, "WorkBench"))).is_equal(70)
		assert_int(int(mining.GetStationCrackStage(station_cell, "WorkBench"))).is_equal(2)
		assert_bool(player.HitVoxelWithTool(station_cell, "CopperPickaxe")).is_true()
		assert_bool(bool(mining.HasStationCrackOverlay(station_cell, "WorkBench"))).is_false()
		assert_int(int(mining.GetStationCrackStage(station_cell, "WorkBench"))).is_equal(-1)
		assert_int(int(mining.FurnitureCrackOverlayCount)).is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)
