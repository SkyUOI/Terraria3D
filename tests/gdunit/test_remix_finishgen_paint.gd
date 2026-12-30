extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-FINISHREMIX-PAINT-AND-EVIL-SKY:
# Vanilla WorldGen.FinishRemixWorld (WorldGen.cs:21878):
# - converts Cloud/RainCloud (TileID 189/196) and Sunplate (202) sky tiles into
#   FleshBlock 195 (Crimson) or LesionBlock 474 (Corruption); Drunk+Remix splits by
#   GenVars.crimsonLeft world X half;
# - repaints all dungeon/cracked bricks and LihzahrdBrick (226) DeepPurple 22
#   (Corruption) or DeepRed 13 (Crimson), overriding earlier FinishDrunkGen /
#   FinishGetGoodWorld colors.
# Compressed 3D mapping: world x<0 is left, x>0 right, x=0 center; all temple bricks,
# including hidden interior bricks, are painted (not only air-exposed ones).

const BRICK_IDS := [
	"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
	"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
]

func _write_world_file(seed_value: int, evil: String, drunk: bool, get_good: bool, remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": drunk,
		"GetGoodWorld": get_good,
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, seed_value: int, evil: String,
		drunk: bool, get_good: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(seed_value, evil, drunk, get_good, remix)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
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

func _id(progress: Node, m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _count_ids(world: Node, progress: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := _gen(world, origin, size)
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id := _id(progress, int(buf.get_voxel(x, y, z, 0)))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _scan_dungeon(world: Node, progress: Node) -> Dictionary:
	var ds: Vector2i = progress.DungeonSite
	var dtop := int(world.DungeonTopY)
	var origin := Vector3i(ds.x - 16, dtop - 72, ds.y - 16)
	var size := Vector3i(33, 83, 33)
	var buf := _gen(world, origin, size)
	var cells: Array[Vector3i] = []
	var sample_by_style := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := _id(progress, m)
				if id not in BRICK_IDS:
					continue
				var cell := origin + Vector3i(x, y, z)
				cells.append(cell)
				if not sample_by_style.has(id):
					sample_by_style[id] = cell
	return {"cells": cells, "sample_by_style": sample_by_style}

func _scan_temple(world: Node, progress: Node) -> Dictionary:
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var size := Vector3i(31, 36, 31)
	var buf := _gen(world, origin, size)
	var exposed_cells: Array[Vector3i] = []
	var all_cells: Array[Vector3i] = []
	var hidden_sample := Vector3i.ZERO
	var hidden_found := false
	for z in range(1, size.z - 1):
		for x in range(1, size.x - 1):
			for y in range(1, size.y - 1):
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0 or _id(progress, m) != "LihzahrdBrick":
					continue
				var cell := origin + Vector3i(x, y, z)
				all_cells.append(cell)
				var exposed: bool = int(buf.get_voxel(x - 1, y, z, 0)) == 0 \
					or int(buf.get_voxel(x + 1, y, z, 0)) == 0 \
					or int(buf.get_voxel(x, y - 1, z, 0)) == 0 \
					or int(buf.get_voxel(x, y + 1, z, 0)) == 0 \
					or int(buf.get_voxel(x, y, z - 1, 0)) == 0 \
					or int(buf.get_voxel(x, y, z + 1, 0)) == 0
				if exposed:
					exposed_cells.append(cell)
				elif not hidden_found:
					hidden_found = true
					hidden_sample = cell
	return {"exposed_cells": exposed_cells, "all_cells": all_cells,
		"hidden_found": hidden_found, "hidden_sample": hidden_sample}

func _assert_all_painted(player: CharacterBody3D, cells: Array[Vector3i],
		color: int, label: String) -> void:
	var mismatches := 0
	var first_bad := Vector3i.ZERO
	for cell in cells:
		if int(player.BlockPaintColorForTest(cell)) != color:
			mismatches += 1
			if mismatches == 1:
				first_bad = cell
	assert_int(mismatches).override_failure_message(
		"%s: %d cells differ from color %d, first at %s" % [label, mismatches, color, str(first_bad)]
		).is_equal(0)

func _sky_island_origin(world: Node, progress: Node) -> Array:
	var s: Vector2i = progress.SkyIslandSite
	var top := int(world.SkyIslandTopY)
	return [Vector3i(s.x - 13, top - 9, s.y - 11), Vector3i(27, 17, 23)]

func _sky_lake_origin(world: Node, progress: Node) -> Array:
	var s: Vector2i = progress.SkyLakeSite
	var top := int(world.SkyLakeTopY)
	return [Vector3i(s.x - 13, top - 9, s.y - 11), Vector3i(27, 12, 23)]

func _assert_sky_evil_blocks(world: Node, progress: Node) -> void:
	var sky_site: Vector2i = progress.SkyIslandSite
	var island_id := str(world.RemixEvilCloudBlockIdForXForTest(sky_site.x))
	var island_other := "LesionBlock" if island_id == "FleshBlock" else "FleshBlock"
	var island_crimson := int(world.RemixFinishPaintColorForXForTest(sky_site.x)) == 13
	var island_grass := "CrimsonGrass" if island_crimson else "CorruptGrass"
	var island_stone := "Crimstone" if island_crimson else "Ebonstone"
	var island: Array = _sky_island_origin(world, progress)
	var ic := _count_ids(world, progress, island[0], island[1])
	assert_int(int(ic.get(island_id, 0))).override_failure_message(
		"Remix sky island must convert Cloud/Sunplate to %s" % island_id).is_greater(100)
	assert_int(int(ic.get(island_other, 0))).override_failure_message(
		"Remix sky island must not contain %s" % island_other).is_equal(0)
	assert_int(int(ic.get("Cloud", 0))).override_failure_message(
		"Remix sky island Cloud must be converted").is_equal(0)
	assert_int(int(ic.get("RainCloud", 0))).is_equal(0)
	assert_int(int(ic.get("SunplateBlock", 0))).override_failure_message(
		"Remix sky island SunplateBlock must be converted").is_equal(0)
	# FinishRemixWorld converts every active tile above Main.worldSurface: sky island
	# grass and interior stone also become world evil (Drunk+Remix splits by X half).
	assert_int(int(ic.get("Grass", 0))).override_failure_message(
		"Remix sky island must convert Grass to %s" % island_grass).is_equal(0)
	assert_int(int(ic.get(island_grass, 0))).override_failure_message(
		"Remix sky island must contain %s" % island_grass).is_greater(0)
	assert_int(int(ic.get("Stone", 0))).override_failure_message(
		"Remix sky island must convert Stone to %s" % island_stone).is_equal(0)
	assert_int(int(ic.get(island_stone, 0))).override_failure_message(
		"Remix sky island must contain %s" % island_stone).is_greater(0)

	var lake_site: Vector2i = progress.SkyLakeSite
	var lake_id := str(world.RemixEvilCloudBlockIdForXForTest(lake_site.x))
	var lake_crimson := int(world.RemixFinishPaintColorForXForTest(lake_site.x)) == 13
	var lake_grass := "CrimsonGrass" if lake_crimson else "CorruptGrass"
	var lake: Array = _sky_lake_origin(world, progress)
	var lc := _count_ids(world, progress, lake[0], lake[1])
	assert_int(int(lc.get(lake_id, 0))).override_failure_message(
		"Remix sky lake must convert Cloud to %s" % lake_id).is_greater(100)
	assert_int(int(lc.get("Cloud", 0))).is_equal(0)
	assert_int(int(lc.get("RainCloud", 0))).is_equal(0)
	assert_int(int(lc.get("Grass", 0))).override_failure_message(
		"Remix sky lake must convert Grass to %s" % lake_grass).is_equal(0)
	assert_int(int(lc.get(lake_grass, 0))).override_failure_message(
		"Remix sky lake must contain %s" % lake_grass).is_greater(0)

func test_remix_corruption_paint_evil_sky_and_persistence() -> void:
	var holder: Array = await _spawn_world(true, 2026, "Corruption", false, false, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(world.RemixDungeonPaintSeededForTest)).is_true()
	assert_bool(bool(world.RemixTemplePaintSeededForTest)).is_true()
	assert_int(int(world.RemixFinishPaintColorForXForTest(-5))).is_equal(22)
	assert_int(int(world.RemixFinishPaintColorForXForTest(5))).is_equal(22)
	assert_str(str(world.RemixEvilCloudBlockIdForXForTest(96))).is_equal("LesionBlock")

	var dungeon := _scan_dungeon(world, progress)
	var brick_cells: Array[Vector3i] = dungeon["cells"]
	var sample_by_style: Dictionary = dungeon["sample_by_style"]
	assert_int(brick_cells.size()).is_greater(1000)
	for style_id in BRICK_IDS:
		assert_bool(sample_by_style.has(style_id)).override_failure_message(
			"Missing Remix dungeon brick style " + str(style_id)).is_true()
	_assert_all_painted(player, brick_cells, 22, "Remix Corruption dungeon bricks")

	var temple := _scan_temple(world, progress)
	var exposed_temple: Array[Vector3i] = temple["exposed_cells"]
	var temple_cells: Array[Vector3i] = temple["all_cells"]
	assert_int(exposed_temple.size()).is_greater(200)
	assert_int(temple_cells.size()).is_greater(exposed_temple.size())
	assert_bool(bool(temple["hidden_found"])).is_true()
	_assert_all_painted(player, temple_cells, 22, "Remix Corruption all temple bricks")
	assert_int(int(player.BlockPaintColorForTest(temple["hidden_sample"]))).override_failure_message(
		"Interior hidden LihzahrdBrick cells must also be painted Remix color 22").is_equal(22)
	var full_overlays := brick_cells.size() + temple_cells.size()
	assert_int(int(player.PaintOverlayBlockCountForTest)).override_failure_message(
		"Overlay count must equal painted Remix dungeon + all temple bricks"
		).is_equal(full_overlays)

	_assert_sky_evil_blocks(world, progress)

	# Player repaints survive reload because Remix paint flags persist.
	var repaint_dungeon: Vector3i = sample_by_style["BlueDungeonBrick"]
	var untouched_dungeon: Vector3i = sample_by_style["GreenDungeonBrick"]
	var repaint_temple: Vector3i = exposed_temple[0]
	var untouched_temple: Vector3i = exposed_temple[1]
	player.SetBlockPaintColorForTest(repaint_dungeon, 5, 0)
	player.SetBlockPaintColorForTest(repaint_temple, 6, 0)
	assert_int(int(player.BlockPaintColorForTest(repaint_dungeon))).is_equal(5)
	assert_int(int(player.BlockPaintColorForTest(repaint_temple))).is_equal(6)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("RemixDungeonPaintSeeded")).override_failure_message(
		"Saved state must persist RemixDungeonPaintSeeded").is_true()
	assert_bool(state_text.contains("RemixTemplePaintSeeded")).override_failure_message(
		"Saved state must persist RemixTemplePaintSeeded").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false, 2026, "Corruption", false, false, true)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	assert_bool(bool(world2.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(world2.RemixDungeonPaintSeededForTest)).is_true()
	assert_bool(bool(world2.RemixTemplePaintSeededForTest)).is_true()
	assert_int(int(player2.BlockPaintColorForTest(repaint_dungeon))).override_failure_message(
		"Reload must preserve player dungeon repaint").is_equal(5)
	assert_int(int(player2.BlockPaintColorForTest(untouched_dungeon))).override_failure_message(
		"Reload must retain Remix color 22 on untouched dungeon bricks").is_equal(22)
	assert_int(int(player2.BlockPaintColorForTest(repaint_temple))).override_failure_message(
		"Reload must preserve player temple repaint").is_equal(6)
	assert_int(int(player2.BlockPaintColorForTest(untouched_temple))).override_failure_message(
		"Reload must retain Remix color 22 on untouched temple bricks").is_equal(22)
	assert_int(int(player2.PaintOverlayBlockCountForTest)).is_equal(full_overlays)
	await Helper.dispose_world(self, world2)

func test_remix_crimson_paint_and_flesh_clouds() -> void:
	var holder: Array = await _spawn_world(true, 2026, "Crimson", false, false, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_int(int(world.RemixFinishPaintColorForXForTest(-5))).is_equal(13)
	assert_int(int(world.RemixFinishPaintColorForXForTest(5))).is_equal(13)
	assert_str(str(world.RemixEvilCloudBlockIdForXForTest(96))).is_equal("FleshBlock")

	var dungeon := _scan_dungeon(world, progress)
	var brick_cells: Array[Vector3i] = dungeon["cells"]
	assert_int(brick_cells.size()).is_greater(1000)
	_assert_all_painted(player, brick_cells, 13, "Remix Crimson dungeon bricks")
	var temple := _scan_temple(world, progress)
	var exposed_temple: Array[Vector3i] = temple["exposed_cells"]
	var temple_cells: Array[Vector3i] = temple["all_cells"]
	assert_int(exposed_temple.size()).is_greater(200)
	assert_int(temple_cells.size()).is_greater(exposed_temple.size())
	_assert_all_painted(player, temple_cells, 13, "Remix Crimson all temple bricks")
	assert_int(int(player.PaintOverlayBlockCountForTest)).is_equal(
		brick_cells.size() + temple_cells.size())
	_assert_sky_evil_blocks(world, progress)
	await Helper.dispose_world(self, world)

func test_remix_drunk_split_and_getgood_override() -> void:
	# Drunk+Remix: x<0 and x>0 halves use opposite 13/22 paint and Flesh/Lesion clouds.
	var holder: Array = await _spawn_world(true, 2026, "Corruption", true, false, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.DrunkWorldActiveForTest)).is_true()
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var ds_site: Vector2i = progress.DungeonSite
	var tm_site: Vector2i = progress.TempleSite
	var sky_site: Vector2i = progress.SkyIslandSite
	var dungeon_color := int(world.RemixFinishPaintColorForXForTest(ds_site.x))
	var temple_color := int(world.RemixFinishPaintColorForXForTest(tm_site.x))
	assert_bool(dungeon_color != temple_color).override_failure_message(
		"Drunk+Remix split halves must differ (dungeon %d vs temple %d)" % [dungeon_color, temple_color]).is_true()
	assert_bool(dungeon_color == 13 or dungeon_color == 22).is_true()
	assert_int(int(world.RemixFinishPaintColorForXForTest(0))).override_failure_message(
		"Center column stays non-crimson color 22").is_equal(22)
	var sky_color := int(world.RemixFinishPaintColorForXForTest(sky_site.x))
	var expected_sky_id := str(world.RemixEvilCloudBlockIdForXForTest(sky_site.x))
	assert_str(expected_sky_id).is_equal("FleshBlock" if sky_color == 13 else "LesionBlock")

	var dungeon := _scan_dungeon(world, progress)
	var brick_cells: Array[Vector3i] = dungeon["cells"]
	assert_int(brick_cells.size()).is_greater(1000)
	_assert_all_painted(player, brick_cells, dungeon_color, "Drunk+Remix dungeon bricks")
	var temple := _scan_temple(world, progress)
	var exposed_temple: Array[Vector3i] = temple["exposed_cells"]
	var temple_cells: Array[Vector3i] = temple["all_cells"]
	assert_int(exposed_temple.size()).is_greater(200)
	_assert_all_painted(player, temple_cells, temple_color, "Drunk+Remix all temple bricks")
	assert_int(int(player.PaintOverlayBlockCountForTest)).is_equal(
		brick_cells.size() + temple_cells.size())
	_assert_sky_evil_blocks(world, progress)
	await Helper.dispose_world(self, world)

	# GetGood+Remix: FinishRemixWorld runs after FinishGetGoodWorld and overrides its
	# scanned dungeon color and temple color 17 with Remix corruption color 22.
	var gg_holder: Array = await _spawn_world(true, 2026, "Corruption", false, true, true)
	var gg_world: Node = gg_holder[0]
	var gg_player: CharacterBody3D = gg_holder[1]
	var gg_progress = gg_world.get_node("WorldProgress")
	assert_bool(bool(gg_world.GetGoodWorldActiveForTest)).is_true()
	assert_bool(bool(gg_world.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(gg_world.RemixDungeonPaintSeededForTest)).is_true()
	assert_bool(bool(gg_world.RemixTemplePaintSeededForTest)).is_true()
	var gg_dungeon := _scan_dungeon(gg_world, gg_progress)
	var gg_bricks: Array[Vector3i] = gg_dungeon["cells"]
	assert_int(gg_bricks.size()).is_greater(1000)
	_assert_all_painted(gg_player, gg_bricks, 22, "GetGood+Remix dungeon bricks")
	var gg_temple := _scan_temple(gg_world, gg_progress)
	var gg_exposed: Array[Vector3i] = gg_temple["exposed_cells"]
	var gg_temple_cells: Array[Vector3i] = gg_temple["all_cells"]
	assert_int(gg_exposed.size()).is_greater(200)
	_assert_all_painted(gg_player, gg_temple_cells, 22, "GetGood+Remix all temple bricks")
	assert_int(int(gg_player.PaintOverlayBlockCountForTest)).is_equal(
		gg_bricks.size() + gg_temple_cells.size())
	_assert_sky_evil_blocks(gg_world, gg_progress)
	await Helper.dispose_world(self, gg_world)
