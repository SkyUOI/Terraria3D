extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-LUCKY-CLOVER-HALLOWED-PLANTS:
# 01: HallowedGrass patch with vanilla Tiles_73 HallowedPlants cutout (col 0).
# 02: Deterministic roll 0 harvest drops LuckyClover; WiltedClover item shown too.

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
	var ui: Control = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(0.8).timeout

	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := cell + Vector3i(0, 0, -4)
	var tool = world.Terrain.get_voxel_tool()
	var grass: int = int(world.GetBlockModel("HallowedGrass"))
	var plant: int = int(world.GetBlockModel("HallowedPlants"))
	for dx in range(-4, 5):
		for dz in range(-3, 4):
			tool.set_voxel(origin + Vector3i(dx, -1, dz), grass)
			for dy in range(0, 5):
				tool.set_voxel(origin + Vector3i(dx, dy, dz), 0)
	var planted := 0
	for dx in range(-2, 3):
		for dz in range(-1, 2):
			if (dx + dz) % 2 == 0:
				tool.set_voxel(origin + Vector3i(dx, 0, dz), plant)
				planted += 1
	tool = null
	await physics_frame

	var center: Vector3 = world.Terrain.to_global(Vector3(origin) + Vector3(0.5, 0.65, 0.5))
	player.SetThirdPersonView(false)
	var cam := root.get_camera_3d()
	player.global_position = center + Vector3(0.0, 0.2, 3.0)
	await process_frame
	cam.look_at(center)
	await create_timer(0.4).timeout
	await shot("01_hallowed_plants_field")
	var plants_ok := planted > 0 and str(world.GetVoxelBlockId(origin)) == "HallowedPlants"

	# Harvest the center plant with deterministic LuckyClover Next(1000)==0.
	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 1
	player.LuckyCloverRollOverrideForTest = 0
	var center_cell := origin + Vector3i(0, 0, 0)
	var harvested := bool(player.HitVoxelWithTool(center_cell, "CopperAxe"))
	player.LuckyCloverRollOverrideForTest = -1
	player.PlantSeedRollOverrideForTest = -1
	var lucky_count: int = int(player.CountInventoryItem("LuckyClover"))
	if lucky_count < 1:
		player.GiveItem("LuckyClover", 1)
	player.GiveItem("WiltedClover", 1)
	player.SelectItemById("LuckyClover")
	await create_timer(0.4).timeout
	await shot("02_lucky_clover_harvest")
	var harvest_ok := harvested and lucky_count == 1 and int(player.CountInventoryItem("WiltedClover")) == 1

	print("Hallowed plants / Lucky Clover showcase complete: plants=%s harvest=%s" % [
		str(plants_ok), str(harvest_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if plants_ok and harvest_ok else 1)
