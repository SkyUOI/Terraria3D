extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-INFECTED-DESERT-BLOCKS:
# 01: 4x3 desert block grid converted by Purple/Red/Blue Clentaminator solutions:
#     rows Sand / HardenedSand / Sandstone, columns Pure / Corruption / Crimson / Hallow.
# 02: Real Picksaw mining drops the eight infected desert block items into the inventory
#     with the vanilla CorruptHardenedSand tooltip.
# 03: Inventory with the HallowHardenedSand tooltip (new tile 402 block model + Item_3338 icon).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _hover(node_name: String) -> void:
	var node := ui.find_child(node_name, true, false) as Control
	if node == null:
		return
	_push_motion(node.get_global_rect().get_center())
	await process_frame
	await process_frame

func _voxel_at(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	var value := int(tool.get_voxel(cell))
	tool = null
	return value

func _mine(cell: Vector3i, expected_model: int) -> bool:
	for _i in range(10):
		if _voxel_at(cell) == 0:
			return true
		if _voxel_at(cell) != expected_model:
			return false
		if bool(player.HitVoxelWithTool(cell, "Picksaw")) and _voxel_at(cell) == 0:
			return true
		await physics_frame
	return false

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var wall_z := base.z - 4
	var origin := Vector3i(base.x - 4, base.y + 1, wall_z)
	var progress = world.get_node("WorldProgress")
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 3, origin.y - 2, origin.z - 2), Vector3(16, 11, 5))):
			break
		await physics_frame
	# Clear a stage in front of the forest for the 4x3 block grid.
	for x in range(origin.x - 2, origin.x + 12):
		for y in range(origin.y - 2, origin.y + 8):
			for z in range(origin.z - 2, origin.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	tool = null

	var bases := ["Sand", "HardenedSand", "Sandstone"]
	var modes := ["", "Purple", "Red", "Hallow"]
	var expected := [
		["Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand"],
		["HardenedSand", "CorruptHardenedSand", "CrimsonHardenedSand", "HallowHardenedSand"],
		["Sandstone", "CorruptSandstone", "CrimsonSandstone", "HallowSandstone"],
	]
	var grid_cells: Array = []
	var convert_ok := true
	var edit = world.Terrain.get_voxel_tool()
	for row in range(3):
		for col in range(4):
			var cell := origin + Vector3i(col * 2, (2 - row) * 2, 0)
			edit.set_voxel(cell, int(world.GetBlockModel(str(bases[row]))))
			if col > 0:
				var converted: int = int(progress.ConvertArea(cell, 0, str(modes[col]), 1))
				convert_ok = convert_ok and converted == 1
			var expected_model := int(world.GetBlockModel(str(expected[row][col])))
			var actual_model := int(edit.get_voxel(cell))
			convert_ok = convert_ok and actual_model == expected_model
			grid_cells.append([cell, expected_model, str(expected[row][col])])
	edit = null

	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	var grid_center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 3.5, origin.y + 2.5, origin.z + 0.5))
	cam.global_position = grid_center + Vector3(0.0, 0.15, 5.0)
	cam.look_at(grid_center, Vector3.UP)
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.98, 0.97, 0.95)
	fill.light_energy = 2.4
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = grid_center + Vector3(0.0, 1.0, 2.2)
	player.visible = false

	# Wait for real VoxelTerrain remesh of the edited diorama.
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await create_timer(1.5).timeout
	for _i in range(20):
		await process_frame
	await shot("01_infected_desert_blocks_diorama")

	# Real Picksaw mining of the 8 infected cells (pure column left intact).
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	var selected_ok: bool = bool(player.SelectItemById("Picksaw"))
	var mined_ok := true
	for i in range(grid_cells.size()):
		var col := i % 4
		if col == 0:
			continue
		var entry: Array = grid_cells[i]
		var ok := await _mine(entry[0], entry[1])
		mined_ok = mined_ok and ok
	var expected_drops := ["EbonsandBlock", "CorruptHardenedSand", "CorruptSandstone",
		"CrimsandBlock", "CrimsonHardenedSand", "CrimsonSandstone",
		"PearlsandBlock", "HallowHardenedSand", "HallowSandstone"]
	var drops_ok := true
	for item_id in expected_drops:
		drops_ok = drops_ok and int(player.CountInventoryItem(str(item_id))) == 1

	# 02: inventory with the mined items + CorruptHardenedSand tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_4")
	await shot("02_infected_desert_mined_inventory_corrupt_hardened_sand")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tip1_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.CorruptHardenedSand"))

	# 03: HallowHardenedSand tooltip (new tile 402 block model + Item_3338 icon).
	await _hover("InvSlot_6")
	await shot("03_hallow_hardened_sand_tooltip")
	var tip2_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.HallowHardenedSand"))

	mined_ok = mined_ok and selected_ok
	print("Infected desert blocks showcase complete: convert=%s mined=%s drops=%s tip=%s hallow_tip=%s" % [
		str(convert_ok), str(mined_ok), str(drops_ok), str(tip1_ok), str(tip2_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if convert_ok and mined_ok and drops_ok and tip1_ok and tip2_ok else 1)
