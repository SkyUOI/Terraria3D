extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-ITEM-TOOLTIP-VANILLA-PARITY:
# Vanilla Main.MouseText / MouseText_DrawItemTooltip / Utils.DrawInvBG:
# - panel origin cursor + (14,13), or +(48,13) while an item is held;
# - clamp text at screen - size - 18 => panel right -4 / bottom -14;
# - DrawInvBG color = Color(23,25,81,255) * 0.925f;
# - MouseText lines stack with num3=0, panel = (maxTextW+28, sumLineH+13);
# - Sell price / Buy price / No value lines and prefix modifier colors.

const LINE_NAMES := ["TooltipText", "TooltipBonus", "TooltipPenalty", "TooltipPrice"]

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	get_tree().root.push_input(ev, true)

func _push_click(pos: Vector2) -> void:
	_push_motion(pos)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)

func _open_inventory(ui: Control) -> void:
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame

func _slot_center(ui: Control, index: int) -> Vector2:
	var slot := ui.find_child("InvSlot_%d" % index, true, false) as Control
	assert_object(slot).override_failure_message("Missing InvSlot_%d" % index).is_not_null()
	return slot.get_global_rect().get_center() if slot != null else Vector2.ZERO

func _node_center(ui: Control, node_name: String) -> Vector2:
	var node := ui.find_child(node_name, true, false) as Control
	assert_object(node).override_failure_message("Missing " + node_name).is_not_null()
	return node.get_global_rect().get_center() if node != null else Vector2.ZERO

func _hover_named(ui: Control, node_name: String) -> Control:
	_push_motion(_node_center(ui, node_name))
	await get_tree().process_frame
	await get_tree().process_frame
	return ui.find_child("Tooltip", true, false) as Control

func _hover_slot(ui: Control, index: int) -> Control:
	return await _hover_named(ui, "InvSlot_%d" % index)

func _expected_panel_pos(hud: Control, cursor: Vector2, size: Vector2, held: bool) -> Vector2:
	var pos := cursor + (Vector2(48.0, 13.0) if held else Vector2(14.0, 13.0))
	pos.x = minf(pos.x, hud.size.x - size.x - 4.0)
	pos.y = minf(pos.y, hud.size.y - size.y - 14.0)
	return pos.round()

func _assert_color(actual: Color, expected: Color, label: String) -> void:
	assert_bool(actual.is_equal_approx(expected)).override_failure_message(
		"%s color %s != %s" % [label, str(actual), str(expected)]).is_true()

func _assert_tooltip_geometry(ui: Control, hud: Control, tip: Control, held: bool, label: String, cursor: Vector2) -> void:
	var expected := _expected_panel_pos(hud, cursor, tip.size, held)
	assert_bool(tip.position.distance_to(expected) < 0.55).override_failure_message(
		"%s panel position %s != %s (cursor %s, size %s)" % [
			label, str(tip.position), str(expected), str(cursor), str(tip.size)]).is_true()
	# Panel = (max text width + 28, sum visible Mouse_Text line heights + 13).
	var width := 0.0
	var height := 0.0
	for child_name in LINE_NAMES:
		var lbl := tip.find_child(child_name, false, false) as Label
		assert_object(lbl).override_failure_message("Missing %s" % child_name).is_not_null()
		if lbl == null or not lbl.visible:
			continue
		assert_int(lbl.get_theme_constant("line_spacing")).override_failure_message(
			"%s line_spacing must be vanilla num3=0" % child_name).is_equal(0)
		assert_int(lbl.get_theme_font_size("font_size")).override_failure_message(
			"%s must use Mouse_Text 18px" % child_name).is_equal(18)
		width = maxf(width, lbl.size.x)
		height += lbl.size.y
		if child_name == "TooltipText":
			assert_bool(lbl.position.is_equal_approx(Vector2(14.0, 9.0))).override_failure_message(
				"TooltipText must start at panel + (14,9)").is_true()
	assert_bool(absf(tip.size.x - (width + 28.0)) <= 0.55).override_failure_message(
		"%s panel width %.2f != text %.2f + 28" % [label, tip.size.x, width]).is_true()
	assert_bool(absf(tip.size.y - (height + 13.0)) <= 0.55).override_failure_message(
		"%s panel height %.2f != lines %.2f + 13" % [label, tip.size.y, height]).is_true()

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking or ui.ShopOpen:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_merchant_shop(ui: Control, player: CharacterBody3D) -> bool:
	await _close_ui(ui)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var merchant: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "Merchant":
				merchant = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if merchant == null:
		return false
	merchant.velocity = Vector3.ZERO
	if merchant.has_node("Ai"):
		merchant.get_node("Ai").set_physics_process(false)
	merchant.set_physics_process(false)
	merchant.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(merchant.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func test_item_tooltip_layout_background_colors_held_and_price_lines() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	assert_object(hud).override_failure_message("Missing VanillaHudRoot").is_not_null()
	if hud == null:
		await Helper.dispose_world(self, world)
		return
	await _close_ui(ui)
	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	await _open_inventory(ui)
	var tip := await _hover_slot(ui, 0) as Control
	assert_object(tip).override_failure_message("Tooltip missing").is_not_null()
	if tip == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(tip.is_visible_in_tree()).override_failure_message("Tooltip must show on slot hover").is_true()

	# Utils.DrawInvBG background: Color(23,25,81,255) * 0.925f multiplies RGB and A.
	var bg := tip.find_child("TooltipBackground", false, false) as NinePatchRect
	assert_object(bg).override_failure_message("Missing TooltipBackground").is_not_null()
	if bg != null:
		_assert_color(bg.modulate, Color(23.0 / 255.0, 25.0 / 255.0, 81.0 / 255.0, 1.0) * 0.925, "tooltip background")
	_assert_tooltip_geometry(ui, hud, tip, false, "unheld item", _slot_center(ui, 0) / hud.scale.x)

	# Prefix modifiers: positive green (120,190,120), negative (190,120,120).
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 20)).override_failure_message("Could not equip Warding Shackle").is_true()
	await _open_inventory(ui)
	var tip_bonus := await _hover_named(ui, "EquipSlot_3") as Control
	var bonus_lbl := tip_bonus.find_child("TooltipBonus", false, false) as Label if tip_bonus != null else null
	var pen_lbl := tip_bonus.find_child("TooltipPenalty", false, false) as Label if tip_bonus != null else null
	assert_bool(bonus_lbl != null and bonus_lbl.visible).override_failure_message("Warding prefix should show positive modifier").is_true()
	assert_bool(pen_lbl != null and not pen_lbl.visible).is_true()
	if bonus_lbl != null:
		_assert_color(bonus_lbl.get_theme_color("font_color"), Color(120.0 / 255.0, 190.0 / 255.0, 120.0 / 255.0), "bonus modifier")
	_assert_tooltip_geometry(ui, hud, tip_bonus, false, "positive prefix", _node_center(ui, "EquipSlot_3") / hud.scale.x)
	player.ClearEquippedGear()
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 9)).override_failure_message("Could not equip Broken Shackle").is_true()
	await _open_inventory(ui)
	var tip_pen := await _hover_named(ui, "EquipSlot_3") as Control
	var bonus2 := tip_pen.find_child("TooltipBonus", false, false) as Label if tip_pen != null else null
	var pen2 := tip_pen.find_child("TooltipPenalty", false, false) as Label if tip_pen != null else null
	assert_bool(pen2 != null and pen2.visible).override_failure_message("Broken prefix should show negative modifier").is_true()
	assert_bool(bonus2 != null and not bonus2.visible).is_true()
	if pen2 != null:
		_assert_color(pen2.get_theme_color("font_color"), Color(190.0 / 255.0, 120.0 / 255.0, 120.0 / 255.0), "penalty modifier")
		_assert_tooltip_geometry(ui, hud, tip_pen, false, "negative prefix", _node_center(ui, "EquipSlot_3") / hud.scale.x)
	player.ClearEquippedGear()
	await _open_inventory(ui)

	# Held item adds +34px (panel +14 -> +48) to MouseTextInner X.
	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	player.GiveItem("DirtBlock", 1)
	await _open_inventory(ui)
	await _hover_slot(ui, 0)
	_push_click(_slot_center(ui, 0))
	await get_tree().process_frame
	await get_tree().process_frame
	var tip_held := await _hover_slot(ui, 1) as Control
	assert_object(tip_held).is_not_null()
	if tip_held != null:
		assert_bool(tip_held.is_visible_in_tree()).is_true()
		var text_lbl := tip_held.find_child("TooltipText", false, false) as Label
		assert_bool(text_lbl != null and text_lbl.text.contains(_tr("Items.ItemName.DirtBlock"))).override_failure_message(
			"Held-item tooltip should describe DirtBlock in slot 1").is_true()
		_assert_tooltip_geometry(ui, hud, tip_held, true, "held item", _slot_center(ui, 1) / hud.scale.x)
	# Put the held Torch back into empty slot 0.
	_push_click(_slot_center(ui, 0))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Torch"))).is_equal(1)

	# Shop open: no-value line (gray 120,120,120) and sell price line (prefix 49,
	# tier color 246,138,96 for copper scale).
	assert_bool(await _open_merchant_shop(ui, player)).override_failure_message("Could not open Merchant shop").is_true()
	if not bool(ui.ShopOpen):
		await Helper.dispose_world(self, world)
		return
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 1)
	player.GiveItem("Torch", 1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	await get_tree().process_frame
	var tip_zero := await _hover_slot(ui, 0) as Control
	var price_zero := tip_zero.find_child("TooltipPrice", false, false) as Label if tip_zero != null else null
	if price_zero != null:
		assert_bool(price_zero.visible).override_failure_message("Zero-value item must show No value line").is_true()
		assert_str(price_zero.text).is_equal(_tr("Legacy.LegacyTooltip.51"))
		_assert_color(price_zero.get_theme_color("font_color"), Color(120.0 / 255.0, 120.0 / 255.0, 120.0 / 255.0), "no value")
	var tip_sell := await _hover_slot(ui, 1) as Control
	var price_sell := tip_sell.find_child("TooltipPrice", false, false) as Label if tip_sell != null else null
	if price_sell != null:
		assert_bool(price_sell.visible).override_failure_message("Valuable item in shop must show sell price").is_true()
		assert_bool(price_sell.text.begins_with(_tr("Legacy.LegacyTooltip.49") + " ")).override_failure_message(
			"Sell price line mismatch: " + price_sell.text).is_true()
		_assert_color(price_sell.get_theme_color("font_color"), Color(246.0 / 255.0, 138.0 / 255.0, 96.0 / 255.0), "copper sell price")
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
