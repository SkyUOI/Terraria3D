extends SceneTree

# Rendered Vulkan showcase for COM-TRADE-PRICES-FULL-VALUES-BATCH:
# 01: Inventory tooltip sell price for SteampunkWings (3,000,000 value) with Merchant shop open.
# 02: Inventory tooltip sell price for ShroomiteHeadgear / previously unpriced gear.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	["SteampunkWings", 1],
	["ShroomiteHeadgear", 1],
	["LeatherWhip", 1],
	["CompanionCube", 1],
	["JunoniaShell", 1],
	["CookedMarshmallow", 5],
	["DD2FlameburstTowerT1Popper", 1],
	["Torch", 5],
]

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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _open_shop(type_id: String) -> bool:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	var npc := _find_npc(type_id)
	if npc == null:
		return false
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ShopOpen)

func _shot_item(slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for entry in ITEMS:
		player.GiveItem(str(entry[0]), int(entry[1]))
	if not bool(ui.ShopOpen):
		if not await _open_shop("Merchant"):
			return false
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_%d" % slot, true, false))
	await shot(file_name)
	var tip = ui.find_child("Tooltip", true, false)
	var price = ui.find_child("TooltipPrice", true, false)
	var visible_now: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	var price_text := str(price.text) if price != null else ""
	print("Trade price showcase %s slot%d=%s price='%s' visible=%s" % [
		file_name, slot, str(ITEMS[slot][0]), price_text, str(visible_now)])
	return visible_now and not price_text.is_empty()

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
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame
	player.ClearMainInventory()
	for entry in ITEMS:
		player.GiveItem(str(entry[0]), int(entry[1]))
	var opened: bool = await _open_shop("Merchant")
	var ok1: bool = opened and await _shot_item(0, "01_trade_prices_wings")
	var ok2: bool = opened and await _shot_item(1, "02_trade_prices_headgear")
	print("Trade prices showcase complete: opened=%s ok=%s/%s" % [str(opened), str(ok1), str(ok2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 else 1)
