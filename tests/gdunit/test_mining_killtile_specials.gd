extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-KILLTILE-SPECIAL-SIDE-EFFECTS runtime coverage:
# - tile 51 Cobweb drops Cobweb item 150, but wall 62 SpiderWallUnsafe suppresses it 3/4
# - tile 225 HiveBlock rolls honey (1/3, full honey cell, no drop) else Hive drop +
#   1/2 chance to spawn 1-2 Bee (210) / BeeSmall (211) with initial velocity
# - tile 230 CrispyHoneyBlock fills lava level 4 (128/255) in For the Worthy 1/2
# - tile 58 HellstoneOre fills lava level 4 only below the Underworld depth line
# - tile 57 AshBlock in For the Worthy chain-breaks unsupported face-neighbor Ash with
#   no item, spawns Projectile 40 (AshBallFalling hazard) and recursively continues
# - tile 419 LogicGateLamp break pokes the logic gate below (vanilla PokeLogicGate)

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
	world.get_node("SpawnManager").set_physics_process(false)
	world.FluidSystem.set_process(false)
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
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _enemy_count(type_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			count += 1
	return count

func test_cobweb_hive_lava_and_ash_side_effects() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var fluids = world.FluidSystem
	var origin := _base(world, player) + Vector3i(-14, 16, 4)
	_clear_box(tool, origin, 12, -3, 8, 4)
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)

	# 1. Cobweb: no wall 62 -> always drops Cobweb item 150.
	var web_no_wall := origin
	_place(tool, world, web_no_wall, "CobwebBlock")
	player.CobwebWallRollOverrideForTest = 0
	await _clear_group("dropped_item")
	assert_bool(player.HitVoxelWithTool(web_no_wall, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, web_no_wall)).is_equal("Air")
	assert_int(_drop_total("Cobweb")).override_failure_message(
		"Cobweb without wall 62 must drop Cobweb").is_equal(1)

	# 2. Cobweb with wall 62 on its cell: roll 1..3 suppresses item; roll 0 still drops.
	var web_wall := origin + Vector3i(2, 0, 0)
	_place(tool, world, web_wall, "CobwebBlock")
	assert_bool(world.Walls.PlaceWall(web_wall, Vector3i.UP, "SpiderWallUnsafe")).is_true()
	player.CobwebWallRollOverrideForTest = 1
	await _clear_group("dropped_item")
	assert_bool(player.HitVoxelWithTool(web_wall, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, web_wall)).is_equal("Air")
	assert_int(_drop_total("Cobweb")).override_failure_message(
		"Cobweb with SpiderWallUnsafe and Next(4)!=0 must suppress item drop").is_equal(0)
	assert_bool(world.Walls.HasWall(web_wall, Vector3i.UP)).is_false()

	var web_wall_roll0 := origin + Vector3i(4, 0, 0)
	_place(tool, world, web_wall_roll0, "CobwebBlock")
	assert_bool(world.Walls.PlaceWall(web_wall_roll0, Vector3i.BACK, "SpiderWallUnsafe")).is_true()
	player.CobwebWallRollOverrideForTest = 0
	await _clear_group("dropped_item")
	assert_bool(player.HitVoxelWithTool(web_wall_roll0, "Picksaw")).is_true()
	assert_int(_drop_total("Cobweb")).override_failure_message(
		"Cobweb with SpiderWallUnsafe and Next(4)==0 still drops item").is_equal(1)

	# 3. Cobweb with adjacent solid backing facing the cell via wall 62 suppresses too.
	var web_adjacent := origin + Vector3i(6, 0, 0)
	_place(tool, world, web_adjacent + Vector3i.DOWN, "Stone")
	_place(tool, world, web_adjacent, "CobwebBlock")
	assert_bool(world.Walls.PlaceWall(web_adjacent + Vector3i.DOWN, Vector3i.UP, "SpiderWallUnsafe")).is_true()
	player.CobwebWallRollOverrideForTest = 2
	await _clear_group("dropped_item")
	assert_bool(player.HitVoxelWithTool(web_adjacent, "Picksaw")).is_true()
	assert_int(_drop_total("Cobweb")).override_failure_message(
		"Wall 62 on adjacent solid face should suppress Cobweb").is_equal(0)

	# 4. HiveBlock: honey branch (1/3) fills full honey cell and drops nothing.
	var hive_honey := origin + Vector3i(0, 2, 0)
	_place(tool, world, hive_honey, "HiveBlock")
	player.HiveHoneyRollOverrideForTest = 0
	player.HiveBeeRollOverrideForTest = 0
	player.HiveBeeCountRollOverrideForTest = 0
	player.HiveBeeTypeRollOverrideForTest = 0
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(hive_honey, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, hive_honey)).is_equal("Air")
	assert_int(_drop_total("Hive")).is_equal(0)
	assert_int(_enemy_count("Bee")).is_equal(0)
	assert_int(fluids.GetSimulationFluidTypeAt(_cell_world(world, hive_honey))).override_failure_message(
		"Hive honey branch must create Honey fluid").is_equal(3)
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, hive_honey))).is_equal(8)

	# 5. HiveBlock: non-honey branch drops Hive; 1/2 spawns 2 Bee when Next(3)==0.
	var hive_bees := origin + Vector3i(2, 2, 0)
	_place(tool, world, hive_bees, "HiveBlock")
	player.HiveHoneyRollOverrideForTest = 1
	player.HiveBeeRollOverrideForTest = 0
	player.HiveBeeCountRollOverrideForTest = 0
	player.HiveBeeTypeRollOverrideForTest = 0
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(hive_bees, "Picksaw")).is_true()
	assert_int(_drop_total("Hive")).is_equal(1)
	assert_int(_enemy_count("Bee")).override_failure_message(
		"Hive break Next(3)==0 Next(2)==0 must spawn 2 Bee").is_equal(2)
	assert_int(_enemy_count("BeeSmall")).is_equal(0)
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, hive_bees))).is_equal(0)

	# 6. HiveBlock: 1 bee BeeSmall when count roll !=0 and type roll ==1; bee roll 1 -> none.
	var hive_small := origin + Vector3i(4, 2, 0)
	_place(tool, world, hive_small, "HiveBlock")
	player.HiveHoneyRollOverrideForTest = 2
	player.HiveBeeRollOverrideForTest = 0
	player.HiveBeeCountRollOverrideForTest = 1
	player.HiveBeeTypeRollOverrideForTest = 1
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	assert_bool(player.HitVoxelWithTool(hive_small, "Picksaw")).is_true()
	assert_int(_drop_total("Hive")).is_equal(1)
	assert_int(_enemy_count("BeeSmall")).is_equal(1)
	assert_int(_enemy_count("Bee")).is_equal(0)

	var hive_no_bee := origin + Vector3i(6, 2, 0)
	_place(tool, world, hive_no_bee, "HiveBlock")
	player.HiveHoneyRollOverrideForTest = 2
	player.HiveBeeRollOverrideForTest = 1
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	assert_bool(player.HitVoxelWithTool(hive_no_bee, "Picksaw")).is_true()
	assert_int(_drop_total("Hive")).is_equal(1)
	assert_int(_enemy_count("Bee") + _enemy_count("BeeSmall")).is_equal(0)

	# 7. CrispyHoneyBlock: For the Worthy Next(2)==0 fills lava level 4; non-FTW never.
	world.SetSpecialSeedFlagsForTest(false, true, false)
	var crispy := origin + Vector3i(8, 0, 0)
	_place(tool, world, crispy, "CrispyHoneyBlock")
	player.CrispyHoneyLavaRollOverrideForTest = 0
	await _clear_group("dropped_item")
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(crispy, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, crispy)).is_equal("Air")
	assert_int(_drop_total("CrispyHoneyBlock")).is_equal(1)
	assert_int(fluids.GetSimulationFluidTypeAt(_cell_world(world, crispy))).override_failure_message(
		"CrispyHoneyBlock FTW roll 0 must fill lava").is_equal(2)
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, crispy))).is_equal(4)

	var crispy_roll1 := origin + Vector3i(10, 0, 0)
	_place(tool, world, crispy_roll1, "CrispyHoneyBlock")
	player.CrispyHoneyLavaRollOverrideForTest = 1
	await _clear_group("dropped_item")
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(crispy_roll1, "Picksaw")).is_true()
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, crispy_roll1))).is_equal(0)

	# 8. AshBlock FTW cascade: origin drop + unsupported face-neighbor noItem + hazard.
	var ash_origin := origin + Vector3i(0, 4, 0)
	var ash_chain := ash_origin + Vector3i.RIGHT
	var ash_chain2 := ash_chain + Vector3i.RIGHT
	var ash_supported := ash_origin + Vector3i.LEFT
	var ash_support := ash_supported + Vector3i.DOWN
	_place(tool, world, ash_origin, "AshBlock")
	_place(tool, world, ash_chain, "AshBlock")
	_place(tool, world, ash_chain2, "AshBlock")
	_place(tool, world, ash_supported, "AshBlock")
	_place(tool, world, ash_support, "Stone")
	player.AshCascadeRollOverrideForTest = 0
	await _clear_group("dropped_item")
	await _clear_group("boss_projectile")
	assert_bool(player.HitVoxelWithTool(ash_origin, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, ash_origin)).is_equal("Air")
	assert_str(_id_at(world, tool, ash_chain)).override_failure_message(
		"Unsupported adjacent Ash must chain-break in FTW").is_equal("Air")
	assert_str(_id_at(world, tool, ash_chain2)).override_failure_message(
		"FTW Ash chain must recurse through further unsupported Ash").is_equal("Air")
	assert_str(_id_at(world, tool, ash_supported)).override_failure_message(
		"Ash with solid tile below must not chain-break").is_equal("AshBlock")
	assert_int(_drop_total("AshBlock")).override_failure_message(
		"Only the directly mined Ash drops its item; chain breaks are noItem").is_equal(1)
	assert_int(int(player.LastAshCascadeBrokenCount)).is_equal(2)
	assert_int(int(player.LastAshBallProjectileCount)).is_equal(2)
	assert_int(get_tree().get_nodes_in_group("boss_projectile").size()).override_failure_message(
		"Each chain-broken Ash spawns Projectile 40 hazard").is_equal(2)

	# Failed cascade roll leaves unsupported Ash intact.
	var ash_origin_b := origin + Vector3i(0, 6, 0)
	var ash_chain_b := ash_origin_b + Vector3i.RIGHT
	_place(tool, world, ash_origin_b, "AshBlock")
	_place(tool, world, ash_chain_b, "AshBlock")
	player.AshCascadeRollOverrideForTest = 1
	await _clear_group("dropped_item")
	await _clear_group("boss_projectile")
	assert_bool(player.HitVoxelWithTool(ash_origin_b, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, ash_chain_b)).is_equal("AshBlock")
	assert_int(int(player.LastAshCascadeBrokenCount)).is_equal(0)
	assert_int(int(player.LastAshBallProjectileCount)).is_equal(0)

	# Non-FTW never cascades or fills CrispyHoney lava.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	var ash_normal := origin + Vector3i(0, 8, 0)
	var ash_normal_neighbor := ash_normal + Vector3i.RIGHT
	_place(tool, world, ash_normal, "AshBlock")
	_place(tool, world, ash_normal_neighbor, "AshBlock")
	player.AshCascadeRollOverrideForTest = 0
	await _clear_group("dropped_item")
	await _clear_group("boss_projectile")
	assert_bool(player.HitVoxelWithTool(ash_normal, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, ash_normal_neighbor)).is_equal("AshBlock")

	var crispy_normal := origin + Vector3i(-2, 0, 0)
	_place(tool, world, crispy_normal, "CrispyHoneyBlock")
	player.CrispyHoneyLavaRollOverrideForTest = 0
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(crispy_normal, "Picksaw")).is_true()
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, crispy_normal))).is_equal(0)

	# 9. HellstoneOre above surface drops Hellstone without lava.
	var hell_surface := origin + Vector3i(-4, 0, 0)
	_place(tool, world, hell_surface, "HellstoneOre")
	await _clear_group("dropped_item")
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(hell_surface, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, hell_surface)).is_equal("Air")
	assert_int(_drop_total("Hellstone")).is_equal(1)
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, hell_surface))).is_equal(0)

	# 10. HellstoneOre below the Underworld depth line fills lava level 4.
	var progress = world.get_node("WorldProgress")
	var surf: int = int(progress.GetSurfaceHeightAt(origin.x, origin.z))
	var underworld := Vector3i(origin.x, surf - 470, origin.z)
	player.global_position = _cell_world(world, underworld)
	for _i in range(360):
		if tool.is_area_editable(AABB(Vector3(underworld), Vector3.ONE * 3.0)):
			break
		await get_tree().physics_frame
	assert_bool(tool.is_area_editable(AABB(Vector3(underworld), Vector3.ONE * 3.0))).override_failure_message(
		"Underworld target chunk did not become editable").is_true()
	tool.set_voxel(underworld, int(world.GetBlockModel("HellstoneOre")))
	fluids.ClearSimulation()
	await _clear_group("dropped_item")
	assert_bool(player.HitVoxelWithTool(underworld, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, underworld)).is_equal("Air")
	assert_int(_drop_total("Hellstone")).is_equal(1)
	assert_int(fluids.GetSimulationFluidTypeAt(_cell_world(world, underworld))).override_failure_message(
		"Hellstone below Underworld layer must fill lava").is_equal(2)
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, underworld))).is_equal(4)

	tool = null
	await Helper.dispose_world(self, world)

func test_remix_getgood_ice_slush_water_refill() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var fluids = world.FluidSystem
	var origin := _base(world, player) + Vector3i(-12, 16, 4)
	_clear_box(tool, origin, 12, -3, 5, 4)
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()

	# For the Good World + Remix + not Drunk: Snow/Slush/Ice variants roll 1/2 -> water 64.
	world.SetSpecialSeedFlagsForTest(false, true, true)
	var blocks := ["Snow", "SlushBlock", "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock"]
	for i in range(blocks.size()):
		var cell := origin + Vector3i(i * 2, 0, 0)
		_place(tool, world, cell, str(blocks[i]))
		player.RemixIceWaterRollOverrideForTest = 0
		fluids.ClearSimulation()
		await _clear_group("dropped_item")
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Picksaw should break %s" % str(blocks[i])).is_true()
		assert_str(_id_at(world, tool, cell)).is_equal("Air")
		var world_pos := _cell_world(world, cell)
		assert_int(fluids.GetSimulationFluidTypeAt(world_pos)).override_failure_message(
			"%s roll 0 should fill water" % str(blocks[i])).is_equal(1)
		assert_int(fluids.GetSimulationLevelAt(world_pos)).override_failure_message(
			"%s water level should be 64/255 mapped to 2/8" % str(blocks[i])).is_equal(2)

	# Roll 1 leaves the cell without fluid.
	var no_fill := origin + Vector3i(0, 2, 0)
	_place(tool, world, no_fill, "Ice")
	player.RemixIceWaterRollOverrideForTest = 1
	fluids.ClearSimulation()
	assert_bool(player.HitVoxelWithTool(no_fill, "Picksaw")).is_true()
	assert_int(fluids.GetSimulationLevelAt(_cell_world(world, no_fill))).is_equal(0)

	# Gate failures: not Remix, Drunk, or not GetGood never fills.
	for flags in [[false, true, false], [true, true, true], [false, false, false]]:
		world.SetSpecialSeedFlagsForTest(bool(flags[0]), bool(flags[1]), bool(flags[2]))
		var cell := origin + Vector3i(0, 4, 0)
		_place(tool, world, cell, "Ice")
		player.RemixIceWaterRollOverrideForTest = 0
		fluids.ClearSimulation()
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).is_true()
		assert_int(fluids.GetSimulationLevelAt(_cell_world(world, cell))).override_failure_message(
			"flags %s must not fill water" % str(flags)).is_equal(0)

	player.RemixIceWaterRollOverrideForTest = -1
	world.SetSpecialSeedFlagsForTest(false, false, false)
	tool = null
	await Helper.dispose_world(self, world)

func test_logic_gate_lamp_break_pokes_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base(world, player) + Vector3i(-6, 16, 4)
	var gate := base
	var lamp1 := gate + Vector3i.UP
	var lamp2 := gate + Vector3i.UP * 2
	assert_bool(wiring.AddDeviceColored(gate, "LogicGate_AND", 0)).is_true()
	assert_bool(wiring.AddDeviceColored(lamp1, "LogicGateLamp_On", 1)).is_true()
	assert_bool(wiring.AddDeviceColored(lamp2, "LogicGateLamp_On", 2)).is_true()
	assert_bool(wiring.GetDeviceStateAt(gate)).is_false()
	assert_bool(wiring.GetDeviceStateAt(lamp1)).is_true()
	assert_bool(wiring.GetDeviceStateAt(lamp2)).is_true()

	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.HitVoxelWithTool(lamp2, "Picksaw")).override_failure_message(
		"Picksaw must break tile 419 logic gate lamp").is_true()
	assert_str(str(wiring.GetDeviceTypeAt(lamp2))).is_equal("")
	assert_bool(wiring.GetDeviceStateAt(gate)).override_failure_message(
		"Breaking a logic gate lamp must poke the gate below").is_true()
	assert_int(int(wiring.GetLogicLastOnCount(gate))).is_equal(1)
	assert_int(int(wiring.GetLogicLastTotalCount(gate))).is_equal(1)
	assert_int(int(wiring.GetDeviceFireCount(gate))).is_equal(1)

	await Helper.dispose_world(self, world)
