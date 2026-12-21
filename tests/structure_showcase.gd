extends SceneTree

# Rendered showcase for newly generated vanilla-inspired structures.
# Run via capture-game.sh (requires a rendering display and SCREENSHOT_DIR).

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var terrain
var free_cam: Camera3D

func look_camera(local_pos: Vector3, local_target: Vector3) -> void:
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 75.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_pos)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func look_from(local_pos: Vector3, local_target: Vector3) -> void:
	player.global_position = terrain.to_global(local_pos)
	var cam := root.get_camera_3d()
	cam.look_at(terrain.to_global(local_target), Vector3.UP)

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)

	# Dungeon tower + entrance (outer Dungeon/Snow edge at 118, -26)
	var dtop: int = current_scene.DungeonSurfaceY
	look_from(Vector3(100, dtop + 8, -14), Vector3(118, dtop + 3, -26))
	for _i in range(300):
		await physics_frame
	await shot("01_dungeon")

	# Dungeon treasure room interior (chest + torches)
	look_camera(Vector3(116.5, dtop - 14.4, -27.5), Vector3(121.5, dtop - 16.5, -23.5))
	for _i in range(90):
		await physics_frame
	await shot("01b_dungeon_chest_room")

	# Subterranean Jungle Temple Golem Chamber
	var ttop: int = current_scene.TempleTopY
	look_camera(Vector3(-97.5, ttop - 23.0, -76.5), Vector3(-90.0, ttop - 28.5, -70.0))
	for _i in range(300):
		await physics_frame
	await shot("02_jungle_temple")

	# Corruption chasm
	var ctop: int = current_scene.CorruptionSurfaceY
	look_from(Vector3(126, ctop + 8, 50), Vector3(140, ctop + 1, 40))
	for _i in range(300):
		await physics_frame
	await shot("03_corruption_chasm")

	# Corruption chasm bottom treasure chamber
	look_camera(Vector3(139.7, ctop - 33.8, 39.8), Vector3(140.5, ctop - 35.1, 40.5))
	for _i in range(90):
		await physics_frame
	await shot("03b_corruption_chest")

	# Crimson chasm
	var crtop: int = current_scene.CrimsonSurfaceY
	look_from(Vector3(-154, crtop + 8, 52), Vector3(-140, crtop + 1, 40))
	for _i in range(300):
		await physics_frame
	await shot("04_crimson_chasm")

	print("Structure showcase rendered.")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
