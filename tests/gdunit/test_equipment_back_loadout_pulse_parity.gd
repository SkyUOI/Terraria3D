extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-EQUIPMENT-BACK-LOADOUT-PULSE-VANILLA-PARITY:
# Vanilla ItemSlot.Draw context 8/9/10/11/12 uses Inventory_Back13 with
# GetColorByLoadout = LoadoutSlotColors[activeLoadout, column] * Main.inventoryBack
# (column 0 = equipment/accessory, 1 = vanity, 2 = dye).
# Context 33 utility dye keeps Inventory_Back12 and utility slots Inventory_Back3 with
# default Main.inventoryBack pulse (no loadout tint).

const LOADOUT_COLORS := [
	[[50, 106, 64], [46, 106, 98], [45, 85, 105]],
	[[35, 106, 126], [50, 89, 140], [57, 70, 128]],
	[[122, 63, 83], [104, 46, 85], [84, 37, 87]],
]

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

func _bg(ui: Control, node_name: String) -> TextureRect:
	var node := ui.find_child(node_name, true, false) as Control
	assert_object(node).override_failure_message("Missing " + node_name).is_not_null()
	return node.find_child("Bg", true, false) as TextureRect

func _tint(loadout: int, column: int, byte_value: int) -> Color:
	var c: Array = LOADOUT_COLORS[loadout][column]
	var p := byte_value / 255.0
	return Color(c[0] / 255.0 * p, c[1] / 255.0 * p, c[2] / 255.0 * p, p)

func _assert_bg(ui: Control, node_name: String, expected: Color, texture_suffix: String) -> void:
	var bg := _bg(ui, node_name)
	if bg == null:
		return
	assert_str(str(bg.texture.resource_path)).override_failure_message(
		node_name + " texture").contains(texture_suffix)
	assert_bool(bg.modulate.is_equal_approx(expected)).override_failure_message(
		"%s modulate %s != %s" % [node_name, str(bg.modulate), str(expected)]).is_true()

func _assert_state(ui: Control, loadout: int, byte_value: int) -> void:
	_assert_bg(ui, "EquipSlot_0", _tint(loadout, 0, byte_value), "Inventory_Back13.png")
	_assert_bg(ui, "EquipSlot_7", _tint(loadout, 0, byte_value), "Inventory_Back13.png")
	_assert_bg(ui, "VanitySlot_0", _tint(loadout, 1, byte_value), "Inventory_Back13.png")
	_assert_bg(ui, "VanitySlot_7", _tint(loadout, 1, byte_value), "Inventory_Back13.png")
	_assert_bg(ui, "DyeSlot_0", _tint(loadout, 2, byte_value), "Inventory_Back13.png")
	_assert_bg(ui, "DyeSlot_7", _tint(loadout, 2, byte_value), "Inventory_Back13.png")
	var ex := byte_value / 255.0
	var pulse := Color(ex, ex, ex, ex)
	_assert_bg(ui, "Utility_0", pulse, "Inventory_Back3.png")
	_assert_bg(ui, "Utility_4", pulse, "Inventory_Back3.png")
	_assert_bg(ui, "UtilityDye_0", pulse, "Inventory_Back12.png")
	_assert_bg(ui, "UtilityDye_4", pulse, "Inventory_Back12.png")

func test_equipment_back_pulses_with_inventory_back_and_loadout_colors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)
	player.ChangeLoadout(0)
	ui.RefreshAllHud()
	await get_tree().process_frame

	# Trough byte 180, loadout 0.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_state(ui, 0, 180)

	# Peak byte 240, loadout 0.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_state(ui, 0, 240)

	# Active loadout changes the three column tints at the same pulse byte.
	player.ChangeLoadout(1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_state(ui, 1, 240)
	player.ChangeLoadout(2)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_state(ui, 2, 240)

	# Mid pulse byte 219 with loadout 1.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	player.ChangeLoadout(1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	_assert_state(ui, 1, 219)

	player.ChangeLoadout(0)
	ui.RefreshAllHud()
	ui.SetPlayerInventoryOpen(false)
	ui.set_process(true)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
