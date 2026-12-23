extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INVENTORY-OVERLAY-VANILLA-PARITY:
# Vanilla Main.DrawInventory / DrawTrashItemSlot / DrawBestiaryIcon / DrawEmoteBubblesButton:
# - Inventory open: Bestiary (498,278) and Emote (534,278) 30x30 logical rects; trash (448,258)
#   44.2 slot; BlockSwap (0,44) 21.6x19.8; Ruler center (10,77) 14x14; TorchSwapper (0,68)
#   23.4x21.6 and pushes Ruler down 24 when unlocked.
# - Shop/chest open: QuickStack/Sort hidden, Bestiary (503,446) and Emote (539,446) stay
#   visible/clickable; trash moves to (453,426) at 52*0.755=39.26.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	return [world, player, ui]

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String) -> bool:
	await _close_ui(ui)
	_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _node(ui: Control, node_name: String) -> Control:
	return ui.find_child(node_name, true, false) as Control

func _logical_rect(ui: Control, node_name: String) -> Rect2:
	var node := _node(ui, node_name)
	assert_object(node).override_failure_message("Missing control " + node_name).is_not_null()
	if node == null:
		return Rect2()
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

func _assert_rect(ui: Control, node_name: String, expected_pos: Vector2, expected_size: Vector2, label: String) -> void:
	var rect := _logical_rect(ui, node_name)
	assert_bool(rect.position.distance_to(expected_pos) < 0.85).override_failure_message(
		"%s %s position %s != %s" % [label, node_name, str(rect.position), str(expected_pos)]).is_true()
	assert_bool(rect.size.distance_to(expected_size) < 0.85).override_failure_message(
		"%s %s size %s != %s" % [label, node_name, str(rect.size), str(expected_size)]).is_true()

func test_inventory_and_shop_overlay_matches_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	_assert_rect(ui, "BestiaryButton", Vector2(498, 278), Vector2(30, 30), "inventory")
	_assert_rect(ui, "EmoteButton", Vector2(534, 278), Vector2(30, 30), "inventory")
	_assert_rect(ui, "TrashSlot", Vector2(448, 258), Vector2(44.2, 44.2), "inventory")
	_assert_rect(ui, "QuickStack", Vector2(498, 244), Vector2(32, 30), "inventory")
	_assert_rect(ui, "SortInventory", Vector2(534, 244), Vector2(30, 30), "inventory")
	_assert_rect(ui, "BlockSwap", Vector2(0, 44), Vector2(21.6, 19.8), "inventory")
	_assert_rect(ui, "Ruler", Vector2(3, 70), Vector2(14, 14), "inventory")
	assert_bool(_node(ui, "TorchTypeSwapper").is_visible_in_tree()).override_failure_message(
		"TorchTypeSwapper must stay hidden until Torch God's Favor").is_false()

	# Torch God's Favor unlocks torch swap at (0,68) and pushes info icons down by 24.
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	player.SelectItemById("TorchGodsFavor")
	player.UseSelectedItem()
	ui.SetPlayerInventoryOpen(false)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	assert_bool(_node(ui, "TorchTypeSwapper").is_visible_in_tree()).override_failure_message(
		"TorchTypeSwapper should show after unlock").is_true()
	_assert_rect(ui, "TorchTypeSwapper", Vector2(0, 68), Vector2(23.4, 21.6), "torch swap")
	_assert_rect(ui, "Ruler", Vector2(3, 94), Vector2(14, 14), "torch swap")

	# Shop open: QuickStack/Sort hidden, Bestiary/Emote remain visible and move down 168.
	assert_bool(await _open_shop(ui, player, "Merchant")).override_failure_message(
		"Could not open Merchant").is_true()
	assert_bool(_node(ui, "QuickStack").is_visible_in_tree()).override_failure_message(
		"QuickStack must hide in shop overlay").is_false()
	assert_bool(_node(ui, "SortInventory").is_visible_in_tree()).override_failure_message(
		"SortInventory must hide in shop overlay").is_false()
	var book := _node(ui, "BestiaryButton")
	var emote := _node(ui, "EmoteButton")
	assert_bool(book.is_visible_in_tree()).override_failure_message(
		"BestiaryButton must remain visible in shop overlay").is_true()
	assert_bool(emote.is_visible_in_tree()).override_failure_message(
		"EmoteButton must remain visible in shop overlay").is_true()
	_assert_rect(ui, "BestiaryButton", Vector2(503, 446), Vector2(30, 30), "shop")
	_assert_rect(ui, "EmoteButton", Vector2(539, 446), Vector2(30, 30), "shop")
	_assert_rect(ui, "TrashSlot", Vector2(453, 426), Vector2(39.26, 39.26), "shop")

	# Bestiary button stays functional while the shop is open.
	book.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(_node(ui, "Bestiary").visible).override_failure_message(
		"Bestiary should open from shop overlay").is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	assert_bool(ui.ShopOpen).override_failure_message(
		"Closing Bestiary via Esc must keep the shop open").is_true()

	await _close_ui(ui)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	assert_bool(_node(ui, "QuickStack").is_visible_in_tree()).override_failure_message(
		"QuickStack must return after closing shop").is_true()
	assert_bool(_node(ui, "SortInventory").is_visible_in_tree()).override_failure_message(
		"SortInventory must return after closing shop").is_true()
	_assert_rect(ui, "BestiaryButton", Vector2(498, 278), Vector2(30, 30), "restored")
	_assert_rect(ui, "EmoteButton", Vector2(534, 278), Vector2(30, 30), "restored")
	_assert_rect(ui, "TrashSlot", Vector2(448, 258), Vector2(44.2, 44.2), "restored")
	await Helper.dispose_world(self, world)
