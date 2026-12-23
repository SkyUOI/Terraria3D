extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CHEST-SHOP-SLOT-TEXTURE-VANILLA-PARITY and
# UI-SHOP-REFORGE-SLOT-CONTEXT-TEXTURES:
# Vanilla ItemSlot.Draw uses Inventory_Back2 for context 4/32 (ChestUI chest slots),
# Inventory_Back6 for context 15 (shop grid slots; Main.cs DrawInventory shop loop) and
# Inventory_Back4 for context 5 (Goblin Tinkerer reforge slot). All use default
# color2 = Main.inventoryBack, so their backgrounds follow the 60 Hz byte pulse (180..240).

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
	return [world, player, ui]

func _gray(byte_value: int) -> Color:
	var channel := byte_value / 255.0
	return Color(channel, channel, channel, channel)

func _bg(ui: Control, slot_name: String) -> TextureRect:
	var slot := ui.find_child(slot_name, true, false) as Control
	if slot == null:
		return null
	return slot.find_child("Bg", true, false) as TextureRect

func _assert_slot_bg(ui: Control, slot_name: String, byte_value: int, expected_texture: String, ordinal: String) -> void:
	var bg := _bg(ui, slot_name)
	assert_object(bg).override_failure_message("Missing Bg for " + slot_name).is_not_null()
	if bg == null:
		return
	assert_str(str(bg.texture.resource_path)).override_failure_message(
		"%s background texture" % slot_name).contains(expected_texture)
	assert_bool(bg.modulate.is_equal_approx(_gray(byte_value))).override_failure_message(
		"%s Bg modulate %s != inventoryBack byte %d (%s)" % [slot_name, str(bg.modulate), byte_value, ordinal]).is_true()

func _open_merchant_shop(ui: Control, player: CharacterBody3D) -> bool:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame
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
	var button := ui.find_child("Shop", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _open_goblin_reforge(ui: Control, player: CharacterBody3D) -> bool:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var goblin: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "GoblinTinkerer":
				goblin = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if goblin == null:
		return false
	goblin.velocity = Vector3.ZERO
	if goblin.has_node("Ai"):
		goblin.get_node("Ai").set_physics_process(false)
	goblin.set_physics_process(false)
	goblin.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(goblin.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Reforge", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ReforgeOpen)

func test_chest_and_shop_slot_backgrounds_follow_inventory_back_pulse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Place and open an IceChest through the real placement/open path.
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	tool = null
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message("Could not place IceChest").is_true()
	var chest = get_tree().get_nodes_in_group("storage_chests").back()
	assert_object(chest).override_failure_message("Missing placed IceChest").is_not_null()
	if chest != null:
		chest.AddItem("Torch", 7, 0)
	ui.OpenChest(chest)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_bool((ui.find_child("VanillaChestLayer", true, false) as Control).visible).is_true()
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame

	# Chest slots: trough 180, mid 219, peak 240.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_slot_bg(ui, "ChestSlot_0", 180, "Inventory_Back2.png", "trough")
	_assert_slot_bg(ui, "ChestSlot_39", 180, "Inventory_Back2.png", "trough")
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	_assert_slot_bg(ui, "ChestSlot_0", 219, "Inventory_Back2.png", "mid")
	_assert_slot_bg(ui, "ChestSlot_39", 219, "Inventory_Back2.png", "mid")
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_slot_bg(ui, "ChestSlot_0", 240, "Inventory_Back2.png", "peak")
	_assert_slot_bg(ui, "ChestSlot_39", 240, "Inventory_Back2.png", "peak")

	# Open the Merchant shop and verify all ShopSlot backgrounds follow the same pulse.
	ui.set_process(true)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	assert_bool(await _open_merchant_shop(ui, player)).override_failure_message(
		"Could not open Merchant shop").is_true()
	if not ui.ShopOpen:
		await Helper.dispose_world(self, world)
		return
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_slot_bg(ui, "ShopSlot_0", 180, "Inventory_Back6.png", "trough")
	_assert_slot_bg(ui, "ShopSlot_39", 180, "Inventory_Back6.png", "trough")
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	_assert_slot_bg(ui, "ShopSlot_0", 219, "Inventory_Back6.png", "mid")
	_assert_slot_bg(ui, "ShopSlot_39", 219, "Inventory_Back6.png", "mid")
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_slot_bg(ui, "ShopSlot_0", 240, "Inventory_Back6.png", "peak")
	_assert_slot_bg(ui, "ShopSlot_39", 240, "Inventory_Back6.png", "peak")

	ui.set_process(true)
	await Helper.dispose_world(self, world)


func test_reforge_slot_uses_vanilla_back4_and_follows_inventory_back_pulse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_goblin_reforge(ui, player)).override_failure_message(
		"Could not open Goblin Tinkerer reforge panel").is_true()
	if not ui.ReforgeOpen:
		await Helper.dispose_world(self, world)
		return
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_slot_bg(ui, "ReforgeSlot", 180, "Inventory_Back4.png", "trough")
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	_assert_slot_bg(ui, "ReforgeSlot", 219, "Inventory_Back4.png", "mid")
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_slot_bg(ui, "ReforgeSlot", 240, "Inventory_Back4.png", "peak")
	ui.set_process(true)
	await Helper.dispose_world(self, world)
