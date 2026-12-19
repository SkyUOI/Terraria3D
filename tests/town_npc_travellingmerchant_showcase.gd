extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-TRAVELLINGMERCHANT-DYNAMIC-SHOP-BATCH:
# Travelling Merchant (NPC 368) dialog, dynamic seed 12345 shop, hardmode seed 777 shop
# and the localized Mood report.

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

func _capture_shop(action: String, hover_slot: int, file_name: String) -> bool:
	var shop_button = ui.find_child(action, true, false)
	if shop_button == null or not shop_button.is_visible_in_tree():
		print("TravellingMerchant showcase missing action ", action)
		return false
	shop_button.emit_signal("pressed")
	await process_frame
	await process_frame
	if not bool(ui.ShopOpen):
		print("TravellingMerchant showcase failed to open shop")
		return false
	await _hover_control(ui.find_child("ShopSlot_%d" % hover_slot, true, false))
	await shot(file_name)
	var slots := 0
	for i in range(40):
		if not str(ui.ShopItemAt(i)).is_empty():
			slots += 1
	print("Shop TravellingMerchant open=%s slots=%d slot%d=%s price=%d multiplier=%.2f" % [
		str(ui.ShopOpen), slots, hover_slot, str(ui.ShopItemAt(hover_slot)),
		int(ui.ShopPriceAt(hover_slot)), float(ui.CurrentShopPriceMultiplier)])
	return true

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

	world.TravelShopSeedOverrideForTest = 12345
	world.ResetTravelShopForTest()
	var ok_dialog := false
	var ok_shop := false
	if await _talk_to("TravellingMerchant") != null:
		ok_dialog = true
		await shot("01_travellingmerchant_dialog")
		print("Dialog TravellingMerchant speaker=%s speech=%s" % [
			str(ui.find_child("NpcName", true, false).text),
			str(ui.find_child("Speech", true, false).text)])
		ok_shop = await _capture_shop("Shop", 0, "02_travellingmerchant_shop")
	await _close_ui()

	world.TravelShopSeedOverrideForTest = 777
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.ResetTravelShopForTest()
	var ok_hard := false
	if await _talk_to("TravellingMerchant") != null:
		ok_hard = await _capture_shop("Shop", 0, "03_travellingmerchant_shop_hardmode")
	await _close_ui()

	world.WorldEvents.HardmodeOverrideForTest = -1
	var ok_mood := false
	if await _talk_to("TravellingMerchant") != null:
		var mood_button = ui.find_child("Mood", true, false)
		if mood_button != null:
			mood_button.emit_signal("pressed")
			await process_frame
			await process_frame
			await shot("04_travellingmerchant_mood")
			print("Mood TravellingMerchant speech=%s" % str(ui.find_child("Speech", true, false).text))
			ok_mood = true
	await _close_ui()

	print("Town NPC TravellingMerchant showcase complete: dialog=%s shop=%s hard=%s mood=%s" % [
		str(ok_dialog), str(ok_shop), str(ok_hard), str(ok_mood)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok_dialog and ok_shop and ok_hard and ok_mood else 1)
