extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-FOR-THE-WORTHY-FINISHGEN-DUNGEON-TEMPLE-PAINT-AND-EVIL-SKY-ISLANDS:
# Vanilla WorldGen.FinishGetGoodWorld (WorldGen.cs:21439):
# - picks one paint color (13..24 from dungeon brick types) and recolors all dungeon bricks;
# - recolors LihzahrdBrick (Tile 226) with paint color 17;
# - converts floating-island grass above the lowest clouds to CorruptGrass/CrimsonGrass;
# - inserts RedPotion (678) into 1/10 existing chests.

func _write_getgood_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": true,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(clear_state: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_getgood_world_file()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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


func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf


func _count_id(progress: Node, buf: VoxelBuffer, target: String) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) == target:
					count += 1
	return count


func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map


func test_for_the_worthy_dungeon_temple_paint_evil_sky_islands_and_redpotion() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.GetGoodWorldActiveForTest)).override_failure_message(
		"Written GetGoodWorld metadata must activate WorldPlan.GetGoodWorld").is_true()
	var paint_color := int(world.GetGoodDungeonPaintColorForTest)
	var temple_color := int(world.GetGoodTemplePaintColorForTest)
	var final_style := str(world.GetGoodDungeonPaintFinalStyleForTest)
	var scanned_bricks := int(world.GetGoodDungeonPaintScannedBricksForTest)
	assert_int(paint_color).override_failure_message(
		"FinishGetGoodWorld dungeon color must be vanilla 13..24").is_between(13, 24)
	assert_int(paint_color).override_failure_message(
		"actual For the Worthy color %d style %s scanned %d" % [paint_color, final_style, scanned_bricks]
		).is_equal(24) # seed 2026 deterministic first-column scan: Pink final -> 23..24
	assert_int(temple_color).is_equal(17)
	assert_bool(final_style in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick"]) \
		.override_failure_message("GetGood paint must end on a dungeon brick style").is_true()
	if final_style == "BlueDungeonBrick":
		assert_int(paint_color).is_between(19, 22)
	elif final_style == "GreenDungeonBrick":
		assert_int(paint_color).is_between(15, 18)
	elif final_style == "PinkDungeonBrick":
		assert_bool(paint_color in [13, 14, 23, 24]).is_true()

	# 1. All generated Dungeon bricks are painted one FinishGetGoodWorld color.
	var dungeon_site: Vector2i = progress.DungeonSite
	var cx: int = dungeon_site.x
	var cz: int = dungeon_site.y
	var dtop := int(world.DungeonTopY)
	var d_origin := Vector3i(cx - 16, dtop - 72, cz - 16)
	var d_buf := _gen(world, d_origin, Vector3i(33, 83, 33))
	var dungeon_bricks := 0
	var main_bricks := 0
	var main_bricks_by_x := {}
	var d_sample := {}
	for z in 33:
		for x in 33:
			for y in 83:
				var m := int(d_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in [
					"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
					"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
				]:
					dungeon_bricks += 1
					if id in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick"]:
						main_bricks += 1
						main_bricks_by_x[x] = int(main_bricks_by_x.get(x, 0)) + 1
					if not d_sample.has(id):
						d_sample[id] = d_origin + Vector3i(x, y, z)
	assert_int(dungeon_bricks).is_greater(1000)
	var first_column_x := 999
	for x_key in main_bricks_by_x:
		first_column_x = min(first_column_x, int(x_key))
	var first_column_bricks := int(main_bricks_by_x.get(first_column_x, 0))
	assert_int(first_column_bricks).is_greater(0)
	assert_int(scanned_bricks).override_failure_message(
		"FinishGetGoodWorld must stop after the first dungeon brick x column").is_equal(first_column_bricks)
	assert_int(scanned_bricks).override_failure_message(
		"First dungeon column must be a strict subset of all dungeon bricks").is_less(main_bricks)
	for style_id in [
		"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
		"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
	]:
		assert_bool(d_sample.has(style_id)).override_failure_message(
			"Missing " + style_id).is_true()
		if d_sample.has(style_id):
			var cell: Vector3i = d_sample[style_id]
			assert_int(int(player.BlockPaintColorForTest(cell))).override_failure_message(
				"Dungeon brick %s must be painted with %d" % [style_id, paint_color]
				).is_equal(paint_color)

	# 2. All LihzahrdBrick cells (including hidden interior bricks) receive vanilla
	#    FinishGetGoodWorld color 17.
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(world, t_origin, t_size)
	var exposed_temple := 0
	var temple_bricks := 0
	var temple_sample := Vector3i.ZERO
	var hidden_sample := Vector3i.ZERO
	var hidden_temple := false
	for z in range(1, t_size.z - 1):
		for x in range(1, t_size.x - 1):
			for y in range(1, t_size.y - 1):
				var m := int(t_buf.get_voxel(x, y, z, 0))
				if m == 0 or str(progress.GetBlockIdForModel(m)) != "LihzahrdBrick":
					continue
				temple_bricks += 1
				var exposed: bool = int(t_buf.get_voxel(x - 1, y, z, 0)) == 0 \
					or int(t_buf.get_voxel(x + 1, y, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y - 1, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y + 1, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y, z - 1, 0)) == 0 \
					or int(t_buf.get_voxel(x, y, z + 1, 0)) == 0
				if exposed:
					exposed_temple += 1
					if temple_sample == Vector3i.ZERO:
						temple_sample = t_origin + Vector3i(x, y, z)
				elif not hidden_temple:
					hidden_temple = true
					hidden_sample = t_origin + Vector3i(x, y, z)
	assert_int(exposed_temple).override_failure_message(
		"Temple must expose LihzahrdBrick cells").is_greater(200)
	assert_int(int(player.BlockPaintColorForTest(temple_sample))).override_failure_message(
		"Exposed LihzahrdBrick must be painted color 17").is_equal(temple_color)
	assert_bool(hidden_temple).is_true()
	assert_int(int(player.BlockPaintColorForTest(hidden_sample))).override_failure_message(
		"Interior hidden LihzahrdBrick cells must also be painted color 17").is_equal(temple_color)
	assert_int(temple_bricks).override_failure_message(
		"Temple must contain hidden interior bricks").is_greater(exposed_temple)
	assert_int(int(player.PaintOverlayBlockCountForTest)).override_failure_message(
		"Overlay count must equal painted dungeon bricks + all temple bricks"
		).is_equal(dungeon_bricks + temple_bricks)

	# 3. Floating island grass becomes evil grass; surface spawn grass stays normal.
	var sky_site: Vector2i = progress.SkyIslandSite
	var sky_top := int(world.SkyIslandTopY)
	var sky := _gen(world, Vector3i(sky_site.x - 9, sky_top - 1, sky_site.y - 7), Vector3i(19, 4, 15))
	assert_int(_count_id(progress, sky, "Grass")).override_failure_message(
		"GetGoodWorld floating island grass must become evil grass").is_equal(0)
	assert_int(_count_id(progress, sky, "CorruptGrass")).override_failure_message(
		"Corruption GetGoodWorld sky island must use CorruptGrass").is_greater(30)
	assert_int(_count_id(progress, sky, "CrimsonGrass")).is_equal(0)
	var surf_y := int(progress.GetSurfaceHeightAt(0, 0))
	var spawn_surface := _gen(world, Vector3i(-4, surf_y, -4), Vector3i(9, 3, 9))
	assert_int(_count_id(progress, spawn_surface, "Grass")).is_greater(0)
	assert_int(_count_id(progress, spawn_surface, "CorruptGrass")).is_equal(0)

	# 4. FinishGetGoodWorld chest pass deterministic source: Surface3 RedPotion.
	var chests := _find_chests()
	if chests.has("Surface3"):
		assert_int(int(chests["Surface3"].CountItem("RedPotion"))).override_failure_message(
			"For the Worthy Surface3 must contain one RedPotion").is_equal(1)
	else:
		assert_bool(false).override_failure_message("Missing Surface3 chest").is_true()
	if chests.has("Surface1"):
		assert_int(int(chests["Surface1"].CountItem("MoonLordLegs"))).is_equal(0)
	if chests.has("Surface2"):
		assert_int(int(chests["Surface2"].CountItem("RedPotion"))).is_equal(0)

	# 5. Save/reload preserves player repaints and avoids reseeding.
	var repaint_dungeon: Vector3i = d_sample["BlueDungeonBrick"]
	player.SetBlockPaintColorForTest(repaint_dungeon, 5, 0)
	player.SetBlockPaintColorForTest(temple_sample, 6, 0)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("GetGoodDungeonPaintSeeded")).is_true()
	assert_bool(state_text.contains("GetGoodTemplePaintSeeded")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	assert_int(int(player2.BlockPaintColorForTest(repaint_dungeon))).override_failure_message(
		"Reload must preserve player dungeon repaint").is_equal(5)
	assert_int(int(player2.BlockPaintColorForTest(temple_sample))).override_failure_message(
		"Reload must preserve player temple repaint").is_equal(6)
	var untouched_dungeon: Vector3i = d_sample["GreenDungeonBrick"]
	assert_int(int(player2.BlockPaintColorForTest(untouched_dungeon))).is_equal(paint_color)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(dungeon_bricks + temple_bricks)
	var chests2 := _find_chests()
	if chests2.has("Surface3"):
		assert_int(int(chests2["Surface3"].CountItem("RedPotion"))).is_equal(1)

	await Helper.dispose_world(self, world2)
