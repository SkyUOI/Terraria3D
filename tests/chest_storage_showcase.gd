extends SceneTree

# Rendered Vulkan showcase for CHEST-STORAGE-COMPLETE:
# 01: all 9 newly modeled storage chests closed (Chest/GoldChest/ShadowChest/JungleChest/
#     CorruptionChest/CrimsonChest/SkywareChest/LihzahrdChest/GoldenChest).
# 02: close-up of the front row (SkywareChest, LihzahrdChest, GoldenChest).
# 03: all 9 chests opened (chest_open frames) after 0.6s lid animation.
# 04: close-up of opened SkywareChest / LihzahrdChest / GoldenChest.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var chests: Array = []

const LAYOUT := [
	["Chest", "GoldChest", "ShadowChest"],
	["JungleChest", "CorruptionChest", "CrimsonChest"],
	["SkywareChest", "LihzahrdChest", "GoldenChest"],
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
	cycle.SetMinutes(560.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.6).timeout

	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 12, -8)
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(-13, 13):
		for y in range(-4, 12):
			for z in range(-11, 11):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	for x in range(-9, 7):
		for z in range(-8, 9):
			tool.set_voxel(base + Vector3i(x, -1, z), stone)
	# Small display apron behind the grid so the rear row reads clearly against stone.
	for x in range(-9, 7):
		for y in range(0, 5):
			tool.set_voxel(base + Vector3i(x, y, 8), stone)

	var start := base + Vector3i(-7, 0, -6)
	var placed := 0
	var initial_frames: Array = []
	chests.clear()
	for row in range(3):
		for col in range(3):
			var item_id: String = LAYOUT[row][col]
			var anchor := start + Vector3i(col * 4, 0, row * 4)
			player.ClearMainInventory()
			player.GiveItem(item_id, 1)
			player.SelectItemById(item_id)
			if player.PlaceSelectedBlockAt(anchor):
				placed += 1
			else:
				push_error("Showcase could not place " + item_id + " at " + str(anchor))
	await create_timer(0.25).timeout
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node):
			chests.append(node)
			var visual = node.get_child(0)
			initial_frames.append(visual.mesh.resource_name if visual and visual.mesh else "?")
	print("ChestStorageShowcase placed=%d/9 nodes=%d meshes=%s" % [placed, chests.size(), str(initial_frames)])

	var center: Vector3 = terrain.to_global(Vector3(base.x - 2.0, base.y + 0.35, base.z - 1.0))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = center + Vector3(0.0, 6.0, 10.0)
	camera.look_at(center, Vector3.UP)
	camera.fov = 46.0
	camera.make_current()
	await create_timer(0.8).timeout
	await shot("01_chest_storage_all_closed")

	var front_center: Vector3 = terrain.to_global(Vector3(base.x - 2.0, base.y + 0.52, base.z + 3.0))
	camera.global_position = front_center + Vector3(0.0, 1.7, 4.6)
	camera.look_at(front_center, Vector3.UP)
	camera.fov = 44.0
	await shot("02_chest_storage_front_closeup")

	for chest in chests:
		if is_instance_valid(chest):
			chest.SetOpen(true)
	await create_timer(0.75).timeout
	camera.global_position = center + Vector3(0.0, 6.0, 10.0)
	camera.look_at(center, Vector3.UP)
	camera.fov = 46.0
	await shot("03_chest_storage_all_open")

	camera.global_position = front_center + Vector3(0.0, 1.7, 4.6)
	camera.look_at(front_center, Vector3.UP)
	camera.fov = 44.0
	await shot("04_chest_storage_open_closeup")
	quit(0)
