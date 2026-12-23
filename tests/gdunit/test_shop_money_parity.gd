extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-SHOP-MONEY-ROWS-VANILLA-PARITY:
# Vanilla ItemSlot.DrawMoney (shopx=504, shopy=258):
# - label text at (shopx, shopy+40)=(504,298), MouseText 18px
# - coin centers at (shopx+11+24*i, shopy+75)=(515+24*i,333)
# - ItemStack count labels at 0.75 scale, top-left (shopx+24*i+shift, shopy+75)
# - each displayed coin count clamped to 999; shift -6 when platinum count >99.

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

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

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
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
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _assert_value(ui: Control, index: int, expected_text: String, expected_x: float) -> void:
	var label := ui.find_child("Value_%d" % index, true, false) as Label
	assert_object(label).override_failure_message("Missing Value_%d" % index).is_not_null()
	if label == null:
		return
	assert_str(label.text).override_failure_message("Value_%d text" % index).is_equal(expected_text)
	assert_str(label.theme_type_variation).override_failure_message("Value_%d must use StackCount" % index).is_equal("StackCount")
	assert_int(label.get_theme_font_size("font_size")).override_failure_message("Value_%d font size" % index).is_equal(16)
	assert_bool(label.scale.distance_to(Vector2(0.75, 0.75)) < 0.001).override_failure_message("Value_%d scale %s" % [index, str(label.scale)]).is_true()
	var rect := _logical_rect(ui, label)
	assert_bool(rect.position.distance_to(Vector2(expected_x, 333.0)) < 0.55).override_failure_message(
		"Value_%d position %s != (%s,333)" % [index, str(rect.position), str(expected_x)]).is_true()

func test_shop_money_row_matches_vanilla_draw_money() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_merchant_shop(ui, player)).override_failure_message("Could not open Merchant shop").is_true()

	var purse := ui.find_child("Purse", true, false) as Control
	var coins_label := ui.find_child("Coins", true, false) as Label
	assert_object(purse).override_failure_message("Missing Purse").is_not_null()
	assert_object(coins_label).override_failure_message("Missing Coins label").is_not_null()
	if purse != null:
		assert_bool(_logical_rect(ui, purse).position.distance_to(Vector2(504, 298)) < 0.55).override_failure_message(
			"Purse origin %s != (504,298)" % str(_logical_rect(ui, purse).position)).is_true()
	if coins_label != null:
		assert_str(coins_label.text).is_equal(str(TranslationServer.translate("Legacy.LegacyInterface.26")))
		assert_int(coins_label.get_theme_font_size("font_size")).override_failure_message("Coins label must be MouseText 18px").is_equal(18)
		assert_bool(_logical_rect(ui, coins_label).position.distance_to(Vector2(504, 298)) < 0.55).is_true()

	for i in 4:
		var coin := ui.find_child("Coin_%d" % i, true, false) as Control
		assert_object(coin).override_failure_message("Missing Coin_%d" % i).is_not_null()
		if coin == null:
			continue
		var rect := _logical_rect(ui, coin)
		var center := rect.position + rect.size * 0.5
		assert_bool(center.distance_to(Vector2(515 + 24 * i, 333)) < 0.6).override_failure_message(
			"Coin_%d center %s != (%s,333)" % [i, str(center), str(515 + 24 * i)]).is_true()

	# 123,456,789 copper => 123 platinum (3 digits -> x shift -6), 45 gold, 67 silver, 89 copper.
	player.SetCoinPurseCopper(123456789)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_value(ui, 0, "123", 498.0)
	_assert_value(ui, 1, "45", 528.0)
	_assert_value(ui, 2, "67", 552.0)
	_assert_value(ui, 3, "89", 576.0)

	# 2-digit platinum is not shifted; 100 platinum shifts left by 6.
	player.SetCoinPurseCopper(99000000)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_value(ui, 0, "99", 504.0)
	player.SetCoinPurseCopper(100000000)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_value(ui, 0, "100", 498.0)

	# 1,000 platinum clamps displayed count to 999.
	player.SetCoinPurseCopper(1000000000)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_value(ui, 0, "999", 498.0)
	_assert_value(ui, 1, "0", 528.0)
	_assert_value(ui, 2, "0", 552.0)
	_assert_value(ui, 3, "0", 576.0)

	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
