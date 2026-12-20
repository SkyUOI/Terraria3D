extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-STYLIST-HAIR-WINDOW-BATCH:
# Vanilla Stylist Hair Style action and 534x198 HairStyleBack window with 15 previews,
# HSL color bars, Buy/Cancel labels and live price updates.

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

func _talk_to(type_id: String) -> Node:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	var npc := _find_npc(type_id)
	if npc == null:
		return null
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
		return null
	return npc

func _click_hair_bar(bar_name: String, local_x: float) -> void:
	var bar = ui.find_child(bar_name, true, false) as Control
	if bar == null:
		return
	var down := InputEventMouseButton.new()
	down.button_index = MOUSE_BUTTON_LEFT
	down.pressed = true
	down.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", down)
	await process_frame
	var up := InputEventMouseButton.new()
	up.button_index = MOUSE_BUTTON_LEFT
	up.pressed = false
	up.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", up)
	await process_frame
	await process_frame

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
	var ok1 := false
	var ok2 := false
	var ok3 := false
	if await _talk_to("Stylist") != null:
		var hair_btn = ui.find_child("HairStyle", true, false)
		await shot("01_stylist_dialog")
		print("Dialog Stylist speaker=%s speech=%s hair_action=%s" % [
			str(ui.find_child("NpcName", true, false).text),
			str(ui.find_child("Speech", true, false).text),
			str(hair_btn.text if hair_btn != null else "")])
		ok1 = hair_btn != null and hair_btn.is_visible_in_tree() and str(hair_btn.text) == str(TranslationServer.translate("Main.GameUI.HairStyle"))
		if hair_btn != null:
			var initial_style := int(ui.HairWindowSelectedStyle)
			hair_btn.emit_signal("pressed")
			await process_frame
			await process_frame
			await shot("02_stylist_hair_window")
			print("HairWindow open=%s styles=%d price=%d style=%d" % [
				str(ui.HairWindowOpen), int(ui.HairWindowStyleCount), int(ui.HairWindowPrice), initial_style])
			ok2 = bool(ui.HairWindowOpen) and int(ui.HairWindowStyleCount) == 213
			var slot = ui.find_child("HairSlot_5", true, false)
			if slot != null:
				slot.emit_signal("pressed")
				await process_frame
				await process_frame
			await _click_hair_bar("HairHueBar", 4.0 + 178.0 * 0.25)
			await shot("03_stylist_hair_selected")
			var price := int(ui.HairWindowPrice)
			var selected_style := int(ui.HairWindowSelectedStyle)
			var selected_color := str(ui.HairWindowSelectedColorHex)
			var buy = ui.find_child("HairBuy", true, false)
			print("HairSelected style=%d color=%s price=%d buy=%s" % [
				selected_style, selected_color, price, str(buy.text if buy != null else "")])
			player.SetCoinPurseCopper(1000000)
			if buy != null:
				buy.emit_signal("pressed")
				await process_frame
				await process_frame
			await shot("04_stylist_hair_bought")
			var coins := int(player.TotalCopperCoins)
			print("HairBought open=%s style=%d color=%s coins=%d expected=%d" % [
				str(ui.HairWindowOpen), int(ui.HairWindowSelectedStyle),
				str(ui.HairWindowSelectedColorHex), coins, 1000000 - price])
			ok3 = not bool(ui.HairWindowOpen) and int(ui.HairWindowSelectedStyle) == selected_style \
				and str(ui.HairWindowSelectedColorHex) == selected_color and coins == 1000000 - price and price > 0
	await _close_ui()
	print("Town NPC Stylist showcase complete: dialog=%s window=%s bought=%s" % [str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
