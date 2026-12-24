extends SceneTree

# Rendered Vulkan showcase for UI-SETTINGS-PANEL-INVBACK13-TEXTURES:
# 01: In-game Settings default Audio category with vanilla Inventory_Back13 DrawInvBG
#     outer panel and category/options columns.
# 02: Interface category switched, keeping same vanilla panel textures.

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

func _panel_ok(name: String, expected_alpha: float) -> bool:
	var panel := ui.find_child(name, true, false) as NinePatchRect
	if panel == null:
		return false
	if not str(panel.texture.resource_path).ends_with("Inventory_Back13.png"):
		return false
	if panel.patch_margin_left != 10 or panel.patch_margin_top != 10:
		return false
	return absf(panel.self_modulate.a - expected_alpha) < 0.002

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
	await create_timer(0.4).timeout
	var button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if button != null:
		button.emit_signal("pressed")
	await process_frame
	await process_frame
	var outer_ok := _panel_ok("Options", 0.685)
	var inner_ok := _panel_ok("Categories", 0.785) and _panel_ok("OptionsPage", 0.785)
	await shot("01_settings_audio_panel")
	var category := ui.find_child("Category_1", true, false) as BaseButton
	if category != null:
		category.emit_signal("pressed")
	await process_frame
	await process_frame
	var switched_ok := _panel_ok("OptionsPage", 0.785)
	await shot("02_settings_interface_panel")
	print("Settings panel texture showcase complete: outer=%s inner=%s switched=%s" % [
		str(outer_ok), str(inner_ok), str(switched_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if outer_ok and inner_ok and switched_ok else 1)
