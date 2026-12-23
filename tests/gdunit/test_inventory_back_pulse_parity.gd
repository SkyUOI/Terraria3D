extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INVENTORY-BACK-PULSE-VANILLA-PARITY:
# Vanilla Main.DrawInterface_24_InterfaceLogic2 / ItemSlot.Draw context 0/1/2/6:
# - Main.inventoryBack starts (220,220,220,220);
# - invAlpha starts 1, moves invDir * 0.2 per 60 Hz tick, clamps 180..240 and flips
#   invDir when _invAlpha > 240 / < 180; inventoryBack = (byte)invAlpha for R,G,B,A.
# - Opened main inventory slots (0..9 Inventory_Back9, 10..49 Inventory_Back), coin/ammo
#   and trash backgrounds use that color; closed hotbar keeps its own 200/255 & white styles.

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

func _bg_path(bg: TextureRect) -> String:
	return str(bg.texture.resource_path) if bg != null and bg.texture != null else ""

func _assert_back(ui: Control, node_name: String, byte_value: int, texture_suffix: String) -> void:
	var bg := _bg(ui, node_name)
	if bg == null:
		return
	var ex := byte_value / 255.0
	var expected := Color(ex, ex, ex, ex)
	assert_bool(bg.modulate.is_equal_approx(expected)).override_failure_message(
		"%s bg modulate %s != %s (byte %d)" % [node_name, str(bg.modulate), str(expected), byte_value]).is_true()
	if texture_suffix != "":
		assert_str(_bg_path(bg)).override_failure_message(node_name + " texture").contains(texture_suffix)

func _assert_all_open_backs(ui: Control, byte_value: int) -> void:
	_assert_back(ui, "InvSlot_0", byte_value, "Inventory_Back9.png")
	_assert_back(ui, "InvSlot_9", byte_value, "Inventory_Back9.png")
	_assert_back(ui, "InvSlot_10", byte_value, "Inventory_Back.png")
	_assert_back(ui, "InvSlot_49", byte_value, "Inventory_Back.png")
	for i in range(4):
		_assert_back(ui, "CoinSlot_%d" % i, byte_value, "Inventory_Back.png")
		_assert_back(ui, "AmmoSlot_%d" % i, byte_value, "Inventory_Back.png")
	_assert_back(ui, "TrashSlot", byte_value, "Inventory_Back7.png")

func _assert_near(actual: float, expected: float, message: String, eps: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.5f got %.5f" % [message, expected, actual]).is_true()

func test_open_inventory_background_pulses_vanilla_inventory_back() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("Wood", 99)
	player.GiveItem("Torch", 5)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame

	# Initial Main.inventoryBack before the first InterfaceLogic2 tick is (220,220,220,220).
	ui.ResetInventoryPulseForTest()
	_assert_near(ui.InventoryAlphaForTest, 1.0, "reset invAlpha 1")
	assert_int(ui.InventoryBackByteForTest).is_equal(220)
	# Two 120 Hz half-frames accumulate one 60 Hz tick; first half-frame does nothing.
	ui.AdvanceInventoryPulseForTest(1.0 / 120.0)
	_assert_near(ui.InventoryAlphaForTest, 1.0, "half tick must not step invAlpha")
	assert_int(ui.InventoryBackByteForTest).is_equal(220)
	_assert_all_open_backs(ui, 220)

	# First tick: 1 + 0.2 = 1.2 -> clamps to 180 with invDir +1; byte 180.
	ui.AdvanceInventoryPulseForTest(1.0 / 120.0)
	_assert_near(ui.InventoryAlphaForTest, 180.0, "first tick clamps to 180")
	assert_int(ui.InventoryDirectionForTest).is_equal(1)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_all_open_backs(ui, 180)

	# +50 ticks: float reaches 189.9998 -> byte truncates to 189 like vanilla (byte)invAlpha.
	ui.AdvanceInventoryPulseForTest(50.0 / 60.0)
	_assert_near(ui.InventoryAlphaForTest, 189.9998, "+50 ticks alpha", 0.05)
	assert_int(ui.InventoryBackByteForTest).is_equal(189)
	_assert_all_open_backs(ui, 189)

	# +150 ticks: 219.9994 -> byte 219.
	ui.AdvanceInventoryPulseForTest(150.0 / 60.0)
	_assert_near(ui.InventoryAlphaForTest, 219.9994, "+150 ticks alpha", 0.05)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	_assert_all_open_backs(ui, 219)

	# +100 ticks: 239.9991 -> byte 239, invDir still +1 (not > 240 yet).
	ui.AdvanceInventoryPulseForTest(100.0 / 60.0)
	_assert_near(ui.InventoryAlphaForTest, 239.9991, "+100 ticks alpha", 0.05)
	assert_int(ui.InventoryBackByteForTest).is_equal(239)
	assert_int(ui.InventoryDirectionForTest).is_equal(1)
	_assert_all_open_backs(ui, 239)

	# Next tick: 240.199 -> clamps 240 and flips invDir to -1 (tick 302 from reset).
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	_assert_near(ui.InventoryAlphaForTest, 240.0, "clamped peak alpha")
	assert_int(ui.InventoryDirectionForTest).is_equal(-1)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_all_open_backs(ui, 240)

	# +301 ticks descend to 180.0 and flip invDir back to +1 (tick 603 from reset).
	ui.AdvanceInventoryPulseForTest(301.0 / 60.0)
	_assert_near(ui.InventoryAlphaForTest, 180.0, "603 ticks cycle alpha", 0.05)
	assert_int(ui.InventoryDirectionForTest).is_equal(1)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_all_open_backs(ui, 180)

	# Loop 700 ticks verifying bounds and that background color always equals (byte)alpha.
	ui.ResetInventoryPulseForTest()
	var min_byte := 255
	var max_byte := 0
	var saw_up := false
	var saw_down := false
	for _i in range(700):
		ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
		var alpha: float = ui.InventoryAlphaForTest
		assert_bool(alpha >= 180.0 and alpha <= 240.0).override_failure_message(
			"invAlpha out of range: %f" % alpha).is_true()
		var expected_byte := int(alpha)
		assert_int(ui.InventoryBackByteForTest).override_failure_message(
			"byte truncation mismatch at alpha %f" % alpha).is_equal(expected_byte)
		min_byte = mini(min_byte, expected_byte)
		max_byte = maxi(max_byte, expected_byte)
		if ui.InventoryDirectionForTest > 0:
			saw_up = true
		else:
			saw_down = true
		if _i < 3 or _i > 695:
			_assert_all_open_backs(ui, expected_byte)
	assert_int(min_byte).override_failure_message("reach trough byte 180").is_equal(180)
	assert_bool(max_byte >= 239).override_failure_message("reach peak byte >= 239: %d" % max_byte).is_true()
	assert_bool(saw_up and saw_down).override_failure_message("direction must flip both ways").is_true()

	# Closed hotbar keeps its own Inventory_Back14 white / Inventory_Back 200 styles (no pulse leak).
	ui.SetPlayerInventoryOpen(false)
	ui.set_process(true)
	player.SelectHotbarSlot(0)
	ui.RefreshAllHud()
	for _i in range(40):
		ui.StepHotbarAnimationForTest(1.0 / 60.0)
	ui.RefreshAllHud()
	await get_tree().process_frame
	var hotbar0 := _bg(ui, "InvSlot_0")
	var hotbar1 := _bg(ui, "InvSlot_1")
	assert_str(_bg_path(hotbar0)).override_failure_message("closed selected hotbar texture").contains("Inventory_Back14.png")
	assert_bool(hotbar0.modulate.is_equal_approx(Color.WHITE)).override_failure_message(
		"closed selected hotbar must be white, got %s" % str(hotbar0.modulate)).is_true()
	assert_str(_bg_path(hotbar1)).override_failure_message("closed unselected hotbar texture").contains("Inventory_Back.png")
	assert_bool(hotbar1.modulate.is_equal_approx(Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0))).override_failure_message(
		"closed unselected hotbar must be 200/255, got %s" % str(hotbar1.modulate)).is_true()

	await Helper.dispose_world(self, world)
