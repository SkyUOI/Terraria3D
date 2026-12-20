extends SceneTree

# Rendered Vulkan showcase for COM-CHARACTER-CREATION-HAIR-PICKER-BATCH:
# Vanilla Character Creation -> Hair tab with 10-column scrolling 213-style preview grid.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var choose: Control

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

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	var single = menu.get_node("MainButtons/SinglePlayer") as Button
	if single == null:
		print("CharacterCreation showcase failed: missing SinglePlayer")
		quit(1)
		return
	single.emit_signal("pressed")
	await process_frame
	await process_frame
	choose = menu.get_node("PlayerChoose") as Control
	var new_btn = choose.find_child("NewButton", true, false) as Button
	if new_btn == null:
		print("CharacterCreation showcase failed: missing NewButton")
		quit(1)
		return
	new_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	var hair_tab = choose.find_child("CharTab_2", true, false) as Button
	if hair_tab == null:
		print("CharacterCreation showcase failed: missing CharTab_2")
		quit(1)
		return
	hair_tab.emit_signal("pressed")
	await process_frame
	await process_frame
	var scroll = choose.find_child("HairStyleScroll", true, false) as ScrollContainer
	var grid = choose.find_child("HairStyleGrid", true, false) as GridContainer
	var count := int(choose.HairButtonCountForTest)
	if scroll == null or grid == null:
		print("CharacterCreation showcase failed: missing hair scroll/grid")
		quit(1)
		return
	await shot("01_character_creation_hair_styles")
	print("CharacterCreation style=%d buttons=%d columns=%d scroll_max=%.1f viewport=%.1f" % [
		int(choose.SelectedHairStyleForTest), count, int(grid.columns),
		scroll.get_v_scroll_bar().max_value, scroll.size.y])
	var ok1 := count == 213 and int(grid.columns) == 10 and int(grid.get_child_count()) == 213
	scroll.scroll_vertical = 420
	await process_frame
	await process_frame
	await shot("02_character_creation_hair_scrolled")
	print("CharacterCreation scrolled y=%d" % int(scroll.scroll_vertical))
	var ok2 := int(scroll.scroll_vertical) > 0
	var style_btn = choose.find_child("Hair_228", true, false) as Button
	if style_btn != null:
		style_btn.emit_signal("pressed")
		await process_frame
		await process_frame
		scroll.scroll_vertical = 160
		await process_frame
		await shot("03_character_creation_hair_selected")
		print("CharacterCreation selected style=%d count=%d" % [
			int(choose.SelectedHairStyleForTest), int(choose.HairButtonCountForTest)])
	var ok3 := int(choose.SelectedHairStyleForTest) == 228 and int(choose.HairButtonCountForTest) == 213
	print("CharacterCreation hair showcase complete: styles=%s scrolled=%s selected=%s" % [str(ok1), str(ok2), str(ok3)])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
