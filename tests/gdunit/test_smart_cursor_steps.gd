extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	return [world, player, ui]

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

func _expect_step(player: CharacterBody3D, step_name: String, cell: Vector3i, label: String) -> void:
	player.SetSmartCursorWanted(true, false)
	var showing: bool = player.RefreshSmartCursorForTest(false)
	assert_bool(showing).override_failure_message(
		"%s: Smart Cursor should show (step=%s target=%s)" % [label, str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel)]).is_true()
	assert_str(str(player.SmartCursorStepName)).override_failure_message(
		"%s: expected step %s, got %s" % [label, step_name, str(player.SmartCursorStepName)]).is_equal(step_name)
	assert_bool(player.SmartCursorTargetVoxel == cell).override_failure_message(
		"%s: expected target %s, got %s" % [label, str(cell), str(player.SmartCursorTargetVoxel)]).is_true()

func _placed_furniture_at(item_id: String, origin: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == item_id and node.VoxelPos == origin:
			return node
	return null

func test_remaining_smart_cursor_steps() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	# Clear a large arena around the player so only the fixture under test qualifies.
	_clear_box(tool, base + Vector3i(2, 0, 0), 8, -8, 7)
	var spot := base + Vector3i(4, 1, 0)
	var stone: int = int(world.GetBlockModel("Stone"))
	var dirt: int = int(world.GetBlockModel("Dirt"))
	var grass: int = int(world.GetBlockModel("Grass"))
	var mud: int = int(world.GetBlockModel("Mud"))
	var ash: int = int(world.GetBlockModel("AshBlock"))

	# 1. Step_StaffOfRegrowth: visible exposed Dirt -> use converts Dirt to Grass.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot, dirt)
	_select(player, "StaffofRegrowth")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_StaffOfRegrowth", spot, "Staff of Regrowth")
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(spot))).override_failure_message(
		"Staff of Regrowth should turn exposed Dirt into Grass").is_equal("Grass")
	tool.set_voxel(spot, dirt)
	_select(player, "AcornAxe")
	player.RefreshSmartCursorForTest(false)
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_StaffOfRegrowth")

	# 2. Step_GrassSeeds: Dirt/Mud/Ash ground and consumes one seed.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot, dirt)
	_select(player, "GrassSeeds", 2)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_GrassSeeds", spot, "Grass Seeds")
	var grass_seed_version_before: int = int(world.MossSystem.BlockChangeVersion)
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(spot))).is_equal("Grass")
	assert_int(int(player.CountInventoryItem("GrassSeeds"))).is_equal(1)
	assert_int(int(world.MossSystem.BlockChangeVersion)).override_failure_message(
		"Grass seed conversion should notify MossSystem block changes").is_greater(
		grass_seed_version_before)
	tool.set_voxel(spot, mud)
	_select(player, "JungleGrassSeeds")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_GrassSeeds", spot, "Jungle Grass Seeds on Mud")
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(spot))).is_equal("JungleGrass")
	tool.set_voxel(spot, ash)
	_select(player, "AshGrassSeeds")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_GrassSeeds", spot, "Ash Grass Seeds on Ash")
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(spot))).is_equal("AshGrass")

	# 3. Step_Moss: exposed Stone / MudstoneBlock target.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot, stone)
	_select(player, "GreenMoss")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_Moss", spot, "Moss")

	# 4. Step_Acorns: sapling cell above valid grass with vertical clearance.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot + Vector3i.DOWN, grass)
	_select(player, "Acorn")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_Acorns", spot, "Acorns")

	# 5. Step_GemCorns: GemCorn requires stone/moss ground (vanilla GemTreeGroundTest).
	tool.set_voxel(spot + Vector3i.DOWN, stone)
	_select(player, "GemTreeTopazSeed")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_GemCorns", spot, "GemCorns")

	# 6. Step_AlchemySeeds: herb seed above matching soil (Daybloom on Grass).
	tool.set_voxel(spot + Vector3i.DOWN, grass)
	_select(player, "DaybloomSeeds")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_AlchemySeeds", spot, "Alchemy Seeds")

	# 7. Step_ClayPots: empty cell above solid floor; use places a 3D ClayPot.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot + Vector3i.DOWN, stone)
	_select(player, "ClayPot")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_ClayPots", spot, "Clay Pots")
	player.UseSelectedItem()
	var placed_pot = _placed_furniture_at("ClayPot", spot)
	assert_object(placed_pot).override_failure_message(
		"Smart Cursor should place ClayPot at the highlighted cell").is_not_null()
	if placed_pot != null:
		placed_pot.queue_free()
	await get_tree().process_frame

	# 8. Step_PlanterBox: empty cell next to an existing placed planter box.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var box_cell := spot
	var next_box := spot + Vector3i.RIGHT
	tool.set_voxel(box_cell + Vector3i.DOWN, stone)
	tool.set_voxel(next_box + Vector3i.DOWN, stone)
	_select(player, "DayBloomPlanterBox", 2)
	assert_bool(player.PlaceSelectedBlockAt(box_cell)).override_failure_message(
		"Seed planter box placement failed").is_true()
	_aim_local(player, terrain, Vector3(next_box) + Vector3(0.5, 1.4, 2.2), Vector3(next_box) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_PlanterBox", next_box, "Planter Box")
	player.UseSelectedItem()
	var placed_box = _placed_furniture_at("DayBloomPlanterBox", next_box)
	assert_object(placed_box).override_failure_message(
		"Smart Cursor should place the adjacent Planter Box").is_not_null()
	var seed_box = _placed_furniture_at("DayBloomPlanterBox", box_cell)
	if seed_box != null:
		seed_box.queue_free()
	if placed_box != null:
		placed_box.queue_free()
	await get_tree().process_frame

	# 9. Step_PumpkinSeeds: 2-wide grass patch with 2x2 clear planting space.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot + Vector3i.DOWN, grass)
	tool.set_voxel(spot + Vector3i.RIGHT + Vector3i.DOWN, grass)
	_select(player, "PumpkinSeed")
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_PumpkinSeeds", spot, "Pumpkin Seeds")

	# 10. Step_MinecartTracks: adjacent track candidate; use places connected track voxel.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var track_cell := spot
	tool.set_voxel(track_cell, world.GetBlockModel("MinecartTrack"))
	var new_track := track_cell + Vector3i.RIGHT
	_select(player, "MinecartTrack", 2)
	_aim_local(player, terrain, Vector3(new_track) + Vector3(0.5, 1.4, 2.2), Vector3(new_track) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_MinecartTracks", new_track, "Minecart Tracks")
	player.UseSelectedItem()
	assert_str(str(world.GetVoxelBlockId(new_track))).override_failure_message(
		"Smart Cursor should place MinecartTrack at the snapped neighbor").is_equal("MinecartTrack")

	# 11. Step_Actuators + Step_ActuationRod: wire cell -> actuator -> toggle.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var actuator_cell := spot
	tool.set_voxel(actuator_cell, stone)
	assert_bool(world.Wiring.PlaceWireColor(actuator_cell, 0)).is_true()
	_select(player, "Actuator")
	_aim_local(player, terrain, Vector3(actuator_cell) + Vector3(0.5, 1.4, 2.2), Vector3(actuator_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_Actuators", actuator_cell, "Actuators")
	player.UseSelectedItem()
	assert_bool(world.Wiring.HasDeviceAt(actuator_cell, "Actuator")).override_failure_message(
		"Smart Cursor should place an Actuator on the highlighted wired block").is_true()
	_select(player, "ActuationRod")
	_aim_local(player, terrain, Vector3(actuator_cell) + Vector3(0.5, 1.4, 2.2), Vector3(actuator_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_ActuationRod", actuator_cell, "Actuation Rod")
	player.UseSelectedItem()
	assert_int(int(world.GetVoxelModel(actuator_cell))).override_failure_message(
		"Actuation Rod should toggle the actuated block inactive").is_equal(0)
	# The test clears/overwrites voxels directly instead of using Player.RemoveTerrainCell,
	# so clear the inactive wiring record as production does when the cell is replaced.
	assert_bool(world.Wiring.ClearInactiveBlock(actuator_cell)).is_true()

	# 12. Paint brush / roller / scraper with GlowPaint (illuminant coating).
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var paint_cell := spot
	tool.set_voxel(paint_cell, stone)
	assert_bool(world.Walls.PlaceWall(paint_cell, Vector3i.BACK, "WoodWall")).is_true()
	_select(player, "Paintbrush")
	player.GiveItem("GlowPaint", 10)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(paint_cell) + Vector3(0.5, 1.4, 2.2), Vector3(paint_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_PaintBrush", paint_cell, "Paintbrush")
	player.UseSelectedItem()
	assert_int(int(player.BlockPaintCoatingForTest(paint_cell))).override_failure_message(
		"Paintbrush should apply Illuminant coating").is_equal(1)
	var roller_face := Vector3(paint_cell) + Vector3(0.5, 0.5, 0.5 + 0.52)
	_select(player, "PaintRoller")
	player.GiveItem("GlowPaint", 10)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(paint_cell) + Vector3(0.5, 1.4, 2.2), roller_face)
	player.RefreshSmartCursorForTest(false)
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_PaintRoller")
	assert_bool(player.SmartCursorTargetVoxel == paint_cell).is_true()
	assert_bool(player.SmartCursorTargetWallNormal == Vector3i.BACK).is_true()
	player.UseSelectedItem()
	assert_int(int(player.WallPaintCoatingForTest(paint_cell, Vector3i.BACK))).override_failure_message(
		"Paint Roller should apply Illuminant coating to the wall").is_equal(1)
	_select(player, "PaintScraper")
	_aim_local(player, terrain, Vector3(paint_cell) + Vector3(0.5, 1.4, 2.2), Vector3(paint_cell) + Vector3.ONE * 0.5)
	player.RefreshSmartCursorForTest(false)
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_PaintScrapper")
	player.UseSelectedItem()
	assert_int(int(player.BlockPaintCoatingForTest(paint_cell))).override_failure_message(
		"Paint Scraper should remove block coating").is_equal(0)
	player.ClearPaintForTest()

	# 13. Step_Boulders: valid 2x2 Boulder footprint on solid ground.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var boulder_origin := spot
	tool.set_voxel(boulder_origin + Vector3i.DOWN, stone)
	tool.set_voxel(boulder_origin + Vector3i.RIGHT + Vector3i.DOWN, stone)
	_select(player, "Boulder")
	_aim_local(player, terrain, Vector3(boulder_origin) + Vector3(0.5, 1.2, 2.2), Vector3(boulder_origin) + Vector3(0.5, 0.25, 0.5))
	_expect_step(player, "Step_Boulders", boulder_origin, "Boulders")
	player.UseSelectedItem()
	var placed_boulder = _placed_furniture_at("Boulder", boulder_origin)
	assert_object(placed_boulder).override_failure_message(
		"Smart Cursor should place Boulder at the highlighted origin").is_not_null()
	if placed_boulder != null:
		placed_boulder.queue_free()
	await get_tree().process_frame

	# 14. Step_Pigronata: supported cell with vertical clearance.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var pig_cell := spot
	tool.set_voxel(pig_cell + Vector3i.DOWN, stone)
	_select(player, "Pigronata")
	_aim_local(player, terrain, Vector3(pig_cell) + Vector3(0.5, 1.4, 2.2), Vector3(pig_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_Pigronata", pig_cell, "Pigronata")
	player.UseSelectedItem()
	var placed_pig = _placed_furniture_at("Pigronata", pig_cell)
	assert_object(placed_pig).override_failure_message(
		"Smart Cursor should place Pigronata at the highlighted cell").is_not_null()
	if placed_pig != null:
		placed_pig.queue_free()
	await get_tree().process_frame

	# 15. Step_LawnMower: grass/hallowed targets mow to GolfGrass variants and cut nearby flora.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var mow_cell := spot
	tool.set_voxel(mow_cell, grass)
	var tall_grass: int = int(world.GetBlockModel("TallGrass"))
	tool.set_voxel(mow_cell + Vector3i.UP, tall_grass)
	_select(player, "LawnMower")
	_aim_local(player, terrain, Vector3(mow_cell) + Vector3(0.5, 1.4, 2.2), Vector3(mow_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_LawnMower", mow_cell, "Lawn Mower")
	var mow_version_before: int = int(world.MossSystem.BlockChangeVersion)
	player.UseSelectedItem()
	assert_int(int(world.GetVoxelModel(mow_cell + Vector3i.UP))).override_failure_message(
		"Lawn Mower should cut TallGrass above the highlighted grass").is_equal(0)
	assert_int(int(world.MossSystem.BlockChangeVersion)).override_failure_message(
		"Lawn Mower should notify MossSystem for mowed grass and cut flora").is_greater(
		mow_version_before + 1)
	assert_int(int(world.GetVoxelModel(mow_cell))).override_failure_message(
		"Vanilla Player.MowGrassTile turns Grass (2) into GolfGrass (477)").is_equal(
			int(world.GetBlockModel("GolfGrass")))
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var hallowed_mow_cell := spot
	tool.set_voxel(hallowed_mow_cell, int(world.GetBlockModel("HallowedGrass")))
	_select(player, "LawnMower")
	_aim_local(player, terrain, Vector3(hallowed_mow_cell) + Vector3(0.5, 1.4, 2.2), Vector3(hallowed_mow_cell) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_LawnMower", hallowed_mow_cell, "Lawn Mower Hallowed")
	player.UseSelectedItem()
	assert_int(int(world.GetVoxelModel(hallowed_mow_cell))).override_failure_message(
		"Vanilla Player.MowGrassTile turns HallowedGrass (109) into GolfGrassHallowed (492)").is_equal(
			int(world.GetBlockModel("GolfGrassHallowed")))

	# 16. Step_ColoredWrenches: Red Wrench & BlueWrench extend matching wire and execute placement.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var wire_seed := spot
	var wire_next := spot + Vector3i.RIGHT
	world.Wiring.RemoveDeviceAt(wire_seed)
	world.Wiring.RemoveDeviceAt(wire_next)
	world.Wiring.CutWiresAt(wire_seed)
	world.Wiring.CutWiresAt(wire_next)
	assert_bool(world.Wiring.PlaceWireColor(wire_seed, 0)).is_true()
	_select(player, "Wrench")
	player.GiveItem("Wire", 10)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(wire_next) + Vector3(0.5, 1.4, 2.2), Vector3(wire_next) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_ColoredWrenches", wire_next, "Red Wrench")
	player.UseSelectedItem()
	assert_bool(world.Wiring.HasWire(wire_next, 0)).override_failure_message(
		"Using Red Wrench with Smart Cursor should place red wire at highlighted cell").is_true()

	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	assert_bool(world.Wiring.PlaceWireColor(wire_seed, 1)).is_true()
	_select(player, "BlueWrench")
	player.GiveItem("Wire", 10)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(wire_next) + Vector3(0.5, 1.4, 2.2), Vector3(wire_next) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_ColoredWrenches", wire_next, "Blue Wrench")
	player.UseSelectedItem()
	assert_bool(world.Wiring.HasWire(wire_next, 1)).override_failure_message(
		"Using Blue Wrench with Smart Cursor should place blue wire at highlighted cell").is_true()

	# 17. Step_MulticolorWrench: extends current color and executes placement.
	player.SetMulticolorWrenchColorForTest(2)
	assert_bool(world.Wiring.PlaceWireColor(wire_seed, 2)).is_true()
	_select(player, "MulticolorWrench")
	player.GiveItem("Wire", 10)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(wire_next) + Vector3(0.5, 1.4, 2.2), Vector3(wire_next) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_MulticolorWrench", wire_next, "Multicolor Wrench")
	player.UseSelectedItem()
	assert_bool(world.Wiring.HasWire(wire_next, 2)).override_failure_message(
		"Using Multicolor Wrench with Smart Cursor should place active green wire").is_true()

	# 18. Step_WireCutter: targets occupied wire cell (NOT empty neighbor) and cuts it.
	_select(player, "WireCutter")
	_aim_local(player, terrain, Vector3(wire_seed) + Vector3(0.5, 1.4, 2.2), Vector3(wire_seed) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_WireCutter", wire_seed, "Wire Cutter")
	player.UseSelectedItem()
	assert_bool(world.Wiring.HasAnyWire(wire_seed)).override_failure_message(
		"Using Wire Cutter with Smart Cursor should cut all wires at highlighted cell").is_false()
	world.Wiring.CutWiresAt(wire_next)

	# 19. Step_ActuationRod single-cell + ActuationRodLock consistency.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var act_a := spot
	var act_b := spot + Vector3i.RIGHT
	tool.set_voxel(act_a, stone)
	tool.set_voxel(act_b, stone)
	assert_bool(world.Wiring.PlaceWireColor(act_a, 0)).is_true()
	assert_bool(world.Wiring.PlaceWireColor(act_b, 0)).is_true()
	world.Wiring.PlaceDeviceItem(act_a, "Actuator")
	world.Wiring.PlaceDeviceItem(act_b, "Actuator")
	_select(player, "ActuationRod")
	_aim_local(player, terrain, Vector3(act_a) + Vector3(0.5, 1.4, 2.2), Vector3(act_a) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_ActuationRod", act_a, "ActuationRod Lock A")
	player.UseSelectedItem()
	assert_bool(world.Wiring.IsCellInactive(act_a)).override_failure_message(
		"Smart Cursor Actuation Rod must actuate target cell A").is_true()
	assert_bool(world.Wiring.IsCellInactive(act_b)).override_failure_message(
		"Single-cell Smart Cursor Actuation Rod must NOT toggle neighbor B").is_false()
	# Refresh with isUsingItem=true: lock must skip already-inactive A and lock active B!
	assert_bool(player.RefreshSmartCursorForTest(true)).is_true()
	assert_bool(player.SmartCursorTargetVoxel == act_b).override_failure_message(
		"ActuationRodLock must skip already-actuated A and target B, got %s" % str(player.SmartCursorTargetVoxel)).is_true()
	assert_bool(world.Wiring.ClearInactiveBlock(act_a)).is_true()
	world.Wiring.RemoveDeviceAt(act_a)
	world.Wiring.RemoveDeviceAt(act_b)
	world.Wiring.CutWiresAt(act_a)
	world.Wiring.CutWiresAt(act_b)

	# 20. Step_AlchemySeeds: must NOT re-target an immature stage-0 Daybloom herb.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	tool.set_voxel(spot + Vector3i.DOWN, grass)
	_select(player, "DaybloomSeeds", 2)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_AlchemySeeds", spot, "Daybloom initial plant")
	player.UseSelectedItem()
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Step_AlchemySeeds must NOT re-target freshly planted stage-0 Daybloom").is_false()

	# 21. Step_PaintBrush: targets non-solid WoodPlatform.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var plat_paint := spot
	tool.set_voxel(plat_paint, world.GetBlockModel("WoodPlatform"))
	_select(player, "Paintbrush")
	player.GiveItem("GlowPaint", 5)
	player.SelectHotbarSlot(0)
	_aim_local(player, terrain, Vector3(plat_paint) + Vector3(0.5, 1.4, 2.2), Vector3(plat_paint) + Vector3.ONE * 0.5)
	_expect_step(player, "Step_PaintBrush", plat_paint, "Paintbrush on Platform")
	player.ClearPaintForTest()

	# 22. Step_Walls: horizontal aim prefers vertical wall face over floor.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var floor_solid := spot + Vector3i.DOWN
	var wall_solid := spot + Vector3i.RIGHT
	tool.set_voxel(floor_solid, stone)
	tool.set_voxel(wall_solid, stone)
	_select(player, "WoodWall", 5)
	_aim_local(player, terrain, Vector3(spot) + Vector3(-1.5, 0.5, 0.5), Vector3(wall_solid) + Vector3(0.0, 0.5, 0.5))
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_Walls")
	assert_int(player.SmartCursorTargetWallNormal.y).override_failure_message(
		"Horizontal aim should prefer vertical wall face, not wallpaper floor (normal=%s)" % str(player.SmartCursorTargetWallNormal)).is_equal(0)

	# 23. Step_MinecartTracks: never stacks track directly above/below an existing track.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -8, 5)
	var t_model: int = int(world.GetBlockModel("MinecartTrack"))
	tool.set_voxel(spot, t_model)
	tool.set_voxel(spot + Vector3i.RIGHT + Vector3i.UP, t_model)
	_select(player, "MinecartTrack", 2)
	_aim_local(player, terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot + Vector3i.RIGHT) + Vector3.ONE * 0.5)
	player.SetSmartCursorWanted(true, false)
	if player.RefreshSmartCursorForTest(false):
		assert_bool(player.SmartCursorTargetVoxel != spot + Vector3i.RIGHT).override_failure_message(
			"Step_MinecartTracks must not stack track directly beneath existing track").is_true()

	player.SetSmartCursorWanted(false, false)
	player.ClearSmartCursorAimForTest()
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
