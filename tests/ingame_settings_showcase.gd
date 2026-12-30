extends SceneTree

# Rendered Vulkan showcase for UI-INGAME-SETTINGS-FULL-PARITY:
# 01 General, 02 Interface, 03 Video, 04 Cursor, 05 Keybinds, 06 Achievements.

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
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _press(node_name: String) -> bool:
	var node := ui.find_child(node_name, true, false) as BaseButton
	if node == null:
		return false
	node.emit_signal("pressed")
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
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await create_timer(0.3).timeout
	var ok := true
	if not await _press("VanillaSettingsButton"):
		ok = false
	await shot("01_settings_general")
	var page_names := ["general", "interface", "video", "cursor"]
	for page in [1, 2, 3]:
		if not await _press("Category_%d" % page):
			ok = false
		await shot("0%d_settings_%s" % [page + 1, page_names[page]])
	# Keybinds submenu (Controls row = Category_4)
	if not await _press("Category_4"):
		ok = false
	await shot("05_settings_keybinds")
	var back := ui.find_child("KeybindsBackButton", true, false) as BaseButton
	if back != null:
		back.emit_signal("pressed")
		await process_frame
		await process_frame
	# Achievements submenu (Category_5)
	if not await _press("Category_5"):
		ok = false
	await shot("06_settings_achievements")
	var ach_view := ui.find_child("InGameAchievementsView", true, false)
	var view_ok: bool = ach_view != null and ach_view.is_visible_in_tree()
	print("Ingame settings showcase complete: ok=%s achievements=%s" % [str(ok), str(view_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok and view_ok else 1)
