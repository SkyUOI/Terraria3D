extends SceneTree

# Rendered Vulkan showcase for the main-menu Settings Controls page:
# 01: Localized action rows with vanilla option-button key slots and Reset to Defaults.
# 02: Active capture state ("Press a key...") on the Move Forward key slot.
# 03: Rebound Move Forward = K persisted after capture.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	menu.get_node("Mask").hide()
	await process_frame
	menu.get_node("MainButtons/Settings").emit_signal("pressed")
	await process_frame
	await process_frame
	var panel: Control = menu.get_node("SettingsPanel")
	var tabs := panel.find_child("TabContainer", true, false) as TabContainer
	tabs.current_tab = 2
	await process_frame
	await shot("01_keybindings_default")

	var forward := panel.find_child("KeyButton_move_forward", true, false) as Button
	if forward != null:
		forward.emit_signal("pressed")
	await process_frame
	await shot("02_keybindings_prompt")

	var ev := InputEventKey.new()
	ev.keycode = KEY_K
	ev.physical_keycode = KEY_K
	ev.pressed = true
	root.push_input(ev, true)
	await process_frame
	var release := InputEventKey.new()
	release.keycode = KEY_K
	release.physical_keycode = KEY_K
	release.pressed = false
	root.push_input(release, true)
	await process_frame
	await shot("03_keybindings_rebound")

	var reset := panel.find_child("ResetKeybindingsButton", true, false) as Button
	if reset != null:
		reset.emit_signal("pressed")
	var cfg := ProjectSettings.globalize_path("user://keybindings.cfg")
	if FileAccess.file_exists(cfg):
		DirAccess.remove_absolute(cfg)
	print("Keybindings showcase complete.")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0)
