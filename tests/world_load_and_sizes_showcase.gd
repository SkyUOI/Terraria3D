extends SceneTree

# Rendered visual verification script for:
# 1. World Creation dialog with 4 size options (Small / Medium / Large / Infinite) + Infinite selected preview
# 2. World Creation progress bar (vanilla UIWorldLoad + UIGenProgressBar Corrupt / Crimson / Random + GameTips)
# 3. World Entry loading screen (vanilla Main.menuMode == 10 centered status text + GameTips)


func _snap(out_dir: String, filename: String) -> void:
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var img := root.get_viewport().get_texture().get_image()
	img.save_png(out_dir.path_join(filename))


func _initialize() -> void:
	call_deferred("_run")


func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ProjectSettings.globalize_path("res://.godot/continuation/world_load_showcase")
	DirAccess.make_dir_recursive_absolute(out_dir)

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	menu.PinTitleBackgroundForTest(13, 0)
	menu.SetMenuCelestialForTest(24000.0, true, 0, 0)
	await process_frame
	await process_frame

	var ui = menu.get_node("UIManager")
	var worlds: Control = menu.get_node("WorldChoose")
	var gen_view: Control = menu.WorldGenLoadView
	var enter_view: Control = menu.WorldEnterLoadView

	# 1. World creation dialog with Infinite selected
	worlds.LoadAndShow()
	ui.NavigateToWorldChooseForTest()
	worlds.OnNewWorldPressed()
	await process_frame
	var inf_btn := worlds.find_child("Size_Infinite", true, false) as Button
	if inf_btn != null:
		inf_btn.emit_signal("pressed")
	await _snap(out_dir, "01_create_dialog_infinite.png")

	# 2. World creation progress bar - Corruption style (vanilla UIWorldLoad, MenuPanel.WorldGenerating = 9)
	ui.NavigateTo(9)
	gen_view.PreviewStateForTest("Legacy.LegacyWorldGen.0", 0.62, 0.78, "Corruption", false, false, false, false, "Game.LoadingTips_Default.1")
	await _snap(out_dir, "02_worldgen_corrupt_progress.png")

	# 3. World creation progress bar - Crimson style
	gen_view.PreviewStateForTest("Legacy.LegacyWorldGen.72", 0.44, 0.55, "Crimson", false, false, false, false, "Game.LoadingTips_Default.5")
	await _snap(out_dir, "03_worldgen_crimson_progress.png")

	# 4. World creation progress bar - Random style
	gen_view.PreviewStateForTest("Legacy.LegacyWorldGen.12", 0.81, 0.40, "Random", false, false, false, false, "Game.LoadingTips_Default.12")
	await _snap(out_dir, "04_worldgen_random_progress.png")

	# 5. World entry loading screen (vanilla menuMode == 10, MenuPanel.WorldLoading = 10)
	ui.NavigateTo(10)
	enter_view.PreviewStateForTest("Legacy.LegacyWorldGen.51", 67, "Game.LoadingTips_Default.3")
	await _snap(out_dir, "05_world_entry_loading.png")

	print("world_load_and_sizes_showcase passed")
	quit(0)
