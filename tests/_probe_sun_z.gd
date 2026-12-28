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
	var btn := menu.get_node("MainButtons/SinglePlayer") as Button
	var center := btn.global_position + btn.size * 0.5
	sun_moon.set_process(false)
	sun_moon.position = center
	print("btn center=", center, " sun top_level=", sun_moon.top_level)
	await save_frame("sun_on_button_toplevel")
	var bg: Node = menu.get_node("Background")
	print("bg children=", bg.get_children().map(func(c): return [c.name, c.get_class()]))
	print("root children=", menu.get_children().map(func(c): return c.name))
	sun_moon.top_level = false
	sun_moon.position = center
	await save_frame("sun_on_button_notoplevel")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0)
