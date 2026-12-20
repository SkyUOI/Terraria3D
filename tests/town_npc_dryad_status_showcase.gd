extends SceneTree

# Rendered Vulkan showcase for COM-TOWN-DRYAD-WORLD-PURITY-STATUS-BATCH:
# 01: Dryad dialog with vanilla Status button (Legacy.LegacyInterface.49).
# 02: Real deterministic finite macro-world purity survey result after clicking Status.
# 03: Balanced hallow+corrupt override status branch showing percentages + description.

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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _press_button(name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	await process_frame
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

	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	var ok1 := false
	var ok2 := false
	var ok3 := false
	if await _talk_to("Dryad") != null:
		var status_btn = ui.find_child("Status", true, false)
		var greeting := str(ui.find_child("Speech", true, false).text)
		await shot("01_dryad_status_dialog")
		print("Dialog Dryad speaker=%s speech=%s status=%s" % [
			str(ui.find_child("NpcName", true, false).text), greeting,
			str(status_btn.text if status_btn != null else "")])
		ok1 = status_btn != null and status_btn.is_visible_in_tree() \
			and str(status_btn.text) == _tr("Legacy.LegacyInterface.49") \
			and greeting == _tr("Main.Terraria3D.Town.DryadGreeting")

		if await _press_button("Status"):
			var speech := str(ui.find_child("Speech", true, false).text)
			await shot("02_dryad_world_status")
			print("Real world status speech=%s" % speech)
			ok2 = not speech.is_empty() and speech.contains(str(world.WorldName)) \
				and not speech.contains("Town.DryadSpecialText") \
				and speech == str(ui.GetDryadWorldStatusDialogForTest())

		ui.SetDryadWorldPurityOverrideForTest(10, 12, 0)
		if await _press_button("Status"):
			var speech := str(ui.find_child("Speech", true, false).text)
			await shot("03_dryad_status_balanced")
			var expected := "%s %s" % [
				_tr("Town.DryadSpecialText.WorldStatusHallowCorrupt").format([str(world.WorldName), 10, 12]),
				_tr("Town.DryadSpecialText.WorldDescriptionBalanced")]
			print("Balanced status speech=%s" % speech)
			ok3 = speech == expected
		ui.ClearDryadWorldPurityOverrideForTest()
	await _close_ui()
	print("Town NPC Dryad status showcase complete: dialog=%s status=%s balanced=%s" % [str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
