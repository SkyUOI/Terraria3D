extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CURSOR-HELD-ITEM-VANILLA-PARITY:
# Vanilla Main.CursorColor / DoUpdate_AnimateCursorColors:
#   cursorAlpha starts 0, moves +-0.015 per 60 Hz tick clamped 0.6..1.0, direction flips at ends;
#   cursorScale = cursorAlpha * 0.3 + 0.7 + 0.1 (0.98..1.10).
# Main.DrawInterface_38_MouseCarriedObject draws MouseDisplayItem through
# ItemSlot.Draw context 21 at mouse with inventoryScale = cursorScale and no background:
#   icon center = mouse + (26,26)*cursorScale, scale limited by DrawItem_GetColorAndScale
#     sizeLimit 32 -> finalScale = cursorScale * min(1, 32/max(iconW, iconH));
#   stack count only when stack > 1: top-left mouse + (10,26)*cursorScale, scale cursorScale.

func _spawn_world() -> Array:
	# gdUnit headless defaults to a 64x64 root window, where bottom-center
	# achievement popups (e.g. TIMBER from picking up Wood) cover the inventory.
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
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

func _assert_near(actual: float, expected: float, message: String, eps: float = 0.0005) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.6f got %.6f" % [message, expected, actual]).is_true()

func _assert_vec(actual: Vector2, expected: Vector2, message: String, eps: float = 0.02) -> void:
	assert_bool(actual.distance_to(expected) <= eps).override_failure_message(
		"%s: expected %s got %s" % [message, str(expected), str(actual)]).is_true()

func _center(ui: Control, name: String) -> Vector2:
	var node := ui.find_child(name, true, false) as Control
	assert_object(node).override_failure_message("Missing " + name).is_not_null()
	return node.get_global_rect().get_center()

func _push_click(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)

func _expected_icon_scale(pixels: Vector2, cursor_scale: float) -> float:
	return minf(1.0, 32.0 / maxf(pixels.x, pixels.y)) * cursor_scale

func test_cursor_pulse_icon_and_stack_follow_vanilla_context_21() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var cursor_visual := ui.find_child("CursorHeldItem", true, false) as Control
	assert_object(hud).is_not_null()
	assert_object(cursor_visual).is_not_null()
	if hud == null or cursor_visual == null:
		await Helper.dispose_world(self, world)
		return
	var held_icon := cursor_visual.find_child("HeldIcon", true, false) as TextureRect
	var held_amount := cursor_visual.find_child("HeldAmount", true, false) as Label
	assert_object(held_icon).is_not_null()
	assert_object(held_amount).is_not_null()
	if held_icon == null or held_amount == null:
		await Helper.dispose_world(self, world)
		return

	player.ClearMainInventory()
	player.GiveItem("Wood", 250)
	player.GiveItem("IronBroadsword", 1)
	player.GiveItem("Torch", 1)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)

	# Pick up Wood x250 via real slot click: context 21 draws no slot background.
	_push_click(_center(ui, "InvSlot_0"))
	await get_tree().process_frame
	assert_bool(cursor_visual.is_visible_in_tree()).override_failure_message(
		"Held Wood stack must be visible at cursor").is_true()
	assert_int(cursor_visual.get_child_count()).override_failure_message(
		"Context 21 held item must only contain icon + stack count, no background").is_equal(2)
	assert_str(held_amount.text).override_failure_message("Wood stack count text").is_equal("250")
	assert_str(held_amount.theme_type_variation).is_equal("StackCount")
	assert_int(held_amount.get_theme_font_size("font_size")).is_equal(16)
	assert_bool(held_amount.modulate.is_equal_approx(Color.WHITE)).is_true()

	var mouse := get_viewport().get_mouse_position()
	var cursor_logical := mouse / hud.scale
	_assert_near(hud.scale.x, hud.scale.y, "uniform HUD scale")

	# Fixed 60 Hz tick accumulation: two 120 Hz frames produce one vanilla update tick.
	ui.ResetCursorPulseForTest()
	_assert_near(ui.CursorAlphaForTest, 0.0, "reset cursorAlpha 0")
	ui.AdvanceCursorPulseForTest(1.0 / 120.0)
	_assert_near(ui.CursorAlphaForTest, 0.0, "half tick must not advance pulse")
	ui.AdvanceCursorPulseForTest(1.0 / 120.0)
	_assert_near(ui.CursorAlphaForTest, 0.6, "first full tick clamps 0 -> 0.6")
	assert_int(ui.CursorDirectionForTest).is_equal(1)
	var scale_low := 0.6 * 0.3 + 0.7 + 0.1
	_assert_near(ui.CursorScaleForTest, scale_low, "cursorScale at alpha 0.6 == 0.98")

	# Layout: _cursorVisual at mouse; icon center at +(26,26)*scale; stack at +(10,26)*scale.
	_assert_vec(cursor_visual.position, cursor_logical, "cursor layer at mouse")
	var wood_pixels: Vector2 = held_icon.texture.get_size()
	_assert_vec(wood_pixels, Vector2(24, 22), "Wood icon native 24x22", 0.001)
	var wood_scale := _expected_icon_scale(wood_pixels, ui.CursorScaleForTest)
	_assert_near(wood_scale, scale_low, "24x22 icon is not clamped by sizeLimit 32")
	var wood_size := wood_pixels * wood_scale
	_assert_vec(held_icon.size, wood_size, "icon size = pixels * cursorScale")
	_assert_vec(held_icon.position, Vector2(26.0, 26.0) * ui.CursorScaleForTest - wood_size * 0.5,
		"icon top-left = (26,26)*scale - size/2")
	_assert_vec(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
		cursor_logical + Vector2(26.0, 26.0) * ui.CursorScaleForTest, "icon center = mouse + (26,26)*scale")
	_assert_vec(held_amount.position, Vector2(10.0, 26.0) * ui.CursorScaleForTest,
		"stack count top-left = mouse + (10,26)*scale")
	_assert_vec(held_amount.scale, Vector2.ONE * ui.CursorScaleForTest,
		"stack count scale = cursorScale")

	# 10 ticks: alpha 0.75, scale 1.025, icon/stack grow with the pulse.
	ui.AdvanceCursorPulseForTest(10.0 / 60.0)
	_assert_near(ui.CursorAlphaForTest, 0.75, "10 ticks alpha 0.75")
	_assert_near(ui.CursorScaleForTest, 0.75 * 0.3 + 0.8, "10 ticks cursorScale 1.025")
	_assert_vec(held_icon.size, wood_pixels * (0.75 * 0.3 + 0.8), "icon grows with pulse")
	_assert_vec(held_amount.position, Vector2(10.0, 26.0) * (0.75 * 0.3 + 0.8), "stack grows with pulse")
	_assert_vec(held_amount.scale, Vector2.ONE * (0.75 * 0.3 + 0.8), "stack scale grows with pulse")

	# 17 more ticks: alpha reaches 1.0 and direction flips to -1.
	ui.AdvanceCursorPulseForTest(17.0 / 60.0)
	_assert_near(ui.CursorAlphaForTest, 1.0, "peak alpha 1.0")
	assert_int(ui.CursorDirectionForTest).is_equal(-1)
	_assert_near(ui.CursorScaleForTest, 1.1, "peak cursorScale 1.1")
	_assert_vec(held_icon.size, wood_pixels * 1.1, "icon at peak 1.1")
	_assert_vec(held_icon.position, Vector2(26.0, 26.0) * 1.1 - wood_pixels * 1.1 * 0.5,
		"icon center stays at (26,26)*1.1")
	_assert_vec(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
		cursor_logical + Vector2(26.0, 26.0) * 1.1, "peak icon center")
	_assert_vec(held_amount.position, Vector2(10.0, 26.0) * 1.1, "peak stack position")
	_assert_vec(held_amount.scale, Vector2.ONE * 1.1, "peak stack scale")

	# 27 ticks down: 0.595 clamps to 0.6 and direction flips to +1.
	ui.AdvanceCursorPulseForTest(27.0 / 60.0)
	_assert_near(ui.CursorAlphaForTest, 0.6, "trough alpha 0.6")
	assert_int(ui.CursorDirectionForTest).is_equal(1)
	_assert_near(ui.CursorScaleForTest, scale_low, "trough cursorScale 0.98")
	# One full cycle (27 up + 27 down) returns to the same 0.6 / +1 state.
	ui.AdvanceCursorPulseForTest(54.0 / 60.0)
	_assert_near(ui.CursorAlphaForTest, 0.6, "full 54-tick cycle returns alpha 0.6")
	assert_int(ui.CursorDirectionForTest).is_equal(1)

	# Pick up IronBroadsword (icon 36x36 > 32): DrawItem_GetColorAndScale clamps final
	# scale to cursorScale * 32/36 and stack count is hidden because stack == 1.
	_push_click(_center(ui, "InvSlot_1"))
	await get_tree().process_frame
	ui.AdvanceCursorPulseAtForTest(0.0, cursor_logical)
	assert_str(held_amount.text).override_failure_message(
		"Single held item must not draw stack count").is_equal("")
	var sword_pixels: Vector2 = held_icon.texture.get_size()
	_assert_vec(sword_pixels, Vector2(36, 36), "IronBroadsword icon native 36x36", 0.001)
	var sword_scale := _expected_icon_scale(sword_pixels, scale_low)
	_assert_near(sword_scale, scale_low * 32.0 / 36.0, "sizeLimit 32 clamps 36px icon")
	_assert_vec(held_icon.size, sword_pixels * sword_scale, "clamped icon size")
	_assert_vec(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
		cursor_logical + Vector2(26.0, 26.0) * scale_low, "clamped icon still centered at (26,26)*scale")
	_assert_vec(held_icon.position, Vector2(26.0, 26.0) * scale_low - sword_pixels * sword_scale * 0.5,
		"clamped icon top-left")

	# Trash takes the held item and hides the cursor visual.
	_push_click(_center(ui, "TrashSlot"))
	await get_tree().process_frame
	assert_bool(cursor_visual.is_visible_in_tree()).override_failure_message(
		"Cursor visual must hide after Trash takes held item").is_false()
	ui.set_process(true)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
