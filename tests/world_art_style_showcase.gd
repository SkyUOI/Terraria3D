extends SceneTree

# Rendered visual verification showcase for WORLD-VANILLA-ART-STYLE-OVERHAUL.
# Captures 9 scenes directly comparable to resources/references/ (Forest, Corrupt,
# Desert, Snow, Sea, Underground) plus Forest Night, Jungle, and Sky Island.

var output := OS.get_environment("SCREENSHOT_DIR")
var world
var player: CharacterBody3D
var terrain
var progress
var free_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.30).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func place_torch(cell: Vector3i) -> void:
	player.GiveItem("Torch", 2)
	player.SelectItemById("Torch")
	player.PlaceSelectedBlockAt(cell)
	player.SelectItemById("CopperShortsword")

func look_at_site(local_cam: Vector3, local_target: Vector3, biome: String, depth: int = 0, minutes: float = 520.0, wait_frames: int = 210) -> void:
	# Place player halfway between camera and target so VoxelViewer prioritizes foreground chunks.
	var mid := (local_cam + local_target) * 0.5
	player.global_position = terrain.to_global(mid)
	world.DayCycleNode.CurrentDepth = depth
	world.DayCycleNode.SetMinutes(minutes)
	world.DayCycleNode.ForceVisualBiomeForTest(biome)
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 72.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	world.DayCycleNode.ForceVisualBiomeForTest(biome)
	for _i in range(25):
		await physics_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	player.visible = false
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(520.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()

	# 01: Forest Day (reference: resources/references/Forest.png)
	var lt_y: int = int(progress.GetSurfaceHeightAt(-28, 12))
	await look_at_site(Vector3(-6, lt_y + 10, 32), Vector3(-36, lt_y + 7, 12), "Forest", 0, 520.0, 280)
	await shot("01_forest_day")

	# 02: Forest Night (twinkling stars, dark indigo sky & glowing golden torchlight)
	var ty1: int = int(progress.GetSurfaceHeightAt(-16, 22))
	place_torch(Vector3i(-16, ty1 + 1, 22))
	place_torch(Vector3i(-21, int(progress.GetSurfaceHeightAt(-21, 18)) + 1, 18))
	world.DayCycleNode.SetMoonPhaseForTest(2)
	await look_at_site(Vector3(-6, lt_y + 7, 32), Vector3(-24, lt_y + 9, 14), "Forest", 0, 1340.0, 55)
	await shot("02_forest_night")

	# 03: Corruption (reference: resources/references/Corrupt.png)
	# Look across violet CorruptGrass & purple Ebonwood trees clear of the central chasm.
	var corr_x := 124
	var corr_z := 50
	var corr_y: int = int(progress.GetSurfaceHeightAt(corr_x, corr_z))
	await look_at_site(Vector3(corr_x - 10, corr_y + 9, corr_z + 12), Vector3(corr_x + 14, corr_y + 5, corr_z - 10), "Corruption", 0, 500.0, 230)
	await shot("03_corrupt")

	# 04: Desert + Sun + Clouds + Ribbed Cacti + Pyramid (reference: resources/references/Desert.png)
	var des_x := -74
	var des_z := 82
	var des_y: int = int(progress.GetSurfaceHeightAt(des_x, des_z))
	await look_at_site(Vector3(des_x + 18, des_y + 9, des_z + 20), Vector3(des_x - 4, des_y + 6, des_z - 4), "Desert", 0, 440.0, 220)
	await shot("04_desert")

	# 05: Snow + Boreal Pines + Glacial Cyan Water + Jagged Alpine Peaks (reference: resources/references/Snow.png)
	var sn_x := 76
	var sn_z := -72
	var sn_y: int = int(progress.GetSurfaceHeightAt(sn_x, sn_z))
	var sn_cam_x := sn_x + 11
	var sn_cam_z := sn_z + 13
	var sn_cam_ground: int = max(sn_y, int(progress.GetSurfaceHeightAt(sn_cam_x, sn_cam_z)))
	await look_at_site(Vector3(sn_cam_x, sn_cam_ground + 7, sn_cam_z), Vector3(sn_x - 3, sn_y + 2, sn_z - 4), "Snow", 0, 470.0, 210)
	var snow_tool: VoxelTool = terrain.get_voxel_tool()
	var snow_model: int = world.GetBlockModel("Snow")
	# Ensure a clean open snow-banked icy basin in front of the boreal pines.
	for dx in range(-5, 6):
		for dz in range(-4, 5):
			for dy in range(-2, 12):
				if dy == -2:
					snow_tool.set_voxel(Vector3i(sn_x + dx, sn_y + dy, sn_z + dz), snow_model)
				elif abs(dx) <= 4 and abs(dz) <= 3:
					snow_tool.set_voxel(Vector3i(sn_x + dx, sn_y + dy, sn_z + dz), 0)
	var pool_center: Vector3 = terrain.to_global(Vector3(sn_x + 0.5, sn_y - 0.65, sn_z + 0.5))
	world.FluidSystem.AddFluidBox("SnowShowcasePond", 1, pool_center, Vector3(4.4, 1.2, 3.4))
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await shot("05_snow")

	# 06: Ocean Beach + Palms + Sparkling Cobalt Water + Volcanic Islands (reference: resources/references/Sea.png)
	var oc_x := 156
	var oc_z := 0
	var oc_y: int = int(progress.GetSurfaceHeightAt(oc_x, oc_z))
	await look_at_site(Vector3(oc_x - 10, oc_y + 8, oc_z + 14), Vector3(oc_x + 18, oc_y + 3, oc_z - 4), "Ocean", 0, 420.0, 210)
	await shot("06_ocean")

	# 07: Jungle Surface (waffle-free tropical JungleGrass & Mahogany trees)
	var jg_x := -74
	var jg_z := -40
	var jg_y: int = int(progress.GetSurfaceHeightAt(jg_x, jg_z))
	await look_at_site(Vector3(jg_x + 14, jg_y + 9, jg_z + 14), Vector3(jg_x - 6, jg_y + 5, jg_z - 6), "Jungle", 0, 520.0, 210)
	await shot("07_jungle")

	# 08: Underground Torchlit Stone/Dirt Cave (reference: resources/references/Underground.png)
	var cave_y: int = int(progress.GetSurfaceHeightAt(0, 0)) - 18
	var cave := Vector3i(0, cave_y, 0)
	await look_at_site(Vector3(0.5, cave_y + 2.4, 7.6), Vector3(0.5, cave_y + 1.4, -7.0), "Forest", 1, 520.0, 140)
	var tool: VoxelTool = terrain.get_voxel_tool()
	var dirt_m: int = world.GetBlockModel("Dirt")
	var stone_m: int = world.GetBlockModel("Stone")
	var ore_m: int = world.GetBlockModel("CopperOre")
	for dx in range(-8, 9):
		for dy in range(-1, 6):
			for dz in range(-9, 10):
				var p := cave + Vector3i(dx, dy, dz)
				var edge: bool = absi(dx) == 8 or dy == -1 or dy == 5 or absi(dz) == 9
				if edge:
					var pick := dirt_m if (dy >= 3 or (dx + dz) % 5 == 0) else (ore_m if (dx * 3 + dy * 7 + dz * 5) % 13 == 0 else stone_m)
					tool.set_voxel(p, pick)
				else:
					tool.set_voxel(p, 0)
	place_torch(cave + Vector3i(-3, 0, -2))
	place_torch(cave + Vector3i(3, 0, 2))
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await shot("08_underground_cavern")

	# 09: Sky Island (fluffy white cloud blocks + layered horizon below, zero gray void or root streaks)
	var sky_y: int = int(world.SkyIslandTopY)
	await look_at_site(Vector3(114, sky_y + 7, -80), Vector3(96, sky_y + 2, -96), "Forest", 0, 520.0, 200)
	await shot("09_sky_island")

	if free_cam != null and is_instance_valid(free_cam):
		free_cam.queue_free()
	world.queue_free()
	await create_timer(0.25).timeout
	print("world_art_style_showcase passed")
	quit(0)
