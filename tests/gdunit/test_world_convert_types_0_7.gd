extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0025 regression for vanilla 1.4.5.8 WorldGen.Convert types 0..7:
# - all 8 Solution modes (Green/Purple/Blue/DarkBlue/Red/Sand/Snow/Dirt)
# - exact TileID.Sets.Conversion tile mappings, kill lists, shape/echo preservation
# - wall conversion branches including natural WallCatalog targets
# - real Clentaminator consumption for DarkBlue/Sand/Snow/Dirt Solutions

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("WorldProgress")]

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _put(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, 0 if block_id == "Air" else int(world.GetBlockModel(block_id)))

func _convert_one(world: Node, tool, progress, center: Vector3i, mode: String, source_id: String) -> int:
	_put(world, tool, center, source_id)
	return int(progress.ConvertArea(center, 0, mode, 1))

func _expect_convert(world: Node, tool, progress, center: Vector3i, mode: String, source_id: String, expected: String) -> void:
	var converted := _convert_one(world, tool, progress, center, mode, source_id)
	assert_int(converted).override_failure_message(
		"%s %s should convert (expected %s)" % [mode, source_id, expected]).is_equal(1)
	assert_str(_id_at(world, tool, center)).override_failure_message(
		"%s %s -> %s" % [mode, source_id, expected]).is_equal(expected)

func _expect_kill(world: Node, tool, progress, center: Vector3i, mode: String, source_id: String) -> void:
	var converted := _convert_one(world, tool, progress, center, mode, source_id)
	assert_int(converted).override_failure_message("%s must kill %s" % [mode, source_id]).is_equal(1)
	assert_str(_id_at(world, tool, center)).override_failure_message(
		"%s left %s alive" % [mode, source_id]).is_equal("Air")

func _expect_noop(world: Node, tool, progress, center: Vector3i, mode: String, source_id: String) -> void:
	var converted := _convert_one(world, tool, progress, center, mode, source_id)
	assert_int(converted).override_failure_message(
		"%s must leave %s unchanged" % [mode, source_id]).is_equal(0)
	assert_str(_id_at(world, tool, center)).override_failure_message(
		"%s changed %s unexpectedly" % [mode, source_id]).is_equal(source_id)

func test_convert_tile_types_0_to_7_and_shape_preservation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var center := base + Vector3i(-12, 16, 8)
	for x in range(center.x - 2, center.x + 3):
		for y in range(center.y - 1, center.y + 2):
			for z in range(center.z - 2, center.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# Type 0 Purify (Green Solution).
	_expect_convert(world, tool, progress, center, "GreenSolution", "CorruptGrass", "Grass")
	_expect_convert(world, tool, progress, center, "Purify", "CrimsonGrass", "Grass")
	_expect_convert(world, tool, progress, center, "Green", "HallowedGrass", "Grass")
	_expect_convert(world, tool, progress, center, "GreenSolution", "Ebonstone", "Stone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "Crimstone", "Stone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "Pearlstone", "Stone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "PurpleIceBlock", "Ice")
	_expect_convert(world, tool, progress, center, "GreenSolution", "PinkIceBlock", "Ice")
	_expect_convert(world, tool, progress, center, "GreenSolution", "RedIceBlock", "Ice")
	_expect_convert(world, tool, progress, center, "GreenSolution", "EbonsandBlock", "Sand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "Pearlsand", "Sand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CrimsandBlock", "Sand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CorruptHardenedSand", "HardenedSand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CrimsonHardenedSand", "HardenedSand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "HallowHardenedSand", "HardenedSand")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CorruptSandstone", "Sandstone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CrimsonSandstone", "Sandstone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "HallowSandstone", "Sandstone")
	_expect_convert(world, tool, progress, center, "GreenSolution", "MushroomGrass", "JungleGrass")
	_expect_convert(world, tool, progress, center, "GreenSolution", "GolfGrassHallowed", "GolfGrass")
	_expect_noop(world, tool, progress, center, "GreenSolution", "GolfGrass")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CorruptJungleGrass", "JungleGrass")
	_expect_convert(world, tool, progress, center, "GreenSolution", "CrimsonJungleGrass", "JungleGrass")
	_expect_kill(world, tool, progress, center, "GreenSolution", "CorruptThorns")
	_expect_kill(world, tool, progress, center, "GreenSolution", "CrimsonThorns")
	# Vanilla Convert case 0 leaves JungleThorns (69) and PlanteraThorns (655) unchanged.
	_expect_noop(world, tool, progress, center, "GreenSolution", "JungleThorns")
	_expect_noop(world, tool, progress, center, "GreenSolution", "PlanteraThorns")
	# Vanilla Convert type 0 does not include FleshBlock (TileID 195) in Stone conversion.
	_put(world, tool, center, "FleshBlock")
	assert_int(int(progress.ConvertArea(center, 0, "GreenSolution", 1))).is_equal(0)
	assert_str(_id_at(world, tool, center)).is_equal("FleshBlock")

	# Type 1 Corruption (Purple Solution).
	_expect_convert(world, tool, progress, center, "PurpleSolution", "GreenMoss", "Ebonstone")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "Pearlstone", "Ebonstone")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "HallowedGrass", "CorruptGrass")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "PinkIceBlock", "PurpleIceBlock")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "Pearlsand", "EbonsandBlock")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "HallowHardenedSand", "CorruptHardenedSand")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "HallowSandstone", "CorruptSandstone")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "CrimsonThorns", "CorruptThorns")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "GolfGrass", "CorruptGrass")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "GolfGrassHallowed", "CorruptGrass")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "JungleGrass", "CorruptJungleGrass")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "CrimsonJungleGrass", "CorruptJungleGrass")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "JungleThorns", "CorruptThorns")
	_expect_convert(world, tool, progress, center, "PurpleSolution", "PlanteraThorns", "CorruptThorns")

	# Type 2 Hallow (Blue Solution).
	_expect_convert(world, tool, progress, center, "BlueSolution", "GreenMoss", "Pearlstone")
	_expect_convert(world, tool, progress, center, "BlueSolution", "Crimstone", "Pearlstone")
	_expect_convert(world, tool, progress, center, "BlueSolution", "CorruptGrass", "HallowedGrass")
	_expect_convert(world, tool, progress, center, "BlueSolution", "RedIceBlock", "PinkIceBlock")
	_expect_convert(world, tool, progress, center, "BlueSolution", "EbonsandBlock", "Pearlsand")
	_expect_convert(world, tool, progress, center, "BlueSolution", "CrimsonHardenedSand", "HallowHardenedSand")
	_expect_convert(world, tool, progress, center, "BlueSolution", "CrimsonSandstone", "HallowSandstone")
	_expect_convert(world, tool, progress, center, "BlueSolution", "GolfGrass", "GolfGrassHallowed")
	_expect_noop(world, tool, progress, center, "BlueSolution", "GolfGrassHallowed")
	_expect_noop(world, tool, progress, center, "BlueSolution", "CorruptJungleGrass")
	_expect_noop(world, tool, progress, center, "BlueSolution", "CrimsonJungleGrass")
	_expect_kill(world, tool, progress, center, "BlueSolution", "CorruptThorns")
	_expect_kill(world, tool, progress, center, "BlueSolution", "JungleThorns")
	_expect_kill(world, tool, progress, center, "BlueSolution", "PlanteraThorns")
	# Convert case 2: Mud next to HallowedGrass becomes Dirt.
	_put(world, tool, center, "Mud")
	_put(world, tool, center + Vector3i(1, 0, 0), "HallowedGrass")
	assert_int(int(progress.ConvertArea(center, 0, "BlueSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("Dirt")
	_put(world, tool, center + Vector3i(1, 0, 0), "Air")

	# Type 3 Mushroom (DarkBlue Solution).
	_expect_convert(world, tool, progress, center, "DarkBlueSolution", "JungleGrass", "MushroomGrass")
	_expect_noop(world, tool, progress, center, "DarkBlueSolution", "CorruptJungleGrass")
	_expect_noop(world, tool, progress, center, "DarkBlueSolution", "CrimsonJungleGrass")
	_expect_kill(world, tool, progress, center, "DarkBlueSolution", "CorruptThorns")
	_expect_kill(world, tool, progress, center, "DarkBlueSolution", "CrimsonThorns")
	_expect_kill(world, tool, progress, center, "DarkBlueSolution", "JungleThorns")
	_expect_kill(world, tool, progress, center, "DarkBlueSolution", "PlanteraThorns")

	# Type 4 Crimson (Red Solution).
	_expect_convert(world, tool, progress, center, "RedSolution", "BrownMoss", "Crimstone")
	_expect_convert(world, tool, progress, center, "RedSolution", "Pearlstone", "Crimstone")
	_expect_convert(world, tool, progress, center, "RedSolution", "HallowedGrass", "CrimsonGrass")
	_expect_convert(world, tool, progress, center, "RedSolution", "PurpleIceBlock", "RedIceBlock")
	_expect_convert(world, tool, progress, center, "RedSolution", "Pearlsand", "CrimsandBlock")
	_expect_convert(world, tool, progress, center, "RedSolution", "HallowHardenedSand", "CrimsonHardenedSand")
	_expect_convert(world, tool, progress, center, "RedSolution", "HallowSandstone", "CrimsonSandstone")
	_expect_convert(world, tool, progress, center, "RedSolution", "CorruptThorns", "CrimsonThorns")
	_expect_convert(world, tool, progress, center, "RedSolution", "GolfGrass", "CrimsonGrass")
	_expect_convert(world, tool, progress, center, "RedSolution", "GolfGrassHallowed", "CrimsonGrass")
	_expect_convert(world, tool, progress, center, "RedSolution", "JungleGrass", "CrimsonJungleGrass")
	_expect_convert(world, tool, progress, center, "RedSolution", "CorruptJungleGrass", "CrimsonJungleGrass")
	_expect_convert(world, tool, progress, center, "RedSolution", "JungleThorns", "CrimsonThorns")
	_expect_convert(world, tool, progress, center, "RedSolution", "PlanteraThorns", "CrimsonThorns")

	# Type 5 Sand Solution: Grass/Sand/Snow/Dirt -> Sand, or HardenedSand if below is open.
	_put(world, tool, center + Vector3i(0, -1, 0), "Stone")
	_expect_convert(world, tool, progress, center, "SandSolution", "Grass", "Sand")
	_expect_convert(world, tool, progress, center, "SandSolution", "GolfGrass", "Sand")
	_expect_convert(world, tool, progress, center, "SandSolution", "Dirt", "Sand")
	_expect_convert(world, tool, progress, center, "SandSolution", "Snow", "Sand")
	_put(world, tool, center, "HardenedSand")
	assert_int(int(progress.ConvertArea(center, 0, "SandSolution", 1))).is_equal(0)
	_expect_noop(world, tool, progress, center, "SandSolution", "CorruptJungleGrass")
	_expect_convert(world, tool, progress, center, "SandSolution", "GreenMoss", "Sandstone")
	_expect_convert(world, tool, progress, center, "SandSolution", "Stone", "Sandstone")
	_expect_convert(world, tool, progress, center, "SandSolution", "Ice", "Sandstone")
	_expect_kill(world, tool, progress, center, "SandSolution", "CrimsonThorns")
	_expect_kill(world, tool, progress, center, "SandSolution", "PlanteraThorns")
	_expect_noop(world, tool, progress, center, "SandSolution", "JungleThorns")
	# Open below converts original surface blocks to HardenedSand (397).
	_put(world, tool, center + Vector3i(0, -1, 0), "Air")
	_expect_convert(world, tool, progress, center, "SandSolution", "Dirt", "HardenedSand")
	_put(world, tool, center, "Stone")
	_put(world, tool, center + Vector3i(0, -1, 0), "Stone")

	# Type 6 Snow Solution.
	_expect_convert(world, tool, progress, center, "SnowSolution", "Grass", "Snow")
	_expect_convert(world, tool, progress, center, "SnowSolution", "GolfGrassHallowed", "Snow")
	_expect_convert(world, tool, progress, center, "SnowSolution", "Sand", "Snow")
	_expect_convert(world, tool, progress, center, "SnowSolution", "HardenedSand", "Snow")
	_expect_convert(world, tool, progress, center, "SnowSolution", "Dirt", "Snow")
	_expect_convert(world, tool, progress, center, "SnowSolution", "GreenMoss", "Ice")
	_expect_convert(world, tool, progress, center, "SnowSolution", "Stone", "Ice")
	_expect_convert(world, tool, progress, center, "SnowSolution", "Sandstone", "Ice")
	_expect_kill(world, tool, progress, center, "SnowSolution", "CorruptThorns")
	_expect_kill(world, tool, progress, center, "SnowSolution", "PlanteraThorns")
	_expect_noop(world, tool, progress, center, "SnowSolution", "JungleThorns")

	# Type 7 Dirt Solution.
	_expect_convert(world, tool, progress, center, "DirtSolution", "Ice", "Stone")
	_expect_convert(world, tool, progress, center, "DirtSolution", "Sandstone", "Stone")
	_expect_convert(world, tool, progress, center, "DirtSolution", "CorruptGrass", "Grass")
	_expect_convert(world, tool, progress, center, "DirtSolution", "GolfGrassHallowed", "GolfGrass")
	_expect_noop(world, tool, progress, center, "DirtSolution", "GolfGrass")
	_expect_noop(world, tool, progress, center, "DirtSolution", "CorruptJungleGrass")
	# Buried Sand -> Dirt; exposed Sand -> Grass.
	for offset in [Vector3i.UP, Vector3i.DOWN, Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
		_put(world, tool, center + offset, "Stone")
	_put(world, tool, center, "Sand")
	assert_int(int(progress.ConvertArea(center, 0, "DirtSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("Dirt")
	_put(world, tool, center + Vector3i.UP, "Air")
	_put(world, tool, center, "Sand")
	assert_int(int(progress.ConvertArea(center, 0, "DirtSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("Grass")
	for offset in [Vector3i.UP, Vector3i.DOWN, Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
		_put(world, tool, center + offset, "Air")
	_expect_kill(world, tool, progress, center, "DirtSolution", "CrimsonThorns")
	_expect_kill(world, tool, progress, center, "DirtSolution", "PlanteraThorns")
	_expect_noop(world, tool, progress, center, "DirtSolution", "JungleThorns")

	# Shape preserved: a sloped Stone converts to a sloped Ebonstone model.
	var sloped_stone := int(world.GetBlockModel("Stone", 2))
	var sloped_ebon := int(world.GetBlockModel("Ebonstone", 2))
	tool.set_voxel(center, sloped_stone)
	assert_int(int(progress.ConvertArea(center, 0, "PurpleSolution", 1))).is_equal(1)
	assert_int(int(tool.get_voxel(center))).is_equal(sloped_ebon)

	# Invalid mode is a no-op.
	_put(world, tool, center, "Stone")
	assert_int(int(progress.ConvertArea(center, 0, "NotASolution", 1))).is_equal(0)
	assert_str(_id_at(world, tool, center)).is_equal("Stone")

	await Helper.dispose_world(self, world)

func test_convert_walls_types_0_to_7_and_player_solutions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-14, 15, 6)
	for x in range(origin.x - 2, origin.x + 12):
		for y in range(origin.y - 1, origin.y + 3):
			for z in range(origin.z - 2, origin.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var normal := Vector3i.BACK
	var wall_cell := origin

	var place_wall := func(cell: Vector3i, wall_id: String) -> void:
		if world.Walls.HasWall(cell, normal):
			return
		assert_bool(world.Walls.PlaceWall(cell, normal, wall_id)).override_failure_message(
			"Failed to place wall " + wall_id).is_true()

	# Purify walls: infected grass walls near surface become GrassUnsafe(63) or FlowerUnsafe(65).
	place_wall.call(wall_cell, "CorruptGrassWallUnsafe")
	_put(world, tool, wall_cell, "Stone")
	var walls_before := int(progress.AreaConvertedWalls)
	progress.ConvertArea(wall_cell, 0, "GreenSolution", 1)
	assert_int(int(progress.AreaConvertedWalls)).is_equal(walls_before + 1)
	var purified_wall := str(world.Walls.GetWallId(wall_cell, normal))
	assert_bool(purified_wall in ["GrassWallUnsafe", "FlowerUnsafe"]).override_failure_message(
		"Green Solution purified grass wall to " + purified_wall).is_true()

	# Corruption / Hallow / Crimson StoneWall conversions and natural target catalog IDs.
	var c1 := origin + Vector3i(2, 0, 0)
	place_wall.call(c1, "StoneWall")
	progress.ConvertArea(c1, 0, "PurpleSolution", 1)
	assert_str(str(world.Walls.GetWallId(c1, normal))).is_equal("EbonstoneWallUnsafe")

	var c2 := origin + Vector3i(4, 0, 0)
	place_wall.call(c2, "StoneWall")
	progress.ConvertArea(c2, 0, "BlueSolution", 1)
	assert_str(str(world.Walls.GetWallId(c2, normal))).is_equal("PearlstoneWallUnsafe")

	var c3 := origin + Vector3i(6, 0, 0)
	place_wall.call(c3, "StoneWall")
	progress.ConvertArea(c3, 0, "RedSolution", 1)
	assert_str(str(world.Walls.GetWallId(c3, normal))).is_equal("CrimstoneWallUnsafe")

	# DarkBlue Mushroom conversion: MudWallUnsafe(15) -> MushroomWallUnsafe(80).
	var c4 := origin + Vector3i(8, 0, 0)
	place_wall.call(c4, "MudWallUnsafe")
	progress.ConvertArea(c4, 0, "DarkBlueSolution", 1)
	assert_str(str(world.Walls.GetWallId(c4, normal))).is_equal("MushroomWallUnsafe")

	# Sand/Snow/Dirt wall solution sets.
	var c5 := origin + Vector3i(0, 2, 0)
	place_wall.call(c5, "StoneWall")
	progress.ConvertArea(c5, 0, "SandSolution", 1)
	assert_str(str(world.Walls.GetWallId(c5, normal))).is_equal("SandstoneWallUnsafe")
	var c6 := origin + Vector3i(2, 2, 0)
	place_wall.call(c6, "DirtWallUnsafe")
	progress.ConvertArea(c6, 0, "SandSolution", 1)
	assert_str(str(world.Walls.GetWallId(c6, normal))).is_equal("HardenedSandWallUnsafe")
	var c7 := origin + Vector3i(4, 2, 0)
	place_wall.call(c7, "StoneWall")
	progress.ConvertArea(c7, 0, "SnowSolution", 1)
	assert_str(str(world.Walls.GetWallId(c7, normal))).is_equal("IceWallUnsafe")
	var c8 := origin + Vector3i(6, 2, 0)
	place_wall.call(c8, "DirtWallUnsafe")
	progress.ConvertArea(c8, 0, "SnowSolution", 1)
	assert_str(str(world.Walls.GetWallId(c8, normal))).is_equal("SnowWallUnsafe")
	var c9 := origin + Vector3i(8, 2, 0)
	place_wall.call(c9, "StoneWall")
	progress.ConvertArea(c9, 0, "DirtSolution", 1)
	assert_str(str(world.Walls.GetWallId(c9, normal))).is_equal("StoneUnsafe")

	# Walls not touched outside radius keep their type.
	var c10 := origin + Vector3i(10, 0, 0)
	place_wall.call(c10, "StoneWall")
	progress.ConvertArea(c10 + Vector3i(3, 0, 0), 1, "PurpleSolution", 1)
	assert_str(str(world.Walls.GetWallId(c10, normal))).is_equal("StoneWall")

	# Player Clentaminator finds and consumes the new Solution ammo types.
	var cam: Camera3D = await _stage_sky(player)
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	var sky_center := base + Vector3i(-18, 34, -4)
	for x in range(sky_center.x - 2, sky_center.x + 3):
		for y in range(sky_center.y - 2, sky_center.y + 3):
			for z in range(sky_center.z - 2, sky_center.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var center_world: Vector3 = world.Terrain.to_global(Vector3(sky_center) + Vector3(0.5, 0.5, 0.5))
	_put(world, tool, sky_center, "JungleGrass")
	player.ClearMainInventory()
	player.GiveItem("Clentaminator", 1)
	player.GiveItem("DarkBlueSolution", 2)
	assert_bool(player.SelectItemById("Clentaminator")).is_true()
	await _aim_camera(player, cam, center_world + Vector3(0.0, 0.0, 2.4), center_world, Vector3.UP)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(world.GetVoxelBlockId(sky_center)).override_failure_message(
		"Clentaminator DarkBlueSolution must convert JungleGrass to MushroomGrass").is_equal("MushroomGrass")
	assert_int(int(player.CountInventoryItem("DarkBlueSolution"))).is_equal(1)

	_put(world, tool, sky_center, "Ice")
	player.ClearMainInventory()
	player.GiveItem("Clentaminator2", 1)
	player.GiveItem("DirtSolution", 1)
	assert_bool(player.SelectItemById("Clentaminator2")).is_true()
	await _aim_camera(player, cam, center_world + Vector3(0.0, 0.0, 2.4), center_world, Vector3.UP)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(world.GetVoxelBlockId(sky_center)).override_failure_message(
		"DirtSolution must convert Ice to Stone").is_equal("Stone")
	assert_int(int(player.CountInventoryItem("DirtSolution"))).is_equal(0)

	await Helper.dispose_world(self, world)

func _stage_sky(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 26.0, -4.0)
	await get_tree().physics_frame
	await get_tree().process_frame
	return get_tree().root.get_camera_3d()

func _aim_camera(player: CharacterBody3D, cam: Camera3D, origin: Vector3, target: Vector3, up: Vector3) -> void:
	var offset: Vector3 = cam.global_position - player.global_position
	player.global_position = origin - offset
	await get_tree().process_frame
	if not cam.global_position.is_equal_approx(origin):
		player.global_position += origin - cam.global_position
		await get_tree().process_frame
	cam.look_at(target, up)
	await get_tree().process_frame
	await get_tree().physics_frame
