extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PYLON-PLACEMENT-SUPPORT:
# Vanilla TileObjectData tile 597 (Style3x4) requires a valid bottom anchor
# (SolidTile/SolidWithTop/SolidSide) before TETeleportationPylon placement.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _pylon_at(world: Node, cell: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("placed_pylon"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and node.VoxelPos == cell:
			return node
	return null

func test_pylon_requires_floor_support_and_free_anchor() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	for x in range(-3, 8):
		for y in range(-3, 5):
			for z in range(-3, 4):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))

	var purity := "TeleportationPylonPurity"
	player.ClearMainInventory()
	player.GiveItem(purity, 1)
	assert_bool(player.SelectItemById(purity)).is_true()
	# No floor anchor below: placement fails and does not consume the item.
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"Pylon without floor support must not place").is_false()
	assert_object(_pylon_at(world, base)).is_null()
	assert_int(int(player.CountInventoryItem(purity))).is_equal(1)

	# A valid solid floor anchor allows placement and consumes the item.
	tool.set_voxel(base + Vector3i.DOWN, stone)
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"Pylon with solid floor support should place").is_true()
	assert_object(_pylon_at(world, base)).is_not_null()
	assert_int(int(player.CountInventoryItem(purity))).is_equal(0)

	# Another family cannot overlap the occupied pylon anchor.
	var jungle := "TeleportationPylonJungle"
	player.ClearMainInventory()
	player.GiveItem(jungle, 1)
	assert_bool(player.SelectItemById(jungle)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"Another pylon family must not overlap an existing pylon anchor").is_false()
	assert_int(int(player.CountInventoryItem(jungle))).is_equal(1)

	# A platform is a valid SolidWithTop/SolidSide floor anchor in vanilla.
	var platform_cell := base + Vector3i(4, 0, 0)
	tool.set_voxel(platform_cell + Vector3i.DOWN,
		int(world.GetBlockModel("WoodPlatform")))
	assert_bool(player.PlaceSelectedBlockAt(platform_cell)).override_failure_message(
		"Pylon should place on a platform floor anchor").is_true()
	assert_object(_pylon_at(world, platform_cell)).is_not_null()
	assert_int(int(player.CountInventoryItem(jungle))).is_equal(0)

	await Helper.dispose_world(self, world)
