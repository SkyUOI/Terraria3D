extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-STYLIST-HAIR-WINDOW-BATCH:
# - Stylist NPC dialog exposes vanilla GameUI.HairStyle action beside Shop.
# - opens the 534x198 HairStyleBack window with 15 previews per page, 3 HSL color bars,
#   scroll arrows, Buy/Cancel labels, 213 base styles in classic (vanilla unlock list),
#   live preview changes, price formula, cancel restore, buy coin spend and insufficient funds.

const SPAWN_RADIUS := 6.0

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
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

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _press_button(ui: Control, name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _click_hair_bar(ui: Control, bar_name: String, local_x: float) -> bool:
	var bar = ui.find_child(bar_name, true, false) as Control
	if bar == null or not bar.is_visible_in_tree():
		return false
	var down := InputEventMouseButton.new()
	down.button_index = MOUSE_BUTTON_LEFT
	down.pressed = true
	down.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", down)
	await get_tree().process_frame
	var up := InputEventMouseButton.new()
	up.button_index = MOUSE_BUTTON_LEFT
	up.pressed = false
	up.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", up)
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func test_stylist_hair_window_preview_pricing_scroll_cancel_and_buy() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var stylist := _find_npc("Stylist")
	assert_object(stylist).override_failure_message("Missing Stylist NPC").is_not_null()
	if stylist == null:
		await Helper.dispose_world(self, world)
		return
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	var initial_style := int(ui.HairWindowSelectedStyle)
	var initial_color := str(ui.HairWindowSelectedColorHex)
	assert_int(initial_style).is_equal(1)

	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "Stylist")
	assert_object(talked).override_failure_message("Could not talk to Stylist").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	var shop_btn = ui.find_child("Shop", true, false)
	assert_bool(shop_btn != null and shop_btn.is_visible_in_tree()).is_true()
	var hair_btn = ui.find_child("HairStyle", true, false)
	assert_object(hair_btn).override_failure_message("Stylist missing HairStyle action").is_not_null()
	if hair_btn != null:
		assert_bool(hair_btn.is_visible_in_tree()).is_true()
		assert_str(str(hair_btn.text)).is_equal(_tr("Main.GameUI.HairStyle"))
	assert_bool(ui.HairWindowOpen).is_false()

	assert_bool(await _press_button(ui, "HairStyle")).is_true()
	assert_bool(ui.HairWindowOpen).override_failure_message("HairStyle action should open hair window").is_true()
	assert_bool(ui.IsTalking).is_true()
	var dialog = ui.find_child("NpcChat", true, false)
	assert_bool(dialog == null or not dialog.visible).is_true()
	var panel = ui.find_child("HairStyleBack", true, false)
	assert_object(panel).override_failure_message("Missing HairStyleBack panel").is_not_null()
	if panel != null:
		assert_bool(panel.texture != null and panel.texture.resource_path.get_file() == "HairStyleBack.png").is_true()
		assert_int(int(panel.size.x)).is_equal(534)
		assert_int(int(panel.size.y)).is_equal(198)
	assert_int(int(ui.HairWindowStyleCount)).is_equal(213)
	assert_int(int(ui.HairWindowStyleAt(0))).is_equal(0)
	assert_int(int(ui.HairWindowStyleAt(14))).is_equal(14)
	var visible_slots := 0
	for i in range(15):
		var slot = ui.find_child("HairSlot_%d" % i, true, false)
		if slot != null and slot.is_visible_in_tree():
			visible_slots += 1
	assert_int(visible_slots).is_equal(15)
	for bar_name in ["HairHueBar", "HairSaturationBar", "HairLightnessBar"]:
		assert_object(ui.find_child(bar_name, true, false)).override_failure_message("Missing " + bar_name).is_not_null()
	var buy_btn = ui.find_child("HairBuy", true, false)
	var cancel_btn = ui.find_child("HairCancel", true, false)
	assert_object(buy_btn).is_not_null()
	assert_object(cancel_btn).is_not_null()
	assert_bool(ui.find_child("HairPrev", true, false) == null or not ui.find_child("HairPrev", true, false).is_visible_in_tree()).is_true()
	assert_object(ui.find_child("HairNext", true, false)).is_not_null()
	if buy_btn != null:
		assert_str(str(buy_btn.text)).is_equal(_tr("Main.GameUI.Buy"))
	if cancel_btn != null:
		assert_str(str(cancel_btn.text)).is_equal(_tr("Main.GameUI.Cancel"))
	assert_int(int(ui.HairWindowPrice)).is_equal(0)

	# Select slot 5 -> style 5 and price updates.
	assert_bool(await _press_button(ui, "HairSlot_5")).is_true()
	assert_int(int(ui.HairWindowSelectedStyle)).is_equal(6)
	assert_bool(int(ui.HairWindowPrice) > 0).override_failure_message("Style change should cost copper").is_true()
	if buy_btn != null:
		assert_bool(str(buy_btn.text) != _tr("Main.GameUI.Buy")).is_true()

	# Click the hue bar at 25% -> hair color changes and costs color fee too.
	var color_before_bar := str(ui.HairWindowSelectedColorHex)
	assert_bool(await _click_hair_bar(ui, "HairHueBar", 4.0 + 178.0 * 0.25)).is_true()
	assert_bool(str(ui.HairWindowSelectedColorHex) != color_before_bar).override_failure_message(
		"Clicking hair color bar should update HairColorHex").is_true()
	var changed_color := str(ui.HairWindowSelectedColorHex)

	# Cancel restores old style/color, closes conversation and spends nothing.
	assert_bool(await _press_button(ui, "HairCancel")).is_true()
	assert_bool(ui.HairWindowOpen).is_false()
	assert_bool(ui.IsTalking).is_false()
	assert_int(int(ui.HairWindowSelectedStyle)).is_equal(initial_style)
	assert_str(str(ui.HairWindowSelectedColorHex)).is_equal(initial_color)
	assert_int(int(player.TotalCopperCoins)).is_equal(0)

	# Reopen: scroll arrows and wheel operate on 15-style pages.
	talked = await _talk_to(ui, player, "Stylist")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(await _press_button(ui, "HairStyle")).is_true()
	assert_bool(await _press_button(ui, "HairNext")).is_true()
	assert_int(int(ui.HairWindowStart)).is_equal(15)
	assert_int(int(ui.HairWindowStyleAt(0))).is_equal(15)
	assert_object(ui.find_child("HairPrev", true, false)).is_not_null()
	assert_bool(await _press_button(ui, "HairPrev")).is_true()
	assert_int(int(ui.HairWindowStart)).is_equal(0)
	var window_root = ui.find_child("HairWindow", true, false)
	var wheel := InputEventMouseButton.new()
	wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
	wheel.pressed = true
	window_root.emit_signal("gui_input", wheel)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.HairWindowStart)).is_equal(5)
	assert_bool(await _press_button(ui, "HairPrev")).is_true()

	# Insufficient funds keeps window open and does not alter preview/coins.
	assert_bool(await _press_button(ui, "HairSlot_3")).is_true()
	assert_int(int(ui.HairWindowSelectedStyle)).is_equal(4)
	var price_style_only := int(ui.HairWindowPrice)
	assert_bool(price_style_only > 0).is_true()
	assert_bool(await _press_button(ui, "HairBuy")).is_true()
	assert_bool(ui.HairWindowOpen).override_failure_message(
		"Buy without enough copper must leave hair window open").is_true()
	assert_int(int(player.TotalCopperCoins)).is_equal(0)
	assert_bool(await _press_button(ui, "HairCancel")).is_true()
	assert_int(int(ui.HairWindowSelectedStyle)).is_equal(initial_style)
	assert_str(str(ui.HairWindowSelectedColorHex)).is_equal(initial_color)

	# Buy with enough copper: closes window/conversation, keeps style+color, deducts exact price.
	talked = await _talk_to(ui, player, "Stylist")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(await _press_button(ui, "HairStyle")).is_true()
	assert_bool(await _press_button(ui, "HairSlot_4")).is_true()
	assert_bool(await _click_hair_bar(ui, "HairHueBar", 4.0 + 178.0 * 0.75)).is_true()
	var price_to_pay := int(ui.HairWindowPrice)
	assert_bool(price_to_pay > price_style_only).override_failure_message(
		"Changing both style and color should cost more than style only").is_true()
	var bought_color := str(ui.HairWindowSelectedColorHex)
	player.SetCoinPurseCopper(1000000)
	assert_bool(await _press_button(ui, "HairBuy")).is_true()
	assert_bool(ui.HairWindowOpen).is_false()
	assert_bool(ui.IsTalking).is_false()
	assert_int(int(ui.HairWindowSelectedStyle)).is_equal(5)
	assert_str(str(ui.HairWindowSelectedColorHex)).is_equal(bought_color)
	assert_int(int(player.TotalCopperCoins)).is_equal(1000000 - price_to_pay)

	# Zero-price buy (no changes) is disabled like vanilla npcChatFocus1; Cancel closes.
	talked = await _talk_to(ui, player, "Stylist")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(await _press_button(ui, "HairStyle")).is_true()
	assert_int(int(ui.HairWindowPrice)).is_equal(0)
	var zero_buy = ui.find_child("HairBuy", true, false) as Button
	assert_bool(zero_buy != null and zero_buy.disabled).override_failure_message(
		"Zero-price Buy should be disabled").is_true()
	assert_bool(await _press_button(ui, "HairBuy")).is_true()
	assert_bool(ui.HairWindowOpen).override_failure_message(
		"Zero-price Buy press must not close the hair window").is_true()
	assert_bool(await _press_button(ui, "HairCancel")).is_true()
	assert_bool(ui.HairWindowOpen).is_false()
	assert_int(int(player.TotalCopperCoins)).is_equal(1000000 - price_to_pay)

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
