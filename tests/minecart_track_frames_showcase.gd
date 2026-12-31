extends SceneTree

# Rendered showcase for MINING-MINECART-TRACK-FRAMES:
# 01: all 36 vanilla 1.4.6.2 Minecart frames (X axis) on a dark backdrop.
# 02: pressure frames 20..23, booster frames 30..35 and selected Z-axis frames.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var tool
var cam: Camera3D
var fill: OmniLight3D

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
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.8
	var grounded := 0
	for _i in range(1200):
		await physics_frame
		grounded = grounded + 1 if player.is_on_floor() else 0
		if grounded >= 20:
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for _i in range(30):
		await physics_frame

	tool = world.Terrain.get_voxel_tool()
	var se = player.SpecialEquip
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(0, 26, 6)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(stage.x - 14, stage.y - 5, stage.z - 8), Vector3(28, 20, 14))):
			break
		await physics_frame
	# Clear workspace and place a dark Obsidian backdrop.
	for x in range(stage.x - 13, stage.x + 14):
		for y in range(stage.y - 5, stage.y + 16):
			for z in range(stage.z - 5, stage.z + 6):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var obsidian := int(world.GetBlockModel("Obsidian"))
	for x in range(stage.x - 12, stage.x + 13):
		for y in range(stage.y - 4, stage.y + 15):
			tool.set_voxel(Vector3i(x, y, stage.z - 3), obsidian)

	# Shot 1: 6x6 grid of all normal MinecartTrack frames (0..35), X axis.
	for frame in range(36):
		var col := frame % 6
		var row := frame / 6
		var cell := Vector3i(stage.x - 5 + col * 2, stage.y + 10 - row * 2, stage.z)
		var model: int = int(se.TrackFrameModelForTest("MinecartTrack", false, frame))
		tool.set_voxel(cell, model)
	# Small reference scale blocks behind the grid corners (obsidian wall already dark).

	var center: Vector3 = world.Terrain.to_global(
		Vector3(stage.x, stage.y + 5.5, stage.z + 0.5))
	cam = Camera3D.new()
	cam.fov = 46.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 1.0, 12.2)
	cam.look_at(center, Vector3.UP)
	cam.make_current()
	fill = OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.6
	fill.omni_range = 18.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = world.Terrain.to_global(Vector3(stage.x, stage.y + 10, stage.z + 5))
	await create_timer(3.5).timeout
	for _i in range(30):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(15):
		await physics_frame
	await shot("01_minecart_36_frames")

	# Shot 2: pressure frames 20..23, booster frames 30..35 + selected Z-axis frames.
	# Clear the first grid cells.
	for frame in range(36):
		var col := frame % 6
		var row := frame / 6
		tool.set_voxel(Vector3i(stage.x - 5 + col * 2, stage.y + 10 - row * 2, stage.z), 0)
	for i in range(4):
		var cell := Vector3i(stage.x - 5 + i * 3, stage.y + 8, stage.z)
		tool.set_voxel(cell, int(se.TrackFrameModelForTest("PressureTrack", false, 20 + i)))
	for i in range(6):
		var cell := Vector3i(stage.x - 5 + i * 2, stage.y + 4, stage.z)
		tool.set_voxel(cell, int(se.TrackFrameModelForTest("BoosterTrack", false, 30 + i)))
	var z_frames := [0, 1, 4, 8, 10, 32]
	for i in range(z_frames.size()):
		var cell := Vector3i(stage.x - 5 + i * 2, stage.y + 0, stage.z - 1 + (i % 2))
		tool.set_voxel(cell, int(se.TrackFrameModelForTest("MinecartTrack", true, int(z_frames[i]))))
	await create_timer(3.5).timeout
	for _i in range(30):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	cam.global_position = center + Vector3(3.0, 2.2, 10.0)
	cam.look_at(center + Vector3(0.0, -0.8, 0.0), Vector3.UP)
	cam.fov = 44.0
	cam.make_current()
	await create_timer(0.5).timeout
	await shot("02_track_types_and_z_axis")
	print("Minecart track frame showcase complete frames=",
		se.TrackFrameAtForTest(Vector3i(stage.x - 5, stage.y + 8, stage.z)), ",",
		se.TrackFrameAtForTest(Vector3i(stage.x - 5, stage.y + 4, stage.z)))
	quit(0)
