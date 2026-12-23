extends SceneTree

# Rendered Vulkan showcase for UI-CRAFTING-STRIP-SCROLL-ANIMATION-VANILLA-PARITY:
# 01: Open inventory crafting strip at rest (focusY=0): centered focused recipe
#     (scale 1, Inventory_Back14), 0.75-scale neighbors, 100/(|y|+100) edge rows and
#     GetItemSlotColors fade colors.
# 02: Real wheel-down + 2 animation ticks: focus-row anchor 48.3535, old focus row
#     sliding/scaling above center, ingredients dimmed by |focusY|*2.
# 03: Fast 5-row wheel jump mid-scroll after 10 ticks: rows remain offset around the
#     moving focus anchor with the same clamp/scale/fade rules.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _slot(name: String) -> Control:
	return ui.find_child(name, true, false) as Control

func _bg(name: String) -> TextureRect:
	return _slot(name).find_child("Bg", true, false) as TextureRect

func _icon(name: String) -> TextureRect:
	return _slot(name).find_child("Icon", true, false) as TextureRect

func _gray(byte_value: int) -> Color:
	var v := byte_value / 255.0
	return Color(v, v, v, v)

func _expected_colors(y: float, mid: float, pulse_byte: int) -> Array:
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

func _slot_matches(name: String, y: float, mid: float, pulse_byte: int, focused: bool) -> bool:
	var root := _slot(name)
	if root == null or not root.visible:
		return false
	var scale := maxf(0.75, 100.0 / (absf(y) + 100.0))
	var expected_pos := Vector2(floor(46.0 - 26.0 * scale), floor(30.0 + y * scale - 30.0 * scale))
	if not root.position.is_equal_approx(expected_pos):
		return false
	if not root.size.is_equal_approx(Vector2(52.0, 52.0) * scale):
		return false
	var colors := _expected_colors(y, mid, pulse_byte)
	var bg := _bg(name)
	var path := str(bg.texture.resource_path)
	if focused:
		if not path.ends_with("Inventory_Back14.png"):
			return false
		var ratio := float(colors[0]) / 255.0
		var gold := 1.0 if ratio >= 0.7 else clampf(ratio / 0.7, 0.0, 1.0)
		if not bg.modulate.is_equal_approx(_gray(int(gold * 255.0))):
			return false
	else:
		if not path.ends_with("Inventory_Back4.png"):
			return false
		if not bg.modulate.is_equal_approx(_gray(int(colors[0]))):
			return false
	return _icon(name).modulate.is_equal_approx(_gray(int(colors[1])))

func _ingredient_matches(pulse_byte: int, focus_y: float) -> bool:
	var ing := _slot("Ingredient_0")
	var raw := float(pulse_byte + 50) - absf(focus_y) * 2.0
	var should_visible := raw != 0.0
	if ing == null or ing.visible != should_visible:
		return false
	if not should_visible:
		return true
	var channel: int = max(0, int(raw - 50.0))
	return _bg("Ingredient_0").modulate.is_equal_approx(_gray(channel)) \
		and _icon("Ingredient_0").modulate.is_equal_approx(Color.WHITE)

func _wheel(name: String, button: int) -> void:
	var node := _slot(name)
	if node == null:
		return
	var pos := node.get_global_rect().get_center()
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = button
		ev.pressed = pressed
		root.push_input(ev, true)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true

	# Place a real WorkBench nearby to expose a long Wood/Stone recipe list.
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i(4, 4, 4)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-2, 4):
		for y in range(-1, 8):
			tool.set_voxel(cell + Vector3i(x, y, 0), world.GetBlockModel("Stone") if y < 0 else 0)
	tool = null
	await physics_frame
	player.ClearMainInventory()
	player.GiveItem("Wood", 500)
	player.GiveItem("StoneBlock", 500)
	player.GiveItem("Torch", 20)
	player.GiveItem("WorkBench", 1)
	player.SelectItemById("WorkBench")
	var placed := bool(player.PlaceSelectedBlockAt(cell)) and bool(player.HasNearbyStation("WorkBench"))
	player.SelectItemById("Wood")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	var pulse := int(ui.InventoryBackByteForTest)
	var mid := float(ui.RecipeMiddleYForTest)
	var count := int(ui.AvailableRecipeCountForTest)
	var rest_ok: bool = placed and count >= 6 and pulse == 240 and absf(float(ui.RecipeFocusYForTest)) < 0.001 \
		and _slot_matches("CraftSlot_0", 0.0, mid, pulse, true) \
		and _slot_matches("CraftSlot_1", 65.0, mid, pulse, false) \
		and _slot_matches("CraftSlot_2", 130.0, mid, pulse, false) \
		and _ingredient_matches(pulse, 0.0)
	var fade_offset := -1
	for k in range(1, 8):
		var y: float = float(k) * 65.0
		if y > mid - 100.0 and y <= mid and k < count:
			fade_offset = k
			break
	if fade_offset > 0:
		rest_ok = rest_ok and _slot_matches("CraftSlot_%d" % fade_offset, float(fade_offset) * 65.0, mid, pulse, false)
	await shot("01_crafting_strip_rest_scale_fade")

	# 02: One wheel down, then two fixed 60 Hz animation ticks.
	_wheel("CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	await process_frame
	ui.StepCraftingStripAnimationForTest(2.0 / 60.0)
	var y_scroll := float(ui.RecipeFocusYForTest)
	var scroll_ok: bool = absf(y_scroll - 48.3535) < 0.001 \
		and _slot_matches("CraftSlot_0", y_scroll, mid, pulse, true) \
		and _slot_matches("CraftSlot_-1", y_scroll - 65.0, mid, pulse, false) \
		and _slot_matches("CraftSlot_1", y_scroll + 65.0, mid, pulse, false) \
		and _ingredient_matches(pulse, y_scroll)
	await shot("02_crafting_strip_scroll_mid_tick")

	# Settle, then jump into the outer fade band and sample ten ticks into that ease.
	ui.StepCraftingStripAnimationForTest(20.0 / 60.0)
	var jump_steps := 1
	while float(jump_steps) * 65.0 <= mid - 100.0 and jump_steps + 1 < count:
		jump_steps += 1
	for _i in range(jump_steps):
		_wheel("CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	await process_frame
	var jump_start := float(ui.RecipeFocusYForTest)
	ui.StepCraftingStripAnimationForTest(10.0 / 60.0)
	var jump_y := float(ui.RecipeFocusYForTest)
	var jump_ok: bool = jump_start > mid - 100.0 and absf(jump_y - jump_start) > 50.0 \
		and _slot_matches("CraftSlot_0", jump_y, mid, pulse, true) \
		and _slot_matches("CraftSlot_-1", jump_y - 65.0, mid, pulse, false) \
		and _ingredient_matches(pulse, jump_y)
	await shot("03_crafting_strip_fast_jump_mid_scroll")

	print("Crafting strip scroll showcase complete: placed=%s count=%d mid=%.0f rest=%s scroll=%s jump=%s" % [
		str(placed), count, mid, str(rest_ok), str(scroll_ok), str(jump_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if rest_ok and scroll_ok and jump_ok else 1)
