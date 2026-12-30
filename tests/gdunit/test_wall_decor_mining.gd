extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-WALL-DECOR-DAMAGE runtime coverage:
# Wall-mounted paintings/trophies/decor use vanilla 100-point pickaxe damage
# accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw 210 one-hit)
# before detaching and dropping the decoration item.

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

func _place_wall_painting(world: Node, player: CharacterBody3D, center: Vector3i,
		normal: Vector3i, item_id: String) -> Node:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var across := Vector3i(normal.z, 0, -normal.x)
	for x in range(-2, 3):
		for y in range(-2, 3):
			var solid := center + across * x + Vector3i.UP * y
			tool.set_voxel(solid, stone)
			tool.set_voxel(solid + normal, 0)
			world.Walls.PlaceWall(solid, normal, "StoneWall")
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedDecorationOnWall(center, normal):
		return null
	for node in get_tree().get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and not bool(node.IsRelic) \
				and node.WallNormal == normal and str(node.ItemId) == item_id:
			return node
	return null

func test_wall_painting_pickaxe_accumulation_and_detach_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var mining = world.MiningSystem
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 0)
	var normal := Vector3i.BACK
	await _clear_drops()

	var item_id := "DemonsEye"
	var painting := _place_wall_painting(world, player, center, normal, item_id)
	assert_object(painting).override_failure_message("DemonsEye painting should mount").is_not_null()
	if painting == null:
		await Helper.dispose_world(self, world)
		return
	var anchor: Vector3i = painting.VoxelPos
	assert_bool(player.TryMineWallDecoration(center, normal, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(anchor, item_id))).is_equal(59)
	assert_bool(not painting.is_queued_for_deletion()).is_true()
	assert_int(_drop_total(item_id)).is_equal(0)
	assert_bool(player.TryMineWallDecoration(center, normal, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(70)
	assert_bool(not painting.is_queued_for_deletion()).is_true()
	assert_bool(player.TryMineWallDecoration(center, normal, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should detach the painting").is_true()
	assert_bool(painting.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total(item_id)).is_equal(1)

	# Picksaw 210 detaches another painting in one hit and leaves its backing wall.
	await _clear_drops()
	await get_tree().process_frame
	var fast := _place_wall_painting(world, player, center, normal, item_id)
	assert_object(fast).override_failure_message("second DemonsEye should mount").is_not_null()
	if fast != null:
		assert_bool(player.TryMineWallDecoration(center, normal, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		assert_bool(world.Walls.HasWall(center, normal)).is_true()
		await get_tree().process_frame
		assert_int(_drop_total(item_id)).is_equal(1)

	await Helper.dispose_world(self, world)
