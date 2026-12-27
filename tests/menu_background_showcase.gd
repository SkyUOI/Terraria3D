extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-BACKGROUND-PARITY:
# 01: Main menu using reference Menu.png-style vanilla cliff/valley sky-island
#     backdrop (Background_93 + Background_94) without pines or cloud bands.

var output := OS.get_environment("SCREENSHOT_DIR")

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
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(6):
		await process_frame
	var background := menu.get_node("Background") as Control
	var cliffs := background.find_child("Cliffs", true, false) as TextureRect
	var valley := background.find_child("Valley", true, false) as TextureRect
	await shot("01_main_menu_reference_backdrop")
	var ok := cliffs != null and valley != null and cliffs.visible and valley.visible \
		and background.find_child("Pines", true, false) == null \
		and background.find_child("HighClouds", true, false) == null \
		and background.find_child("LowClouds", true, false) == null
	print("Menu background showcase complete: ok=%s cliffs=%s valley=%s" % [
		str(ok), str(cliffs != null), str(valley != null)])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
