extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-DISPLAY-FURNITURE-CONTENT runtime coverage:
# - ItemFrame/DeadCellsDisplayJar accept any nonempty stack; WeaponRack accepts weapons/tools,
#   fishing poles and vanilla CanBePlacedOnWeaponRacks extras (Bomb); FoodPlatter accepts food
# - Right-click interaction stores one item preserving PrefixId, drops replaced contents,
#   consumes one from stack, drops on retrieve, and shows/hides DisplayContentVisual
# - Mining an occupied single-slot display drops its content with PrefixId and leaves the
#   furniture intact; the next mine destroys it and drops the furniture item
# - Floor support loss drops both stored content and furniture

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.get_node("SpawnManager").set_physics_process(false)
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

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _drops_of(item_id: String) -> Array:
	var out := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			out.append(node)
	return out

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in _drops_of(item_id):
		total += int(node.Amount)
	return total

func _drop_prefix(item_id: String) -> int:
	for node in _drops_of(item_id):
		return int(node.PrefixId)
	return -1

func _place_display(world: Node, player: CharacterBody3D, item_id: String, cell: Vector3i) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	return null

func _select(player: CharacterBody3D, item_id: String, amount: int = 1, prefix: int = 0) -> void:
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest(item_id, amount, prefix)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func test_display_furniture_interaction_and_mining_content_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 10
	var z: int = base.z + 4
	var cx: int = base.x - 4
	var edit_box := AABB(Vector3(cx - 12, floor_y - 2, z - 4), Vector3(34, 11, 9))
	for _i in range(360):
		if tool.is_area_editable(edit_box):
			break
		await get_tree().physics_frame
	assert_bool(tool.is_area_editable(edit_box)).override_failure_message(
		"Display furniture stage chunk was not editable").is_true()
	tool.mode = VoxelTool.MODE_SET
	tool.value = 0
	tool.do_box(Vector3i(cx - 11, floor_y, z - 4), Vector3i(cx + 21, floor_y + 7, z + 4))
	var stone := int(world.GetBlockModel("Stone"))
	tool.value = stone
	tool.do_box(Vector3i(cx - 11, floor_y - 1, z - 4), Vector3i(cx + 21, floor_y - 1, z + 4))

	var frame_cell := Vector3i(cx - 8, floor_y, z)
	var frame_replace_cell := Vector3i(cx - 4, floor_y, z)
	var jar_cell := Vector3i(cx, floor_y, z)
	var weapon_cell := Vector3i(cx + 4, floor_y, z)
	var food_cell := Vector3i(cx + 9, floor_y, z)
	var pedestal_cell := Vector3i(cx + 14, floor_y, z)

	# 1. ItemFrame: place with PrefixId, replace drops old + keeps new, retrieve drops new.
	var frame := _place_display(world, player, "ItemFrame", frame_replace_cell)
	assert_object(frame).override_failure_message("ItemFrame should place").is_not_null()
	if frame != null:
		assert_bool(bool(frame.IsDisplayFurniture)).is_true()
		assert_bool(bool(frame.HasDisplayContent)).is_false()
		_select(player, "WoodenSword", 1, 4)
		await _clear_drops()
		assert_bool(frame.TryInteractDisplay(player)).override_failure_message(
			"ItemFrame should accept a held stack").is_true()
		assert_str(str(frame.DisplayContentItemId)).is_equal("WoodenSword")
		assert_int(int(frame.DisplayContentPrefixId)).is_equal(4)
		assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(0)
		assert_object(frame.get_node_or_null("DisplayContentVisual")).override_failure_message(
			"Stored display item should create a visible overlay").is_not_null()

		_select(player, "Apple", 2, 0)
		assert_bool(frame.TryInteractDisplay(player)).is_true()
		assert_int(_drop_total("WoodenSword")).is_equal(1)
		assert_int(_drop_prefix("WoodenSword")).override_failure_message(
			"Replacing ItemFrame content must preserve old PrefixId").is_equal(4)
		assert_str(str(frame.DisplayContentItemId)).is_equal("Apple")
		assert_int(int(player.CountInventoryItem("Apple"))).is_equal(1)
		await _clear_drops()

		player.ClearMainInventory()
		assert_bool(frame.TryInteractDisplay(player)).override_failure_message(
			"Empty hand should retrieve stored ItemFrame content").is_true()
		assert_int(_drop_total("Apple")).is_equal(1)
		assert_bool(bool(frame.HasDisplayContent)).is_false()
		assert_object(frame.get_node_or_null("DisplayContentVisual")).is_null()
		await _clear_drops()

	# 2. DeadCellsDisplayJar accepts any stack and preserves PrefixId through retrieval.
	var jar := _place_display(world, player, "DeadCellsDisplayJar", jar_cell)
	assert_object(jar).override_failure_message("DeadCellsDisplayJar should place").is_not_null()
	if jar != null:
		_select(player, "WoodenSword", 1, 7)
		assert_bool(jar.TryInteractDisplay(player)).is_true()
		assert_str(str(jar.DisplayContentItemId)).is_equal("WoodenSword")
		assert_int(int(jar.DisplayContentPrefixId)).is_equal(7)
		player.ClearMainInventory()
		assert_bool(jar.TryInteractDisplay(player)).is_true()
		assert_int(_drop_prefix("WoodenSword")).override_failure_message(
			"DisplayJar retrieval must preserve PrefixId").is_equal(7)
		assert_bool(bool(jar.HasDisplayContent)).is_false()
		await _clear_drops()

	# 3. WeaponRack fit: Apple/Dirt rejected, WoodenSword/Bomb/WoodFishingPole accepted.
	var rack := _place_display(world, player, "WeaponRack", weapon_cell)
	assert_object(rack).override_failure_message("WeaponRack should place").is_not_null()
	if rack != null:
		_select(player, "Apple", 1, 0)
		assert_bool(rack.TryInteractDisplay(player)).override_failure_message(
			"WeaponRack must reject food").is_false()
		assert_bool(bool(rack.HasDisplayContent)).is_false()
		assert_int(int(player.CountInventoryItem("Apple"))).is_equal(1)
		_select(player, "DirtBlock", 1, 0)
		assert_bool(rack.TryInteractDisplay(player)).is_false()

		_select(player, "WoodenSword", 1, 4)
		assert_bool(rack.TryInteractDisplay(player)).is_true()
		assert_str(str(rack.DisplayContentItemId)).is_equal("WoodenSword")
		assert_int(int(rack.DisplayContentPrefixId)).is_equal(4)
		assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(0)
		await _clear_drops()

		_select(player, "Bomb", 1, 0)
		assert_bool(rack.TryInteractDisplay(player)).override_failure_message(
			"Vanilla CanBePlacedOnWeaponRacks item 166 Bomb should fit").is_true()
		assert_str(str(rack.DisplayContentItemId)).is_equal("Bomb")
		assert_int(_drop_total("WoodenSword")).is_equal(1)
		assert_int(_drop_prefix("WoodenSword")).is_equal(4)
		await _clear_drops()

		_select(player, "WoodFishingPole", 1, 0)
		assert_bool(rack.TryInteractDisplay(player)).is_true()
		assert_str(str(rack.DisplayContentItemId)).is_equal("WoodFishingPole")
		assert_int(_drop_total("Bomb")).is_equal(1)
		await _clear_drops()

		player.ClearMainInventory()
		assert_bool(rack.TryInteractDisplay(player)).is_true()
		assert_int(_drop_total("WoodFishingPole")).is_equal(1)
		assert_bool(bool(rack.HasDisplayContent)).is_false()
		await _clear_drops()

	# 4. FoodPlatter fit: Sword rejected, Apple/BowlofSoup accepted and retrieved.
	var platter := _place_display(world, player, "FoodPlatter", food_cell)
	assert_object(platter).override_failure_message("FoodPlatter should place").is_not_null()
	if platter != null:
		_select(player, "WoodenSword", 1, 0)
		assert_bool(platter.TryInteractDisplay(player)).override_failure_message(
			"FoodPlatter must reject non-food").is_false()
		assert_bool(bool(platter.HasDisplayContent)).is_false()
		_select(player, "Apple", 1, 3)
		assert_bool(platter.TryInteractDisplay(player)).is_true()
		assert_str(str(platter.DisplayContentItemId)).is_equal("Apple")
		assert_int(int(platter.DisplayContentPrefixId)).is_equal(3)
		await _clear_drops()
		_select(player, "WoodenSword", 1, 0)
		assert_bool(platter.TryInteractDisplay(player)).override_failure_message(
			"Holding a non-food item should retrieve platter contents").is_true()
		assert_int(_drop_total("Apple")).is_equal(1)
		assert_int(_drop_prefix("Apple")).is_equal(3)
		assert_bool(bool(platter.HasDisplayContent)).is_false()
		await _clear_drops()
		_select(player, "BowlofSoup", 1, 0)
		assert_bool(platter.TryInteractDisplay(player)).is_true()
		assert_str(str(platter.DisplayContentItemId)).is_equal("BowlofSoup")
		await _clear_drops()

	# 5. Mining occupied ItemFrame drops content and keeps frame; second mine removes frame.
	var mined_frame := _place_display(world, player, "ItemFrame", frame_cell)
	assert_object(mined_frame).override_failure_message("Mining ItemFrame should place").is_not_null()
	if mined_frame != null:
		assert_bool(mined_frame.SetDisplayContentForTest("WoodenSword", 5)).is_true()
		await _clear_drops()
		assert_bool(player.HitVoxelWithTool(frame_cell, "Picksaw")).override_failure_message(
			"Occupied display KillTile returns before removing furniture").is_false()
		assert_bool(is_instance_valid(mined_frame) and not mined_frame.is_queued_for_deletion()).is_true()
		assert_int(_drop_total("WoodenSword")).is_equal(1)
		assert_int(_drop_prefix("WoodenSword")).override_failure_message(
			"Mining display content must preserve PrefixId").is_equal(5)
		assert_bool(bool(mined_frame.HasDisplayContent)).is_false()
		assert_int(_drop_total("ItemFrame")).is_equal(0)
		await _clear_drops()
		assert_bool(player.HitVoxelWithTool(frame_cell, "Picksaw")).override_failure_message(
			"Second mine should destroy the empty ItemFrame").is_true()
		assert_bool(mined_frame.is_queued_for_deletion()).is_true()
		assert_int(_drop_total("ItemFrame")).is_equal(1)
		await _clear_drops()

	# 6. Support loss drops stored content and furniture, and removes the display node.
	# ItemFrame is a 2-wide floor model (vanilla Style2x2), so both anchor cells need support.
	tool.set_voxel(pedestal_cell, stone)
	tool.set_voxel(pedestal_cell + Vector3i.RIGHT, stone)
	var supported_frame := _place_display(world, player, "ItemFrame", pedestal_cell + Vector3i.UP)
	assert_object(supported_frame).override_failure_message(
		"ItemFrame on stone pedestal should place").is_not_null()
	if supported_frame != null:
		assert_bool(supported_frame.SetDisplayContentForTest("WoodenSword", 6)).is_true()
		await _clear_drops()
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.HitVoxelWithTool(pedestal_cell, "Picksaw")).override_failure_message(
			"Picksaw should mine the stone support").is_true()
		assert_str(str(world.GetVoxelBlockId(pedestal_cell))).is_equal("Air")
		assert_bool(supported_frame.is_queued_for_deletion()).override_failure_message(
			"Support loss must remove the display furniture").is_true()
		assert_int(_drop_total("WoodenSword")).is_equal(1)
		assert_int(_drop_prefix("WoodenSword")).override_failure_message(
			"Support-loss content drop must preserve PrefixId").is_equal(6)
		assert_int(_drop_total("ItemFrame")).is_equal(1)
		await _clear_drops()

	tool = null
	await Helper.dispose_world(self, world)

func test_display_furniture_content_persists_roundtrip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 6
	var z: int = base.z + 4
	var x: int = base.x + 3
	var edit_box := AABB(Vector3(x - 4, floor_y - 2, z - 3), Vector3(16, 8, 7))
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(360):
		if tool.is_area_editable(edit_box):
			break
		await get_tree().physics_frame
	assert_bool(tool.is_area_editable(edit_box)).override_failure_message(
		"Persistence stage chunk was not editable").is_true()
	tool.mode = VoxelTool.MODE_SET
	tool.value = 0
	tool.do_box(Vector3i(x - 3, floor_y, z - 3), Vector3i(x + 8, floor_y + 5, z + 3))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(x - 3, floor_y - 1, z - 3), Vector3i(x + 8, floor_y - 1, z + 3))
	var frame_cell := Vector3i(x, floor_y, z)
	var rack_cell := Vector3i(x + 4, floor_y, z)
	var frame := _place_display(world, player, "ItemFrame", frame_cell)
	var rack := _place_display(world, player, "WeaponRack", rack_cell)
	assert_object(frame).override_failure_message("ItemFrame should place").is_not_null()
	assert_object(rack).override_failure_message("WeaponRack should place").is_not_null()
	if frame != null:
		assert_bool(frame.SetDisplayContentForTest("TerraBlade", 5)).is_true()
	if rack != null:
		assert_bool(rack.SetDisplayContentForTest("CopperPickaxe", 4)).is_true()
	tool = null
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(
		ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("TerraBlade")).override_failure_message(
		"Saved world state must include ItemFrame content").is_true()
	assert_bool(state_text.contains("CopperPickaxe")).override_failure_message(
		"Saved world state must include WeaponRack content").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	await get_tree().process_frame
	await get_tree().process_frame
	var found_frame := false
	var found_rack := false
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.FurnitureId) == "ItemFrame" and node.VoxelPos == frame_cell:
			found_frame = true
			assert_str(str(node.DisplayContentItemId)).is_equal("TerraBlade")
			assert_int(int(node.DisplayContentPrefixId)).is_equal(5)
			assert_bool(bool(node.HasDisplayContent)).is_true()
			assert_object(node.get_node_or_null("DisplayContentVisual")).override_failure_message(
				"Restored display content must create its visual overlay").is_not_null()
		elif str(node.FurnitureId) == "WeaponRack" and node.VoxelPos == rack_cell:
			found_rack = true
			assert_str(str(node.DisplayContentItemId)).is_equal("CopperPickaxe")
			assert_int(int(node.DisplayContentPrefixId)).is_equal(4)
			assert_bool(bool(node.HasDisplayContent)).is_true()
	assert_bool(found_frame).override_failure_message("Reloaded ItemFrame missing").is_true()
	assert_bool(found_rack).override_failure_message("Reloaded WeaponRack missing").is_true()
	await Helper.dispose_world(self, world2)

func test_display_furniture_favorite_and_item_time_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 8
	var z: int = base.z + 4
	var cx: int = base.x - 2
	var tool = world.Terrain.get_voxel_tool()
	var edit_box := AABB(Vector3(cx - 4, floor_y - 2, z - 3), Vector3(12, 10, 7))
	for _i in range(360):
		if tool.is_area_editable(edit_box):
			break
		await get_tree().physics_frame
	assert_bool(tool.is_area_editable(edit_box)).is_true()
	tool.mode = VoxelTool.MODE_SET
	tool.value = 0
	tool.do_box(Vector3i(cx - 3, floor_y, z - 3), Vector3i(cx + 7, floor_y + 5, z + 3))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(cx - 3, floor_y - 1, z), Vector3i(cx + 7, floor_y - 1, z))
	var frame := _place_display(world, player, "ItemFrame", Vector3i(cx, floor_y, z))
	assert_object(frame).is_not_null()
	if frame == null:
		tool = null
		await Helper.dispose_world(self, world)
		return

	# 1. Favorited fitting item on empty frame: no placement, item stays in inventory.
	_select(player, "WoodenSword", 1, 4)
	player.SetMainSlotFavoriteForTest(0, true)
	assert_bool(player.MainSlotFavoriteForTest(0)).is_true()
	assert_bool(frame.TryInteractDisplay(player)).override_failure_message(
		"Favorited item cannot be placed in ItemFrame").is_false()
	assert_bool(bool(frame.HasDisplayContent)).is_false()
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(1)

	# 2. ItemTimeIsZero gate on empty frame: fitting item does nothing during use-time.
	_select(player, "WoodenSword", 1, 4)
	player.SetUseCooldownForTest(0.5)
	assert_bool(player.ItemTimeIsZeroForTest).is_false()
	assert_bool(frame.TryInteractDisplay(player)).is_true()
	assert_bool(bool(frame.HasDisplayContent)).override_failure_message(
		"Item use-time gate must block frame placement").is_false()
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(1)
	player.SetUseCooldownForTest(0.0)
	assert_bool(player.ItemTimeIsZeroForTest).is_true()
	assert_bool(frame.TryInteractDisplay(player)).is_true()
	assert_str(str(frame.DisplayContentItemId)).is_equal("WoodenSword")
	assert_int(int(frame.DisplayContentPrefixId)).is_equal(4)
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(0)

	# 3. ItemTimeIsZero gate on occupied frame: fitting item neither replaces nor retrieves.
	_select(player, "Apple", 1, 0)
	player.SetUseCooldownForTest(0.5)
	assert_bool(frame.TryInteractDisplay(player)).is_true()
	assert_str(str(frame.DisplayContentItemId)).override_failure_message(
		"Item use-time gate must not retrieve/replace occupied frame").is_equal("WoodenSword")
	assert_int(int(player.CountInventoryItem("Apple"))).is_equal(1)
	player.SetUseCooldownForTest(0.0)

	# 4. Favorited fitting item on occupied frame falls through to vanilla retrieve branch.
	player.SetMainSlotFavoriteForTest(0, true)
	await _clear_drops()
	assert_bool(frame.TryInteractDisplay(player)).is_true()
	assert_bool(bool(frame.HasDisplayContent)).override_failure_message(
		"Favorited item should retrieve existing frame content, not place").is_false()
	assert_int(_drop_total("WoodenSword")).is_equal(1)
	assert_int(_drop_prefix("WoodenSword")).is_equal(4)
	assert_int(int(player.CountInventoryItem("Apple"))).is_equal(1)
	await _clear_drops()
	tool = null
	await Helper.dispose_world(self, world)
