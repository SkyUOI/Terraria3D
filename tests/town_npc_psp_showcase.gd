extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-PAINTER-PRINCESS-SANTACLAUS-SHOP-BATCH:
# Painter dialog + primary shop + Decor shop, Princess dialog + shop, and
# SantaClaus dialog + shop.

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

func _capture_shop_state(type_id: String, action: String, hover_slot: int, file_name: String) -> bool:
	var shop_button = ui.find_child(action, true, false)
	if shop_button == null or not shop_button.is_visible_in_tree():
		print("Town NPC showcase missing action ", action, " for ", type_id)
		return false
	shop_button.emit_signal("pressed")
	await process_frame
	await process_frame
	if not bool(ui.ShopOpen):
		print("Town NPC showcase failed to open ", action, " shop for ", type_id)
		return false
	await _hover_control(ui.find_child("ShopSlot_%d" % hover_slot, true, false))
	await shot(file_name)
	var slots := 0
	for i in range(40):
		if not str(ui.ShopItemAt(i)).is_empty():
			slots += 1
	print("Shop %s/%s open=%s slots=%d slot%d=%s price=%d" % [
		type_id, action, str(ui.ShopOpen), slots, hover_slot,
		str(ui.ShopItemAt(hover_slot)), int(ui.ShopPriceAt(hover_slot))])
	await _close_ui()
	return true

func _capture_npc(type_id: String, hover_slot: int, prefix: String) -> bool:
	var npc := await _talk_to(type_id)
	if npc == null:
		print("Town NPC showcase failed to talk to ", type_id)
		return false
	await shot(prefix + "_dialog")
	var speaker := str(ui.find_child("NpcName", true, false).text)
	var speech := str(ui.find_child("Speech", true, false).text)
	print("Dialog %s speaker=%s speech=%s" % [type_id, speaker, speech])
	return await _capture_shop_state(type_id, "Shop", hover_slot, prefix + "_shop")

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
	# Santa Claus arrives after Frost Legion defeat during the Christmas season.
	world.XMasSeasonOverrideForTest = 1
	world.MarkFrostLegionDefeated()
	world.TrySpawnSantaClausIfEligible()
	await process_frame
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
	var ok1: bool = await _capture_npc("Painter", 0, "01_painter")
	var ok2 := false
	if await _talk_to("Painter") != null:
		ok2 = await _capture_shop_state("Painter", "Decor", 0, "02_painter_decor")
	await _close_ui()
	var ok3: bool = await _capture_npc("Princess", 0, "03_princess")
	var ok4: bool = await _capture_npc("SantaClaus", 0, "04_santaclaus")
	print("Town NPC PSP showcase complete: painter=%s decor=%s princess=%s santa=%s" % [
		str(ok1), str(ok2), str(ok3), str(ok4)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 and ok4 else 1)
