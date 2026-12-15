extends SceneTree

# Rendered showcase for LIT-01 voxel RGB lighting: an enclosed underground stone chamber
# captured before lighting, with torches only, and with torches + lava.
# Run via capture-game.sh.

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var terrain
var lighting

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.5).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func build_room(center: Vector3i) -> void:
	var tool: VoxelTool = terrain.get_voxel_tool()
	var stone: int = current_scene.GetBlockModel("Stone")
	for dx in range(-10, 11):
		for dy in range(-1, 6):
			for dz in range(-11, 12):
				var c := center + Vector3i(dx, dy, dz)
				var edge: bool = abs(dx) == 10 or dy == -1 or dy == 5 or abs(dz) == 11
				if edge:
					tool.set_voxel(c, stone)
				else:
					tool.set_voxel(c, 0)

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	lighting = world.Lighting
	for _i in range(90):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()

	var base := Vector3i((player.global_position / 0.5).floor())
	var room := base + Vector3i(6, -14, 4)
	build_room(room)

	# Select a non-torch item so the hand torch does not contribute.
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	lighting.RebuildNow()
	print("chamber center sun=", lighting.GetSunlightAtCell(room), " local=", lighting.GetLocalLightAtCell(room))

	var cam := Camera3D.new()
	cam.fov = 60.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = terrain.to_global(Vector3(room.x + 0.5, room.y + 2.15, room.z + 9.35))
	cam.look_at(terrain.to_global(Vector3(room.x + 0.5, room.y + 1.05, room.z - 7.5)), Vector3.UP)
	# Large voxel edits need a few seconds for VoxelTerrain chunk remeshing before capture.
	for _i in range(260):
		await physics_frame
	await shot("01_underground_before")

	# Torches only: warm vanilla TorchColor(0) = (1.0, 0.95, 0.8).
	player.GiveItem("Torch", 4)
	player.SelectItemById("Torch")
	var torch_a := room + Vector3i(-3, 0, 4)
	var torch_b := room + Vector3i(3, 0, 4)
	if not player.PlaceSelectedBlockAt(torch_a):
		print("torch A placement failed")
	if not player.PlaceSelectedBlockAt(torch_b):
		print("torch B placement failed")
	player.SelectItemById("StoneBlock")
	lighting.RebuildNow()
	print("after torches: A=", lighting.GetLocalLightAtCell(torch_a), " center=", lighting.GetLocalLightAtCell(room))
	for _i in range(20):
		await physics_frame
	await shot("02_underground_torch")

	# Add a glowing lava pool at the back of the hall: vanilla lava light RGB (0.55, 0.33, 0.11).
	var lava_cells_center := room + Vector3i(0, 0, -8)
	var local_lava_center := Vector3(lava_cells_center.x + 0.5, lava_cells_center.y + 0.35, lava_cells_center.z + 0.5)
	current_scene.FluidSystem.AddFluidBox("ShowcaseLava", 2,
		terrain.to_global(local_lava_center), Vector3(3.0, 0.7, 3.0) * 0.5)
	lighting.RebuildNow()
	print("after lava: lava=", lighting.GetLocalLightAtCell(lava_cells_center), " center=", lighting.GetLocalLightAtCell(room))
	for _i in range(20):
		await physics_frame
	await shot("03_underground_torch_lava")

	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
