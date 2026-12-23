extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CRAFTING-STRIP-BACK-PULSE-VANILLA-PARITY:
# CraftingUI.DrawRecipesList draws recipe slots through ItemSlot.Draw context 22:
# - focused recipe: DrawGoldBGForCraftingMaterial -> Inventory_Back14; when
#   inventoryBack.A / 255 >= 0.7 color2 becomes pure white (inventoryBack.A is 180..240);
# - other recipe slots and ingredient slots: Inventory_Back4 with color2 = temporary
#   Main.inventoryBack = (inventoryAlpha, same x4), i.e. the pulsing invAlpha byte RGBA.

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

func _assert_bg(ui: Control, node_name: String, byte_value: int, white: bool) -> void:
	var bg := _bg(ui, node_name)
	if bg == null:
		return
	var expected: Color
	if white:
		expected = Color.WHITE
		assert_str(str(bg.texture.resource_path)).override_failure_message(
			node_name + " focused recipe must use Inventory_Back14").contains("Inventory_Back14.png")
	else:
		var ex := byte_value / 255.0
		expected = Color(ex, ex, ex, ex)
		assert_str(str(bg.texture.resource_path)).override_failure_message(
			node_name + " recipe/ingredient must use Inventory_Back4").contains("Inventory_Back4.png")
	assert_bool(bg.modulate.is_equal_approx(expected)).override_failure_message(
		"%s bg modulate %s != %s (byte %d)" % [node_name, str(bg.modulate), str(expected), byte_value]).is_true()

func _wheel(ui: Control, node_name: String, button: int) -> void:
	var node := ui.find_child(node_name, true, false) as Control
	assert_object(node).is_not_null()
	if node == null:
		return
	var pos := node.get_global_rect().get_center()
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = button
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)

func test_crafting_strip_and_ingredients_use_inventory_back_pulse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("Wood", 250)
	player.GiveItem("StoneBlock", 50)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame

	var focus := ui.find_child("CraftSlot_0", true, false) as Control
	var next := ui.find_child("CraftSlot_1", true, false) as Control
	var ing0 := ui.find_child("Ingredient_0", true, false) as Control
	assert_bool(focus.visible).override_failure_message("Focus recipe slot must be visible").is_true()
	assert_bool(next.visible).override_failure_message("Second recipe slot must be visible (Wood crafts multiple recipes)").is_true()
	assert_bool(ing0.visible).override_failure_message("Ingredient_0 must be visible").is_true()

	# Trough byte 180.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(180)
	_assert_bg(ui, "CraftSlot_0", 180, true)
	_assert_bg(ui, "CraftSlot_1", 180, false)
	_assert_bg(ui, "Ingredient_0", 180, false)
	var ing1 := ui.find_child("Ingredient_1", true, false) as Control
	if ing1 != null and ing1.visible:
		_assert_bg(ui, "Ingredient_1", 180, false)

	# Mid pulse byte 219 (+200 ticks from 180).
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(219)
	_assert_bg(ui, "CraftSlot_0", 219, true)
	_assert_bg(ui, "CraftSlot_1", 219, false)
	_assert_bg(ui, "Ingredient_0", 219, false)

	# Peak byte 240 (reset + 302 ticks flips invDir).
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	_assert_bg(ui, "CraftSlot_0", 240, true)
	_assert_bg(ui, "CraftSlot_1", 240, false)
	_assert_bg(ui, "Ingredient_0", 240, false)

	# Scrolling focus down one recipe reveals CraftSlot_-1 as a non-focused Back4 slot
	# while CraftSlot_0 stays the focused Back14 slot. The focus-row Y anchor starts at
	# +65 before the first smooth-scroll tick; CraftingUI then fades ingredient slots by
	# (inventoryBack.A + 50 - |focusY|*2) - 50 = 110 at pulse byte 240.
	var before := str(ui.FocusedRecipe)
	_wheel(ui, "CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	await get_tree().process_frame
	assert_bool(str(ui.FocusedRecipe) != before).override_failure_message("Wheel down should focus next recipe").is_true()
	var prev := ui.find_child("CraftSlot_-1", true, false) as Control
	assert_bool(prev.visible).override_failure_message("CraftSlot_-1 should appear after scrolling focus").is_true()
	_assert_bg(ui, "CraftSlot_-1", 240, false)
	_assert_bg(ui, "CraftSlot_0", 240, true)
	_assert_bg(ui, "CraftSlot_1", 240, false)
	_assert_bg(ui, "Ingredient_0", 110, false)

	# Ease the 65px focus anchor to 0 (9 ticks): focused row snaps to center and the
	# ingredient backgrounds return to the plain inventoryBack pulse byte.
	ui.StepCraftingStripAnimationForTest(9.0 / 60.0)
	assert_float(ui.RecipeFocusYForTest).is_equal_approx(0.0, 0.001)
	_assert_bg(ui, "CraftSlot_0", 240, true)
	_assert_bg(ui, "CraftSlot_-1", 240, false)
	_assert_bg(ui, "CraftSlot_1", 240, false)
	_assert_bg(ui, "Ingredient_0", 240, false)

	ui.set_process(true)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
