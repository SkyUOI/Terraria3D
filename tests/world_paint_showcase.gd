extends SceneTree

# Rendered Vulkan showcase for WORLD-PAINT-COLOR:
# 01 Front view of 30 painted stone blocks and painted background walls.
# 02 Angled view showing tinted overlays retaining underlying block/wall textures.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.6).timeout

	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -8)
	var stone: int = int(world.GetBlockModel("Stone"))
	# Clear an air pocket around both display panels.
	for x in range(-2, 14):
		for y in range(-2, 5):
			for z in range(-2, 3):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	# Left panel: painted solid stone blocks, colors 1..15.
	for i in range(15):
		var cell := base + Vector3i(i % 5, i / 5, 0)
		tool.set_voxel(cell, stone)
		player.SetBlockPaintColorForTest(cell, i + 1, 0)
	# Right panel: painted background walls on solid backing, colors 16..30.
	for i in range(15):
		var cell := base + Vector3i(6 + (i % 5), i / 5, 0)
		tool.set_voxel(cell, stone)
		world.Walls.PlaceWall(cell, Vector3i.BACK, "WoodWall")
		player.SetWallPaintColorForTest(cell, Vector3i.BACK, i + 16, 0)

	var center: Vector3 = terrain.to_global(Vector3(base) + Vector3(5.5, 1.5, 0.5))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 0.6, 6.2)
	camera.look_at(center + Vector3(0, 0.35, 0), Vector3.UP)
	camera.fov = 55.0
	camera.make_current()
	print("WorldPaintShowcase blocks=%d walls=%d" % [
		int(player.PaintOverlayBlockCountForTest), int(player.PaintOverlayWallCountForTest)])
	await create_timer(0.8).timeout
	await shot("01_paint_blocks_walls")

	camera.global_position = center + Vector3(-3.6, 1.25, 4.8)
	camera.look_at(center + Vector3(0, 0.25, 0), Vector3.UP)
	await shot("02_paint_blocks_walls_angle")
	quit(0)
