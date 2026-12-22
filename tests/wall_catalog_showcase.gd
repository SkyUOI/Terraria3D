extends SceneTree

# Rendered Vulkan showcase for WALL-PLACE-ALL:
# Shows 24 distinct newly supported vanilla wall textures on a 6x4 display panel.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

const WALLS := [
	"StoneWall", "DirtWall", "WoodWall", "GrayBrickWall", "RedBrickWall", "BlueBrickWall",
	"GlassWall", "ObsidianBrickWall", "CandyCaneWall", "SnowBrickWall", "ShimmerWall", "HallowedBrickWall",
	"ChlorophyteBrickWall", "LihzahrdBrickWall", "EbonwoodWall", "PalmWoodWall", "SpookyWoodWall", "MarbleWall",
	"GraniteWall", "MeteoriteBrickWall", "CrystalBlockWall", "SpiderWall", "AshWoodWall", "PineTreeBlockWall",
]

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
	for x in range(-2, 9):
		for y in range(-2, 6):
			for z in range(-2, 3):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var wall_count := 0
	for i in range(WALLS.size()):
		var cell := base + Vector3i(i % 6, i / 6, 0)
		tool.set_voxel(cell, stone)
		if world.Walls.PlaceWall(cell, Vector3i.BACK, str(WALLS[i])):
			wall_count += 1

	var center: Vector3 = terrain.to_global(Vector3(base) + Vector3(2.5, 1.5, 0.5))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 0.8, 6.4)
	camera.look_at(center + Vector3(0, 0.25, 0), Vector3.UP)
	camera.fov = 52.0
	camera.make_current()
	print("WallCatalogShowcase walls=%d/%d" % [wall_count, WALLS.size()])
	await create_timer(0.8).timeout
	await shot("01_wall_catalog_panel")

	camera.global_position = center + Vector3(-3.8, 1.2, 5.0)
	camera.look_at(center + Vector3(0, 0.2, 0), Vector3.UP)
	await shot("02_wall_catalog_angle")
	quit(0)
