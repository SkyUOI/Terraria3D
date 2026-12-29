extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"

# TASK-0030/0032 runtime for vanilla thorn hazards:
# - TouchDamageImmediate 32=10, 69=17, 352=10, 655=100 with Main.DamageVar ±15%/luck
#   (ApplyTouchDamage passes 0 - luck), 40/20-tick TileContactDamage cooldown,
#   TouchDamageDestroyTile break, no item drop, no general-invincibility leak.
# - Main.tileLavaDeath removes all four thorn tiles in simulated and static lava.
# - PlanteraThorns (655) auto-destroy without an active Plantera NPC (group boss).
# - For-the-Worthy Plantera hooks spawn 3-5 x 15-30 thorns in empty cells on arrival;
#   lines stay in one vertical 3D plane (XY or YZ) preserving vanilla direction logic.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	world.Thorns.SimulationEnabled = false
	player.Health = 100000
	player.HealthMax = 100000
	player.Godmode = false
	player.LuckOverrideForTest = 0.0
	player.DamageVarFirstRollOverrideForTest = 0
	player.DamageVarBonusRollOverrideForTest = 0
	player.set_physics_process(false)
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

func _player_center_in_cell(world: Node, player: CharacterBody3D, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y, cell.z + 0.5)) + Vector3.UP * float(player.FeetOffsetY)

func test_thorn_touch_damage_destroy_and_cooldown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 4, -1, 8, 4)
	player.ClearMainInventory()

	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Test baseline requires zero defense for exact TouchDamageImmediate assertions").is_equal(0)
	var body_cell := origin + Vector3i(0, 2, 0)
	var cases := [
		["CorruptThorns", 10],
		["JungleThorns", 17],
		["CrimsonThorns", 10],
		["PlanteraThorns", 100],
	]
	for entry in cases:
		var thorn_id := str(entry[0])
		var expected_damage := int(entry[1])
		world.SetVoxelForTest(body_cell, thorn_id)
		assert_str(_id_at(world, tool, body_cell)).is_equal(thorn_id)
		player.global_position = _player_center_in_cell(world, player, body_cell)
		await get_tree().process_frame
		player.ResetTileContactCooldownForTest()
		var hp_before := int(player.Health)
		var events_before := int(player.TileContactDamageEvents)
		var destroyed_before := int(player.ThornsDestroyedByTouch)
		player.AdvanceThornContactForTest(1)
		assert_int(hp_before - int(player.Health)).override_failure_message(
			"%s must deal TouchDamageImmediate %d" % [thorn_id, expected_damage]).is_equal(expected_damage)
		assert_int(int(player.TileContactDamageEvents)).is_equal(events_before + 1)
		assert_int(int(player.ThornsDestroyedByTouch)).is_equal(destroyed_before + 1)
		assert_str(_id_at(world, tool, body_cell)).override_failure_message(
			"TouchDamageDestroyTile must break " + thorn_id).is_equal("Air")
		assert_bool(world.HasRecordedVoxelEditForTest(body_cell)).is_true()
		assert_int(int(player.TileContactCooldownTicks)).is_equal(40)
		assert_float(float(player.InvincibilityTimeRemaining)).is_equal(0.0)

	# TileContactDamage cooldown: second overlapping thorn still breaks but deals no damage
	# until 40 ticks elapse; then a third thorn damages again.
	var lower := origin + Vector3i(0, 2, 2)
	var upper := origin + Vector3i(0, 3, 2)
	world.SetVoxelForTest(lower, "JungleThorns")
	world.SetVoxelForTest(upper, "JungleThorns")
	player.global_position = _player_center_in_cell(world, player, lower)
	await get_tree().process_frame
	player.ResetTileContactCooldownForTest()
	var hp_start := int(player.Health)
	var touch_events := int(player.TileContactDamageEvents)
	player.AdvanceThornContactForTest(1)
	assert_int(hp_start - int(player.Health)).is_equal(17)
	assert_str(_id_at(world, tool, lower)).is_equal("Air")
	assert_str(_id_at(world, tool, upper)).is_equal("JungleThorns")
	player.AdvanceThornContactForTest(1)
	assert_int(int(player.TileContactDamageEvents)).is_equal(touch_events + 1)
	assert_str(_id_at(world, tool, upper)).is_equal("Air")
	player.AdvanceThornContactForTest(39)
	world.SetVoxelForTest(lower, "JungleThorns")
	player.AdvanceThornContactForTest(1)
	assert_int(int(player.TileContactDamageEvents)).is_equal(touch_events + 2)
	assert_str(_id_at(world, tool, lower)).is_equal("Air")

	# Non-thorn hazard / empty around player must not hurt or alter.
	player.ResetTileContactCooldownForTest()
	var h_before := int(player.Health)
	world.SetVoxelForTest(lower, "TallGrass")
	player.AdvanceThornContactForTest(1)
	assert_int(int(player.Health)).is_equal(h_before)
	assert_str(_id_at(world, tool, lower)).is_equal("TallGrass")

	# Main.DamageVar ±15% and luck: ApplyTouchDamage passes (0 - player.Luck) as luck.
	# player luck +1 => DamageVar luck -1 => negative proc may keep the lower roll (8).
	# player luck -0.7 (cap) => DamageVar luck +0.7 => positive proc may keep the higher roll (12).
	var variance_cases := [
		[0.0, 15, -15, 0.0, 12, "zero luck +15% rounds 11.5 to 12"],
		[0.0, -15, 15, 0.0, 8, "zero luck -15% rounds 8.5 to 8"],
		[1.0, 15, -15, 0.0, 8, "positive player luck reduces thorn damage"],
		[-0.7, -15, 15, 0.0, 12, "negative player luck increases thorn damage"],
		[0.4, 15, -15, 0.5, 12, "missed negative luck proc keeps first roll"],
	]
	for entry in variance_cases:
		player.LuckOverrideForTest = float(entry[0])
		player.DamageVarFirstRollOverrideForTest = int(entry[1])
		player.DamageVarBonusRollOverrideForTest = int(entry[2])
		player.DamageVarLuckProcOverrideForTest = float(entry[3])
		world.SetVoxelForTest(body_cell, "CorruptThorns")
		player.global_position = _player_center_in_cell(world, player, body_cell)
		await get_tree().process_frame
		player.ResetTileContactCooldownForTest()
		var before := int(player.Health)
		player.AdvanceThornContactForTest(1)
		assert_int(before - int(player.Health)).override_failure_message(
			str(entry[5])).is_equal(int(entry[4]))
	player.LuckOverrideForTest = 0.0
	player.DamageVarFirstRollOverrideForTest = 0
	player.DamageVarBonusRollOverrideForTest = 0
	player.DamageVarLuckProcOverrideForTest = NAN

	await Helper.dispose_world(self, world)

func test_thorn_lava_death_simulation_static_and_water_control() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 5, -1, 8, 5)

	# Simulation lava cells: ThornHazardSystem detects before FluidSystem prunes; all four
	# thorn TileIDs are in Main.tileLavaDeath.
	var lava_cells := [
		origin + Vector3i(-2, 2, 0), origin + Vector3i(-1, 2, 0),
		origin + Vector3i(0, 2, 0), origin + Vector3i(1, 2, 0),
	]
	var lava_ids := ["CorruptThorns", "JungleThorns", "CrimsonThorns"]
	for i in range(lava_ids.size()):
		var cell: Vector3i = lava_cells[i]
		world.SetVoxelForTest(cell, str(lava_ids[i]))
		world.FluidSystem.SetSimulationCell(cell, 2, 8)
		var removals_before := int(world.Thorns.TotalLavaThornRemovals)
		world.Thorns.StepWorldTickForTest()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"Lava must destroy " + str(lava_ids[i])).is_equal("Air")
		assert_int(int(world.Thorns.TotalLavaThornRemovals)).is_equal(removals_before + 1)
		world.FluidSystem.ClearSimulation()

	# PlanteraThorns lava death requires an active Plantera so the earlier
	# no-Plantera self-destroy rule does not claim the removal.
	var plantera = world.SpawnManager.SpawnBossAt("Plantera",
		world.Terrain.to_global(Vector3(origin + Vector3i(0, 20, 0))))
	await get_tree().physics_frame
	assert_object(plantera).override_failure_message("Plantera failed to spawn for lava test").is_not_null()
	if plantera != null:
		var plantera_lava_cell: Vector3i = lava_cells[3]
		world.SetVoxelForTest(plantera_lava_cell, "PlanteraThorns")
		world.FluidSystem.SetSimulationCell(plantera_lava_cell, 2, 8)
		var plantera_lava_before := int(world.Thorns.TotalLavaThornRemovals)
		world.Thorns.StepWorldTickForTest()
		assert_str(_id_at(world, tool, plantera_lava_cell)).is_equal("Air")
		assert_int(int(world.Thorns.TotalLavaThornRemovals)).is_equal(plantera_lava_before + 1)
		world.FluidSystem.ClearSimulation()

	# FluidSystem simulation tick also resolves lava/thorn collision synchronously before prune.
	var sync_cell := origin + Vector3i(2, 2, 0)
	world.SetVoxelForTest(sync_cell, "JungleThorns")
	world.FluidSystem.SetSimulationCell(sync_cell, 2, 8)
	var sync_before := int(world.Thorns.TotalLavaThornRemovals)
	world.FluidSystem.RunSimulationSteps(1)
	assert_str(_id_at(world, tool, sync_cell)).is_equal("Air")
	assert_int(int(world.Thorns.TotalLavaThornRemovals)).is_equal(sync_before + 1)
	world.FluidSystem.ClearSimulation()

	# Static lava volume contact.
	var volume_cell := origin + Vector3i(-2, 3, 2)
	var volume_center: Vector3 = world.Terrain.to_global(Vector3(volume_cell) + Vector3.ONE * 0.5)
	world.FluidSystem.AddFluidBox("ThornLavaTest", 2, volume_center, Vector3(2.0, 2.0, 2.0))
	world.SetVoxelForTest(volume_cell, "CrimsonThorns")
	var vol_before := int(world.Thorns.TotalLavaThornRemovals)
	world.Thorns.StepWorldTickForTest()
	assert_str(_id_at(world, tool, volume_cell)).is_equal("Air")
	assert_int(int(world.Thorns.TotalLavaThornRemovals)).is_equal(vol_before + 1)

	# Water is not lava: thorn survives both static/step and simulation contact checks.
	var water_cell := origin + Vector3i(3, 2, 2)
	world.SetVoxelForTest(water_cell, "JungleThorns")
	world.FluidSystem.SetSimulationCell(water_cell, 1, 8)
	world.Thorns.StepWorldTickForTest()
	assert_str(_id_at(world, tool, water_cell)).is_equal("JungleThorns")
	world.FluidSystem.ClearSimulation()

	await Helper.dispose_world(self, world)

func test_plantera_thorns_planar_direction_mapping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 16, -17, 17, 16)
	var spawn_cell := origin + Vector3i(0, 8, 0)
	var spawn_world: Vector3 = world.Terrain.to_global(Vector3(spawn_cell) + Vector3.ONE * 0.5)
	var saw_xy_plane := false
	var saw_yz_plane := false
	var saw_vertical_step := false
	var saw_horizontal_step := false
	for seed in range(1, 33):
		_clear_box(tool, origin, 16, -17, 17, 16)
		var spawned := int(world.Thorns.SpawnPlanteraThornsAtForTest(spawn_world, 1, 15, seed))
		var raw: Array = Array(world.Thorns.GetLastSpawnedPlanteraThornsForTest())
		assert_int(raw.size()).override_failure_message(
			"last-spawned test list must match placed count").is_equal(spawned)
		assert_int(spawned).override_failure_message(
			"single 15-cell line must place at least one cell").is_greater_equal(1)
		var cells: Array = []
		for item in raw:
			var parts := str(item).split(",")
			cells.append(Vector3i(int(parts[0]), int(parts[1]), int(parts[2])))
		var same_x := true
		var same_z := true
		var has_vertical := false
		var has_horizontal := false
		for cell in cells:
			if cell.x != spawn_cell.x:
				same_x = false
			if cell.z != spawn_cell.z:
				same_z = false
			if cell.y != spawn_cell.y:
				has_vertical = true
			if cell.x != spawn_cell.x or cell.z != spawn_cell.z:
				has_horizontal = true
		assert_bool(same_x or same_z).override_failure_message(
			"PlanteraThorns line must remain in one vertical plane (seed %d cells %s)" % [seed, str(cells)]).is_true()
		assert_bool(has_vertical or has_horizontal).override_failure_message(
			"PlanteraThorns line should leave the origin cell (seed %d cells %s)" % [seed, str(cells)]).is_true()
		# A vertical-only line (no 1/5 switch yet) lies in both vertical planes; count it for
		# neither plane until it makes a horizontal move along X or Z.
		if same_z and not same_x:
			saw_xy_plane = true
		if same_x and not same_z:
			saw_yz_plane = true
		if has_vertical:
			saw_vertical_step = true
		if has_horizontal:
			saw_horizontal_step = true
	assert_bool(saw_xy_plane).override_failure_message(
		"PlanteraThorns must be able to use the vertical XY plane").is_true()
	assert_bool(saw_yz_plane).override_failure_message(
		"PlanteraThorns must be able to use the vertical YZ plane").is_true()
	assert_bool(saw_vertical_step).override_failure_message(
		"PlanteraThorns must include vertical movement").is_true()
	assert_bool(saw_horizontal_step).override_failure_message(
		"PlanteraThorns must include horizontal movement after switches").is_true()
	await Helper.dispose_world(self, world)

func test_plantera_thorns_despawn_spawner_and_worthy_hook_delivery() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 5)
	_clear_box(tool, origin, 16, -17, 17, 16)

	# Deterministic 3-line x 15-cell PlanteraThorns spawner in empty space.
	var spawn_cell := origin + Vector3i(0, 8, 0)
	var spawn_world: Vector3 = world.Terrain.to_global(Vector3(spawn_cell) + Vector3.ONE * 0.5)
	var spawned := int(world.Thorns.SpawnPlanteraThornsAtForTest(spawn_world, 3, 15, 12345))
	# Every line starts at the same hook cell; the first line fills it and each of the
	# 3 lines advances up to 14 more empty cells (origin shared, overlaps skipped).
	assert_int(spawned).override_failure_message(
		"3 empty-space lines of length 15 must place 1 shared origin + up to 42 cells").is_between(1, 43)
	assert_str(_id_at(world, tool, spawn_cell)).override_failure_message(
		"PlanteraThorns line starts at the hook cell").is_equal("PlanteraThorns")
	assert_int(int(world.Thorns.TrackedPlanteraThornCount)).is_equal(spawned)
	# No active Plantera -> 655 self-destroys on the next world tick.
	var auto_before := int(world.Thorns.TotalPlanteraThornsAutoRemoved)
	world.Thorns.StepWorldTickForTest()
	assert_str(_id_at(world, tool, spawn_cell)).is_equal("Air")
	assert_int(int(world.Thorns.TotalPlanteraThornsAutoRemoved)).is_equal(auto_before + spawned)
	assert_int(int(world.Thorns.TrackedPlanteraThornCount)).is_equal(0)

	# With an active Plantera alive, 655 persists; when Plantera dies it self-destroys.
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)
	var plantera = world.SpawnManager.SpawnBossAt("Plantera", pc + Vector3(0.0, 8.0, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(plantera).override_failure_message("Plantera failed to spawn").is_not_null()
	if plantera == null:
		await Helper.dispose_world(self, world)
		return
	var alive_cell := origin + Vector3i(4, 8, 0)
	world.SetVoxelForTest(alive_cell, "PlanteraThorns")
	world.Thorns.StepWorldTickForTest()
	assert_str(_id_at(world, tool, alive_cell)).override_failure_message(
		"PlanteraThorns must persist while Plantera (NPC 262) is alive").is_equal("PlanteraThorns")
	plantera.TakeDamage(99999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	world.Thorns.StepWorldTickForTest()
	assert_str(_id_at(world, tool, alive_cell)).override_failure_message(
		"PlanteraThorns must die when no active Plantera exists").is_equal("Air")

	# For the Worthy: Plantera hooks spawn thorns on arrival (localAI[3] trigger).
	world.SetSpecialSeedFlagsForTest(false, true, false)
	var worthy = world.SpawnManager.SpawnBossAt("Plantera", pc + Vector3(0.0, 8.0, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(worthy).override_failure_message("For-the-Worthy Plantera failed to spawn").is_not_null()
	if worthy != null:
		Engine.time_scale = 3.0
		var saw_hook_spawn := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(worthy.PlanteraThornsSpawned) > 0 and int(world.Thorns.TrackedPlanteraThornCount) > 0:
				saw_hook_spawn = true
				break
		Engine.time_scale = 1.0
		world.SetSpecialSeedFlagsForTest(false, false, false)
		assert_bool(saw_hook_spawn).override_failure_message(
			"For-the-Worthy Plantera hook arrival should spawn PlanteraThorns (spawned=%d tracked=%d)" % [
				int(worthy.PlanteraThornsSpawned), int(world.Thorns.TrackedPlanteraThornCount)]).is_true()
		# Boss death cleanup removes all hook-spawned thorns.
		worthy.TakeDamage(99999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		world.Thorns.StepWorldTickForTest()
		assert_int(int(world.Thorns.TrackedPlanteraThornCount)).is_equal(0)
	else:
		world.SetSpecialSeedFlagsForTest(false, false, false)

	await Helper.dispose_world(self, world)
