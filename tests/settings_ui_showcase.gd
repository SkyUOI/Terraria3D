extends SceneTree

# Rendered Vulkan showcase for the vanilla-styled main-menu Settings panel:
# 01: Video tab (vanilla UIPanel border/background, title, selected tab, sliders,
#     fullscreen toggle button, resolution/language option buttons, back button).
# 02: Audio tab showing music/sound sliders with live percent labels.
# 03: Controls tab with keybinding list inside scroll container.
# 04: Language tab with the 12 language option list.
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
	await shot("01_settings_video")
	for i in [1, 2, 3]:
		tabs.current_tab = i
		await shot("%02d_settings_%s" % [i + 1, ["video", "audio", "controls", "language"][i]])
	print("Settings UI showcase complete.")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0)
