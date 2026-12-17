extends SceneTree

# Rendered Vulkan showcase for the vanilla-style scrolling Credits screen:
# 01: Top of credits roll with title tab, panel border/background and fixed footer.
# 02: Mid-scroll showing centered gold headings and white body lines.
# 03: End of credits roll with the fixed Thanks for playing footer and Back button.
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
	menu.get_node("MainButtons/Credits").emit_signal("pressed")
	await process_frame
	await process_frame
	var panel: Control = menu.get_node("CreditsPanel")
	var view: Control = panel.find_child("CreditsView", true, false)
	view.AutoScroll = false
	view.ResetScroll()
	await shot("01_credits_top")

	var max_scroll: int = int(view.MaxScroll)
	view.SetScrollOffsetForTest(float(max_scroll) * 0.45)
	await shot("02_credits_mid")
	view.SetScrollOffsetForTest(float(max_scroll))
	await shot("03_credits_end")

	print("Credits showcase complete.")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0)
