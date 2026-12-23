extends SceneTree

# Rendered Vulkan showcase for UI-CURSOR-HELD-ITEM-VANILLA-PARITY:
# 01: holding Wood x250 (Inventory open) at cursorAlpha 0.6 / cursorScale 0.98:
#     no slot background, 24x22 icon centered at mouse+(26,26)*0.98, stack count at
#     mouse+(10,26)*0.98 scaled 0.98.
# 02: same held stack at peak cursorAlpha 1.0 / cursorScale 1.1 (27 ticks later).
# 03: holding single IronBroadsword (36x36 icon clamped to sizeLimit 32 -> 35.2px at
#     scale 1.1), stack count hidden because stack == 1.

const CURSOR_LOGICAL := Vector2(600.0, 340.0)
const TICK := 1.0 / 60.0

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var hud: Control
var cursor_visual: Control
var held_icon: TextureRect
var held_amount: Label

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

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _push_click(pos: Vector2) -> void:
	_push_motion(pos)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		root.push_input(ev, true)

func _center(node_name: String) -> Vector2:
	var node := ui.find_child(node_name, true, false) as Control
	return node.get_global_rect().get_center()

func _near(a: float, b: float, eps: float = 0.02) -> bool:
	return absf(a - b) <= eps

func _vec_near(a: Vector2, b: Vector2, eps: float = 0.03) -> bool:
	return a.distance_to(b) <= eps

func _icon_scale(pixels: Vector2, cursor_scale: float) -> float:
	return minf(1.0, 32.0 / maxf(pixels.x, pixels.y)) * cursor_scale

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
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	hud = ui.find_child("VanillaHudRoot", true, false) as Control
	cursor_visual = ui.find_child("CursorHeldItem", true, false) as Control
	held_icon = cursor_visual.find_child("HeldIcon", true, false) as TextureRect
	held_amount = cursor_visual.find_child("HeldAmount", true, false) as Label
	player.ClearMainInventory()
	player.GiveItem("Wood", 250)
	player.GiveItem("IronBroadsword", 1)
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	# Freeze automatic _Process pulse so 60 Hz ticks are deterministic.
	ui.set_process(false)

	var cursor_viewport := CURSOR_LOGICAL * hud.scale

	# Pick up Wood x250 with a real click, then park the pointer in the world area.
	_push_click(_center("InvSlot_0"))
	await process_frame
	_push_motion(cursor_viewport)
	ui.ResetCursorPulseForTest()
	ui.AdvanceCursorPulseAtForTest(TICK, CURSOR_LOGICAL)
	var wood_pixels: Vector2 = held_icon.texture.get_size()
	var scale_low := 0.6 * 0.3 + 0.7 + 0.1
	var wood_low := wood_pixels * _icon_scale(wood_pixels, scale_low)
	var low_ok: bool = cursor_visual.visible and cursor_visual.get_child_count() == 2 \
		and held_amount.text == "250" and held_amount.theme_type_variation == "StackCount" \
		and _near(ui.CursorAlphaForTest, 0.6, 0.0005) and _near(ui.CursorScaleForTest, scale_low, 0.0005) \
		and _vec_near(cursor_visual.position, CURSOR_LOGICAL) \
		and _vec_near(held_icon.size, wood_low) \
		and _vec_near(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
			CURSOR_LOGICAL + Vector2(26.0, 26.0) * scale_low) \
		and _vec_near(held_amount.position, Vector2(10.0, 26.0) * scale_low) \
		and _vec_near(held_amount.scale, Vector2.ONE * scale_low) \
		and _vec_near((cursor_visual.position + held_icon.position + held_icon.size * 0.5) * hud.scale,
			cursor_viewport + Vector2(26.0, 26.0) * scale_low * hud.scale, 0.05)
	await shot("01_cursor_held_stack_scale_098")

	# 27 ticks: alpha peaks at 1.0, direction flips, cursorScale 1.1.
	ui.AdvanceCursorPulseAtForTest(27.0 * TICK, CURSOR_LOGICAL)
	var wood_high := wood_pixels * _icon_scale(wood_pixels, 1.1)
	var high_ok: bool = cursor_visual.visible and held_amount.text == "250" \
		and _near(ui.CursorAlphaForTest, 1.0, 0.0005) and ui.CursorDirectionForTest == -1 \
		and _near(ui.CursorScaleForTest, 1.1, 0.0005) \
		and _vec_near(held_icon.size, wood_high) \
		and _vec_near(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
			CURSOR_LOGICAL + Vector2(26.0, 26.0) * 1.1) \
		and _vec_near(held_amount.position, Vector2(10.0, 26.0) * 1.1) \
		and _vec_near(held_amount.scale, Vector2.ONE * 1.1)
	await shot("02_cursor_held_stack_scale_110")

	# Exchange Wood for single IronBroadsword (36x36 -> 32px sizeLimit, 35.2px at scale 1.1).
	_push_click(_center("InvSlot_1"))
	await process_frame
	_push_motion(cursor_viewport)
	ui.AdvanceCursorPulseAtForTest(0.0, CURSOR_LOGICAL)
	var sword_pixels: Vector2 = held_icon.texture.get_size()
	var sword_size := sword_pixels * _icon_scale(sword_pixels, 1.1)
	var single_ok: bool = cursor_visual.visible and held_amount.text == "" \
		and _vec_near(sword_pixels, Vector2(36.0, 36.0), 0.001) \
		and _near(_icon_scale(sword_pixels, 1.1), 1.1 * 32.0 / 36.0, 0.0005) \
		and _vec_near(held_icon.size, sword_size, 0.03) \
		and _vec_near(held_icon.size, Vector2(35.2, 35.2), 0.03) \
		and _vec_near(cursor_visual.position + held_icon.position + held_icon.size * 0.5,
			CURSOR_LOGICAL + Vector2(26.0, 26.0) * 1.1) \
		and _vec_near(held_icon.position, Vector2(26.0, 26.0) * 1.1 - sword_size * 0.5)
	await shot("03_cursor_held_single_icon_clamp32")

	print("Cursor held item showcase complete: low=%s high=%s single_clamp=%s" % [
		str(low_ok), str(high_ok), str(single_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if low_ok and high_ok and single_ok else 1)
