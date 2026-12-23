extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-ABIGAILSFLOWER-GRAVEYARD-PLANT:
# 01: Abigail's Flower (TileID 624) grown on graveyard grass beside a Tombstone.
# 02: Real cut drops AbigailsFlower (5114) into inventory with tooltip.
# 03: After cutting, a flower can regrow again near the graveyard.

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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _place_item(item_id: String, anchor: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(anchor))

func _voxel_at(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	return int(tool.get_voxel(cell))

func _wait_physics(frames: int) -> void:
	for _i in range(frames):
		await physics_frame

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
	world.DayCycleNode.SetMinutes(1020.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	world.Graveyard.AbigailGrowthEnabledForTest = false
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	# Build a small graveyard lawn: Grass top with Dirt/Stone underneath.
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 0, -10)
	var tool = world.Terrain.get_voxel_tool()
	var grass: int = world.GetBlockModel("Grass")
	var dirt: int = world.GetBlockModel("Dirt")
	var stone: int = world.GetBlockModel("Stone")
	var edit_box := AABB(Vector3(origin.x - 8, origin.y - 4, origin.z - 8), Vector3(30, 24, 18))
	for _i in range(240):
		if tool.is_area_editable(edit_box):
			break
		await physics_frame
	for x in range(origin.x - 8, origin.x + 22):
		for z in range(origin.z - 8, origin.z + 10):
			for y in range(0, 24):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), grass)
			tool.set_voxel(Vector3i(x, origin.y - 2, z), dirt)
			tool.set_voxel(Vector3i(x, origin.y - 3, z), dirt)
			tool.set_voxel(Vector3i(x, origin.y - 4, z), stone)
	# Deep stone shaft in the lawn to verify valid-ground check.
	for dy in range(1, 11):
		tool.set_voxel(Vector3i(origin.x + 5, origin.y - dy, origin.z), stone)
	tool = null
	await process_frame

	var tomb_a := origin + Vector3i(0, 0, 0)
	var tomb_b := origin + Vector3i(8, 0, -3)
	var placed_a := _place_item("Tombstone", tomb_a)
	var placed_b := _place_item("CrossGraveMarker", tomb_b)
	await process_frame
	world.Graveyard.RefreshNow()

	# Rule checks through the real growth path:
	# roll != 0 fails, invalid offset fails, unsupported ground fails.
	var roll_fail: bool = not world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_a, 1, 2, 1)
	var offset_fail: bool = not world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_a, 10, 1, 0)
	var ground_fail: bool = not world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_a, 5, 0, 0)
	var grown: bool = world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_a, 1, 2, 0)
	var flower_cell := tomb_a + Vector3i(1, 0, 2)
	var flower_model: int = world.GetBlockModel("AbigailsFlower")
	var grown_ok: bool = grown and _voxel_at(flower_cell) == flower_model
	var nearby_fail: bool = true
	if grown_ok:
		nearby_fail = not world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_a, 6, 2, 0)

	var cam := Camera3D.new()
	cam.name = "AbigailShowcaseCamera"
	cam.fov = 48.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = world.Terrain.to_global(Vector3(origin.x + 3.2, origin.y + 2.4, origin.z + 7.5))
	cam.look_at(world.Terrain.to_global(Vector3(origin.x + 2.2, origin.y + 0.55, origin.z + 1.6)))
	cam.make_current()
	await create_timer(1.8).timeout
	# Large voxel edits need time for VoxelTerrain chunk remeshing before capture.
	await _wait_physics(500)
	await shot("01_abigail_flower_grown_near_tombstone")

	# Real cut: MineVoxelAt cuts the plant and adds ItemID 5114.
	player.ClearMainInventory()
	var before: int = int(player.CountInventoryItem("AbigailsFlower"))
	var cut_ok: bool = bool(player.MineVoxelAt(flower_cell, false))
	var after: int = int(player.CountInventoryItem("AbigailsFlower"))
	var cell_empty: bool = _voxel_at(flower_cell) == 0
	var removed_known: bool = not world.Graveyard.HasKnownAbigailFlowerForTest(flower_cell)
	var cut_rules_ok: bool = cut_ok and cell_empty and after - before == 1 and removed_known

	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("02_abigail_flower_collected_inventory")
	var tip := ui.find_child("Tooltip", true, false)
	var tip_text := ui.find_child("TooltipText", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree() and tip_text != null \
		and str(tip_text.text).contains(str(TranslationServer.translate("Items.ItemName.AbigailsFlower")))

	# Close inventory and regrow at another valid grass spot after the cut.
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	var regrown: bool = world.Graveyard.TryGrowAbigailsFlowerNearForTest(tomb_b, -2, 2, 0)
	var second_cell := tomb_b + Vector3i(-2, 0, 2)
	var regrown_ok: bool = regrown and _voxel_at(second_cell) == flower_model
	if regrown_ok:
		cam.global_position = world.Terrain.to_global(Vector3(origin.x + 10.0, origin.y + 2.6, origin.z + 7.5))
		cam.look_at(world.Terrain.to_global(Vector3(origin.x + 7.2, origin.y + 0.55, origin.z - 0.2)))
		await create_timer(0.8).timeout
		await _wait_physics(420)
	await shot("03_abigail_flower_regrown_after_cut")

	var rules_ok: bool = placed_a and placed_b and roll_fail and offset_fail and ground_fail \
		and grown_ok and nearby_fail and cut_rules_ok and regrown_ok
	print("Abigail's Flower showcase complete: placed=%s/%s rules=%s roll_fail=%s offset_fail=%s ground_fail=%s grown=%s nearby_fail=%s cut=%s regrown=%s tip=%s" % [
		str(placed_a), str(placed_b), str(rules_ok), str(roll_fail), str(offset_fail),
		str(ground_fail), str(grown_ok), str(nearby_fail), str(cut_rules_ok), str(regrown_ok), str(tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if rules_ok and tip_ok else 1)
