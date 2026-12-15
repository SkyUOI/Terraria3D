extends SceneTree

# Rendered Vulkan showcase for the hardmode Mythril/Orichalcum voxel ore blocks
# (Tiles_108 / Tiles_222 atlas rows) and their hotbar item icons.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Ore showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	# Build a lit stone diorama showing all six hardmode ore blocks:
	# top row Cobalt / Mythril / Adamantite, bottom row Palladium / Orichalcum / Titanium.
	var base := Vector3i((player.global_position / 0.5).floor())
	var wall_z := base.z - 6
	var tool: VoxelTool = scene.Terrain.get_voxel_tool()
	# The wall sits in the neighbouring z chunk; wait for streaming to make it editable
	# before writing, otherwise the edit can be dropped across a chunk load race.
	for _i in range(240):
		var probe := Vector3(base.x + 0.5, base.y + 5.0, wall_z + 0.5)
		if tool.is_area_editable(AABB(probe, Vector3.ONE)):
			break
		await physics_frame
	var stone: int = scene.GetBlockModel("Stone")
	for y in range(0, 10):
		for x in range(-10, 10):
			tool.set_voxel(Vector3i(base.x + x, base.y + y, wall_z), stone)
	var panel_x := [-10, -3, 4]
	var top_ores := ["CobaltOre", "MythrilOre", "AdamantiteOre"]
	var bottom_ores := ["PalladiumOre", "OrichalcumOre", "TitaniumOre"]
	for col in range(3):
		var top_model: int = scene.GetBlockModel(top_ores[col])
		var bottom_model: int = scene.GetBlockModel(bottom_ores[col])
		for dy in range(6, 10):
			for dx in range(6):
				tool.set_voxel(Vector3i(base.x + panel_x[col] + dx, base.y + dy, wall_z), top_model)
		for dy in range(1, 5):
			for dx in range(6):
				tool.set_voxel(Vector3i(base.x + panel_x[col] + dx, base.y + dy, wall_z), bottom_model)
	# Release the VoxelTool so the terrain flushes and remeshes the edited chunks.
	tool = null

	cam = Camera3D.new()
	cam.fov = 55.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	var light := OmniLight3D.new()
	light.position = player.global_position + Vector3(0.0, 3.5, -1.5)
	light.light_color = Color(1.0, 0.93, 0.78)
	light.light_energy = 2.2
	light.omni_range = 18.0
	root.add_child(light)

	# Show all six ore icons and the two hardmode forge icons in the hotbar.
	player.ClearMainInventory()
	for ore_id in ["CobaltOre", "PalladiumOre", "MythrilOre", "OrichalcumOre", "AdamantiteOre", "TitaniumOre"]:
		player.GiveItem(ore_id, 45)
	player.GiveItem("AdamantiteForge", 1)
	player.GiveItem("TitaniumForge", 1)
	player.GiveItem("Pwnhammer", 1)
	player.SelectItemById("CobaltOre")

	var wall_center: Vector3 = scene.Terrain.to_global(Vector3(base.x - 0.5, base.y + 5.0, wall_z + 0.5))
	cam.global_position = wall_center + Vector3(0.0, 0.4, 9.5)
	cam.look_at(wall_center + Vector3(0.0, 0.0, 0.0), Vector3.UP)
	# Large voxel edits need time for VoxelTerrain chunk remeshing before capture.
	for _i in range(500):
		await physics_frame
	await shot("01_mythril_orichalcum_ore_veins")

	print("Ore showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
