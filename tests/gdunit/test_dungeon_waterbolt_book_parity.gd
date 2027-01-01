extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CHEST-DUNGEON-BOOKSHELF-WATERBOLT:
# - Vanilla Dungeon Books tile 50 frameX=90 (style 5, BooksEcho 707) drops WaterBolt
#   (ItemID 165) instead of being hardcoded inside the first Dungeon chest.
# - Normal Books (tile 50 other styles, item Book 149) place as 1x1 small decor on
#   tables/floors, are one-hit tileNoFail targets (CopperPickaxe), and drop Book.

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

func _furniture_nodes(id: String) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == id:
			result.append(node)
	return result

func _drop_count(item_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			count += 1
	return count

func test_dungeon_waterbolt_book_breaks_into_waterbolt() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(player.HasPlacedFurnitureModel("WaterBoltBook")).override_failure_message(
		"WaterBoltBook should be a registered placed model").is_true()
	assert_bool(player.HasPlacedFurnitureModel("Book")).override_failure_message(
		"Book should be a registered placed model").is_true()
	var books := _furniture_nodes("WaterBoltBook")
	assert_int(books.size()).override_failure_message(
		"Compressed Dungeon must place one WaterBoltBook").is_equal(1)
	if books.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var book = books[0]
	assert_bool(book.is_in_group("floor_models")).override_failure_message(
		"WaterBoltBook is a 1x1 Books tile, not a floor model").is_false()
	var visual = book.get_child(0) as MeshInstance3D
	assert_object(visual).override_failure_message(
		"WaterBoltBook should render its shared WaterBolt item mesh").is_not_null()
	if visual != null:
		assert_bool(visual.mesh is ArrayMesh).is_true()
		assert_float(visual.scale.x).override_failure_message(
			"Books visual should shrink the item mesh to a 16px tile").is_equal_approx(0.028125, 0.0001)
	var before := _drop_count("WaterBolt")
	assert_bool(player.HitVoxelWithTool(book.VoxelPos, "CopperPickaxe")).override_failure_message(
		"CopperPickaxe should mine tileNoFail Books tile 50 in one hit").is_true()
	assert_bool(book.is_queued_for_deletion()).override_failure_message(
		"Breaking WaterBoltBook should remove its node").is_true()
	assert_int(_drop_count("WaterBolt")).override_failure_message(
		"WaterBoltBook must drop WaterBolt").is_equal(before + 1)
	await Helper.dispose_world(self, world)

func test_book_item_places_breaks_and_drops_book() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i(4, 4, 4)
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(cell + Vector3i.DOWN, world.GetBlockModel("Stone"))
	tool.set_voxel(cell, 0)
	player.ClearMainInventory()
	player.GiveItem("Book", 1)
	assert_bool(player.SelectItemById("Book")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Book item should place as a Books small-decor tile").is_true()
	assert_int(player.CountInventoryItem("Book")).is_equal(0)
	var placed = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Book" and node.VoxelPos == cell:
			placed = node
			break
	assert_object(placed).override_failure_message("Placed Book decor should exist").is_not_null()
	if placed == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(placed.is_in_group("floor_models")).is_false()
	var before := _drop_count("Book")
	assert_bool(player.HitVoxelWithTool(cell, "CopperPickaxe")).override_failure_message(
		"CopperPickaxe should mine placed Book").is_true()
	assert_bool(placed.is_queued_for_deletion()).override_failure_message(
		"Breaking placed Book should remove its node").is_true()
	assert_int(_drop_count("Book")).override_failure_message(
		"Normal Books tile must drop Book").is_equal(before + 1)
	assert_int(_drop_count("WaterBolt")).override_failure_message(
		"Normal Books tile must not drop WaterBolt").is_equal(0)
	await Helper.dispose_world(self, world)
