extends SceneTree

# Rendered showcase for MINING-DISPLAY-FURNITURE-CONTENT:
# - 01: empty ItemFrame / DeadCellsDisplayJar / WeaponRack / FoodPlatter
# - 02: same four displays holding TerraBlade, Starfury, CopperPickaxe and Apple
# Verifies the stored-item overlay is visible, positioned inside each piece and
# tracks right-click interaction/retrieval.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

func _initialize() -> void:
	run.call_deferred()

func _fail(message: String) -> void:
	push_error(message)
	quit(1)

func _shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _select(item_id: String, prefix_id: int = 0) -> void:
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest(item_id, 1, prefix_id)
	if not player.SelectItemById(item_id):
		_fail("Counter not selectable: " + item_id)

func _place(item_id: String, cell: Vector3i) -> Node:
	_select(item_id)
	if not player.PlaceSelectedBlockAt(cell):
		_fail("Could not place " + item_id + " at " + str(cell))
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	_fail("Placed furniture node not found: " + item_id)
	return null

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.Player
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.get_node("MainGameUI").visible = false

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var run := {}
	for z in range(base.z - 8, base.z + 9):
		var heights := []
		var dirs := []
		for x in range(base.x - 18, base.x + 26):
			var top := 0
			for y in range(base.y + 14, base.y - 14, -1):
				if tool.get_voxel(Vector3i(x, y, z)) != 0:
					top = y
					break
			var ok: bool = top > 0 \
				and tool.get_voxel(Vector3i(x, top + 1, z)) == 0 \
				and tool.get_voxel(Vector3i(x, top + 2, z)) == 0 \
				and tool.get_voxel(Vector3i(x, top + 3, z)) == 0
			heights.append(top)
			dirs.append(ok)
		for i in range(heights.size() - 12):
			if not dirs.slice(i, i + 12).all(func(v): return v):
				continue
			if heights[i] != heights[i + 1]:
				continue
			if heights[i + 3] != heights[i + 4]:
				continue
			if heights[i + 6] != heights[i + 7] or heights[i + 7] != heights[i + 8]:
				continue
			if heights[i + 10] != heights[i + 11]:
				continue
			var spread: int = max(heights[i], max(heights[i + 3], max(heights[i + 7], heights[i + 10]))) \
				- min(heights[i], min(heights[i + 3], min(heights[i + 7], heights[i + 10])))
			if not run.is_empty() and int(run.spread) <= spread:
				continue
			run = {
				"x": base.x - 18 + i,
				"z": z,
				"ys": [heights[i], heights[i + 3], heights[i + 7], heights[i + 10]],
				"spread": spread,
			}
	if run.is_empty():
		_fail("No flat natural surface run for display furniture showcase")
	var x0: int = int(run.x)
	var z0: int = int(run.z)
	var ys: Array = run.ys
	print("SHOWCASE_GROUND run=%s" % str(run))
	var frame := _place("ItemFrame", Vector3i(x0, int(ys[0]) + 1, z0))
	var jar := _place("DeadCellsDisplayJar", Vector3i(x0 + 3, int(ys[1]) + 1, z0))
	var rack := _place("WeaponRack", Vector3i(x0 + 7, int(ys[2]) + 1, z0))
	var platter := _place("FoodPlatter", Vector3i(x0 + 10, int(ys[3]) + 1, z0))
	tool = null

	var avg_y: float = (float(ys[0]) + float(ys[1]) + float(ys[2]) + float(ys[3])) * 0.25 + 1.0
	var center := Vector3(x0 + 5.5, avg_y + 0.9, z0 + 0.5)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = world.Terrain.to_global(center + Vector3(0.0, 1.4, 7.0))
	camera.look_at(world.Terrain.to_global(center))
	camera.make_current()
	world.get_viewport().get_camera_3d()
	await create_timer(1.5).timeout
	await _shot("01_display_furniture_empty")

	var samples := [
		[frame, "TerraBlade", 5],
		[jar, "Starfury", 0],
		[rack, "CopperPickaxe", 4],
		[platter, "Apple", 0],
	]
	for sample in samples:
		var display: Node = sample[0]
		_select(str(sample[1]), int(sample[2]))
		if not display.TryInteractDisplay(player):
			_fail("Right-click display rejected " + str(sample[1]))
		if str(display.DisplayContentItemId) != str(sample[1]):
			_fail("Display content mismatch for " + str(sample[1]))
		if display.get_node_or_null("DisplayContentVisual") == null:
			_fail("Missing stored-item overlay for " + str(sample[1]))
		if player.CountInventoryItem(str(sample[1])) != 0:
			_fail("Display placement did not consume held item " + str(sample[1]))
	await create_timer(0.5).timeout
	await _shot("02_display_furniture_populated")

	for sample in samples:
		var display: Node = sample[0]
		player.ClearMainInventory()
		if not display.TryInteractDisplay(player):
			_fail("Empty-hand retrieval failed for " + str(sample[1]))
		if bool(display.HasDisplayContent):
			_fail("Retrieval did not clear display " + str(sample[1]))
		var found := false
		for drop in get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == str(sample[1]):
				found = true
		if not found:
			_fail("Retrieval did not drop " + str(sample[1]))
	await create_timer(0.4).timeout
	await _shot("03_display_furniture_retrieved")
	print("DISPLAY_FURNITURE_SHOWCASE_OK")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
