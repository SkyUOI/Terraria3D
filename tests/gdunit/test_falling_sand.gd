extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-FALLING-SAND-SILT-SLUSH runtime:
# - removing support under a mixed falling column triggers all six vanilla falling blocks,
#   clears source cells immediately, falls with fixed 60Hz vanilla gravity, and settles in
#   original order on the solid floor without dropping items;
# - a falling block placed in air starts falling and lands on the first air cell above floor;
# - CactusBlock above sand blocks sandfall until the cactus is removed, then sand falls;
# - platforms stop falling blocks (FallingBlockDoesNotFallThroughPlatforms);
# - occupied current cell at landing drops the block item;
# - falling through cutout plants clears the plant.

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
			npc.velocity = Vector3.ZERO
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

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(-rx, rx + 1):
		for y in range(ry0, ry1 + 1):
			for z in range(-rz, rz + 1):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _place(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _fill_drop_count(item_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func test_falling_column_gravity_order_and_all_six_blocks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 2, -1, 10, 1)

	# Floor Stone y0, removable Dirt support y1, mixed 6-block falling column y2..y7.
	_place(world, tool, origin, "Stone")
	_place(world, tool, origin + Vector3i.UP, "Dirt")
	var column := [
		["Sand", "SandBlock"],
		["SiltBlock", "SiltBlock"],
		["SlushBlock", "SlushBlock"],
		["Pearlsand", "PearlsandBlock"],
		["EbonsandBlock", "EbonsandBlock"],
		["CrimsandBlock", "CrimsandBlock"],
	]
	for i in range(column.size()):
		_place(world, tool, origin + Vector3i.UP * (2 + i), str(column[i][0]))

	var drop_before := _fill_drop_count("SandBlock") + _fill_drop_count("SiltBlock") + \
		_fill_drop_count("SlushBlock") + _fill_drop_count("PearlsandBlock") + \
		_fill_drop_count("EbonsandBlock") + _fill_drop_count("CrimsandBlock")
	var moss = world.MossSystem
	var trigger_version_before: int = int(moss.BlockChangeVersion)
	assert_bool(player.HitVoxelWithTool(origin + Vector3i.UP, "Picksaw")).override_failure_message(
		"Picksaw should break Dirt support").is_true()
	assert_str(_id_at(world, tool, origin + Vector3i.UP)).is_equal("Air")
	assert_int(int(moss.BlockChangeVersion) - trigger_version_before).override_failure_message(
		"Clearing falling source cells should notify MossSystem block changes").is_greater(
		column.size())

	# Trigger clears all unsupported source cells and creates one falling entity per block.
	assert_int(player.ActiveFallingBlockCountForTest()).override_failure_message(
		"all six falling blocks must start falling immediately").is_equal(6)
	for i in range(column.size()):
		assert_str(_id_at(world, tool, origin + Vector3i.UP * (2 + i))).override_failure_message(
			"source cell %d should clear when falling starts" % i).is_equal("Air")

	# Advance fixed 60Hz ticks (vanilla 0.41 px/tick^2, max 10 px/tick); bottom lands first.
	var landing_version_before: int = int(moss.BlockChangeVersion)
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	assert_int(int(moss.BlockChangeVersion) - landing_version_before).override_failure_message(
		"Falling block landings should notify MossSystem block changes").is_greater(
		column.size() - 1)
	# Final stack: y1..y6 must preserve order on stone floor y0 and not drop items.
	for i in range(column.size()):
		var expected_cell := origin + Vector3i.UP * (1 + i)
		assert_str(_id_at(world, tool, expected_cell)).override_failure_message(
			"falling block %d expected %s at %s" % [i, str(column[i][0]), str(expected_cell)]).is_equal(str(column[i][0]))
	assert_str(_id_at(world, tool, origin + Vector3i.UP * 7)).is_equal("Air")
	var drop_after := _fill_drop_count("SandBlock") + _fill_drop_count("SiltBlock") + \
		_fill_drop_count("SlushBlock") + _fill_drop_count("PearlsandBlock") + \
		_fill_drop_count("EbonsandBlock") + _fill_drop_count("CrimsandBlock")
	assert_int(drop_after).override_failure_message(
		"normal falling landing must preserve blocks, not drop items").is_equal(drop_before)

	# Placement in air triggers falling; lands on first air cell above floor.
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	var air_cell := origin + Vector3i(2, 6, 0)
	_place(world, tool, origin + Vector3i(2, 0, 0), "Stone")
	assert_bool(player.PlaceSelectedBlockAt(air_cell)).override_failure_message(
		"placing Sand in air should succeed and start falling").is_true()
	assert_str(_id_at(world, tool, air_cell)).is_equal("Air")
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(1)
	assert_int(int(player.CountInventoryItem("SandBlock"))).is_equal(0)
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	assert_str(_id_at(world, tool, origin + Vector3i(2, 1, 0))).override_failure_message(
		"placed sand should land on floor y0").is_equal("Sand")

	tool = null
	await Helper.dispose_world(self, world)

func test_cactus_blocks_sandfall_platforms_stop_fall_and_occupied_landing_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-4, 14, 5)
	_clear_box(tool, origin, 5, -1, 12, 1)

	# 1. Cactus above sand blocks AllowsSandfall until cactus removed.
	_place(world, tool, origin, "Stone")
	_place(world, tool, origin + Vector3i.UP, "Dirt")
	_place(world, tool, origin + Vector3i.UP * 2, "Sand")
	_place(world, tool, origin + Vector3i.UP * 3, "CactusBlock")
	assert_bool(player.HitVoxelWithTool(origin + Vector3i.UP, "Picksaw")).is_true()
	player.AdvanceFallingBlocksForTest(60)
	assert_str(_id_at(world, tool, origin + Vector3i.UP * 2)).override_failure_message(
		"CactusBlock above sand prevents sandfall").is_equal("Sand")
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	# Removing the cactus unblocks and drops the sand to y1 (Picksaw axe 25 -> two hits).
	var cactus_cell := origin + Vector3i.UP * 3
	assert_bool(player.HitVoxelWithTool(cactus_cell, "Picksaw")).is_false()
	assert_bool(player.HitVoxelWithTool(cactus_cell, "Picksaw")).is_true()
	assert_int(player.ActiveFallingBlockCountForTest()).override_failure_message(
		"removing blocking cactus should let unsupported sand below start falling").is_equal(1)
	player.AdvanceFallingBlocksForTest(600)
	assert_str(_id_at(world, tool, origin + Vector3i.UP)).is_equal("Sand")
	assert_str(_id_at(world, tool, origin + Vector3i.UP * 2)).is_equal("Air")

	# 2. Platform supports falling blocks (FallingBlockDoesNotFallThroughPlatforms): sand
	#    placed above air over a platform stops in the cell directly above the platform.
	var plat_floor := origin + Vector3i(4, 0, 0)
	_place(world, tool, plat_floor, "WoodPlatform")
	var air_over_plat := plat_floor + Vector3i.UP * 3
	_place(world, tool, air_over_plat, "Sand")
	# Direct tool placement does not trigger falling; call the system through a support
	# removal? Place via player item to run trigger cleanly.
	_place(world, tool, air_over_plat, "Air")
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(air_over_plat)).is_true()
	player.AdvanceFallingBlocksForTest(600)
	assert_str(_id_at(world, tool, plat_floor + Vector3i.UP)).override_failure_message(
		"falling sand must land on top of platform cell, not pass through").is_equal("Sand")
	assert_str(_id_at(world, tool, plat_floor)).is_equal("WoodPlatform")

	# 3. If the logical landing cell is occupied while falling, drop the block item instead.
	var drop_col := Vector3i(2, 0, 0)
	_place(world, tool, origin + drop_col, "Stone")
	for dy in range(1, 12):
		_place(world, tool, origin + drop_col + Vector3i(0, dy, 0), "Air")
	var drop_cell := origin + drop_col + Vector3i(0, 9, 0)
	player.ClearMainInventory()
	player.GiveItem("SiltBlock", 1)
	assert_bool(player.SelectItemById("SiltBlock")).is_true()
	var silt_before := _fill_drop_count("SiltBlock")
	assert_bool(player.PlaceSelectedBlockAt(drop_cell)).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(1)
	# Advance until entity enters the cell directly above the floor, then obstruct it.
	var guard := 0
	while guard < 600 and int(player.ActiveFallingBlockCountForTest()) > 0:
		var current: Vector3i = system.ActiveFallCellForTest(0)
		if current.y == origin.y + 1:
			break
		player.AdvanceFallingBlocksForTest(1)
		guard += 1
	var occupied_cell: Vector3i = system.ActiveFallCellForTest(0)
	assert_int(occupied_cell.y).is_equal(origin.y + 1)
	assert_int(occupied_cell.x).is_equal(origin.x + 2)
	tool.set_voxel(occupied_cell, int(world.GetBlockModel("Stone")))
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	assert_int(_fill_drop_count("SiltBlock")).override_failure_message(
		"occupied landing cell should spawn SiltBlock drop").is_equal(silt_before + 1)
	assert_int(int(system.TotalDroppedFalls)).is_greater(0)
	assert_str(_id_at(world, tool, occupied_cell)).is_equal("Stone")

	tool = null
	await Helper.dispose_world(self, world)

func test_falling_block_damages_player_and_enemy() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 1, -1, 14, 1)

	# 1. Falling Sand hits the player capsule for vanilla 10 raw damage (defense applies).
	_place(world, tool, origin, "Stone")
	for dy in range(1, 10):
		_place(world, tool, origin + Vector3i(0, dy, 0), "Air")
	var floor_top_world: Vector3 = world.Terrain.to_global(
		Vector3(origin.x + 0.5, origin.y + 1.0, origin.z + 0.5))
	player.global_position = floor_top_world + Vector3.UP * float(player.FeetOffsetY)
	await get_tree().process_frame
	player.Health = 100
	player.HealthMax = 100
	player.InvincibilityTime = 0.0
	player.IncomingDamageVarianceRollOverrideForTest = 0
	var player_before := int(player.Health)
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	var p_local: Vector3 = world.Terrain.to_local(player.global_position)
	var body_top_local_y := p_local.y + float(player.FeetOffsetY) / 0.5
	var drop_cell := Vector3i(int(floor(p_local.x)), int(floor(body_top_local_y)) + 2, int(floor(p_local.z)))
	for dy in range(0, 3):
		_place(world, tool, drop_cell + Vector3i(0, dy, 0), "Air")
	assert_bool(player.PlaceSelectedBlockAt(drop_cell)).override_failure_message(
		"placing Sand above player should start falling").is_true()
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(1)
	player.AdvanceFallingBlocksForTest(600)
	var defense_damage: int = max(1, 10 - int(int(player.EffectiveDefense) * 0.5))
	assert_int(player_before - int(player.Health)).override_failure_message(
		"falling sand should deal vanilla 10 damage to player (after defense %d)" % int(player.EffectiveDefense)).is_equal(defense_damage)

	# 2. Falling Silt/Slush hits a hostile NPC (GreenSlime) for vanilla 10 damage.
	var enemy_origin := origin + Vector3i(4, 0, 0)
	_clear_box(tool, enemy_origin, 0, -1, 8, 0)
	_place(world, tool, enemy_origin, "Stone")
	var desired_world: Vector3 = world.Terrain.to_global(
		Vector3(enemy_origin.x + 0.5, enemy_origin.y + 2.5, enemy_origin.z + 0.5))
	world.SpawnManager.SpawnMinion("GreenSlime", desired_world)
	await get_tree().process_frame
	var enemy: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			enemy = node
			break
	assert_object(enemy).override_failure_message("GreenSlime enemy did not spawn").is_not_null()
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.Health.Defense = 0
	enemy.Health.MaxHealth = 100
	enemy.Health.CurrentHealth = 100
	var collider = enemy.HitCollider
	if collider != null and is_instance_valid(collider):
		enemy.global_position += desired_world - collider.global_position
	else:
		enemy.global_position = desired_world
	var fall_cell := enemy_origin + Vector3i.UP * 4
	for dy in range(0, 3):
		_place(world, tool, fall_cell + Vector3i(0, dy, 0), "Air")
	player.ClearMainInventory()
	player.GiveItem("SlushBlock", 1)
	assert_bool(player.SelectItemById("SlushBlock")).is_true()
	var enemy_before := int(enemy.Health.CurrentHealth)
	assert_bool(player.PlaceSelectedBlockAt(fall_cell)).override_failure_message(
		"placing Slush above enemy should start falling").is_true()
	player.AdvanceFallingBlocksForTest(600)
	assert_int(enemy_before - int(enemy.Health.CurrentHealth)).override_failure_message(
		"falling SlushBlock should deal 10 damage to hostile NPC (before=%d after=%d)" % [
			enemy_before, int(enemy.Health.CurrentHealth)]).is_equal(10)

	tool = null
	await Helper.dispose_world(self, world)


func test_falling_block_suffocation_matches_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 2, -1, 10, 2)

	# Stone floor; player stands on it; falling Sand lands inside the player's body cells.
	_place(world, tool, origin, "Stone")
	var floor_top_world: Vector3 = world.Terrain.to_global(
		Vector3(origin.x + 0.5, origin.y + 1.0, origin.z + 0.5))
	player.global_position = floor_top_world + Vector3.UP * float(player.FeetOffsetY)
	await get_tree().process_frame
	player.Health = 100000
	player.HealthMax = 100000
	player.RemoveBuff("Suffocation")
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	var drop_cell := origin + Vector3i.UP * 6
	for dy in range(1, 6):
		_place(world, tool, origin + Vector3i(0, dy, 0), "Air")
	assert_bool(player.PlaceSelectedBlockAt(drop_cell)).is_true()
	player.AdvanceFallingBlocksForTest(600)
	assert_str(_id_at(world, tool, origin + Vector3i.UP)).override_failure_message(
		"falling sand should land in the player's occupied air cell").is_equal("Sand")
	assert_bool(player.InSuffocatingBlockForTest).override_failure_message(
		"player overlapping a full falling block cell should be in suffocating tile").is_true()
	# Baseline after the falling impact (10 raw damage minus defense); suffocation is direct.
	var hp_start := int(player.Health)

	# Vanilla suffocateDelay: 5 ticks delay, AddBuff(68,1) on tick 6, lifeRegenCount -40/tick.
	player.AdvanceTileSuffocationForTest(5)
	assert_int(int(player.SuffocationDelayTicks)).is_equal(5)
	assert_bool(player.HasBuff("Suffocation")).override_failure_message(
		"buff 68 must not apply until after the 5-tick delay").is_false()
	assert_int(int(player.Health)).is_equal(hp_start)
	player.AdvanceTileSuffocationForTest(1)  # tick 6: buff applied, lifeRegenCount -40
	assert_bool(player.HasBuff("Suffocation")).is_true()
	player.AdvanceTileSuffocationForTest(13)  # ticks 7..19: count -560, no damage yet
	assert_int(int(player.Health)).override_failure_message(
		"suffocation is 5 direct damage per 15 active buff ticks (tick 20 first hit)").is_equal(hp_start)
	assert_int(int(player.SuffocationDamageEvents)).is_equal(0)
	player.AdvanceTileSuffocationForTest(1)  # tick 20: count <= -600 -> HurtLifeRegen(5)
	assert_int(hp_start - int(player.Health)).override_failure_message(
		"first vanilla suffocation HitLifeRegen(5) should bypass defense").is_equal(5)
	assert_int(int(player.SuffocationDamageEvents)).is_equal(1)
	player.AdvanceTileSuffocationForTest(15)  # next 600/40 = 15 ticks -> 5 more
	assert_int(int(player.SuffocationDamageEvents)).is_equal(2)
	assert_int(hp_start - int(player.Health)).is_equal(10)

	# Leave the block: delay resets, buff 68 expires, no further damage.
	_place(world, tool, origin + Vector3i.UP, "Air")
	player.AdvanceTileSuffocationForTest(5)
	assert_bool(player.InSuffocatingBlockForTest).is_false()
	assert_int(int(player.SuffocationDelayTicks)).is_equal(0)
	assert_bool(player.HasBuff("Suffocation")).is_false()
	var hp_after_leave := int(player.Health)
	player.AdvanceTileSuffocationForTest(120)
	assert_int(int(player.Health)).override_failure_message(
		"leaving sand should stop suffocation damage once the buff expires").is_equal(hp_after_leave)

	# A normal rollout with no block in the body does not apply delay or buff.
	player.RemoveBuff("Suffocation")
	for dy in range(1, 5):
		_place(world, tool, origin + Vector3i(0, dy, 0), "Air")
	player.AdvanceTileSuffocationForTest(30)
	assert_int(int(player.SuffocationDelayTicks)).is_equal(0)
	assert_bool(player.HasBuff("Suffocation")).is_false()

	tool = null
	await Helper.dispose_world(self, world)


func test_falling_block_fluid_interaction_wet_lag_splash_and_landing_displacement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 2, 5)
	_clear_box(tool, origin, 8, -1, 14, 2)

	# Three vertical shafts: col0 wet (simulated water), col4 dry control, col8 water cell to exit.
	var wet_floor := origin
	var dry_floor := origin + Vector3i(4, 0, 0)
	var exit_floor := origin + Vector3i(8, 0, 0)
	_place(world, tool, wet_floor, "Stone")
	_place(world, tool, dry_floor, "Stone")
	_place(world, tool, exit_floor, "Stone")
	for dy in range(1, 9):
		world.FluidSystem.SetSimulationCell(wet_floor + Vector3i(0, dy, 0), 1, 8)

	player.ClearMainInventory()
	player.GiveItem("SandBlock", 2)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	var wet_drop := wet_floor + Vector3i(0, 7, 0)
	var dry_drop := dry_floor + Vector3i(0, 7, 0)
	assert_bool(player.PlaceSelectedBlockAt(wet_drop)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(dry_drop)).is_true()
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(2)

	# First 5 fixed ticks: both fall, but wet block moves with previous-tick velocity
	# (vanilla wetVelocity captured before AI_010 gravity for aiStyle 10).
	player.AdvanceFallingBlocksForTest(5)
	var system: Node = world.get_node("FallingBlockSystem")
	var wet_idx: int = -1
	var dry_idx: int = -1
	for i in range(int(player.ActiveFallingBlockCountForTest())):
		var cell: Vector3i = system.ActiveFallCellForTest(i)
		if cell.x == wet_floor.x and cell.z == wet_floor.z:
			wet_idx = i
		elif cell.x == dry_floor.x and cell.z == dry_floor.z:
			dry_idx = i
	assert_int(wet_idx).override_failure_message("wet falling block missing").is_greater_equal(0)
	assert_int(dry_idx).override_failure_message("dry falling block missing").is_greater_equal(0)
	var wet_offset: float = float(system.ActiveFallOffsetForTest(wet_idx))
	var dry_offset: float = float(system.ActiveFallOffsetForTest(dry_idx))
	assert_bool(system.ActiveFallWetForTest(wet_idx)).is_true()
	assert_bool(system.ActiveFallWetForTest(dry_idx)).is_false()
	assert_bool(wet_offset > 0.0 and dry_offset > wet_offset).override_failure_message(
		"wet fall should lag dry fall by the vanilla one-tick wetVelocity delay (wet=%f dry=%f)" % [wet_offset, dry_offset]).is_true()
	assert_int(int(system.TotalWetEntries)).is_equal(1)
	assert_int(int(system.TotalWetExits)).is_equal(0)
	assert_int(int(system.TotalWetTicks)).is_equal(5)
	assert_int(int(system.TotalSplashEvents)).is_equal(1)

	# Continue to landing: the solid Sand placed into the simulated water cell consumes it.
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	assert_str(_id_at(world, tool, wet_floor + Vector3i.UP)).is_equal("Sand")
	assert_str(_id_at(world, tool, dry_floor + Vector3i.UP)).is_equal("Sand")
	var landing_local := Vector3(float(wet_floor.x) + 0.5, float(wet_floor.y) + 1.5, float(wet_floor.z) + 0.5)
	var landing_world: Vector3 = world.Terrain.to_global(landing_local)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(landing_world))).override_failure_message(
		"landed falling block should displace simulated water in its landing cell").is_equal(0)
	var above_local := Vector3(float(wet_floor.x) + 0.5, float(wet_floor.y) + 2.5, float(wet_floor.z) + 0.5)
	var above_world: Vector3 = world.Terrain.to_global(above_local)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(above_world))).is_equal(8)

	# Pass through a single water cell above the floor: expect entry + exit splashes.
	var entries_before := int(system.TotalWetEntries)
	var exits_before := int(system.TotalWetExits)
	var splashes_before := int(system.TotalSplashEvents)
	world.FluidSystem.SetSimulationCell(exit_floor + Vector3i(0, 5, 0), 1, 8)
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(exit_floor + Vector3i(0, 7, 0))).is_true()
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	assert_str(_id_at(world, tool, exit_floor + Vector3i.UP)).is_equal("Sand")
	assert_int(int(system.TotalWetEntries)).is_equal(entries_before + 1)
	assert_int(int(system.TotalWetExits)).is_equal(exits_before + 1)
	assert_int(int(system.TotalSplashEvents)).override_failure_message(
		"wet entry and exit should each play a splash sound").is_equal(splashes_before + 2)

	tool = null
	await Helper.dispose_world(self, world)


func test_falling_block_destroys_lifecrystal_like_vanilla_ai010() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 2, 5)
	_clear_box(tool, origin, 2, -1, 12, 2)
	_place(world, tool, origin, "Stone")
	_place(world, tool, origin + Vector3i.LEFT, "Stone")
	# Full vanilla 2x2 LifeCrystalBlock footprint: bottom-left anchor + 3 companion cells.
	var crystal_anchor := origin + Vector3i(-1, 4, 0)
	_place(world, tool, crystal_anchor, "LifeCrystalBlock")
	for offset in [Vector3i.RIGHT, Vector3i.UP, Vector3i.RIGHT + Vector3i.UP]:
		_place(world, tool, crystal_anchor + offset, "LifeCrystalBlockPart")
	var crystal_cells := [
		crystal_anchor, crystal_anchor + Vector3i.RIGHT,
		crystal_anchor + Vector3i.UP, crystal_anchor + Vector3i.RIGHT + Vector3i.UP,
	]
	for cell in crystal_cells:
		assert_str(_id_at(world, tool, cell)).is_equal("LifeCrystalBlock")

	var crystal_before := _fill_drop_count("LifeCrystal")
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	var sand_cell := origin + Vector3i(0, 8, 0)
	assert_bool(player.PlaceSelectedBlockAt(sand_cell)).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	var destroyed_before := int(system.TotalSandfallDestroyedBlocks)
	player.AdvanceFallingBlocksForTest(600)

	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	for cell in crystal_cells:
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"falling Sand should destroy the whole 2x2 LifeCrystalBlock in its path").is_equal("Air")
	assert_str(_id_at(world, tool, origin + Vector3i.UP)).override_failure_message(
		"Sand should continue through destroyed LifeCrystalBlock and land on floor").is_equal("Sand")
	assert_int(_fill_drop_count("LifeCrystal")).override_failure_message(
		"destroyed 2x2 LifeCrystalBlock should drop one LifeCrystal").is_equal(crystal_before + 1)
	assert_int(int(system.TotalSandfallDestroyedBlocks)).is_equal(destroyed_before + 1)

	tool = null
	await Helper.dispose_world(self, world)


func test_falling_block_smooths_top_slopes_but_not_bottom_or_platforms() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 2, 5)
	_clear_box(tool, origin, 8, -1, 12, 1)

	var stone := int(world.GetBlockModel("Stone"))
	var slope1_col := origin + Vector3i(0, 0, 0)
	var slope2_col := origin + Vector3i(2, 0, 0)
	var bottom_slope_col := origin + Vector3i(4, 0, 0)
	var platform_col := origin + Vector3i(6, 0, 0)
	var cols: Array[Vector3i] = [slope1_col, slope2_col, bottom_slope_col, platform_col]
	for col in cols:
		tool.set_voxel(col, stone)
	# Top slopes (shape 2/3) smooth to full Stone; bottom slope 4 remains; platform slope 2 remains.
	tool.set_voxel(slope1_col + Vector3i.UP, int(world.GetBlockModel("Stone", 2)))
	tool.set_voxel(slope2_col + Vector3i.UP, int(world.GetBlockModel("Stone", 3)))
	tool.set_voxel(bottom_slope_col + Vector3i.UP, int(world.GetBlockModel("Stone", 4)))
	tool.set_voxel(platform_col + Vector3i.UP, int(world.GetBlockModel("WoodPlatform", 2)))

	player.ClearMainInventory()
	player.GiveItem("SandBlock", 4)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	for col in cols:
		assert_bool(player.PlaceSelectedBlockAt(col + Vector3i(0, 5, 0))).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	var smoothed_before := int(system.TotalSmoothedSlopes)
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)

	for col in cols:
		assert_str(_id_at(world, tool, col + Vector3i(0, 2, 0))).override_failure_message(
			"falling Sand should settle directly above support at %s" % str(col)).is_equal("Sand")
	# Top slopes are now full Stone cubes with same block identity.
	for col in [slope1_col, slope2_col]:
		assert_str(_id_at(world, tool, col + Vector3i.UP)).is_equal("Stone")
		assert_int(int(world.GetVoxelShape(col + Vector3i.UP))).override_failure_message(
			"top slope support should smooth to full cube at %s" % str(col)).is_equal(0)
	# Bottom slope (shape 4) and platform slope (shape 2) are untouched.
	assert_int(int(world.GetVoxelShape(bottom_slope_col + Vector3i.UP))).is_equal(4)
	assert_str(_id_at(world, tool, bottom_slope_col + Vector3i.UP)).is_equal("Stone")
	assert_int(int(world.GetVoxelShape(platform_col + Vector3i.UP))).is_equal(2)
	assert_str(_id_at(world, tool, platform_col + Vector3i.UP)).is_equal("WoodPlatform")
	assert_int(int(system.TotalSmoothedSlopes)).override_failure_message(
		"only two non-platform top slopes should be smoothed").is_equal(smoothed_before + 2)

	tool = null
	await Helper.dispose_world(self, world)


func test_falling_block_fluid_splash_dust_matches_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 2, 5)
	_clear_box(tool, origin, 8, -1, 12, 1)

	var fluid_types: Array[int] = [1, 2, 3, 4] # Water, Lava, Honey, Shimmer
	var expected_dust_ids: Array[int] = [33, 35, 152, 308]
	var cols: Array[Vector3i] = []
	for i in range(4):
		var col := origin + Vector3i(i * 2, 0, 0)
		cols.append(col)
		_place(world, tool, col, "Stone")
		world.FluidSystem.SetSimulationCell(col + Vector3i(0, 4, 0), fluid_types[i], 8)

	player.ClearMainInventory()
	player.GiveItem("SandBlock", 4)
	assert_bool(player.SelectItemById("SandBlock")).is_true()
	for col in cols:
		assert_bool(player.PlaceSelectedBlockAt(col + Vector3i(0, 7, 0))).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	player.AdvanceFallingBlocksForTest(600)
	assert_int(player.ActiveFallingBlockCountForTest()).is_equal(0)
	for col in cols:
		assert_str(_id_at(world, tool, col + Vector3i.UP)).is_equal("Sand")

	# Each column enters and exits its single fluid cell: 2 bursts x 10 puffs per liquid.
	var counts := {}
	for node in get_tree().get_nodes_in_group("fluid_splash_dust"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		var dust_id := int(node.DustId)
		counts[dust_id] = int(counts.get(dust_id, 0)) + 1
		assert_int(int(node.PuffCount)).override_failure_message(
			"vanilla splash dust burst should have 10 puffs (dust %d)" % dust_id).is_equal(10)
		assert_bool(bool(node.UsesVanillaAtlas)).override_failure_message(
			"Dust.png atlas burst for dust %d" % dust_id).is_true()
	for expected in expected_dust_ids:
		assert_int(int(counts.get(expected, 0))).override_failure_message(
			"expected 2 entry+exit splash bursts for DustID %d (got %s)" % [expected, str(counts)]).is_equal(2)
	assert_int(int(system.TotalSplashDustBursts)).is_equal(8)
	assert_int(int(system.TotalSplashEvents)).is_equal(8)

	tool = null
	await Helper.dispose_world(self, world)


func test_suffocation_exact_capsule_and_halfblock_collision() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 3, -1, 8, 3)

	# Diagonal block cell corner: old capsule-bounding AABB overlapped, but exact vertical
	# capsule (radius 0.45/0.5 - 2px inset = 0.775 voxel) does not reach at dx=dz=0.6.
	var diag_cell := origin + Vector3i(1, 0, 1)
	_place(world, tool, diag_cell, "Sand")
	player.global_position = world.Terrain.to_global(Vector3(origin.x + 0.4, origin.y + 0.5, origin.z + 0.4))
	await get_tree().process_frame
	assert_bool(player.InSuffocatingBlockForTest).override_failure_message(
		"diagonal corner outside capsule radius must not suffocate").is_false()
	player.global_position = world.Terrain.to_global(Vector3(origin.x + 0.48, origin.y + 0.5, origin.z + 0.48))
	await get_tree().process_frame
	assert_bool(player.InSuffocatingBlockForTest).override_failure_message(
		"diagonal point inside capsule radius should suffocate").is_true()

	# Half block shape 1 occupies lower half [y, y+0.5]. Position capsule bottom above
	# y+0.5 but still overlapping a full block's upper half: half must not hurt, full must.
	_place(world, tool, diag_cell, "Air")
	var half_cell := origin
	tool.set_voxel(half_cell, int(world.GetBlockModel("Sand", 1)))
	player.global_position = world.Terrain.to_global(Vector3(half_cell.x + 0.5, half_cell.y + 2.0, half_cell.z + 0.5))
	await get_tree().process_frame
	assert_bool(player.InSuffocatingBlockForTest).override_failure_message(
		"half block lower half should not touch capsule bottom at +0.675").is_false()
	_place(world, tool, half_cell, "Sand")
	await get_tree().process_frame
	assert_bool(player.InSuffocatingBlockForTest).override_failure_message(
		"full block same cell should overlap capsule bottom at +0.675").is_true()

	tool = null
	await Helper.dispose_world(self, world)


func test_suffocation_life_regen_residual_damage_after_leaving() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 2, -1, 8, 2)
	_place(world, tool, origin, "Stone")
	var body_cell := origin + Vector3i.UP
	_place(world, tool, body_cell, "Sand")
	player.global_position = world.Terrain.to_global(
		Vector3(origin.x + 0.5, origin.y + 1.0, origin.z + 0.5)) + Vector3.UP * float(player.FeetOffsetY)
	await get_tree().process_frame
	player.Health = 100000
	player.HealthMax = 100000
	player.RemoveBuff("Suffocation")
	assert_bool(player.InSuffocatingBlockForTest).is_true()

	# Ticks 1..8: ticks 6..8 accumulate lifeRegenCount = -40/-80/-120, no damage yet.
	player.AdvanceTileSuffocationForTest(8)
	assert_int(int(player.Health)).is_equal(100000)
	# Leave with -120: tick 9 still has the one-tick buff active (-160), no damage yet.
	_place(world, tool, body_cell, "Air")
	player.AdvanceTileSuffocationForTest(1)
	assert_int(int(player.Health)).is_equal(100000)
	# Tick 10: buff expired, not suffocating, count -160 <= -120 -> damage
	# min(160/120,4)=1, count becomes -40 (residual retained).
	player.AdvanceTileSuffocationForTest(1)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"vanilla non-suffocating negative lifeRegenCount (-160) should deal 1 residual damage").is_equal(1)
	# Tick 11+: count -40 > -120, no further residual damage.
	player.AdvanceTileSuffocationForTest(60)
	assert_int(100000 - int(player.Health)).is_equal(1)
	assert_bool(player.HasBuff("Suffocation")).is_false()
	assert_int(int(player.SuffocationDelayTicks)).is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_spawns_falls_and_matches_vanilla_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = world.SoundManagerNode
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -6, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1
	player.ClearMainInventory()

	# Blue cracked brick 481 -> projectile 736, dust 275. Place a platform above the
	# stone floor: debris 736..738 is NOT in FallingBlockDoesNotFallThroughPlatforms,
	# so it falls through the platform and dies on the stone floor below.
	var brick_cell := origin
	var platform_cell := origin + Vector3i(0, -2, 0)
	var floor_cell := origin + Vector3i(0, -4, 0)
	_place(world, tool, floor_cell, "Stone")
	_place(world, tool, platform_cell, "WoodPlatform")
	_place(world, tool, brick_cell, "CrackedBlueBrick")
	var dust_before := get_tree().get_nodes_in_group("mining_dust").size()
	assert_bool(player.HitVoxelWithTool(brick_cell, "CopperPickaxe")).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	assert_int(int(player.ActiveFallingBlockCountForTest())).is_equal(0)
	assert_int(int(system.TotalSpawnedDebris)).is_equal(1)
	assert_int(int(system.LastDebrisProjectileId)).is_equal(736)
	assert_str(str(system.ActiveDebrisBlockIdForTest(0))).is_equal("CrackedBlueBrick")
	assert_int(int(system.ActiveDebrisProjectileIdForTest(0))).is_equal(736)
	assert_int(int(system.ActiveDebrisTileIdForTest(0))).is_equal(481)
	assert_bool(system.ActiveDebrisSpawnCellForTest(0) == brick_cell).is_true()
	var spawn_y := float(system.ActiveDebrisYForTest(0))
	assert_float(float(system.ActiveDebrisVelocityVoxelsPerTickForTest(0))).override_failure_message(
		"initial projectile velocity is vanilla 0.41 px/tick").is_equal_approx(0.025625, 0.0001)
	player.AdvanceFallingBlocksForTest(1)
	assert_float(float(system.ActiveDebrisVelocityVoxelsPerTickForTest(0))).override_failure_message(
		"first AI_010 tick adds 0.41 px/tick gravity -> 0.82 px/tick").is_equal_approx(0.05125, 0.0001)
	assert_float(float(system.ActiveDebrisYForTest(0))).is_less(spawn_y)
	assert_float(float(system.LastDebrisVelocityVoxelsPerTick)).is_equal_approx(0.05125, 0.0001)

	var impacts_before := int(system.TotalDebrisTileImpacts)
	var spatial_before := int(sm.SpatialPlayedCount)
	var cracked_drops_before_impact := _fill_drop_count("CrackedBlueBrick")
	player.AdvanceFallingBlocksForTest(120)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_int(int(system.TotalDebrisTileImpacts)).is_equal(impacts_before + 1)
	assert_int(int(system.LastDebrisDustId)).is_equal(275)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_127")
	assert_bool(system.LastDebrisImpactCell == floor_cell + Vector3i.UP).override_failure_message(
		"debris must pass through the platform and die on the stone floor top cell").is_true()
	assert_str(_id_at(world, tool, platform_cell)).is_equal("WoodPlatform")
	var dust_nodes := get_tree().get_nodes_in_group("mining_dust")
	assert_int(dust_nodes.size()).is_equal(dust_before + 2)
	var last_dust = dust_nodes[dust_nodes.size() - 1]
	assert_int(int(last_dust.DustId)).is_equal(275)
	assert_int(int(last_dust.PuffCount)).is_equal(3)
	assert_int(_fill_drop_count("CrackedBlueBrick")).is_equal(cracked_drops_before_impact)

	# Green 482 -> projectile 737, dust 276.
	var green_cell := origin + Vector3i(2, 0, 0)
	var green_floor := origin + Vector3i(2, -4, 0)
	_place(world, tool, green_floor, "Stone")
	_place(world, tool, green_cell, "CrackedGreenBrick")
	dust_before = get_tree().get_nodes_in_group("mining_dust").size()
	assert_bool(player.HitVoxelWithTool(green_cell, "CopperPickaxe")).is_true()
	assert_int(int(system.LastDebrisProjectileId)).is_equal(737)
	assert_str(str(system.ActiveDebrisBlockIdForTest(0))).is_equal("CrackedGreenBrick")
	spatial_before = int(sm.SpatialPlayedCount)
	player.AdvanceFallingBlocksForTest(120)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_int(int(system.LastDebrisDustId)).is_equal(276)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_127")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	dust_nodes = get_tree().get_nodes_in_group("mining_dust")
	assert_int(dust_nodes.size()).is_equal(dust_before + 2)
	last_dust = dust_nodes[dust_nodes.size() - 1]
	assert_int(int(last_dust.DustId)).is_equal(276)
	assert_int(int(last_dust.PuffCount)).is_equal(3)

	# Pink 483 -> projectile 738, dust 277.
	var pink_cell := origin + Vector3i(4, 0, 0)
	var pink_floor := origin + Vector3i(4, -4, 0)
	_place(world, tool, pink_floor, "Stone")
	_place(world, tool, pink_cell, "CrackedPinkBrick")
	dust_before = get_tree().get_nodes_in_group("mining_dust").size()
	assert_bool(player.HitVoxelWithTool(pink_cell, "CopperPickaxe")).is_true()
	assert_int(int(system.LastDebrisProjectileId)).is_equal(738)
	assert_str(str(system.ActiveDebrisBlockIdForTest(0))).is_equal("CrackedPinkBrick")
	spatial_before = int(sm.SpatialPlayedCount)
	player.AdvanceFallingBlocksForTest(120)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_int(int(system.LastDebrisDustId)).is_equal(277)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_127")
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	dust_nodes = get_tree().get_nodes_in_group("mining_dust")
	assert_int(dust_nodes.size()).is_equal(dust_before + 2)
	last_dust = dust_nodes[dust_nodes.size() - 1]
	assert_int(int(last_dust.DustId)).is_equal(277)
	assert_int(int(last_dust.PuffCount)).is_equal(3)
	assert_int(int(system.TotalSpawnedDebris)).is_equal(3)
	assert_int(int(system.TotalDebrisTileImpacts)).is_equal(3)
	player.CrackedBrickCascadeRollOverrideForTest = -1

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_breaks_cracked_brick_below_with_half_chance() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -6, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1

	# Roll 0: top blue cracked brick's debris (736) kills on the green cracked brick
	# directly below -> 50% branch breaks it via KillTile (default noItem:false drops
	# CrackedGreenBrick in the world) and spawns green debris 737.
	var top_break := origin
	var below_break := origin + Vector3i(0, -1, 0)
	_place(world, tool, origin + Vector3i(0, -4, 0), "Stone")
	_place(world, tool, below_break, "CrackedGreenBrick")
	_place(world, tool, top_break, "CrackedBlueBrick")
	var green_drops_before := _fill_drop_count("CrackedGreenBrick")
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(top_break, "CopperPickaxe")).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	system.DebrisBelowBreakRollOverrideForTest = 0
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	assert_int(int(system.ActiveDebrisProjectileIdForTest(0))).is_equal(736)
	player.AdvanceFallingBlocksForTest(3)
	assert_str(_id_at(world, tool, below_break)).override_failure_message(
		"debris 736 must break the cracked brick below when Next(2)==0").is_equal("Air")
	assert_int(int(system.TotalDebrisBrickBreaks)).is_equal(1)
	assert_int(_fill_drop_count("CrackedGreenBrick")).is_equal(green_drops_before + 1)
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	assert_int(int(system.ActiveDebrisProjectileIdForTest(0))).is_equal(737)
	assert_str(str(system.ActiveDebrisBlockIdForTest(0))).is_equal("CrackedGreenBrick")
	assert_bool(system.ActiveDebrisSpawnCellForTest(0) == below_break).is_true()
	var green_drops_after_break := _fill_drop_count("CrackedGreenBrick")
	player.AdvanceFallingBlocksForTest(120)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_int(int(system.LastDebrisDustId)).is_equal(276)
	assert_int(_fill_drop_count("CrackedGreenBrick")).is_equal(green_drops_after_break)

	# Roll 1: same vertical pair but the 50% roll fails; pink below survives and no
	# dropped item spawns. Top blue debris dies on it and leaves no active entity.
	var top_save := origin + Vector3i(3, 0, 0)
	var below_save := top_save + Vector3i(0, -1, 0)
	_place(world, tool, top_save + Vector3i(0, -4, 0), "Stone")
	_place(world, tool, below_save, "CrackedPinkBrick")
	_place(world, tool, top_save, "CrackedBlueBrick")
	var pink_drops_before := _fill_drop_count("CrackedPinkBrick")
	var breaks_before := int(system.TotalDebrisBrickBreaks)
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(top_save, "CopperPickaxe")).is_true()
	system.DebrisBelowBreakRollOverrideForTest = 1
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	player.AdvanceFallingBlocksForTest(10)
	assert_str(_id_at(world, tool, below_save)).override_failure_message(
		"debris below-brick Next(2) roll 1 must save the cracked brick").is_equal("CrackedPinkBrick")
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_int(int(system.TotalDebrisBrickBreaks)).is_equal(breaks_before)
	assert_int(_fill_drop_count("CrackedPinkBrick")).is_equal(pink_drops_before)
	system.DebrisBelowBreakRollOverrideForTest = -1
	player.CrackedBrickCascadeRollOverrideForTest = -1

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_network_client_is_visual_only() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -6, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1

	# Client visual-only debris 736 from host RPC must fall, play its kill effects,
	# and never mutate a cracked brick directly below (host sends that tile edit).
	var top_cell := origin
	var below_cell := origin + Vector3i.DOWN
	_place(world, tool, origin + Vector3i(0, -4, 0), "Stone")
	_place(world, tool, below_cell, "CrackedGreenBrick")
	world.Network.SetForceClientModeForTest(true)
	var received_before := int(world.Network.CrackedBrickDebrisPacketsReceived)
	world.Network.ClientCrackedBrickDebrisSpawned(top_cell, 481)
	assert_int(int(world.Network.CrackedBrickDebrisPacketsReceived)).is_equal(received_before + 1)
	var system: Node = world.get_node("FallingBlockSystem")
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	assert_int(int(system.ActiveDebrisProjectileIdForTest(0))).is_equal(736)
	system.DebrisBelowBreakRollOverrideForTest = 0
	var spatial_before := int(world.SoundManagerNode.SpatialPlayedCount)
	player.AdvanceFallingBlocksForTest(120)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_str(_id_at(world, tool, below_cell)).override_failure_message(
		"client visual debris must not break the cracked brick below").is_equal("CrackedGreenBrick")
	assert_int(int(system.TotalDebrisBrickBreaks)).is_equal(0)
	assert_int(_fill_drop_count("CrackedGreenBrick")).is_equal(0)
	assert_int(int(world.SoundManagerNode.SpatialPlayedCount)).is_equal(spatial_before + 1)
	assert_str(str(world.SoundManagerNode.LastSpatialSound)).is_equal("Item_127")
	# Invalid projectile tile IDs are ignored by the client receive handler.
	world.Network.ClientCrackedBrickDebrisSpawned(top_cell, 123)
	assert_int(int(world.Network.CrackedBrickDebrisPacketsReceived)).is_equal(received_before + 1)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	system.DebrisBelowBreakRollOverrideForTest = -1
	player.CrackedBrickCascadeRollOverrideForTest = -1
	world.Network.SetForceClientModeForTest(false)

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_top_slope_contact_height() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -4, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1

	# Top slope shape2 descends toward +X; shape3 descends toward -X. Debris must
	# contact at 13/16 top, slide along the wedge instead of dying, then fall at the
	# low edge and die on the floor below the downhill neighbor cell.
	var system: Node = null
	for shape in [2, 3]:
		var downhill := 1 if int(shape) == 2 else -1
		var brick_cell := origin + Vector3i((int(shape) - 2) * 2, 0, 0)
		var slope_cell := brick_cell + Vector3i.DOWN
		tool.set_voxel(slope_cell, int(world.GetBlockModel("Stone", int(shape))))
		_place(world, tool, slope_cell + Vector3i.DOWN, "Stone")
		_place(world, tool, slope_cell + Vector3i(downhill, -1, 0), "Stone")
		_place(world, tool, brick_cell, "CrackedBlueBrick")
		player.ClearMainInventory()
		assert_bool(player.HitVoxelWithTool(brick_cell, "CopperPickaxe")).is_true()
		system = world.get_node("FallingBlockSystem")
		system.DebrisBelowBreakRollOverrideForTest = 1
		assert_int(int(system.ActiveDebrisCount)).is_equal(1)
		player.AdvanceFallingBlocksForTest(8)
		assert_bool(bool(system.ActiveDebrisOnSlopeForTest(0))).override_failure_message(
			"shape %d debris should be sliding on the slope" % int(shape)).is_true()
		var slide_x := float(system.ActiveDebrisXForTest(0))
		if int(shape) == 2:
			assert_float(slide_x).override_failure_message(
				"shape2 must slide toward +X").is_greater(float(brick_cell.x) + 0.55)
		else:
			assert_float(slide_x).override_failure_message(
				"shape3 must slide toward -X").is_less(float(brick_cell.x) + 0.45)
		player.AdvanceFallingBlocksForTest(120)
		assert_int(int(system.ActiveDebrisCount)).is_equal(0)
		var exit_x := float(slope_cell.x) + (1.3125 if int(shape) == 2 else -0.3125)
		var impact_x := float(system.LastDebrisImpactX)
		if int(shape) == 2:
			assert_float(impact_x).override_failure_message(
				"shape2 debris must keep horizontal velocity after exiting slope").is_greater(exit_x + 0.02)
			assert_float(impact_x).is_less(exit_x + 0.26)
		else:
			assert_float(impact_x).override_failure_message(
				"shape3 debris must keep horizontal velocity after exiting slope").is_less(exit_x - 0.02)
			assert_float(impact_x).is_greater(exit_x - 0.26)
		var expected_y := float(slope_cell.y) + 0.3125
		assert_float(float(system.LastDebrisImpactY)).override_failure_message(
			"shape %d debris should land on the low-side floor after sliding" % int(shape)).is_equal_approx(expected_y, 0.001)
	system.DebrisBelowBreakRollOverrideForTest = -1
	player.CrackedBrickCascadeRollOverrideForTest = -1

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_late_join_snapshot_restores_inflight_state() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -6, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1

	# Host spawns in-flight debris, captures full late-join snapshot.
	var brick_cell := origin
	_place(world, tool, brick_cell, "CrackedBlueBrick")
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(brick_cell, "CopperPickaxe")).is_true()
	player.AdvanceFallingBlocksForTest(1)
	var system: Node = world.get_node("FallingBlockSystem")
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	var host_y := float(system.ActiveDebrisYForTest(0))
	var snapshot_json := str(world.Network.CaptureWiringSnapshotForTest())
	var parsed = JSON.parse_string(snapshot_json)
	assert_object(parsed).is_not_null()
	var debris_entries: Array = []
	if parsed is Dictionary:
		debris_entries = parsed.get("Debris", [])
	assert_int(debris_entries.size()).override_failure_message(
		"late-join snapshot JSON must include active debris 736..738").is_equal(1)
	if debris_entries.size() > 0:
		var entry: Dictionary = debris_entries[0]
		assert_int(int(entry.get("TileId", -1))).is_equal(481)
		assert_float(float(entry.get("YPos", 0.0))).is_equal_approx(host_y, 0.001)

	# Client receives full snapshot and restores exact in-flight state; then dies
	# on a cracked brick below without mutating world state.
	var below_cell := origin + Vector3i.DOWN
	_place(world, tool, below_cell, "CrackedGreenBrick")
	world.Network.SetForceClientModeForTest(true)
	var received_before := int(world.Network.WiringSnapshotPacketsReceived)
	world.Network.ClientWiringSnapshot(snapshot_json)
	assert_int(int(world.Network.WiringSnapshotPacketsReceived)).is_equal(received_before + 1)
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	assert_int(int(system.ActiveDebrisProjectileIdForTest(0))).is_equal(736)
	assert_float(float(system.ActiveDebrisYForTest(0))).is_equal_approx(host_y, 0.001)
	system.DebrisBelowBreakRollOverrideForTest = 0
	player.AdvanceFallingBlocksForTest(60)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	assert_str(_id_at(world, tool, below_cell)).override_failure_message(
		"late-join visual debris must not break client-side cracked brick").is_equal("CrackedGreenBrick")
	assert_int(int(system.TotalDebrisBrickBreaks)).is_equal(0)

	# A new full snapshot without Debris clears stale client visual debris.
	system.SpawnNetworkCrackedBrickDebris(origin, 482)
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	world.Network.ClientWiringSnapshot("{\"Wires\":[],\"Devices\":[],\"InactiveBlocks\":[],\"Debris\":[]}")
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	system.DebrisBelowBreakRollOverrideForTest = -1
	player.CrackedBrickCascadeRollOverrideForTest = -1
	world.Network.SetForceClientModeForTest(false)

	tool = null
	await Helper.dispose_world(self, world)


func test_cracked_brick_debris_slope_side_collision_kills_on_wall() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 16, 5)
	_clear_box(tool, origin, 8, -4, 10, 2)
	player.CrackedBrickCascadeRollOverrideForTest = 1

	# Shape2 slope with a solid wall adjacent at its downhill +X side: debris slides
	# into the wall side and is destroyed before reaching the low edge of the slope.
	var brick_cell := origin
	var slope_cell := origin + Vector3i.DOWN
	var wall_cell := slope_cell + Vector3i.RIGHT
	tool.set_voxel(slope_cell, int(world.GetBlockModel("Stone", 2)))
	tool.set_voxel(wall_cell, int(world.GetBlockModel("Stone")))
	_place(world, tool, brick_cell, "CrackedBlueBrick")
	player.ClearMainInventory()
	assert_bool(player.HitVoxelWithTool(brick_cell, "CopperPickaxe")).is_true()
	var system: Node = world.get_node("FallingBlockSystem")
	system.DebrisBelowBreakRollOverrideForTest = 1
	assert_int(int(system.ActiveDebrisCount)).is_equal(1)
	player.AdvanceFallingBlocksForTest(40)
	assert_int(int(system.ActiveDebrisCount)).is_equal(0)
	var impact_x := float(system.LastDebrisImpactX)
	assert_float(impact_x).override_failure_message(
		"debris should die on the adjacent wall side while sliding").is_less(float(slope_cell.x) + 1.0)
	assert_float(impact_x).is_greater(float(slope_cell.x) + 0.55)
	assert_str(_id_at(world, tool, wall_cell)).is_equal("Stone")
	system.DebrisBelowBreakRollOverrideForTest = -1
	player.CrackedBrickCascadeRollOverrideForTest = -1

	tool = null
	await Helper.dispose_world(self, world)
