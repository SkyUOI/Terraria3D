extends SceneTree

# Rendered Vulkan showcase for UI-ITEM-TOOLTIP-VANILLA-PARITY:
# 01: Inventory item tooltip with Utils.DrawInvBG background, 14/13 offset and line metrics.
# 02: Cursor-held item adds MouseTextInner +34px (panel offset 48 instead of 14).
# 03: Merchant shop open: zero-value item shows gray "No value" price line.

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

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
	if node == null:
		return Vector2.ZERO
	return node.get_global_rect().get_center()

func _hover(node_name: String) -> void:
	_push_motion(_center(node_name))
	await process_frame
	await process_frame

func _close_ui() -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking or ui.ShopOpen:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _open_inventory() -> void:
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await process_frame

func _open_merchant_shop() -> bool:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var merchant: Node = null
	for npc in get_nodes_in_group("npc"):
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
	merchant.visible = true
	merchant.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(merchant.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ShopOpen)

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
	await create_timer(0.8).timeout
	await process_frame

	# 01: regular inventory item tooltip.
	await _close_ui()
	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	player.GiveItem("DirtBlock", 1)
	await _open_inventory()
	await _hover("InvSlot_1")
	await shot("01_item_tooltip_inventory")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var bg := ui.find_child("TooltipBackground", true, false) as NinePatchRect
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var normal_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree() \
		and bg != null and tip_text != null \
		and bg.modulate.is_equal_approx(Color(23.0 / 255.0, 25.0 / 255.0, 81.0 / 255.0, 1.0) * 0.925) \
		and tip_text.position.is_equal_approx(Vector2(14.0, 9.0)) \
		and tip_text.text.contains(_tr("Items.ItemName.DirtBlock"))

	# 02: pick up Torch from slot 0, then hover DirtBlock in slot 1: held-item offset.
	_push_click(_center("InvSlot_0"))
	await process_frame
	await process_frame
	await _hover("InvSlot_1")
	await shot("02_item_tooltip_held_offset")
	var tip_held := ui.find_child("Tooltip", true, false) as Control
	var held_cursor: Vector2 = _center("InvSlot_1") / (ui.find_child("VanillaHudRoot", true, false) as Control).scale.x
	var held_ok: bool = tip_held != null and tip_held.visible \
		and tip_held.position.distance_to((held_cursor + Vector2(48.0, 13.0)).round()) < 0.8
	# Return held Torch to empty slot 0.
	_push_click(_center("InvSlot_0"))
	await process_frame
	await process_frame

	# 03: shop open with zero-value DirtBlock hovered -> "No value".
	var shop_ok := await _open_merchant_shop()
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 1)
	player.GiveItem("Torch", 1)
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	await _hover("InvSlot_0")
	await shot("03_item_tooltip_shop_no_value")
	var price := ui.find_child("TooltipPrice", true, false) as Label
	var no_value_ok: bool = shop_ok and tip != null and tip.visible and price != null and price.visible \
		and price.text == _tr("Legacy.LegacyTooltip.51") \
		and price.get_theme_color("font_color").is_equal_approx(Color(120.0 / 255.0, 120.0 / 255.0, 120.0 / 255.0))

	print("Item tooltip showcase complete: normal=%s held=%s shop_no_value=%s" % [
		str(normal_ok), str(held_ok), str(no_value_ok)])
	await _close_ui()
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if normal_ok and held_ok and no_value_ok else 1)
