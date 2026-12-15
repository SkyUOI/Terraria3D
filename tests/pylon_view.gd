extends SceneTree

func _initialize():
	run.call_deferred()

func run():
	var camera := Camera3D.new()
	root.add_child(camera)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = maxf(3.2, 10.8 * root.size.y / root.size.x)
	camera.position = Vector3(0, 1.1, 9)
	var light := DirectionalLight3D.new()
	root.add_child(light)
	light.rotation_degrees = Vector3(-40, -30, 0)
	var families := ["Purity", "Jungle", "Desert", "Snow", "Hallow", "Underground"]
	var pylons := []
	for i in families.size():
		var pylon = load("res://src/PlacedPylon.cs").new()
		pylon.PylonType = families[i]
		pylon.position.x = (i - 2.5) * 1.8
		root.add_child(pylon)
		var model = pylon.get_node("PylonModel")
		var pivot = model.get_node("PylonCrystalPivot")
		var base = model.get_child(0).get_child(0).get_aabb()
		var gem = pivot.get_child(0).get_child(0).get_aabb()
		if not is_zero_approx(base.position.y) or base.size.z < 1.0 or base.size.x > 1.501 \
				or not gem.size.is_equal_approx(Vector3(0.875, 1.375, 0.875)) \
				or not is_equal_approx(pivot.position.y, 1.25):
			push_error("Invalid pylon dimensions for " + families[i])
			quit(1)
			return
		pylons.append(pylon)
	for angle in [0, 45, 90, 180]:
		for pylon in pylons:
			pylon.rotation_degrees.y = angle
		camera.position.y = 1.1 if angle == 0 else 4.0
		camera.look_at(Vector3.UP * 1.1)
		await process_frame
		await RenderingServer.frame_post_draw
		var path := OS.get_environment("SCREENSHOT_DIR").path_join("%d.png" % angle)
		if root.get_texture().get_image().save_png(path) != OK:
			quit(1)
			return
	quit()
