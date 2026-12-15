extends SceneTree

# Rendered showcase for vanilla hammer shapes (full, half, slopes 1-4) built with
# VoxelBlockyModelMesh variants. Run via capture-game.sh.

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var terrain

func _initialize():
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.5).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func run():
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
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
	var z := base.z + 4
	var x_start := base.x - 5
	var row_y := base.y + 4
	var platform_y := base.y + 2

	player.GiveItem("StoneBlock", 30)
	player.GiveItem("WoodPlatform", 20)
	player.GiveItem("WoodenHammer", 1)
	# Six solid shapes: full, half, slope1, slope2, slope3, slope4.
	var shape_cells: Array[Vector3i] = []
	for i in range(6):
		var cell := Vector3i(x_start + i * 2, row_y, z)
		player.SelectItemById("StoneBlock")
		if not player.PlaceSelectedBlockAt(cell + Vector3i.DOWN):
			print("Support placement failed for shape ", i)
		if not player.PlaceSelectedBlockAt(cell):
			print("Shape block placement failed for shape ", i)
		player.SelectItemById("WoodenHammer")
		for _hit in range(i):
			player.HammerVoxelAt(cell)
		print("shape ", i, " -> ", current_scene.GetVoxelShape(cell), " model ", current_scene.GetVoxelModel(cell))
		shape_cells.append(cell)

	# Four platform hammer states: flat, slope1, slope2, half.
	var platform_shapes := [0, 1, 2, 3]
	for i in range(4):
		var cell := Vector3i(base.x - 4 + i * 2, platform_y, z)
		player.SelectItemById("WoodPlatform")
		if not player.PlaceSelectedBlockAt(cell):
			print("Platform placement failed for state ", i)
		player.SelectItemById("WoodenHammer")
		for _hit in range(platform_shapes[i]):
			player.HammerVoxelAt(cell)
		print("platform ", i, " -> shape ", current_scene.GetVoxelShape(cell), " model ", current_scene.GetVoxelModel(cell))

	# Decorative wild plants placed on the visible foreground grass surface.
	var tool: VoxelTool = terrain.get_voxel_tool()
	var plant_ids := ["TallGrass", "YellowMarigold", "SkyBlueFlower", "TallGrass", "YellowMarigold"]
	for i in range(5):
		var px := base.x - 4 + i * 2
		var pz := base.z + 7
		var target := Vector3i.ZERO
		for py in range(base.y + 8, base.y - 10, -1):
			var c := Vector3i(px, py, pz)
			if current_scene.GetVoxelModel(c) != 0 and current_scene.GetVoxelBlockId(c) == "Grass":
				target = c + Vector3i.UP
				break
		if target != Vector3i.ZERO:
			tool.set_voxel(target, current_scene.GetBlockModel(plant_ids[i]))
		else:
			print("No grass cell for plant ", i)

	var cam := Camera3D.new()
	cam.fov = 46.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	var center_local := Vector3(base.x + 0.5, row_y - 0.6, z)
	cam.global_position = terrain.to_global(Vector3(base.x + 0.5, row_y + 2.0, z + 12.5))
	cam.look_at(terrain.to_global(center_local), Vector3.UP)
	for _i in range(240):
		await physics_frame
	await shot("01_hammer_shapes")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
