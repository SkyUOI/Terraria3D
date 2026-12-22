extends SceneTree

# Rendered Vulkan showcase for WALL-ATLAS-FRAMING:
# 01: static 3-panel wall display showing vanilla border/corner/interior frame stitching.
# 02: close-up of the DirtWall panel with a 1x1 window hole (inner border frames).
# 03/04: animated wall panels (ArcaneRuneWall, GoldStarryGlassWall, WaterfallWall, CogWall)
#        at tick 0 and after 45 vanilla ticks.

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
	world.Walls.set_process(false)
	await create_timer(0.6).timeout

	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -8)
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(-13, 13):
		for y in range(-9, 10):
			for z in range(-3, 7):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	for x in range(-8, 8):
		for y in range(-2, 4):
			tool.set_voxel(base + Vector3i(x, y, 0), stone)

	var walls = world.Walls
	var placed := 0
	# Panel left: DirtWall 5x4 with a missing center cell.
	for x in range(-8, -3):
		for y in range(-1, 3):
			if x == -6 and y == 0:
				continue
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "DirtWall"):
				placed += 1
	# Panel middle: GrayBrickWall 5x4.
	for x in range(-2, 3):
		for y in range(-1, 3):
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "GrayBrickWall"):
				placed += 1
	# Panel right: ShimmerWall 4x4.
	for x in range(4, 8):
		for y in range(-1, 3):
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "ShimmerWall"):
				placed += 1
	print("WallAtlasShowcase static panels walls=%d" % placed)

	var center_local := Vector3(base.x, base.y + 1.0, base.z + 0.5)
	var center: Vector3 = terrain.to_global(center_local)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 0.5, 8.4)
	camera.look_at(center + Vector3(0, 0.1, 0), Vector3.UP)
	camera.fov = 52.0
	camera.make_current()
	await create_timer(0.8).timeout
	await shot("01_wall_atlas_static_panels")

	var close_center: Vector3 = terrain.to_global(center_local + Vector3(-6.3, 0.0, 0.0))
	camera.global_position = close_center + Vector3(0.8, 0.2, 3.6)
	camera.look_at(close_center, Vector3.UP)
	camera.fov = 44.0
	await shot("02_wall_atlas_dirt_closeup")

	# Animated panels on the same backdrop.
	walls.ClearWalls()
	walls.SetWallAnimationTickForTest(0)
	placed = 0
	for x in range(-8, -3):
		for y in range(-1, 3):
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "ArcaneRuneWall"):
				placed += 1
	for x in range(-2, 3):
		for y in range(-1, 3):
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "GoldStarryGlassWall"):
				placed += 1
	for x in range(4, 8):
		for y in range(-1, 3):
			if walls.PlaceWall(base + Vector3i(x, y, 0), Vector3i.BACK, "WaterfallWall"):
				placed += 1
	var rune_sample := base + Vector3i(-6, 1, 0)
	var star_sample := base + Vector3i(0, 1, 0)
	var fall_sample := base + Vector3i(5, 1, 0)
	print("WallAtlasShowcase anim panels walls=%d frames0 rune=%d star=%d fall=%d" % [
		placed,
		int(walls.GetWallAnimationFrameForTest(rune_sample, Vector3i.BACK)),
		int(walls.GetWallAnimationFrameForTest(star_sample, Vector3i.BACK)),
		int(walls.GetWallAnimationFrameForTest(fall_sample, Vector3i.BACK)),
	])

	camera.global_position = center + Vector3(0.0, 1.0, 8.8)
	camera.look_at(center + Vector3(0, 0.6, 0), Vector3.UP)
	camera.fov = 54.0
	await create_timer(0.8).timeout
	await shot("03_wall_atlas_anim_tick0")

	walls.AdvanceWallAnimationForTest(45)
	print("WallAtlasShowcase anim tick45 rune=%d star=%d fall=%d" % [
		int(walls.GetWallAnimationFrameForTest(rune_sample, Vector3i.BACK)),
		int(walls.GetWallAnimationFrameForTest(star_sample, Vector3i.BACK)),
		int(walls.GetWallAnimationFrameForTest(fall_sample, Vector3i.BACK)),
	])
	await shot("04_wall_atlas_anim_tick45")
	quit(0)
