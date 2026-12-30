extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-DRUNK-FINISHGEN-CRACKED-BRICKS-AND-SNOW-TO-MUD:
# Vanilla WorldGen.FinishDrunkGen (WorldGen.cs:21784):
# - paints dungeon bricks AND TileID.Sets.CrackedBricks (481/482/483) with one color 13..24;
# - paints exposed LihzahrdBrick (TileID 226) with color 16;
# - converts SnowBlock (147) / IceBlock (161) within a 3x3 neighborhood of JungleGrass (60)
#   into Mud (59).
# Vanilla DungeonPitTrap places cracked dungeon bricks in floor strips; in this project each
# Blue/Pink/Green Dungeon vault has a 3-wide cracked-brick floor strip that is painted by
# FinishDrunkGen and FinishGetGoodWorld. Compressed 3D snow rule: Snow/Ice voxels within
# Chebyshev distance 1 of a natural surface JungleGrass column convert to Mud in Drunk worlds.

const CRACKED_IDS := ["CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick"]
const BRICK_IDS := [
	"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
	"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
]
const BORDER_SIZE := Vector3i(50, 40, 50)

const TEST_SEED := 1001

func _find_border_box(world: Node, progress: Node) -> Dictionary:
	var clock = world.DayCycleNode
	var dirs := [
		Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1),
		Vector2i(1, 1), Vector2i(-1, -1), Vector2i(1, -1), Vector2i(-1, 1),
	]
	var sectors: Array[Vector2i] = [progress.JungleSectorSite, progress.SnowSectorSite]
	for center in sectors:
		for z in range(center.y - 110, center.y + 111):
			for x in range(center.x - 110, center.x + 111):
				if abs(x) >= 143 and abs(z) <= 170:
					continue
				if str(clock.GetSurfaceBiome(Vector2i(x, z))) != "Jungle":
					continue
				for d in dirs:
					var nx: int = x + d.x
					var nz: int = z + d.y
					if abs(nx) >= 143 and abs(nz) <= 170:
						continue
					if str(clock.GetSurfaceBiome(Vector2i(nx, nz))) == "Snow":
						var jy: int = int(progress.GetSurfaceHeightAt(x, z))
						var sy: int = int(progress.GetSurfaceHeightAt(nx, nz))
						if abs(jy - sy) <= 1:
							var origin := Vector3i(nx - 25, sy - 20, nz - 25)
							return {
								"origin": origin,
								"jungle": Vector3i(x, jy, z),
								"snow": Vector3i(nx, sy, nz),
							}
	return {}

func _write_world_file(seed_value: int, drunk: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": "Infinite",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": drunk,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(clear_state: bool, seed_value: int = 2026, drunk: bool = false) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(seed_value, drunk)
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


func _block_id(progress: Node, buf: VoxelBuffer, x: int, y: int, z: int) -> String:
	var m := int(buf.get_voxel(x, y, z, 0))
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))


func test_cracked_bricks_are_placeable_and_normal_world_border_baseline() -> void:
	var holder: Array = await _spawn_world(true, TEST_SEED, false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.DrunkWorldActiveForTest)).is_false()

	# All three cracked bricks are real placeable voxel blocks with hammer shapes.
	for id in CRACKED_IDS:
		assert_int(int(world.GetBlockModel(str(id)))).override_failure_message(
			"Missing cube model for " + str(id)).is_greater(0)
		assert_int(int(world.GetBlockModel(str(id), 1))).override_failure_message(
			"Missing half shape for " + str(id)).is_greater(0)
		assert_int(int(world.GetBlockModel(str(id), 4))).override_failure_message(
			"Missing slope shape for " + str(id)).is_greater(0)
		assert_str(str(world.GetBlockDropItemId(str(id)))).override_failure_message(
			"Wrong drop for " + str(id)).is_equal(str(id))

	var terrain: Node = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(0, 2, 4)
	var area := AABB(Vector3(origin) - Vector3.ONE, Vector3(8, 3, 3))
	var editable := false
	for _i in range(240):
		if tool.is_area_editable(area):
			editable = true
			break
		await get_tree().physics_frame
	assert_bool(editable).override_failure_message("Spawn area never became editable").is_true()
	# Clear the air row and place all three cracked brick types through Player placement.
	for x in range(-1, 6):
		for y in range(-1, 2):
			for z in range(-1, 2):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)
	var idx := 0
	for id in CRACKED_IDS:
		var cell := origin + Vector3i(idx, 0, 0)
		player.ClearMainInventory()
		player.GiveItem(str(id), 1)
		assert_int(int(player.CountInventoryItem(str(id)))).is_equal(1)
		assert_bool(player.SelectItemById(str(id))).override_failure_message(
			"Could not select " + str(id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place " + str(id)).is_true()
		assert_str(str(progress.GetBlockIdForModel(world.GetVoxelModel(cell)))).override_failure_message(
			"Placed block mismatch for " + str(id)).is_equal(str(id))
		assert_int(int(player.CountInventoryItem(str(id)))).is_equal(0)
		idx += 1

	# Non-Drunk seed 2026 baseline: natural JungleGrass/Snow border keeps Snow.
	var border := _find_border_box(world, progress)
	assert_bool(border.size() > 0).override_failure_message(
		"Expected a natural Jungle/Snow border on seed 2026").is_true()
	if border.size() > 0:
		var border_origin: Vector3i = border["origin"]
		var normal_buf := _gen(world, border_origin, BORDER_SIZE)
		var sample_local: Vector3i = border["snow"] - border_origin
		var jungle_local: Vector3i = border["jungle"] - border_origin
		assert_str(_block_id(progress, normal_buf, sample_local.x, sample_local.y, sample_local.z)).override_failure_message(
			"Normal world border sample must stay Snow").is_equal("Snow")
		assert_str(_block_id(progress, normal_buf, jungle_local.x, jungle_local.y, jungle_local.z)).override_failure_message(
			"Normal world border sample must be JungleGrass").is_equal("JungleGrass")
	await Helper.dispose_world(self, world)


func test_drunk_snow_near_jungle_grass_to_mud_and_cracked_brick_paint_coverage() -> void:
	# Baseline normal world buffer for exact adjacency comparison.
	var normal_holder: Array = await _spawn_world(true, TEST_SEED, false)
	var normal_world: Node = normal_holder[0]
	var normal_progress = normal_world.get_node("WorldProgress")
	var border := _find_border_box(normal_world, normal_progress)
	assert_bool(border.size() > 0).override_failure_message(
		"Expected a natural Jungle/Snow border on Drunk seed %d" % TEST_SEED).is_true()
	var border_origin: Vector3i = border["origin"]
	var sample_snow: Vector3i = border["snow"]
	var normal_buf := _gen(normal_world, border_origin, BORDER_SIZE)
	await Helper.dispose_world(self, normal_world)

	var holder: Array = await _spawn_world(true, TEST_SEED, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.DrunkWorldActiveForTest)).override_failure_message(
		"Written DrunkWorld seed 2026 must activate DrunkWorld").is_true()

	# Build expected conversion set from normal-world JungleGrass 3x3x3 neighborhoods.
	var expected_mud := {}
	for z in range(1, BORDER_SIZE.z - 1):
		for x in range(1, BORDER_SIZE.x - 1):
			for y in range(1, BORDER_SIZE.y - 1):
				if _block_id(progress, normal_buf, x, y, z) != "JungleGrass":
					continue
				for dz in range(-1, 2):
					for dx in range(-1, 2):
						for dy in range(-1, 2):
							var nx := x + dx
							var ny := y + dy
							var nz := z + dz
							if nx < 1 or ny < 1 or nz < 1 \
								or nx >= BORDER_SIZE.x - 1 or ny >= BORDER_SIZE.y - 1 or nz >= BORDER_SIZE.z - 1:
								continue
							var nid := _block_id(progress, normal_buf, nx, ny, nz)
							if nid == "Snow" or nid == "Ice":
								expected_mud[Vector3i(nx, ny, nz)] = true
	assert_int(expected_mud.size()).override_failure_message(
		"Seed 2026 normal border must contain Snow/Ice adjacent to JungleGrass").is_greater(0)
	var sample_local := sample_snow - border_origin
	assert_bool(expected_mud.has(sample_local)).override_failure_message(
		"Known seed 2026 border Snow cell must be in the expected conversion set").is_true()

	var drunk_buf := _gen(world, border_origin, BORDER_SIZE)
	var converted := 0
	var mismatches := 0
	for z in range(1, BORDER_SIZE.z - 1):
		for x in range(1, BORDER_SIZE.x - 1):
			for y in range(1, BORDER_SIZE.y - 1):
				var key := Vector3i(x, y, z)
				var nid := _block_id(progress, normal_buf, x, y, z)
				var did := _block_id(progress, drunk_buf, x, y, z)
				if expected_mud.has(key):
					if did == "Mud":
						converted += 1
					else:
						mismatches += 1
				elif nid == "Snow" or nid == "Ice":
					if did != nid:
						mismatches += 1
	assert_int(converted).override_failure_message(
		"Drunk FinishDrunkGen must convert adjacent Snow/Ice to Mud").is_equal(expected_mud.size())
	assert_int(mismatches).override_failure_message(
		"Drunk snow-to-mud conversion must exactly match JungleGrass 3x3x3 adjacency").is_equal(0)
	assert_str(_block_id(progress, drunk_buf, sample_local.x, sample_local.y, sample_local.z)).override_failure_message(
		"Known border sample must become Mud").is_equal("Mud")

	# Dungeon vault cracked-brick pit-trap strips exist in all three styles.
	var dungeon_site: Vector2i = progress.DungeonSite
	var cx: int = dungeon_site.x
	var cz: int = dungeon_site.y
	var dtop := int(world.DungeonTopY)
	var d_origin := Vector3i(cx - 16, dtop - 72, cz - 16)
	var d_size := Vector3i(33, 83, 33)
	var d_buf := _gen(world, d_origin, d_size)
	var cracked_cells := {}
	var brick_cells := 0
	for z in d_size.z:
		for x in d_size.x:
			for y in d_size.y:
				var m := int(d_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in BRICK_IDS:
					brick_cells += 1
				if id in CRACKED_IDS:
					cracked_cells[d_origin + Vector3i(x, y, z)] = id
	assert_int(brick_cells).is_greater(1000)
	for cracked_id in CRACKED_IDS:
		var count := 0
		for cell in cracked_cells:
			if str(cracked_cells[cell]) == str(cracked_id):
				count += 1
		assert_int(count).override_failure_message(
			"Missing generated cracked vault floor strip for " + str(cracked_id)).is_greater(0)
	# Each style strip loses central cells to the connecting tunnel floor, so require
	# remaining visible cracked cells in all three vault wings.
	for cracked_id in CRACKED_IDS:
		var style_count := 0
		for cell in cracked_cells:
			if str(cracked_cells[cell]) == str(cracked_id):
				style_count += 1
		assert_int(style_count).override_failure_message(
			"Expected surviving cracked floor strip cells for " + str(cracked_id)).is_greater_equal(3)

	# FinishDrunkGen paints cracked bricks along with Blue/Green/Pink dungeon bricks.
	var paint_color := int(world.DrunkDungeonPaintColorForTest)
	assert_int(paint_color).is_between(13, 24)
	var final_style := str(world.DrunkDungeonPaintFinalStyleForTest)
	if final_style == "BlueDungeonBrick":
		assert_int(paint_color).is_between(19, 22)
	elif final_style == "GreenDungeonBrick":
		assert_int(paint_color).is_between(15, 18)
	elif final_style == "PinkDungeonBrick":
		assert_bool(paint_color in [13, 14, 23, 24]).is_true()
	else:
		assert_bool(false).override_failure_message("Unexpected Drunk final style " + final_style).is_true()
	for cell in cracked_cells:
		assert_int(int(player.BlockPaintColorForTest(cell))).override_failure_message(
			"Generated %s at %s must be FinishDrunkGen painted" % [str(cracked_cells[cell]), str(cell)]
			).is_equal(paint_color)

	# Vanilla FinishDrunkGen paints every LihzahrdBrick (including hidden interior bricks) color 16.
	var temple_color := int(world.DrunkTemplePaintColorForTest)
	assert_int(temple_color).is_equal(16)
	assert_bool(bool(world.DrunkTemplePaintSeededForTest)).is_true()
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(world, t_origin, t_size)
	var exposed_temple := 0
	var temple_bricks := 0
	var temple_sample := Vector3i.ZERO
	for z in range(1, t_size.z - 1):
		for x in range(1, t_size.x - 1):
			for y in range(1, t_size.y - 1):
				var tm := int(t_buf.get_voxel(x, y, z, 0))
				if tm == 0 or str(progress.GetBlockIdForModel(tm)) != "LihzahrdBrick":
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
	assert_int(exposed_temple).is_greater(200)
	assert_int(int(player.BlockPaintColorForTest(temple_sample))).override_failure_message(
		"Exposed LihzahrdBrick in Drunk world must be painted 16").is_equal(16)
	assert_int(temple_bricks).override_failure_message(
		"Temple must include hidden interior bricks").is_greater(exposed_temple)
	assert_int(int(player.PaintOverlayBlockCountForTest)).override_failure_message(
		"Paint overlay count must include cracked dungeon bricks and all temple bricks"
		).is_equal(brick_cells + temple_bricks)
	await Helper.dispose_world(self, world)
