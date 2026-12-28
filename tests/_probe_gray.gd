extends SceneTree

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	var loading = load("res://src/ui/loading/loading.tscn").instantiate()
	root.add_child(loading)
	current_scene = loading
	var t0 := Time.get_ticks_msec()
	var last_sig := ""
	var saved := 0
	while Time.get_ticks_msec() - t0 < 8500:
		await process_frame
		var img := root.get_texture().get_image()
		if img == null:
			continue
		var w := img.get_width()
		var h := img.get_height()
		var c := img.get_pixel(w / 2, h / 2)
		var edge := img.get_pixel(w / 2, 2)
		var sig := "%.2f,%.2f,%.2f|%.2f,%.2f,%.2f|%.2f,%.2f,%.2f|%s" % [
			c.r, c.g, c.b, edge.r, edge.g, edge.b,
			img.get_pixel(4, h / 2).r, img.get_pixel(4, h / 2).g, img.get_pixel(4, h / 2).b,
			current_scene.scene_file_path.get_file() if current_scene != null else "null"]
		if sig != last_sig:
			last_sig = sig
			print("t=", Time.get_ticks_msec() - t0, " ", sig)
			if saved < 30:
				img.save_png(output.path_join("f_%02d_%d.png" % [saved, Time.get_ticks_msec() - t0]))
				saved += 1
		# detect gray frame: all channels near equal and 0.15..0.45
		var mx := maxf(c.r, maxf(c.g, c.b))
		var mn := minf(c.r, minf(c.g, c.b))
		if mx - mn < 0.03 and c.r > 0.15 and c.r < 0.5:
			print("GRAY FRAME t=", Time.get_ticks_msec() - t0, " c=", c, " edge=", edge, " scene=", current_scene.scene_file_path if current_scene else "null")
			img.save_png(output.path_join("gray_%d.png" % (Time.get_ticks_msec() - t0)))
	quit(0)
