extends SceneTree

# Rendered showcase for MINING-SAPLING-PLACEMENT-AND-GROWTH:
# - Foreground: authentic TileID 20/590/595/615 sapling sprites (Forest, Snow,
#   Corrupt, Palm, Ash, Topaz Gem, Sakura, Willow).
# - Background: actual grown Forest / Sakura / Willow trees.
# - Second shot: underground Topaz Gem tree grown from TopazGemSapling.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var tool
var cam: Camera3D
var fill: OmniLight3D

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

func _set_box(min_cell: Vector3i, max_cell: Vector3i, model: int) -> void:
	for x in range(min_cell.x, max_cell.x + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for z in range(min_cell.z, max_cell.z + 1):
				tool.set_voxel(Vector3i(x, y, z), model)

func _ground_patch(center: Vector3i, block_id: String, radius: int = 1) -> void:
	var model := int(world.GetBlockModel(block_id))
	for x in range(-radius, radius + 1):
		for z in range(-radius, radius + 1):
			tool.set_voxel(center + Vector3i(x, 0, z), model)

func _spawn_sapling(cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _grow(cell: Vector3i, sapling_id: String) -> bool:
	tool.set_voxel(cell, int(world.GetBlockModel(sapling_id)))
	return bool(world.Trees.GrowSaplingForTest(cell))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.8
	var grounded := 0
	for _i in range(1200):
		await physics_frame
		grounded = grounded + 1 if player.is_on_floor() else 0
		if grounded >= 20:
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
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.Trees.SimulationEnabled = false
	world.Trees.GrowthRollZeroForTest = true
	for _i in range(30):
		await physics_frame

	tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var ground_y := base.y
	var area_min := base + Vector3i(-12, 0, -13)
	var area_max := base + Vector3i(12, 23, 11)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(area_min), Vector3(area_max - area_min + Vector3i.ONE))):
			break
		await physics_frame
	_set_box(area_min, area_max, 0)

	# Background grown trees, spaced for 3D canopies.
	var tree_row_z := base.z + 6
	var tree_specs := [
		[-6, "Grass", "ForestSapling"],
		[-1, "Grass", "SakuraSapling"],
		[4, "Grass", "WillowSapling"],
	]
	for spec in tree_specs:
		var center := Vector3i(base.x + int(spec[0]), ground_y, tree_row_z)
		_ground_patch(center, str(spec[1]), 1)
		if not _grow(center + Vector3i.UP, str(spec[2])):
			print("Sapling showcase failed growing ", spec[2], " at ", center,
				" reason=", world.Trees.LastGrowthFailureReason, " base=", base)
			quit(1)
			return

	# Foreground sapling row covering all four vanilla sapling tile sheets.
	var sapling_specs := [
		["Grass", "ForestSapling"],
		["Snow", "SnowSapling"],
		["CorruptGrass", "CorruptSapling"],
		["Sand", "PalmSapling"],
		["AshGrass", "AshSapling"],
		["Stone", "TopazGemSapling"],
		["Grass", "SakuraSapling"],
		["Grass", "WillowSapling"],
	]
	var sx := base.x - 7
	for spec in sapling_specs:
		var ground := Vector3i(sx, ground_y, base.z + 2)
		tool.set_voxel(ground, int(world.GetBlockModel(str(spec[0]))))
		_spawn_sapling(ground + Vector3i.UP, str(spec[1]))
		sx += 2

	cam = Camera3D.new()
	cam.fov = 66.0
	cam.keep_aspect = Camera3D.KEEP_HEIGHT
	cam.near = 0.05
	root.add_child(cam)
	var look_center: Vector3 = world.Terrain.to_global(
		Vector3(base.x + 0.0, ground_y + 8.0, base.z + 3.5))
	cam.global_position = world.Terrain.to_global(
		Vector3(base.x + 0.0, ground_y + 9.0, base.z - 10.0))
	cam.look_at(look_center, Vector3.UP)
	cam.make_current()
	fill = OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 16.0
	fill.shadow_enabled = false
	root.add_child(fill)
	fill.global_position = world.Terrain.to_global(
		Vector3(base.x + 0.0, ground_y + 9.0, base.z + 0.0))
	for _i in range(120):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	await shot("01_saplings_and_surface_trees")

	# Underground cavern with a grown Topaz Gem tree, fully below worldSurface.
	var ug_x := base.x + 8
	var ug_z := base.z - 4
	var ug_y := ground_y
	for _i in range(80):
		if ground_y - ug_y >= 22 and world.Trees.IsUndergroundCellForTest(Vector3i(ug_x, ug_y + 20, ug_z)):
			break
		ug_y -= 1
	if not world.Trees.IsUndergroundCellForTest(Vector3i(ug_x, ug_y + 20, ug_z)):
		print("Sapling showcase could not find underground cell")
		quit(1)
		return
	var cave_min := Vector3i(ug_x - 7, ug_y - 1, ug_z - 12)
	var cave_max := Vector3i(ug_x + 7, ug_y + 20, ug_z + 8)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(cave_min), Vector3(cave_max - cave_min + Vector3i.ONE))):
			break
		await physics_frame
	# Carve a lit cave room in the solid underground rock, leaving a 5x5 stone floor.
	_set_box(Vector3i(ug_x - 6, ug_y + 1, ug_z - 11),
		Vector3i(ug_x + 6, ug_y + 19, ug_z + 7), 0)
	_ground_patch(Vector3i(ug_x, ug_y, ug_z), "Stone", 2)
	if not _grow(Vector3i(ug_x, ug_y + 1, ug_z), "TopazGemSapling"):
		print("Sapling showcase failed growing underground gem tree: ",
			world.Trees.LastGrowthFailureReason)
		quit(1)
		return
	var ug_center: Vector3 = world.Terrain.to_global(
		Vector3(ug_x + 0.0, ug_y + 8.0, ug_z + 0.5))
	cam.global_position = world.Terrain.to_global(
		Vector3(ug_x + 0.0, ug_y + 8.0, ug_z - 10.0))
	cam.fov = 78.0
	cam.make_current()
	cam.look_at(ug_center, Vector3.UP)
	fill.global_position = world.Terrain.to_global(
		Vector3(ug_x + 2.0, ug_y + 9.0, ug_z - 5.0))
	fill.light_energy = 4.0
	fill.omni_range = 18.0
	for _i in range(150):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await shot("02_gem_tree_underground")
	print("Sapling growth showcase complete")
	quit(0)
