extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CRAFTING-STRIP-SCROLL-ANIMATION-VANILLA-PARITY:
# Vanilla CraftingUI.DrawRecipesList / AdjustRecipeOffsets:
# - availableRecipeY[i] = focusRowY + (i - focusRecipe) * 65
# - focus row Y = MoveTowards(focusRowY * 0.97, 0, 6.5) per 60 Hz tick
# - scale = max(0.75, 100 / (|y| + 100))
# - x = (int)(46 - 26*scale), y = (int)(410 + y*scale - 30*scale + adjY)
# - GetItemSlotColors fades recipe bg/icon in the outer 100px band
# - ingredient backgrounds use inventoryBack.A + 50 - |focusY|*2 - 50 alpha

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

func _slot(ui: Control, name: String) -> Control:
	var node := ui.find_child(name, true, false) as Control
	assert_object(node).override_failure_message("Missing " + name).is_not_null()
	return node

func _bg(ui: Control, name: String) -> TextureRect:
	return _slot(ui, name).find_child("Bg", true, false) as TextureRect

func _icon(ui: Control, name: String) -> TextureRect:
	return _slot(ui, name).find_child("Icon", true, false) as TextureRect

func _amount(ui: Control, name: String) -> Label:
	return _slot(ui, name).find_child("Amount", true, false) as Label

func _gray(byte_value: int) -> Color:
	var v := byte_value / 255.0
	return Color(v, v, v, v)

func _expected_slot_colors(y: float, mid: float, pulse_byte: int) -> Array:
	var inv_alpha: float = float(pulse_byte + 50)
	var light: float = 255.0
	if absf(y) > mid - 100.0:
		var fade: float = mid - absf(y)
		inv_alpha = 150.0 * fade * 0.01
		light = 255.0 * fade * 0.01
	inv_alpha -= 50.0
	if inv_alpha < 0.0:
		inv_alpha = 0.0
	return [int(inv_alpha), int(light)]

func _assert_slot_visual(ui: Control, name: String, y: float, mid: float, pulse_byte: int, focused: bool) -> void:
	var root := _slot(ui, name)
	assert_bool(root.visible).override_failure_message(name + " should be visible").is_true()
	var scale: float = maxf(0.75, 100.0 / (abs(y) + 100.0))
	assert_vector(root.position).override_failure_message("%s position y=%.2f scale=%.4f" % [name, y, scale]).is_equal(
		Vector2(floor(46.0 - 26.0 * scale), floor(30.0 + y * scale - 30.0 * scale)))
	assert_bool(root.size.is_equal_approx(Vector2(52.0, 52.0) * scale)).override_failure_message(
		"%s size %s != %s" % [name, str(root.size), str(Vector2(52.0, 52.0) * scale)]).is_true()
	var colors := _expected_slot_colors(y, mid, pulse_byte)
	var bg_byte: int = int(colors[0])
	var icon_byte: int = int(colors[1])
	var bg := _bg(ui, name)
	if focused:
		assert_str(str(bg.texture.resource_path)).override_failure_message(name + " focused background").contains("Inventory_Back14.png")
		var ratio: float = bg_byte / 255.0
		var gold: float = 1.0 if ratio >= 0.7 else clampf(ratio / 0.7, 0.0, 1.0)
		assert_bool(bg.modulate.is_equal_approx(Color(gold, gold, gold, gold))).override_failure_message(
			"%s focused bg %s != gold %.4f (bg byte %d)" % [name, str(bg.modulate), gold, bg_byte]).is_true()
	else:
		assert_str(str(bg.texture.resource_path)).override_failure_message(name + " non-focused background").contains("Inventory_Back4.png")
		assert_bool(bg.modulate.is_equal_approx(_gray(bg_byte))).override_failure_message(
			"%s bg %s != gray byte %d" % [name, str(bg.modulate), bg_byte]).is_true()
	var icon := _icon(ui, name)
	assert_bool(icon.modulate.is_equal_approx(_gray(icon_byte))).override_failure_message(
		"%s icon modulate %s != gray byte %d" % [name, str(icon.modulate), icon_byte]).is_true()
	var amount := _amount(ui, name)
	assert_bool(amount.modulate.is_equal_approx(_gray(icon_byte))).override_failure_message(
		"%s amount modulate %s != gray byte %d" % [name, str(amount.modulate), icon_byte]).is_true()

func _assert_ingredients(ui: Control, pulse_byte: int, focus_y: float, visible_expected := true) -> void:
	var raw: float = float(pulse_byte + 50) - absf(focus_y) * 2.0
	var should_draw: bool = raw != 0.0
	var channel: int = max(0, int(raw - 50.0))
	var ing := _slot(ui, "Ingredient_0")
	assert_bool(ing.visible).override_failure_message(
		"Ingredient_0 visibility at focusY %.3f raw %.3f" % [focus_y, raw]).is_equal(visible_expected and should_draw)
	if not ing.visible:
		return
	assert_bool(_bg(ui, "Ingredient_0").modulate.is_equal_approx(_gray(channel))).override_failure_message(
		"Ingredient_0 bg %s != gray byte %d (raw %.3f)" % [str(_bg(ui, "Ingredient_0").modulate), channel, raw]).is_true()
	assert_bool(_icon(ui, "Ingredient_0").modulate.is_equal_approx(Color.WHITE)).is_true()
	assert_bool(_amount(ui, "Ingredient_0").modulate.is_equal_approx(Color.WHITE)).is_true()

func _wheel(ui: Control, node_name: String, button: int) -> void:
	var node := _slot(ui, node_name)
	var pos := node.get_global_rect().get_center()
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = button
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)

func _prepare_open_crafting() -> Array:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	# Place a real WorkBench nearby so Wood/Stone unlock a long recipe list.
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i(4, 4, 4)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-2, 4):
		for y in range(-1, 8):
			tool.set_voxel(cell + Vector3i(x, y, 0), world.GetBlockModel("Stone") if y < 0 else 0)
	tool = null
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("Wood", 500)
	player.GiveItem("StoneBlock", 500)
	player.GiveItem("Torch", 20)
	player.GiveItem("WorkBench", 1)
	assert_bool(player.SelectItemById("WorkBench")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message("Could not place test WorkBench").is_true()
	assert_bool(player.HasNearbyStation("WorkBench")).is_true()
	player.SelectItemById("Wood")
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await get_tree().process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	assert_int(ui.InventoryBackByteForTest).is_equal(240)
	return [world, player, ui]

func test_recipe_strip_smooth_scroll_scale_fade_and_anchor() -> void:
	var holder: Array = await _prepare_open_crafting()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var count := int(ui.AvailableRecipeCountForTest)
	assert_int(count).override_failure_message("Expected a long WorkBench recipe list").is_greater_equal(6)
	var mid := float(ui.RecipeMiddleYForTest)
	assert_bool(mid > 150.0).override_failure_message("Unexpected crafting middleY %f" % mid).is_true()
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(0.0, 0.001)

	# Rest geometry: focused 52px scale 1 at x=20,y=0; neighbors clamp to 0.75 at x=26.
	_assert_slot_visual(ui, "CraftSlot_0", 0.0, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_1", 65.0, mid, 240, false)
	_assert_slot_visual(ui, "CraftSlot_2", 130.0, mid, 240, false)
	assert_bool(_slot(ui, "CraftSlot_0").size.is_equal_approx(Vector2(52, 52))).is_true()
	assert_bool(_slot(ui, "CraftSlot_1").size.is_equal_approx(Vector2(39, 39))).is_true()
	_assert_ingredients(ui, 240, 0.0)

	# Pick one visible outer-band row (middleY-100 < y <= middleY) to verify GetItemSlotColors.
	var fade_offset := -1
	for k in range(1, 8):
		var y: float = float(k) * 65.0
		if y > mid - 100.0 and y <= mid and k < count:
			fade_offset = k
			break
	assert_int(fade_offset).override_failure_message("No visible fade-band recipe offset for middleY %f count %d" % [mid, count]).is_greater_equal(1)
	var fade_y: float = float(fade_offset) * 65.0
	_assert_slot_visual(ui, "CraftSlot_%d" % fade_offset, fade_y, mid, 240, false)
	var fade_colors := _expected_slot_colors(fade_y, mid, 240)
	assert_int(int(fade_colors[1])).override_failure_message("Fade-band row must have dimmed icon light").is_less(255)
	var first_hidden := -1
	for k in range(1, 8):
		if float(k) * 65.0 > mid and k < count:
			first_hidden = k
			break
	if first_hidden >= 0:
		assert_bool(_slot(ui, "CraftSlot_%d" % first_hidden).visible).override_failure_message(
			"Recipe beyond middleY must be hidden").is_false()

	# Real wheel down: focus switches to recipe 1; anchor starts at +65 and Draw happens
	# immediately (the next _Process tick eases it toward 0).
	var old_focus := str(ui.FocusedRecipe)
	_wheel(ui, "CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	await get_tree().process_frame
	assert_bool(str(ui.FocusedRecipe) != old_focus).override_failure_message("Wheel down should focus next recipe").is_true()
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(65.0, 0.001)
	_assert_slot_visual(ui, "CraftSlot_0", 65.0, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_-1", 0.0, mid, 240, false)
	_assert_slot_visual(ui, "CraftSlot_1", 130.0, mid, 240, false)
	_assert_ingredients(ui, 240, 65.0)

	# Tick 1: MoveTowards(65*0.97=63.05, 0, 6.5) = 56.55; old focus grows/shrinks smoothly.
	ui.StepCraftingStripAnimationForTest(1.0 / 60.0)
	var y1 := float(ui.RecipeFocusYForTest)
	assert_float(y1).is_equal_approx(56.55, 0.001)
	_assert_slot_visual(ui, "CraftSlot_0", y1, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_-1", y1 - 65.0, mid, 240, false)
	_assert_ingredients(ui, 240, y1)
	var mid_scale: float = 100.0 / (absf(y1 - 65.0) + 100.0)
	assert_bool(mid_scale > 0.75 and mid_scale < 1.0).override_failure_message(
		"Old focus row should be mid-scale between 0.75 and 1, got %f" % mid_scale).is_true()
	assert_bool(_slot(ui, "CraftSlot_-1").size.x > 39.0 and _slot(ui, "CraftSlot_-1").size.x < 52.0).is_true()

	# Remaining 8 ticks settle at 0 (9 ticks total).
	ui.StepCraftingStripAnimationForTest(8.0 / 60.0)
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(0.0, 0.001)
	_assert_slot_visual(ui, "CraftSlot_0", 0.0, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_-1", -65.0, mid, 240, false)
	_assert_slot_visual(ui, "CraftSlot_1", 65.0, mid, 240, false)
	_assert_ingredients(ui, 240, 0.0)

	# Wheel up returns focus and animates from -65 with the same symmetric law.
	_wheel(ui, "CraftSlot_0", MOUSE_BUTTON_WHEEL_UP)
	await get_tree().process_frame
	assert_str(str(ui.FocusedRecipe)).is_equal(old_focus)
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(-65.0, 0.001)
	_assert_slot_visual(ui, "CraftSlot_0", -65.0, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_1", 0.0, mid, 240, false)
	_assert_ingredients(ui, 240, -65.0)
	ui.StepCraftingStripAnimationForTest(1.0 / 60.0)
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(-56.55, 0.001)
	var neg_y := float(ui.RecipeFocusYForTest)
	_assert_slot_visual(ui, "CraftSlot_0", neg_y, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_1", neg_y + 65.0, mid, 240, false)
	ui.StepCraftingStripAnimationForTest(8.0 / 60.0)
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(0.0, 0.001)
	_assert_slot_visual(ui, "CraftSlot_0", 0.0, mid, 240, true)
	_assert_ingredients(ui, 240, 0.0)

	# Fast multi-row wheel: anchor accumulates +65 per row; pick enough rows that the
	# newly focused row lands in the outer fade band for any viewport, then verify the
	# faded Inventory_Back14 gold brightness, faded icon and skipped ingredient draw.
	var jump_steps := 1
	while float(jump_steps) * 65.0 <= mid - 100.0 and jump_steps + 1 < count:
		jump_steps += 1
	var jump_y_expected: float = float(jump_steps) * 65.0
	assert_bool(jump_y_expected > mid - 100.0 and jump_y_expected <= mid).override_failure_message(
		"Jump target %.1f should sit in fade band (%.1f, %.1f]" % [jump_y_expected, mid - 100.0, mid]).is_true()
	for _i in range(jump_steps):
		_wheel(ui, "CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	await get_tree().process_frame
	var jump_y := float(ui.RecipeFocusYForTest)
	assert_float(jump_y).is_equal_approx(jump_y_expected, 0.001)
	var jumped_focus := str(ui.FocusedRecipe)
	_assert_slot_visual(ui, "CraftSlot_0", jump_y, mid, 240, true)
	_assert_slot_visual(ui, "CraftSlot_%d" % (-jump_steps), 0.0, mid, 240, false)
	var jump_colors := _expected_slot_colors(jump_y, mid, 240)
	assert_int(int(jump_colors[0])).override_failure_message("Jumped focus bg alpha should fade").is_less(180)
	assert_int(int(jump_colors[1])).override_failure_message("Jumped focus icon light should fade").is_less(255)
	# Ingredients clamp to alpha 0 but still draw while raw != 0.
	_assert_ingredients(ui, 240, jump_y)

	# Long ease settles at 0; frame-accumulated ticks stop early once y reaches 0.
	ui.StepCraftingStripAnimationForTest(120.0 / 60.0)
	assert_float(float(ui.RecipeFocusYForTest)).is_equal_approx(0.0, 0.001)
	assert_str(str(ui.FocusedRecipe)).is_equal(jumped_focus)
	_assert_slot_visual(ui, "CraftSlot_0", 0.0, mid, 240, true)
	_assert_ingredients(ui, 240, 0.0)

	# Live _Process path: re-enable UI processing and let real frames ease a wheel step.
	ui.set_process(true)
	var live_before := str(ui.FocusedRecipe)
	_wheel(ui, "CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(str(ui.FocusedRecipe) != live_before).override_failure_message(
		"Live wheel down should advance focus").is_true()
	assert_float(float(ui.RecipeFocusYForTest)).override_failure_message(
		"Live _Process should ease recipe focus Y back to 0 (got %f)" % float(ui.RecipeFocusYForTest)).is_equal_approx(0.0, 0.01)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
