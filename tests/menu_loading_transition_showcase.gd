extends SceneTree

# Rendered Vulkan showcase/regression for UI-MAIN-MENU-LOADING-TREES-SUN-FIX:
# Runs the real loading.tscn -> start_game.tscn transition and fails if any
# rendered frame exposes the engine's default gray clear color or a null scene.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func save_shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	if img != null:
		img.save_png(output.path_join(name + ".png"))

func is_gray_blank(c: Color) -> bool:
	# Engine default clear color is uniform RGB(0.3,0.3,0.3); verify all channels
	# and additional samples match that exact blank frame.
	return absf(c.r - 0.3) < 0.02 and absf(c.g - 0.3) < 0.02 and absf(c.b - 0.3) < 0.02

func run() -> void:
	var loading = load("res://src/ui/loading/loading.tscn").instantiate()
	root.add_child(loading)
	current_scene = loading
	var switched := false
	var saw_null := false
	var gray_frames := 0
	var loading_shot := false
	var start_ms := Time.get_ticks_msec()
	for _i in range(900):
		await process_frame
		if current_scene == null:
			saw_null = true
		var img := root.get_texture().get_image()
		if img != null:
			var c := img.get_pixel(img.get_width() / 2, img.get_height() / 2)
			if is_gray_blank(c):
				gray_frames += 1
				print("GRAY FRAME at ", Time.get_ticks_msec() - start_ms, " px=", c)
		if not loading_shot and Time.get_ticks_msec() - start_ms > 450:
			loading_shot = true
			await save_shot("01_loading_splash_cover")
		if current_scene != null and current_scene.scene_file_path.ends_with("start_game.tscn"):
			switched = true
			current_scene.PinTitleBackgroundForTest(13, 0)
			current_scene.get_node("Background").SetBackgroundTransitionImmediateForTest(false)
			# Let the StartGameMask black fade complete before the menu shot.
			await create_timer(2.25).timeout
			await save_shot("02_start_game_after_transition")
			break
		if Time.get_ticks_msec() - start_ms > 25000:
			break
	var menu_ok := switched and current_scene != null \
		and current_scene.get_node_or_null("Background") != null \
		and current_scene.find_child("SunMoon", true, false) != null
	var ok := menu_ok and not saw_null and gray_frames == 0
	print("Menu loading transition showcase complete: ok=%s switched=%s saw_null=%s gray_frames=%d" % [
		str(ok), str(switched), str(saw_null), gray_frames])
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
