extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_box(tool: VoxelTool, origin: Vector3i, radius_xz: int, min_y: int, max_y: int) -> void:
	for x in range(origin.x - radius_xz, origin.x + radius_xz + 1):
		for y in range(origin.y + min_y, origin.y + max_y + 1):
			for z in range(origin.z - radius_xz, origin.z + radius_xz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	player.SelectHotbarSlot(0)

func _aim_local(player: CharacterBody3D, terrain: VoxelTerrain, origin_local: Vector3, target_local: Vector3) -> void:
	var origin: Vector3 = terrain.to_global(origin_local)
	var target: Vector3 = terrain.to_global(target_local)
	player.SetSmartCursorAimForTest(origin, (target - origin).normalized())

func _refresh(player: CharacterBody3D, step_name: String, cell: Vector3i) -> bool:
	player.SetSmartCursorWanted(true, false)
	var showing: bool = player.RefreshSmartCursorForTest(false)
	if showing:
		assert_str(str(player.SmartCursorStepName)).is_equal(step_name)
		assert_bool(player.SmartCursorTargetVoxel == cell).is_true()
	return showing

func test_world_paint_color_apply_coexist_clear_and_persist() -> void:
	var holder: Array = await _spawn_world()
	var world = holder[0]
	var player = holder[1]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	_clear_box(tool, base + Vector3i(2, 0, 0), 8, -2, 7)
	var spot := base + Vector3i(4, 1, 0)
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 1)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(spot)).override_failure_message(
		"Test painted block placement should succeed").is_true()
	assert_bool(world.Walls.PlaceWall(spot, Vector3i.BACK, "WoodWall")).is_true()

	# Paintbrush uses RedPaint from main inventory, consumes one, tints block + overlay.
	_select(player, "Paintbrush")
	player.GiveItem("RedPaint", 2)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	assert_bool(_refresh(player, "Step_PaintBrush", spot)).is_true()
	player.UseSelectedItem()
	assert_int(int(player.BlockPaintColorForTest(spot))).override_failure_message(
		"Paintbrush should apply RedPaint color id 1").is_equal(1)
	assert_int(player.CountInventoryItem("RedPaint")).override_failure_message(
		"Applying paint should consume exactly one RedPaint").is_equal(1)
	assert_int(int(player.PaintOverlayBlockCountForTest)).is_equal(1)

	# Re-applying the same color does not consume another paint.
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	player.UseSelectedItem()
	assert_int(int(player.BlockPaintColorForTest(spot))).is_equal(1)
	assert_int(player.CountInventoryItem("RedPaint")).override_failure_message(
		"Re-applying same paint color must not consume another item").is_equal(1)

	# GlowPaint coating combines with existing color without overwriting it.
	_select(player, "Paintbrush")
	player.GiveItem("GlowPaint", 1)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	assert_bool(_refresh(player, "Step_PaintBrush", spot)).is_true()
	player.UseSelectedItem()
	assert_int(int(player.BlockPaintColorForTest(spot))).is_equal(1)
	assert_int(int(player.BlockPaintCoatingForTest(spot))).is_equal(1)
	assert_int(player.CountInventoryItem("GlowPaint")).is_equal(0)

	# Paint Roller applies BluePaint color id 9 to the wall and consumes one.
	var roller_face := Vector3(spot) + Vector3(0.5, 0.5, 0.5 + 0.52)
	_select(player, "PaintRoller")
	player.GiveItem("BluePaint", 1)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), roller_face)
	assert_bool(_refresh(player, "Step_PaintRoller", spot)).is_true()
	assert_bool(player.SmartCursorTargetWallNormal == Vector3i.BACK).is_true()
	player.UseSelectedItem()
	assert_int(int(player.WallPaintColorForTest(spot, Vector3i.BACK))).is_equal(9)
	assert_int(player.CountInventoryItem("BluePaint")).is_equal(0)
	assert_int(int(player.PaintOverlayWallCountForTest)).is_equal(1)

	# Save persists both block and wall paint; reload restores data and overlays.
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("PaintBlocks")).is_true()
	assert_bool(state_text.contains("PaintWalls")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2 = reloaded[0]
	var player2 = reloaded[1]
	var terrain2: VoxelTerrain = world2.Terrain
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(world2.Walls.HasWall(spot, Vector3i.BACK)).override_failure_message(
		"Saved wall should be restored after reload").is_true()
	assert_int(int(player2.BlockPaintColorForTest(spot))).override_failure_message(
		"Reloaded painted block color should be red").is_equal(1)
	assert_int(int(player2.BlockPaintCoatingForTest(spot))).override_failure_message(
		"Reloaded painted block coating should be glow").is_equal(1)
	assert_int(int(player2.WallPaintColorForTest(spot, Vector3i.BACK))).override_failure_message(
		"Reloaded painted wall color should be blue").is_equal(9)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(1)
	assert_int(int(player2.PaintOverlayWallCountForTest)).is_equal(1)

	# Scraper removes both paint color and coating, plus overlay.
	_select(player2, "PaintScraper")
	_aim_local(player2, terrain2, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	assert_bool(_refresh(player2, "Step_PaintScrapper", spot)).is_true()
	player2.UseSelectedItem()
	assert_int(int(player2.BlockPaintColorForTest(spot))).is_equal(0)
	assert_int(int(player2.BlockPaintCoatingForTest(spot))).is_equal(0)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(0)

	# Removing a painted wall cleans wall paint state and overlay.
	player2.SetWallPaintColorForTest(spot, Vector3i.BACK, 12, 0)
	assert_int(int(player2.PaintOverlayWallCountForTest)).is_equal(1)
	assert_bool(world2.Walls.RemoveWall(spot, Vector3i.BACK)).is_true()
	assert_int(int(player2.WallPaintColorForTest(spot, Vector3i.BACK))).is_equal(0)
	assert_int(int(player2.PaintOverlayWallCountForTest)).is_equal(0)

	# Removing a painted block cleans block paint state and overlay.
	player2.SetBlockPaintColorForTest(spot, 5, 0)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(1)
	assert_bool(player2.MineVoxelAt(spot, false)).is_true()
	assert_int(int(player2.BlockPaintColorForTest(spot))).is_equal(0)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(0)

	await Helper.dispose_world(self, world2)
