extends SceneTree

# Rendered showcase for DISPLAY-DOLL-HAT-RACK-CONTENT:
# - 01: empty Mannequin / Womannquin / HatRack
# - 02: Mannequin with armor+accessory+weapon+dye, Womannquin with armor+weapon,
#       HatRack with two hats+dye (verifies stored-item overlays)
# - 03: empty-hand retrieval clears content and overlays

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
		_fail("Item not selectable: " + item_id)

func _place(item_id: String, cell: Vector3i) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		_fail("Counter not selectable: " + item_id)
	if not player.PlaceSelectedBlockAt(cell):
		_fail("Could not place " + item_id + " at " + str(cell))
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	_fail("Placed furniture node not found: " + item_id)
	return null

func _put(display: Node, item_id: String, prefix_id: int = 0) -> void:
	_select(item_id, prefix_id)
	if not display.TryInteractDisplay(player):
		_fail("%s rejected %s" % [str(display.FurnitureId), item_id])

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
				and tool.get_voxel(Vector3i(x, top + 3, z)) == 0 \
				and tool.get_voxel(Vector3i(x, top + 4, z)) == 0
			heights.append(top)
			dirs.append(ok)
		for i in range(heights.size() - 10):
			if not dirs.slice(i, i + 10).all(func(v): return v):
				continue
			if heights[i] != heights[i + 1]:
				continue
			if heights[i + 3] != heights[i + 4]:
				continue
			if heights[i + 6] != heights[i + 7] or heights[i + 7] != heights[i + 8]:
				continue
			var spread: int = max(heights[i], max(heights[i + 3], heights[i + 7])) \
				- min(heights[i], min(heights[i + 3], heights[i + 7]))
			if not run.is_empty() and int(run.spread) <= spread:
				continue
			run = {
				"x": base.x - 18 + i,
				"z": z,
				"ys": [heights[i], heights[i + 3], heights[i + 7]],
				"spread": spread,
			}
	tool = null
	if run.is_empty():
		_fail("No flat natural surface run for display doll showcase")
	var x0: int = int(run.x)
	var z0: int = int(run.z)
	var ys: Array = run.ys
	var mannequin := _place("Mannequin", Vector3i(x0, int(ys[0]) + 1, z0))
	var woman := _place("Womannquin", Vector3i(x0 + 3, int(ys[1]) + 1, z0))
	var rack := _place("HatRack", Vector3i(x0 + 7, int(ys[2]) + 1, z0))
	var avg_y: float = (float(ys[0]) + float(ys[1]) + float(ys[2])) / 3.0
	var center := Vector3(x0 + 4.5, avg_y + 1.1, z0 + 0.5)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = world.Terrain.to_global(center + Vector3(0.0, 1.3, 6.2))
	camera.look_at(world.Terrain.to_global(center))
	camera.make_current()
	await create_timer(1.5).timeout
	await _shot("01_display_doll_hat_rack_empty")

	_put(mannequin, "GoldHelmet", 5)
	_put(mannequin, "GoldChainmail", 7)
	_put(mannequin, "GoldGreaves", 0)
	_put(mannequin, "Shackle", 3)
	_put(mannequin, "WoodenSword", 4)
	_put(mannequin, "RedDye", 2)
	_put(woman, "GoldHelmet", 6)
	_put(woman, "GoldChainmail", 8)
	_put(woman, "GoldGreaves", 0)
	_put(woman, "TerraBlade", 5)
	_put(woman, "BlueDye", 0)
	_put(rack, "TopHat", 2)
	_put(rack, "GoldHelmet", 9)
	_put(rack, "RedDye", 1)
	for node in [mannequin, woman, rack]:
		if not bool(node.HasMultiSlotDisplayContent):
			_fail("Store failed on " + str(node.FurnitureId))
		if node.get_node_or_null("MultiSlotContentVisual") == null:
			_fail("Visual overlay missing on " + str(node.FurnitureId))
	# 02 shows vanilla dye tint + pose cycling (Jumping pose 2 lifts preview).
	if not mannequin.ChangeDisplayDollPose() or int(mannequin.DisplayDollPose) != 1:
		_fail("Mannequin pose did not advance to Sitting")
	if not mannequin.ChangeDisplayDollPose() or int(mannequin.DisplayDollPose) != 2:
		_fail("Mannequin pose did not advance to Jumping")
	if not bool(mannequin.MultiSlotVisualIsDyedForTest(0)):
		_fail("Mannequin head dye tint missing")
	await create_timer(0.5).timeout
	await _shot("02_display_doll_hat_rack_populated")

	player.ClearMainInventory()
	if not mannequin.TryInteractDisplay(player):
		_fail("Empty-hand retrieval failed on Mannequin")
	if bool(mannequin.HasMultiSlotDisplayContent) or mannequin.get_node_or_null("MultiSlotContentVisual") != null:
		_fail("Mannequin visual not cleared after retrieval")
	await create_timer(0.4).timeout
	await _shot("03_display_doll_after_retrieval")

	# 04: favorited inventory slot renders Inventory_Back10 with expanded HUD.
	var ui = world.get_node("MainGameUI")
	ui.visible = true
	player.ClearMainInventory()
	player.GiveItem("TerraBlade", 1)
	player.SetMainSlotFavoriteForTest(0, true)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await create_timer(0.4).timeout
	await _shot("04_favorite_inventory_slot")
	ui.SetPlayerInventoryOpen(false)
	print("DISPLAY_DOLL_SHOWCASE_OK ground=%s" % str(run))
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
