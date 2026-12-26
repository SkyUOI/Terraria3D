extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-DRUNK-FINISHGEN-PAINT-AND-REDPOTION-CHEST:
# Vanilla WorldGen.FinishDrunkGen (WorldGen.cs:21784):
# - chooses one paint color 13..24 from dungeon brick types and paints all dungeon bricks;
# - inserts MoonLordLegs (5001, 1/15) and RedPotion (678, 1/30) into existing chests.
# Compressed 3D mapping: deterministic dungeon paint color + all generated dungeon bricks
# painted once and persisted; MoonLordLegs in Surface1, RedPotion in Surface2.

func _write_drunk_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 5162020,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(clear_state: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_drunk_world_file()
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


func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map


func test_drunk_finishgen_dungeon_paint_persistence_and_redpotion_chest() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(world.DrunkWorldActiveForTest)).is_true()
	var paint_color := int(world.DrunkDungeonPaintColorForTest)
	assert_int(paint_color).override_failure_message(
		"FinishDrunkGen paint color must be one of vanilla 13..24").is_between(13, 24)
	assert_int(paint_color).is_equal(18) # seed 5162020 deterministic mapping

	# Generate the full dungeon bounds and verify every brick style is painted.
	var cx: int = 118
	var cz: int = -26
	var dtop := int(world.DungeonTopY)
	var origin := Vector3i(cx - 16, dtop - 72, cz - 16)
	var size := Vector3i(33, 83, 33)
	var buf := _gen(world, origin, size)
	var progress = world.get_node("WorldProgress")
	var brick_cells := 0
	var sample_by_style := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id not in [
					"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
					"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
				]:
					continue
				brick_cells += 1
				if not sample_by_style.has(id):
					sample_by_style[id] = origin + Vector3i(x, y, z)
	assert_int(brick_cells).override_failure_message(
		"Dungeon bounds must contain brick cells").is_greater(1000)
	for style_id in [
		"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
		"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
	]:
		assert_bool(sample_by_style.has(style_id)).override_failure_message(
			"Missing dungeon brick style " + style_id).is_true()
		if sample_by_style.has(style_id):
			var cell: Vector3i = sample_by_style[style_id]
			assert_int(int(player.BlockPaintColorForTest(cell))).override_failure_message(
				"%s at %s must be painted with FinishDrunkGen color %d" % [style_id, str(cell), paint_color]
				).is_equal(paint_color)
	assert_int(int(player.PaintOverlayBlockCountForTest)).override_failure_message(
		"Every generated dungeon brick should receive a paint overlay").is_equal(brick_cells)

	# Non-dungeon surface blocks are not painted by FinishDrunkGen.
	var spawn_surface := Vector3i(0, int(progress.GetSurfaceHeightAt(0, 0)), 0)
	assert_int(int(player.BlockPaintColorForTest(spawn_surface))).override_failure_message(
		"FinishDrunkGen paint must only recolor dungeon bricks").is_equal(0)

	# FinishDrunkGen chest pass: MoonLordLegs on Surface1, RedPotion on Surface2.
	var chests := _find_chests()
	assert_bool(chests.has("Surface1")).is_true()
	assert_bool(chests.has("Surface2")).is_true()
	if chests.has("Surface1"):
		assert_int(int(chests["Surface1"].CountItem("MoonLordLegs"))).is_equal(1)
	if chests.has("Surface2"):
		assert_int(int(chests["Surface2"].CountItem("RedPotion"))).override_failure_message(
			"Drunk Surface2 chest must contain one RedPotion (ItemID 678)").is_equal(1)

	# Repaint one dungeon cell to verify the seeded flag prevents worldgen repaint on reload.
	var repaint_cell: Vector3i = sample_by_style["BlueDungeonBrick"]
	var untouched_cell: Vector3i = sample_by_style["GreenDungeonBrick"]
	player.SetBlockPaintColorForTest(repaint_cell, 5, 0)
	assert_int(int(player.BlockPaintColorForTest(repaint_cell))).is_equal(5)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("DrunkDungeonPaintSeeded")).override_failure_message(
		"Saved state must persist DrunkDungeonPaintSeeded").is_true()
	assert_bool(state_text.contains("\"PaintBlocks\"")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	assert_bool(bool(world2.DrunkWorldActiveForTest)).is_true()
	assert_int(int(player2.BlockPaintColorForTest(repaint_cell))).override_failure_message(
		"Reload must preserve player repaint instead of reseeding worldgen paint").is_equal(5)
	assert_int(int(player2.BlockPaintColorForTest(untouched_cell))).override_failure_message(
		"Reload must retain seeded worldgen paint on untouched dungeon bricks").is_equal(paint_color)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(brick_cells)
	var chests2 := _find_chests()
	if chests2.has("Surface1"):
		assert_int(int(chests2["Surface1"].CountItem("MoonLordLegs"))).is_equal(1)
	if chests2.has("Surface2"):
		assert_int(int(chests2["Surface2"].CountItem("RedPotion"))).is_equal(1)

	await Helper.dispose_world(self, world2)
