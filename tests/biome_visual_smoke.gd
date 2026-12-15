extends SceneTree

# Run with the disposable Test.wld fixture from scripts/test_project.sh.
var failed := false
var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		failed = true

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var clock = world.DayCycleNode
	var player = world.Player
	var sky = world.get_node("WorldEnvironment").environment.sky.sky_material
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.current = true
	camera.rotation_degrees.x = 12
	player.set_physics_process(false)
	clock.set_process(false)
	var columns := {}
	for x in range(-4000, 4001, 100):
		for z in range(-4000, 4001, 100):
			var column := Vector2i(x, z)
			columns[clock.GetSurfaceBiome(column)] = column
	clock.TimeFrozen = true
	clock.SetMinutes(720)
	var daylight: Color = sky.sky_horizon_color
	var evil := "Crimson" if columns.has("Crimson") else "Corruption"
	for biome in ["Jungle", evil, "Forest"]:
		if not columns.has(biome):
			check(false, "Missing generated biome " + biome)
			continue
		var p: Vector2i = columns[biome]
		player.global_position = world.Terrain.to_global(Vector3(p.x, 100, p.y))
		var before: Color = sky.sky_horizon_color
		clock._process(0.016)
		var transition: Color = sky.sky_horizon_color
		clock._process(10.0)
		var after: Color = sky.sky_horizon_color
		check(transition != before and transition != after, "Abrupt sky change " + biome)
		if biome == "Jungle":
			check(after.g == daylight.g and after.b < daylight.b, "Jungle color")
		elif biome == evil:
			check(after.g < daylight.g and after.b < daylight.b, "Evil color")
			clock.BloodMoonActive = true
			clock.SetMinutes(0)
			check(sky.sky_top_color.r > sky.sky_top_color.b, "Blood moon override")
			clock.BloodMoonActive = false
			clock.SetMinutes(720)
		else:
			check(after.is_equal_approx(daylight), "Forest color restoration")
		if not output.is_empty() and DisplayServer.get_name() != "headless":
			camera.global_position = player.global_position
			await create_timer(1.2).timeout
			await RenderingServer.frame_post_draw
			check(root.get_texture().get_image().save_png(output.path_join(biome + ".png")) == OK, biome)
		print(biome, " ", p, " ", after)
	world.queue_free()
	await create_timer(0.3).timeout
	quit(1 if failed else 0)
