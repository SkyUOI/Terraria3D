extends SceneTree

# Rendered showcase for MINING-TRACK-ECHO-COATING-VARIANTS:
# 01: echo sight off -> uncoated track frames visible; echo-coated track hidden.
# 02: echo sight on (Spectre Goggles) -> echo-coated track becomes visible.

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

	var tool = world.Terrain.get_voxel_tool()
	var se = player.SpecialEquip
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(0, 26, 6)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(stage.x - 14, stage.y - 5, stage.z - 8), Vector3(28, 20, 14))):
			break
		await physics_frame
	for x in range(stage.x - 12, stage.x + 13):
		for y in range(stage.y - 4, stage.y + 14):
			for z in range(stage.z - 5, stage.z + 6):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var obsidian := int(world.GetBlockModel("Obsidian"))
	for x in range(stage.x - 11, stage.x + 12):
		for y in range(stage.y - 3, stage.y + 13):
			tool.set_voxel(Vector3i(x, y, stage.z - 3), obsidian)

	# Left uncoated flat track; center echo-coated flat track; right uncoated ramp.
	var uncoated_cell := Vector3i(stage.x - 5, stage.y + 6, stage.z)
	var coated_cell := Vector3i(stage.x - 1, stage.y + 6, stage.z)
	var ramp_cell := Vector3i(stage.x + 4, stage.y + 6, stage.z)
	tool.set_voxel(uncoated_cell, int(se.TrackFrameModelForTest("MinecartTrack", false, 1)))
	tool.set_voxel(coated_cell, int(se.TrackFrameModelForTest("MinecartTrack", false, 1)))
	tool.set_voxel(ramp_cell, int(se.TrackFrameModelForTest("MinecartTrack", false, 6)))
	player.SetBlockPaintColorForTest(coated_cell, 0, 2)
	var coated_model := int(world.GetVoxelModel(coated_cell))
	var base_model := int(se.TrackFrameModelForTest("MinecartTrack", false, 1))
	if coated_model == base_model:
		print("Track echo coating showcase failed: coating did not swap model")
		quit(1)
		return

	var center: Vector3 = world.Terrain.to_global(
		Vector3(stage.x, stage.y + 6.0, stage.z + 0.5))
	cam = Camera3D.new()
	cam.fov = 44.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 2.2, 8.0)
	cam.look_at(center + Vector3(0.0, 0.2, 0.0), Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.6
	fill.omni_range = 18.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = world.Terrain.to_global(Vector3(stage.x, stage.y + 10, stage.z + 5))
	await create_timer(4.0).timeout
	for _i in range(45):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(45):
		await physics_frame
	await create_timer(1.0).timeout
	await shot("01_echo_sight_off")

	player.GiveItem("SpectreGoggles", 1)
	player.EquipAccessory("SpectreGoggles")
	if not bool(player.EchoSightActiveForTest):
		print("Track echo coating showcase failed: echo sight not active")
		quit(1)
		return
	await create_timer(0.5).timeout
	for _i in range(4):
		await physics_frame
	await shot("02_echo_sight_on")
	print("Track echo coating showcase complete coated_model=", coated_model)
	quit(0)
