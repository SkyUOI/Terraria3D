extends SceneTree

# Rendered Vulkan showcase for UI-SETTINGS-RIGHT-CONTENT-ANCHOR-PARITY:
# 01: Audio settings page with right column centered on vanilla 3/4 anchor and
#     slider labels/bars at vanilla offsets.
# 02: Interface page switched, preserving right-column anchors.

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

func _is_close(a: float, b: float) -> bool:
	return absf(a - b) <= 0.05

func _check_page(page: Control, require_sliders: bool) -> bool:
	if page == null:
		return false
	var headings := page.find_children("Heading", "Label", true, false)
	if headings.is_empty():
		return false
	for heading in headings:
		var label := heading as Label
		if not _is_close(label.position.x + label.size.x * 0.5, 147.5):
			return false
	if require_sliders:
		for slider_name in ["MusicVolume", "SoundVolume", "CameraZoom", "UiScale"]:
			var slider := page.find_child(slider_name, true, false) as HSlider
			var label := page.find_child(slider_name + "Value", true, false) as Label
			if slider == null or label == null:
				return false
			if not _is_close(slider.position.x, 152.0) or not _is_close(slider.size.x, 133.5):
				return false
			if not _is_close(label.position.x + label.get_combined_minimum_size().x * 0.5, 77.5):
				return false
		for action_name in ["AutoSave", "ToggleCamBtn"]:
			var button := page.find_child(action_name, true, false) as Button
			if button == null or not _is_close(button.position.x + button.size.x * 0.5, 147.5):
				return false
	else:
		var show_tips := page.find_child("ShowTips", true, false) as Button
		if show_tips == null or not _is_close(show_tips.position.x + show_tips.size.x * 0.5, 147.5):
			return false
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
	await create_timer(0.4).timeout
	var button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if button != null:
		button.emit_signal("pressed")
	await process_frame
	await process_frame
	var page := ui.find_child("OptionsPage", true, false) as Control
	var audio_ok := _check_page(page, true)
	await shot("01_settings_right_anchor_audio")
	var category := ui.find_child("Category_1", true, false) as BaseButton
	if category != null:
		category.emit_signal("pressed")
	await process_frame
	await process_frame
	var interface_ok := _check_page(page, false)
	await shot("02_settings_right_anchor_interface")
	print("Settings right content anchor showcase complete: audio=%s interface=%s" % [
		str(audio_ok), str(interface_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if audio_ok and interface_ok else 1)
