extends SceneTree

# Rendered showcase for MINING-MINECART-PAIRED-BACKTRACK:
# Left: paired (Front=1 straight, Back=4 curve). Middle: swapped paired (4,1).
# Right: single frame 1 for comparison; background Z-axis paired (1,4).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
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

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(-2, 14, -2)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(stage.x - 8, stage.y - 4, stage.z - 6), Vector3(20, 14, 14))):
			break
		await physics_frame
	for x in range(stage.x - 7, stage.x + 13):
		for y in range(stage.y - 3, stage.y + 9):
			for z in range(stage.z - 5, stage.z + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(stage.x - 5, stage.x + 12):
		for z in range(stage.z - 3, stage.z + 7):
			tool.set_voxel(Vector3i(x, stage.y - 1, z), stone)
	for x in range(stage.x - 5, stage.x + 12):
		for y in range(stage.y, stage.y + 6):
			tool.set_voxel(Vector3i(x, y, stage.z - 3), stone)

	var spec = player.SpecialEquip
	var y := stage.y
	var paired_a := Vector3i(stage.x, y, stage.z)
	var paired_b := Vector3i(stage.x + 2, y, stage.z)
	var single_c := Vector3i(stage.x + 4, y, stage.z)
	var paired_z := Vector3i(stage.x + 2, y, stage.z + 2)
	tool.set_voxel(paired_a, int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 1, 4)))
	tool.set_voxel(paired_b, int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 4, 1)))
	tool.set_voxel(single_c, int(spec.TrackFrameModelForTest("MinecartTrack", false, 1)))
	tool.set_voxel(paired_z, int(spec.TrackPairedFrameModelForTest("MinecartTrack", true, 1, 4)))
	tool = null
	await create_timer(4.0).timeout
	for _i in range(45):
		await physics_frame

	var center: Vector3 = world.Terrain.to_global(
		Vector3(stage.x + 2.0, stage.y + 0.6, stage.z + 1.0))
	cam = Camera3D.new()
	cam.fov = 40.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 2.8, 3.6)
	cam.look_at(center + Vector3(0.0, -0.2, 0.0), Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 18.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 4.0, 3.0)
	world.Lighting.RebuildNow()
	for _i in range(45):
		await physics_frame
	await create_timer(0.8).timeout
	await shot("01_paired_front_back_tracks")
	print("Minecart paired BackTrack showcase complete")
	quit(0)
