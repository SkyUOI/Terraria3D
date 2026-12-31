extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PYLON-SUPPORT-FRAME:
# Vanilla TETeleportationPylon.Framing_CheckTile destroys a pylon and drops its
# item when its floor support is lost; replacing support with another solid keeps it.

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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _pylon_at(world: Node, cell: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("placed_pylon"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and node.VoxelPos == cell:
			return node
	return null

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func test_pylon_floor_support_loss_and_replacement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	for x in range(-3, 4):
		for y in range(-3, 5):
			for z in range(-3, 4):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	tool.set_voxel(base + Vector3i.DOWN, stone)

	var item_id := "TeleportationPylonPurity"
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"Pylon should place on supported floor").is_true()
	var pylon := _pylon_at(world, base)
	assert_object(pylon).is_not_null()
	if pylon == null:
		await Helper.dispose_world(self, world)
		return

	# Replacing the support floor with another solid keeps the pylon framed.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.GiveItem("DirtBlock", 5)
	assert_bool(player.SelectItemById("DirtBlock")).is_true()
	assert_bool(player.ReplaceBlockAt(base + Vector3i.DOWN)).override_failure_message(
		"Support floor replacement should succeed").is_true()
	assert_str(str(world.GetVoxelBlockId(base + Vector3i.DOWN))).is_equal("Dirt")
	assert_bool(not pylon.is_queued_for_deletion()).override_failure_message(
		"Solid floor replacement must keep the pylon").is_true()
	assert_int(_drop_total(item_id)).is_equal(0)

	# Breaking the support floor removes the pylon and drops its item.
	assert_bool(player.HitVoxelWithTool(base + Vector3i.DOWN, "Picksaw")).is_true()
	assert_int(int(world.GetVoxelModel(base + Vector3i.DOWN))).is_equal(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(pylon) or pylon.is_queued_for_deletion()).override_failure_message(
		"Pylon must be removed when its floor support is lost").is_true()
	assert_int(_drop_total(item_id)).override_failure_message(
		"Support-loss pylon removal must drop one pylon item").is_equal(1)
	await Helper.dispose_world(self, world)
