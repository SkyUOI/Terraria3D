extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# PREFIX-PRESERVE-STORAGE-EQUIP-SHOP runtime coverage:
# - Armor/accessory/vanity quick-equip preserves source PrefixId, supports consuming
#   an exact clicked inventory slot, and returns the replaced piece with its PrefixId
# - Merchant shop sell stores PrefixId in buyback; shift-buy and cursor-buy return it
#   with the original PrefixId and coin math unchanged
# - Sorting storage keeps distinct-prefix stacks separate (C# pure test covers invariants)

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
	player.SetThirdPersonView(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _main_slot_with_prefix(player: CharacterBody3D, item_id: String, prefix_id: int) -> int:
	for i in range(50):
		if str(player.MainSlotItemForTest(i)) == item_id and int(player.MainSlotPrefixForTest(i)) == prefix_id:
			return i
	return -1

func _accessory_slot(player: CharacterBody3D, item_id: String, prefix_id: int, vanity: bool = false) -> int:
	for i in range(7):
		if str(player.EquippedAccessoryItemForTest(i, vanity)) == item_id \
				and int(player.EquippedAccessoryPrefixForTest(i, vanity)) == prefix_id:
			return i
	return -1

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _click_shop_slot(ui: Control, slot: int, shift: bool = false) -> void:
	var control: Control = ui.find_child("ShopSlot_%d" % slot, true, false)
	assert_object(control).override_failure_message("ShopSlot_%d missing" % slot).is_not_null()
	if control == null:
		return
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_LEFT
	ev.pressed = true
	ev.shift_pressed = shift
	control.emit_signal("gui_input", ev)

func _open_merchant_shop(ui: Control, player: CharacterBody3D) -> bool:
	var merchant: Node = Helper.ensure_town_npc(get_tree(), "Merchant")
	if merchant == null:
		return false
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != merchant:
			npc.global_position = player.global_position + Vector3(220.0, 0.0, 0.0)
	if merchant.has_node("Ai"):
		merchant.get_node("Ai").set_physics_process(false)
	merchant.set_physics_process(false)
	merchant.velocity = Vector3.ZERO
	merchant.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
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

func test_quick_equip_preserves_prefix_and_exact_slot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	player.ClearMainInventory()
	player.ClearEquippedGear()
	# Legacy one-id quick equip takes the source stack's PrefixId (slot 0, selected).
	player.SetMainSlotForTest(0, "GoldHelmet", 1, 5)
	assert_bool(player.EquipSelectedArmor("GoldHelmet")).is_true()
	assert_str(str(player.EquippedArmorItemForTest(0, false))).is_equal("GoldHelmet")
	assert_int(int(player.EquippedArmorPrefixForTest(0, false))).is_equal(5)
	assert_int(int(player.MainSlotPrefixForTest(0))).is_equal(-1)

	# Exact clicked slot wins over another duplicate with a different prefix.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.SetMainSlotForTest(3, "GoldHelmet", 1, 3)
	player.SetMainSlotForTest(5, "GoldHelmet", 1, 8)
	assert_bool(player.EquipArmorFromInventorySlot(5)).is_true()
	assert_int(int(player.EquippedArmorPrefixForTest(0, false))).is_equal(8)
	assert_str(str(player.MainSlotItemForTest(3))).is_equal("GoldHelmet")
	assert_int(int(player.MainSlotPrefixForTest(3))).is_equal(3)
	assert_int(int(player.MainSlotPrefixForTest(5))).is_equal(-1)

	# Replacing armor returns the previous piece with its own PrefixId.
	player.SetMainSlotForTest(1, "UpgradedMiningHead", 1, 9)
	assert_bool(player.EquipArmorFromInventorySlot(1)).is_true()
	assert_str(str(player.EquippedArmorItemForTest(0, false))).is_equal("UpgradedMiningHead")
	assert_int(int(player.EquippedArmorPrefixForTest(0, false))).is_equal(9)
	assert_bool(_main_slot_with_prefix(player, "GoldHelmet", 8) >= 0).override_failure_message(
		"Replaced GoldHelmet must return to inventory with prefix 8").is_true()

	# Accessories: exact-slot equip and legacy id equip preserve PrefixId.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.SetMainSlotForTest(2, "Shackle", 1, 2)
	player.SetMainSlotForTest(6, "Shackle", 1, 9)
	assert_bool(player.EquipAccessoryFromInventorySlot(6)).is_true()
	assert_bool(_accessory_slot(player, "Shackle", 9) >= 0).override_failure_message(
		"Shackle should equip with prefix 9").is_true()
	assert_int(int(player.MainSlotPrefixForTest(2))).is_equal(2)

	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.SetMainSlotForTest(4, "Aglet", 1, 6)
	assert_bool(player.EquipAccessory("Aglet")).is_true()
	assert_bool(_accessory_slot(player, "Aglet", 6) >= 0).override_failure_message(
		"Legacy EquipAccessory must preserve prefix 6").is_true()

	# Vanity armor/accessories preserve prefixes and return replaced vanity pieces.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, "GoldHelmet", 1, 4)
	assert_bool(player.EquipVanityArmorFromInventorySlot(0)).is_true()
	assert_str(str(player.EquippedArmorItemForTest(0, true))).is_equal("GoldHelmet")
	assert_int(int(player.EquippedArmorPrefixForTest(0, true))).is_equal(4)
	player.SetMainSlotForTest(1, "UpgradedMiningHead", 1, 7)
	assert_bool(player.EquipVanityArmor("UpgradedMiningHead")).is_true()
	assert_str(str(player.EquippedArmorItemForTest(0, true))).is_equal("UpgradedMiningHead")
	assert_int(int(player.EquippedArmorPrefixForTest(0, true))).is_equal(7)
	assert_bool(_main_slot_with_prefix(player, "GoldHelmet", 4) >= 0).override_failure_message(
		"Replaced vanity armor must return with prefix 4").is_true()

	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, "Shackle", 1, 5)
	assert_bool(player.EquipVanityAccessoryFromInventorySlot(0, 0)).is_true()
	assert_bool(_accessory_slot(player, "Shackle", 5, true) >= 0).is_true()
	player.SetMainSlotForTest(1, "Aglet", 1, 3)
	assert_bool(player.EquipVanityAccessoryFromInventorySlot(1, 0)).is_true()
	assert_bool(_accessory_slot(player, "Aglet", 3, true) >= 0).is_true()
	assert_bool(_main_slot_with_prefix(player, "Shackle", 5) >= 0).override_failure_message(
		"Replaced vanity accessory must return with prefix 5").is_true()

	await Helper.dispose_world(self, world)

func test_merchant_sell_buyback_and_cursor_buy_preserve_prefix() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	assert_bool(await _open_merchant_shop(ui, player)).override_failure_message(
		"Failed to open Merchant shop").is_true()
	if not ui.ShopOpen:
		await Helper.dispose_world(self, world)
		return

	var empty_slot := -1
	for i in range(40):
		if str(ui.ShopItemAt(i)).is_empty():
			empty_slot = i
			break
	assert_bool(empty_slot >= 0).override_failure_message(
		"Merchant shop should have an empty buyback slot").is_true()

	# 1. Sell a reforged stack from the cursor; buy back via shift-purchase into storage.
	player.ClearMainInventory()
	player.SetHeldCursorForTest("WoodenSword", 1, 5)
	player.SetCoinPurseCopper(100000)
	var coins_before: int = int(player.TotalCopperCoins)
	_click_shop_slot(ui, 0)
	assert_str(str(player.HeldCursorItemIdForTest)).override_failure_message(
		"Selling to the shop should clear the cursor").is_equal("")
	assert_bool(ui.TryBuyShopSlotIntoInventory(empty_slot)).override_failure_message(
		"Buyback shift-purchase should succeed").is_true()
	var bought_slot := _main_slot_with_prefix(player, "WoodenSword", 5)
	assert_bool(bought_slot >= 0).override_failure_message(
		"Buyback into inventory must preserve the sold PrefixId 5").is_true()
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		"Sell then buyback at the same price should restore coins").is_equal(coins_before)
	assert_bool(ui.TryBuyShopSlotIntoInventory(empty_slot)).is_false()

	# 2. Sell again and buy back onto the cursor; prefix must survive cursor purchase.
	player.ClearMainInventory()
	player.SetHeldCursorForTest("WoodenSword", 1, 7)
	coins_before = int(player.TotalCopperCoins)
	_click_shop_slot(ui, 0)
	assert_str(str(player.HeldCursorItemIdForTest)).is_equal("")
	player.SetHeldCursorForTest("", 0, 0)
	_click_shop_slot(ui, empty_slot)
	assert_str(str(player.HeldCursorItemIdForTest)).override_failure_message(
		"Buying a buyback entry should fill the cursor").is_equal("WoodenSword")
	assert_int(int(player.HeldCursorPrefixForTest)).override_failure_message(
		"Cursor purchase from buyback must preserve PrefixId 7").is_equal(7)
	assert_int(int(player.TotalCopperCoins)).is_equal(coins_before)

	# Closing the inventory stows the cursor item into storage without losing prefix.
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	assert_bool(_main_slot_with_prefix(player, "WoodenSword", 7) >= 0).override_failure_message(
		"Stowed cursor buyback stack must keep PrefixId 7").is_true()

	await Helper.dispose_world(self, world)
