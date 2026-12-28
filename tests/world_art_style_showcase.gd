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
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func look_at_site(local_cam: Vector3, local_target: Vector3, biome: String, depth: int = 0, minutes: float = 520.0, wait_frames: int = 160) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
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
	var lt_y: int = int(progress.GetSurfaceHeightAt(-20, 12))
	await look_at_site(Vector3(-4, lt_y + 7, 26), Vector3(-28, lt_y + 6, 8), "Forest", 0, 520.0, 200)
	await shot("01_forest_day")

	# 02: Forest Night (stars, moon, dark blue sky & golden torchlight)
	var torch_pos := Vector3i(-16, int(progress.GetSurfaceHeightAt(-16, 14)) + 1, 14)
	world.PlaceTorchAt(torch_pos, "Torch")
	world.PlaceTorchAt(torch_pos + Vector3i(4, 0, -2), "Torch")
	world.DayCycleNode.SetMoonPhaseForTest(2)
	await look_at_site(Vector3(-4, lt_y + 6, 26), Vector3(-22, lt_y + 8, 10), "Forest", 0, 1340.0, 80)
	await shot("02_forest_night")

	# 03: Corruption (reference: resources/references/Corrupt.png)
	var corr_x := 140
	var corr_z := 40
	var corr_y: int = int(progress.GetSurfaceHeightAt(corr_x, corr_z))
	await look_at_site(Vector3(corr_x - 16, corr_y + 9, corr_z + 18), Vector3(corr_x + 4, corr_y + 6, corr_z - 4), "Corruption", 0, 520.0, 200)
	await shot("03_corrupt")

	# 04: Desert (reference: resources/references/Desert.png)
	var des_x := -74
	var des_z := 82
	var des_y: int = int(progress.GetSurfaceHeightAt(des_x, des_z))
	await look_at_site(Vector3(des_x + 18, des_y + 10, des_z + 20), Vector3(des_x - 2, des_y + 5, des_z - 2), "Desert", 0, 510.0, 200)
	await shot("04_desert")

	# 05: Snow (reference: resources/references/Snow.png) + glacial cyan water pool
	var sn_x := 76
	var sn_z := -72
	var sn_y: int = int(progress.GetSurfaceHeightAt(sn_x, sn_z))
	var pool_center: Vector3 = terrain.to_global(Vector3(sn_x - 4, sn_y - 1.5, sn_z + 4))
	world.FluidSystem.AddFluidBox("SnowShowcasePond", 1, pool_center, Vector3(11.0, 2.2, 9.0))
	await look_at_site(Vector3(sn_x + 16, sn_y + 8, sn_z + 18), Vector3(sn_x - 4, sn_y + 4, sn_z - 2), "Snow", 0, 510.0, 200)
	await shot("05_snow")

	# 06: Ocean Beach + Palms + Water (reference: resources/references/Sea.png)
	var oc_x := 156
	var oc_z := 0
	var oc_y: int = int(progress.GetSurfaceHeightAt(oc_x, oc_z))
	await look_at_site(Vector3(oc_x - 12, oc_y + 8, oc_z + 16), Vector3(oc_x + 16, oc_y + 2, oc_z - 4), "Ocean", 0, 500.0, 200)
	await shot("06_ocean")

	# 07: Jungle Surface (waffle-free tropical JungleGrass & Mahogany trees)
	var jg_x := -74
	var jg_z := -40
	var jg_y: int = int(progress.GetSurfaceHeightAt(jg_x, jg_z))
	await look_at_site(Vector3(jg_x + 16, jg_y + 9, jg_z + 16), Vector3(jg_x - 4, jg_y + 5, jg_z - 4), "Jungle", 0, 520.0, 200)
	await shot("07_jungle")

	# 08: Underground Glowing Mushroom Cavern + Warm Torches (reference: Underground.png)
	var mu_x := 32
	var mu_z := 72
	var mu_y: int = int(progress.GetSurfaceHeightAt(mu_x, mu_z)) - 96
	world.PlaceTorchAt(Vector3i(mu_x - 3, mu_y - 3, mu_z - 2), "Torch")
	world.PlaceTorchAt(Vector3i(mu_x + 4, mu_y - 3, mu_z + 2), "Torch")
	await look_at_site(Vector3(mu_x + 8, mu_y + 2, mu_z + 9), Vector3(mu_x, mu_y - 3, mu_z), "Forest", 2, 520.0, 200)
	await shot("08_underground_cavern")

	# 09: Sky Island (fluffy cloud blocks + horizon panorama below, zero gray void)
	var sky_y: int = int(world.SkyIslandTopY)
	await look_at_site(Vector3(114, sky_y + 7, -80), Vector3(96, sky_y + 2, -96), "Forest", 0, 520.0, 200)
	await shot("09_sky_island")

	world.queue_free()
	await create_timer(0.25).timeout
	print("world_art_style_showcase passed")
	quit(0)
