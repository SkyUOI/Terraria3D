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
		# sample center pixel and corner
		print("FRAME ", name, " center=", img.get_pixel(img.get_width() / 2, img.get_height() / 2),
			" corner=", img.get_pixel(4, 4), " t=", Time.get_ticks_msec())

func run() -> void:
	var loading = load("res://src/ui/loading/loading.tscn").instantiate()
	root.add_child(loading)
	current_scene = loading
	await process_frame
	await create_timer(0.3).timeout
	await save_frame("loading_030")
	await create_timer(1.2).timeout
	await save_frame("loading_150")
	await create_timer(2.8).timeout
	await save_frame("loading_430")
	var switched := false
	for i in range(400):
		await process_frame
		if current_scene != null and current_scene.scene_file_path.ends_with("start_game.tscn"):
			switched = true
			print("SWITCHED at frame ", i, " t=", Time.get_ticks_msec())
			break
	if not switched:
		print("NOT SWITCHED")
	for i in range(40):
		await save_frame("start_%02d" % i)
		await create_timer(0.05).timeout
	quit(0)
