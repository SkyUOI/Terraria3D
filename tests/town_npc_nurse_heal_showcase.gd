extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-NURSE-HEAL-COST-SERVICE-BATCH:
# Vanilla Nurse Heal action with localized price and success dialogue after paying,
# full heal and removable-debuff cleanup.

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
	player.Health = 30
	player.HealthMax = 100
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
	player.ClearMainInventory()
	player.SetCoinPurseCopper(1000000)
	player.ApplyBuff("OnFire", 5.0)
	if await _talk_to("Nurse") != null:
		var heal_btn = ui.find_child("Heal", true, false)
		await shot("01_nurse_dialog_heal_cost")
		var cost := int(ui.NurseHealCostForTest)
		print("Dialog Nurse speaker=%s speech=%s heal=%s cost=%d" % [
			str(ui.find_child("NpcName", true, false).text),
			str(ui.find_child("Speech", true, false).text),
			str(heal_btn.text if heal_btn != null else ""), cost])
		ok1 = heal_btn != null and heal_btn.is_visible_in_tree() and str(heal_btn.text).length() > str(TranslationServer.translate("Legacy.LegacyInterface.54")).length()
		var coins_before := int(player.TotalCopperCoins)
		if heal_btn != null:
			heal_btn.emit_signal("pressed")
			await process_frame
			await process_frame
			await shot("02_nurse_healed")
			var speech := str(ui.find_child("Speech", true, false).text)
			var coins_after := int(player.TotalCopperCoins)
			print("Healed Nurse speech=%s health=%d coins_before=%d coins_after=%d on_fire=%s" % [
				speech, int(player.Health), coins_before, coins_after, str(player.HasBuff("OnFire"))])
			ok2 = int(player.Health) == 100 and not bool(player.HasBuff("OnFire")) \
				and coins_before - coins_after == cost and coins_before - coins_after > 0
	await _close_ui()
	print("Town NPC Nurse showcase complete: dialog=%s healed=%s" % [str(ok1), str(ok2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 else 1)
