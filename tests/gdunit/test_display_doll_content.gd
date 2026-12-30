extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# DISPLAY-DOLL-HAT-RACK-CONTENT runtime coverage:
# - Mannequin/Womannquin (TEDisplayDoll) store head/body/legs/accessories/mount/misc/dye
#   slots with PrefixId; HatRack stores 2 hats + 2 dyes; right-click auto-fits and replaces
# - Occupied DisplayDoll/HatRack are unbreakable (KillTile returns early, no drops)
# - Empty-hand retrieval returns all stored stacks with PrefixId and re-enables breaking
# - Support loss (Framing_CheckTile) kills the entity, drops the furniture item, and does
#   not drop stored contents (vanilla TileEntityType<T>.Kill has no content drop)
# - Multi-slot contents persist through world_state.json round-trip with PrefixId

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

func _main_slot_with_prefix(player: CharacterBody3D, item_id: String, prefix_id: int) -> int:
	for i in range(50):
		if str(player.MainSlotItemForTest(i)) == item_id and int(player.MainSlotPrefixForTest(i)) == prefix_id:
			return i
	return -1

func _clear_stage(world: Node, cx: int, floor_y: int, z: int, half_width: int = 12) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var edit_box := AABB(Vector3(cx - half_width, floor_y - 2, z - 2), Vector3(half_width * 2 + 1, 10, 5))
	for _i in range(360):
		if tool.is_area_editable(edit_box):
			break
		await get_tree().physics_frame
	assert_bool(tool.is_area_editable(edit_box)).override_failure_message(
		"Display doll stage chunk was not editable").is_true()
	tool.mode = VoxelTool.MODE_SET
	tool.value = 0
	tool.do_box(Vector3i(cx - half_width, floor_y, z - 2), Vector3i(cx + half_width, floor_y + 7, z + 2))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(cx - half_width, floor_y - 1, z), Vector3i(cx + half_width, floor_y - 1, z))
	tool = null
	for _i in range(3):
		await get_tree().process_frame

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

func test_display_doll_and_hat_rack_content_breakability_and_retrieval() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 10
	var z: int = base.z + 4
	var cx: int = base.x - 4
	await _clear_stage(world, cx, floor_y, z, 14)

	var mannequin_cell := Vector3i(cx - 10, floor_y, z)
	var woman_cell := Vector3i(cx - 6, floor_y, z)
	var rack_cell := Vector3i(cx - 1, floor_y, z)
	var mannequin := _place_display(world, player, "Mannequin", mannequin_cell)
	var woman := _place_display(world, player, "Womannquin", woman_cell)
	var hat_rack := _place_display(world, player, "HatRack", rack_cell)
	assert_object(mannequin).override_failure_message("Mannequin should place (2x3)").is_not_null()
	assert_object(woman).override_failure_message("Womannquin should place (2x3)").is_not_null()
	assert_object(hat_rack).override_failure_message("HatRack should place (3x4)").is_not_null()
	if mannequin == null or woman == null or hat_rack == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(mannequin.IsMultiSlotDisplayFurniture)).is_true()
	assert_bool(bool(woman.IsMultiSlotDisplayFurniture)).is_true()
	assert_bool(bool(hat_rack.IsMultiSlotDisplayFurniture)).is_true()
	assert_bool(bool(mannequin.HasMultiSlotDisplayContent)).is_false()
	assert_object(mannequin.get_node_or_null("MultiSlotContentVisual")).is_null()

	# 1. Mannequin equip slots: head/body/legs/accessory replacement/mount/misc/dye.
	_select(player, "GoldHelmet", 1, 5)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(0))).is_equal("GoldHelmet")
	assert_int(int(mannequin.MultiSlotPrefixId(0))).is_equal(5)
	assert_int(int(player.CountInventoryItem("GoldHelmet"))).is_equal(0)
	_select(player, "GoldChainmail", 1, 7)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(1))).is_equal("GoldChainmail")
	assert_int(int(mannequin.MultiSlotPrefixId(1))).is_equal(7)
	_select(player, "GoldGreaves", 1, 0)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(2))).is_equal("GoldGreaves")
	_select(player, "Shackle", 1, 3)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(3))).is_equal("Shackle")
	assert_int(int(mannequin.MultiSlotPrefixId(3))).is_equal(3)
	# Same accessory replaces its existing slot and returns the old stack with PrefixId.
	_select(player, "Shackle", 1, 8)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_int(int(mannequin.MultiSlotPrefixId(3))).is_equal(8)
	assert_bool(_main_slot_with_prefix(player, "Shackle", 3) >= 0).override_failure_message(
		"Replaced accessory must return to inventory with prefix 3").is_true()
	_select(player, "SlimySaddle", 1, 0)
	assert_bool(mannequin.TryInteractDisplay(player)).override_failure_message(
		"Mount items are accepted by DisplayDoll equip[8], not accessory slots").is_true()
	assert_str(str(mannequin.MultiSlotItemId(8))).is_equal("SlimySaddle")
	_select(player, "RedDye", 1, 2)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(9))).is_equal("RedDye")
	assert_int(int(mannequin.MultiSlotPrefixId(9))).is_equal(2)
	_select(player, "WoodenSword", 1, 4)
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_str(str(mannequin.MultiSlotItemId(18))).is_equal("WoodenSword")
	assert_int(int(mannequin.MultiSlotPrefixId(18))).is_equal(4)
	assert_bool(bool(mannequin.HasMultiSlotDisplayContent)).is_true()
	var overlay: Node = mannequin.get_node_or_null("MultiSlotContentVisual")
	assert_object(overlay).override_failure_message(
		"Stored DisplayDoll items should create visual overlay").is_not_null()
	if overlay != null:
		assert_int(overlay.get_child_count()).is_equal(6) # head/body/legs/accessory/mount/misc

	# Multi-stack into an occupied slot is a vanilla TryFitting no-op.
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, "WoodenSword", 2, 6)
	assert_bool(player.SelectItemById("WoodenSword")).is_true()
	assert_bool(mannequin.TryInteractDisplay(player)).is_true()
	assert_int(int(mannequin.MultiSlotPrefixId(18))).is_equal(4)
	assert_int(int(player.CountInventoryItem("WoodenSword"))).is_equal(2)

	# 2. HatRack head slots cycle 0/1 and return replaced hats with PrefixId; dyes fill 2/3.
	_select(player, "TopHat", 1, 2)
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_str(str(hat_rack.MultiSlotItemId(0))).is_equal("TopHat")
	assert_int(int(hat_rack.MultiSlotPrefixId(0))).is_equal(2)
	_select(player, "GoldHelmet", 1, 9)
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_str(str(hat_rack.MultiSlotItemId(1))).is_equal("GoldHelmet")
	assert_int(int(hat_rack.MultiSlotPrefixId(1))).is_equal(9)
	_select(player, "TopHat", 1, 6)
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_int(int(hat_rack.MultiSlotPrefixId(0))).is_equal(6)
	assert_bool(_main_slot_with_prefix(player, "TopHat", 2) >= 0).override_failure_message(
		"Replaced hat must return to inventory with prefix 2").is_true()
	_select(player, "RedDye", 1, 1)
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_str(str(hat_rack.MultiSlotItemId(2))).is_equal("RedDye")
	_select(player, "BlueDye", 1, 0)
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_str(str(hat_rack.MultiSlotItemId(3))).is_equal("BlueDye")
	assert_object(hat_rack.get_node_or_null("MultiSlotContentVisual")).is_not_null()
	# Dye slots tint matching visual pieces (DisplayDoll dye[i] -> equip[i], misc uses dye[8];
	# HatRack dye[0..1] -> hat slots 0..1).
	assert_bool(bool(mannequin.MultiSlotVisualIsDyedForTest(0))).override_failure_message(
		"Mannequin head should be tinted by dye slot 9 (RedDye)").is_true()
	assert_bool(bool(mannequin.MultiSlotVisualIsDyedForTest(1))).is_false()
	var red_tint: Color = mannequin.MultiSlotVisualDyeColorForTest(0)
	assert_bool(red_tint.r > 0.9 and red_tint.g < 0.1 and red_tint.b < 0.1).is_true()
	assert_bool(bool(hat_rack.MultiSlotVisualIsDyedForTest(0))).is_true()
	assert_bool(bool(hat_rack.MultiSlotVisualIsDyedForTest(1))).is_true()
	var blue_tint: Color = hat_rack.MultiSlotVisualDyeColorForTest(1)
	assert_bool(blue_tint.b > 0.9 and blue_tint.r < 0.1).is_true()

	# 3. Occupied DisplayDoll/HatRack are unbreakable and drop nothing.
	await _clear_drops()
	assert_bool(player.HitVoxelWithTool(mannequin.VoxelPos, "Picksaw")).override_failure_message(
		"Occupied Mannequin must not be mined").is_false()
	assert_bool(is_instance_valid(mannequin) and not mannequin.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("Mannequin")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(hat_rack.VoxelPos, "Picksaw")).override_failure_message(
		"Occupied HatRack must not be mined").is_false()
	assert_bool(is_instance_valid(hat_rack) and not hat_rack.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("HatRack")).is_equal(0)

	# 4. Empty-hand right-click retrieves every stack with PrefixId and clears content.
	player.ClearMainInventory()
	assert_bool(mannequin.TryInteractDisplay(player)).override_failure_message(
		"Empty hand retrieves DisplayDoll contents").is_true()
	assert_bool(bool(mannequin.HasMultiSlotDisplayContent)).is_false()
	assert_object(mannequin.get_node_or_null("MultiSlotContentVisual")).is_null()
	for expected in [
		["GoldHelmet", 5], ["GoldChainmail", 7], ["GoldGreaves", 0], ["Shackle", 8],
		["SlimySaddle", 0], ["RedDye", 2], ["WoodenSword", 4],
	]:
		assert_bool(_main_slot_with_prefix(player, str(expected[0]), int(expected[1])) >= 0)\
			.override_failure_message("Retrieved %s must keep prefix %d" % [expected[0], expected[1]]).is_true()
	assert_bool(bool(mannequin.IsBreakableDisplayFurniture)).is_true()
	await _clear_drops()
	assert_bool(player.HitVoxelWithTool(mannequin.VoxelPos, "Picksaw")).override_failure_message(
		"Empty Mannequin should now be mineable").is_true()
	assert_bool(mannequin.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("Mannequin")).is_equal(1)

	player.ClearMainInventory()
	assert_bool(hat_rack.TryInteractDisplay(player)).is_true()
	assert_bool(bool(hat_rack.HasMultiSlotDisplayContent)).is_false()
	for expected in [["TopHat", 6], ["GoldHelmet", 9], ["RedDye", 1], ["BlueDye", 0]]:
		assert_bool(_main_slot_with_prefix(player, str(expected[0]), int(expected[1])) >= 0)\
			.override_failure_message("Retrieved %s must keep prefix %d" % [expected[0], expected[1]]).is_true()

	# 5. Support loss kills occupied DisplayDoll, drops Mannequin, and drops no stored items.
	var support_cell := Vector3i(cx + 5, floor_y - 1, z)
	var loss_cell := Vector3i(cx + 5, floor_y, z)
	var loss_doll := _place_display(world, player, "Mannequin", loss_cell)
	assert_object(loss_doll).is_not_null()
	if loss_doll != null:
		assert_bool(loss_doll.SetMultiSlotItemForTest(0, "GoldHelmet", 1, 3)).is_true()
		await _clear_drops()
		player.ClearMainInventory()
		player.SetMainSlotForTest(0, "Picksaw", 1, 0)
		assert_bool(player.HitVoxelWithTool(support_cell, "Picksaw")).override_failure_message(
			"Picksaw should mine DisplayDoll support").is_true()
		assert_str(str(world.GetVoxelBlockId(support_cell))).is_equal("Air")
		assert_bool(loss_doll.is_queued_for_deletion()).override_failure_message(
			"Support loss framing destroys DisplayDoll entity").is_true()
		assert_bool(bool(loss_doll.HasMultiSlotDisplayContent)).override_failure_message(
			"Framing loss kills the tile entity and clears stored slots").is_false()
		assert_int(_drop_total("Mannequin")).override_failure_message(
			"Support loss drops the Mannequin furniture item").is_equal(1)
		assert_int(_drop_total("GoldHelmet")).override_failure_message(
			"Vanilla TEDisplayDoll.Kill/OnRemoved drops no stored items on framing loss").is_equal(0)
		await _clear_drops()

	await Helper.dispose_world(self, world)

func test_display_doll_and_hat_rack_persist_roundtrip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 10
	var z: int = base.z + 4
	var cx: int = base.x - 4
	await _clear_stage(world, cx, floor_y, z, 12)

	var doll_cell := Vector3i(cx - 8, floor_y, z)
	var rack_cell := Vector3i(cx + 1, floor_y, z)
	var doll := _place_display(world, player, "Mannequin", doll_cell)
	var rack := _place_display(world, player, "HatRack", rack_cell)
	assert_object(doll).override_failure_message("Mannequin should place for persistence").is_not_null()
	assert_object(rack).override_failure_message("HatRack should place for persistence").is_not_null()
	if doll == null or rack == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(doll.SetMultiSlotItemForTest(0, "GoldHelmet", 1, 5)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(1, "GoldChainmail", 1, 6)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(8, "SlimySaddle", 1, 0)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(9, "RedDye", 2, 2)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(18, "WoodenSword", 1, 4)).is_true()
	assert_bool(rack.SetMultiSlotItemForTest(0, "TopHat", 1, 3)).is_true()
	assert_bool(rack.SetMultiSlotItemForTest(1, "GoldHelmet", 1, 8)).is_true()
	assert_bool(rack.SetMultiSlotItemForTest(2, "BlueDye", 1, 1)).is_true()
	assert_bool(doll.SetDisplayDollPoseForTest(2)).is_true()
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(
		ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
	assert_bool(state_text.contains("DisplaySlots")).override_failure_message(
		"Saved world state must include multi-slot display data").is_true()
	assert_bool(state_text.contains("GoldChainmail")).is_true()
	assert_bool(state_text.contains("SlimySaddle")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	await get_tree().process_frame
	await get_tree().process_frame
	var found_doll: Node = null
	var found_rack: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.FurnitureId) == "Mannequin" and node.VoxelPos == doll_cell:
			found_doll = node
		elif str(node.FurnitureId) == "HatRack" and node.VoxelPos == rack_cell:
			found_rack = node
	assert_object(found_doll).override_failure_message("Reloaded Mannequin missing").is_not_null()
	assert_object(found_rack).override_failure_message("Reloaded HatRack missing").is_not_null()
	if found_doll != null:
		assert_bool(bool(found_doll.HasMultiSlotDisplayContent)).is_true()
		assert_str(str(found_doll.MultiSlotItemId(0))).is_equal("GoldHelmet")
		assert_int(int(found_doll.MultiSlotPrefixId(0))).is_equal(5)
		assert_str(str(found_doll.MultiSlotItemId(1))).is_equal("GoldChainmail")
		assert_int(int(found_doll.MultiSlotPrefixId(1))).is_equal(6)
		assert_str(str(found_doll.MultiSlotItemId(8))).is_equal("SlimySaddle")
		assert_str(str(found_doll.MultiSlotItemId(9))).is_equal("RedDye")
		assert_int(int(found_doll.MultiSlotAmount(9))).is_equal(2)
		assert_int(int(found_doll.MultiSlotPrefixId(9))).is_equal(2)
		assert_str(str(found_doll.MultiSlotItemId(18))).is_equal("WoodenSword")
		assert_int(int(found_doll.MultiSlotPrefixId(18))).is_equal(4)
		assert_int(int(found_doll.DisplayDollPose)).override_failure_message(
			"Persisted DisplayDoll pose must restore").is_equal(2)
		assert_object(found_doll.get_node_or_null("MultiSlotContentVisual")).override_failure_message(
			"Reloaded occupied DisplayDoll must rebuild its visual overlay").is_not_null()
		assert_bool(player2.HitVoxelWithTool(found_doll.VoxelPos, "Picksaw")).is_false()
	if found_rack != null:
		assert_str(str(found_rack.MultiSlotItemId(0))).is_equal("TopHat")
		assert_int(int(found_rack.MultiSlotPrefixId(0))).is_equal(3)
		assert_str(str(found_rack.MultiSlotItemId(1))).is_equal("GoldHelmet")
		assert_int(int(found_rack.MultiSlotPrefixId(1))).is_equal(8)
		assert_str(str(found_rack.MultiSlotItemId(2))).is_equal("BlueDye")
		assert_int(int(found_rack.MultiSlotPrefixId(2))).is_equal(1)
	player2.ClearMainInventory()
	if found_doll != null:
		assert_bool(found_doll.TryInteractDisplay(player2)).is_true()
		assert_bool(_main_slot_with_prefix(player2, "GoldHelmet", 5) >= 0).is_true()
		assert_bool(_main_slot_with_prefix(player2, "WoodenSword", 4) >= 0).is_true()
	await Helper.dispose_world(self, world2)

func test_multi_slot_display_rejects_favorite_items() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 10
	var z: int = base.z + 4
	var cx: int = base.x - 4
	await _clear_stage(world, cx, floor_y, z, 10)
	var doll_cell := Vector3i(cx - 4, floor_y, z)
	var rack_cell := Vector3i(cx + 3, floor_y, z)
	var doll := _place_display(world, player, "Mannequin", doll_cell)
	var rack := _place_display(world, player, "HatRack", rack_cell)
	assert_object(doll).is_not_null()
	assert_object(rack).is_not_null()
	if doll == null or rack == null:
		await Helper.dispose_world(self, world)
		return

	# Favorited armor rejected by Mannequin TryFitting quick-place.
	_select(player, "GoldHelmet", 1, 5)
	player.SetMainSlotFavoriteForTest(0, true)
	assert_bool(doll.TryInteractDisplay(player)).override_failure_message(
		"Favorited item must not auto-fit into DisplayDoll").is_false()
	assert_bool(bool(doll.HasMultiSlotDisplayContent)).is_false()
	assert_int(int(player.CountInventoryItem("GoldHelmet"))).is_equal(1)

	# Non-favorited armor still fits.
	_select(player, "GoldHelmet", 1, 5)
	assert_bool(doll.TryInteractDisplay(player)).is_true()
	assert_str(str(doll.MultiSlotItemId(0))).is_equal("GoldHelmet")
	assert_int(int(doll.MultiSlotPrefixId(0))).is_equal(5)

	# Favorited accessory rejected while occupied doll keeps existing content.
	_select(player, "Shackle", 1, 8)
	player.SetMainSlotFavoriteForTest(0, true)
	assert_bool(doll.TryInteractDisplay(player)).is_false()
	assert_str(str(doll.MultiSlotItemId(3))).is_equal("")
	assert_int(int(player.CountInventoryItem("Shackle"))).is_equal(1)

	# Favorited hat rejected by HatRack quick-place.
	_select(player, "TopHat", 1, 3)
	player.SetMainSlotFavoriteForTest(0, true)
	assert_bool(rack.TryInteractDisplay(player)).override_failure_message(
		"Favorited hat must not auto-fit into HatRack").is_false()
	assert_str(str(rack.MultiSlotItemId(0))).is_equal("")
	assert_int(int(player.CountInventoryItem("TopHat"))).is_equal(1)

	# Empty-hand retrieval is unaffected by the favorite gate.
	player.ClearMainInventory()
	assert_bool(doll.TryInteractDisplay(player)).is_true()
	assert_bool(bool(doll.HasMultiSlotDisplayContent)).is_false()
	await Helper.dispose_world(self, world)

func test_display_doll_pose_cycle_dyes_and_favorite_ui() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var floor_y: int = base.y + 10
	var z: int = base.z + 4
	var cx: int = base.x - 4
	await _clear_stage(world, cx, floor_y, z, 8)
	var cell := Vector3i(cx - 2, floor_y, z)
	var doll := _place_display(world, player, "Mannequin", cell)
	assert_object(doll).is_not_null()
	if doll == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(doll.SetMultiSlotItemForTest(0, "GoldHelmet", 1, 5)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(18, "WoodenSword", 1, 4)).is_true()

	# Hammer pounds tile 470 -> TEDisplayDoll.TryChangePose cycle.
	assert_bool(player.HitVoxelWithTool(doll.VoxelPos, "WoodenHammer")).is_true()
	assert_int(int(doll.DisplayDollPose)).is_equal(1)
	var overlay: Node3D = doll.get_node_or_null("MultiSlotContentVisual")
	assert_object(overlay).is_not_null()
	if overlay != null:
		assert_bool(overlay.position.y < -0.02).override_failure_message(
			"Sitting pose should lower the display preview").is_true()
	assert_bool(player.HitVoxelWithTool(doll.VoxelPos, "WoodenHammer")).is_true()
	assert_int(int(doll.DisplayDollPose)).is_equal(2)
	overlay = doll.get_node_or_null("MultiSlotContentVisual")
	if overlay != null:
		assert_bool(overlay.position.y > 0.02).is_true()
	assert_bool(player.HitVoxelWithTool(doll.VoxelPos, "WoodenHammer")).is_true()
	assert_int(int(doll.DisplayDollPose)).is_equal(3)
	overlay = doll.get_node_or_null("MultiSlotContentVisual")
	if overlay != null:
		assert_bool(overlay.rotation.y > 0.1).is_true()
	# Misc weapon unlocks Use1..5 poses 4..8, then wraps to Standing 0.
	for expected_pose in [4, 5, 6, 7, 8, 0]:
		assert_bool(player.HitVoxelWithTool(doll.VoxelPos, "WoodenHammer")).is_true()
		assert_int(int(doll.DisplayDollPose)).is_equal(expected_pose)
	# Without a misc weapon Use poses are invalid and next hammer wraps from Walking to Standing.
	doll.SetMultiSlotItemForTest(18, "", 0, 0)
	doll.SetDisplayDollPoseForTest(3)
	# Raw pose 3 + 1 = 4 invalid without misc -> 0.
	assert_bool(player.HitVoxelWithTool(doll.VoxelPos, "WoodenHammer")).is_true()
	assert_int(int(doll.DisplayDollPose)).is_equal(0)

	# Accessory incompatibility integration through MultiSlotFits.
	assert_bool(doll.SetMultiSlotItemForTest(3, "DemonWings", 1, 0)).is_true()
	assert_bool(doll.MultiSlotFits(4, "AngelWings")).override_failure_message(
		"Second wing must collide instead of fitting a free accessory slot").is_false()
	assert_bool(doll.MultiSlotFits(3, "AngelWings")).is_true()
	assert_bool(doll.MultiSlotFits(4, "Shackle")).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(4, "Yoraiz0rWings", 1, 0)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(4, "AmmoCycler4", 1, 0)).is_true()
	assert_bool(doll.SetMultiSlotItemForTest(4, "AmmoCyclerFullInv", 1, 0)).is_true()
	assert_bool(doll.MultiSlotFits(4, "AmmoCyclerFullInv")).is_true() # same slot replacement
	assert_bool(doll.MultiSlotFits(5, "AmmoCyclerFullInv")).is_false()

	# Inventory Alt+Left toggles ItemStack.IsFavorite and shows Inventory_Back10.
	var ui: Control = world.get_node("MainGameUI")
	player.ClearMainInventory()
	player.GiveItem("WoodenSword", 1)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var slot: Control = ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot).is_not_null()
	if slot != null:
		var toggle := InputEventMouseButton.new()
		toggle.button_index = MOUSE_BUTTON_LEFT
		toggle.pressed = true
		toggle.alt_pressed = true
		slot.emit_signal("gui_input", toggle)
		await get_tree().process_frame
		assert_bool(player.MainSlotFavoriteForTest(0)).is_true()
		var bg := slot.get_node_or_null("Bg") as TextureRect
		assert_object(bg).is_not_null()
		if bg != null and bg.texture != null:
			assert_str(bg.texture.resource_path).override_failure_message(
				"Favorited inventory slot should use Inventory_Back10").ends_with("Inventory_Back10.png")
		slot.emit_signal("gui_input", toggle)
		await get_tree().process_frame
		assert_bool(player.MainSlotFavoriteForTest(0)).is_false()
		ui.SetPlayerInventoryOpen(false)
		await get_tree().process_frame
	await Helper.dispose_world(self, world)
