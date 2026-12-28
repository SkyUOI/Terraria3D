extends SceneTree

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func save_frame(name: String) -> void:
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	if img != null and not output.is_empty():
		img.save_png(output.path_join(name + ".png"))

func run() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(6):
		await process_frame
	var sun_moon := menu.find_child("SunMoon", true, false) as Sprite2D
	for t in [[13500.0, true], [22000.0, true], [27000.0, true], [30000.0, true], [36000.0, true], [16200.0, false]]:
		menu.SetMenuCelestialForTest(t[0], t[1], 3, 2)
		await process_frame
		await process_frame
		print("T=", t, " sun pos=", sun_moon.global_position, " z=", sun_moon.z_index, " top=", sun_moon.top_level, " idx=", sun_moon.get_parent().get_parent().get_index(), " root_children=", menu.get_children().map(func(c): return c.name))
		await save_frame("menu_t%d_%s" % [int(t[0]), "day" if t[1] else "night"])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0)
