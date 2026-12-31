class_name TestFluidParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-FLUID-PARITY (vanilla Liquid.cs / Player.cs liquid rules):
# 1. Liquid merge table (Water+Lava=Obsidian 56, Water+Honey=HoneyBlock 229,
#    Lava+Honey=CrispyHoneyBlock 230, any liquid+Shimmer=ShimmerBlock 659), Shimmer (type 4)
#    static volumes, falling and same-cell/tick contact solidification.
# 2. 3D cellular flow: free fall, symmetric horizontal equalization, volume conservation for
#    all four liquids, isolated two-cell leveling, and Empty Bucket scoop threshold/Shimmer refusal.
# 3. Player liquid rules: 7-tick breath drain + 2-HP drowning, air/Gills recovery, 80-damage
#    lava contact with 7s (420-tick) cooldown + On Fire!, Obsidian Skin immunity, honey regen,
#    bucket fill/pour/Bottomless/Shimmer interactions.
# 4. Vanilla liquid jump control (Player.Update/controlJump): fresh press only, grounded or
#    Flipper (accFlipper) mid-water kick, finite single impulse, vanilla jumpSpeed ratios.

func _spawn_world(disable_player_physics: bool = true) -> Array:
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
	if disable_player_physics:
		player.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.FluidSystem]

func _cell_to_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _find_open_column(world: Node, player: CharacterBody3D, offset: Vector3i, start_dy: int = 18) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	for dy in range(start_dy, start_dy + 40):
		var c := base + offset + Vector3i(0, dy, 0)
		if world.GetVoxelModel(c) == 0 and world.GetVoxelModel(c + Vector3i.UP) == 0 and world.GetVoxelModel(c + Vector3i.DOWN) == 0:
			return c
	return base + offset + Vector3i(0, 40, 0)

func _set_block(world: Node, tool, cell: Vector3i, id: String) -> void:
	tool.set_voxel(cell, world.GetBlockModel(id))

func test_merge_table_shimmer_volume_and_contact_blocks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]

	# Vanilla Liquid.GetLiquidMergeTypes / CreateLiquidMergeTile table.
	assert_str(str(fluids.MixFluids(1, 2))).is_equal("Obsidian")
	assert_str(str(fluids.MixFluids(2, 1))).is_equal("Obsidian")
	assert_str(str(fluids.MixFluids(1, 3))).is_equal("HoneyBlock")
	assert_str(str(fluids.MixFluids(2, 3))).is_equal("CrispyHoneyBlock")
	for other in [1, 2, 3]:
		assert_str(str(fluids.MixFluids(other, 4))).override_failure_message(
			"Any non-Shimmer liquid touching Shimmer should form ShimmerBlock (tile 659)").is_equal("ShimmerBlock")
		assert_str(str(fluids.MixFluids(4, other))).is_equal("ShimmerBlock")
	assert_str(str(fluids.MixFluids(4, 4))).is_empty()
	assert_str(str(fluids.MixFluids(1, 1))).is_empty()

	# Shimmer (FluidType 4) is a first-class static fluid volume.
	var shimmer_center := Vector3(260.0, 100.0, 200.0)
	fluids.AddFluidBox("ShimmerTest", 4, shimmer_center, Vector3(4.0, 4.0, 4.0))
	assert_int(int(fluids.GetFluidTypeAt(shimmer_center))).is_equal(4)

	# Direct same-cell add: Water cell + Shimmer source converts into a ShimmerBlock voxel.
	var tool = world.Terrain.get_voxel_tool()
	var same_cell := _find_open_column(world, player, Vector3i(9, 0, 9))
	_set_block(world, tool, same_cell + Vector3i.DOWN, "Stone")
	fluids.ClearSimulation()
	fluids.SetSimulationCell(same_cell, 1, 8)
	var mix_before := int(fluids.MixEvents)
	var mix_version_before: int = int(world.MossSystem.BlockChangeVersion)
	assert_bool(bool(fluids.AddSimulationSource(_cell_to_world(world, same_cell), 4, 8))).is_true()
	assert_str(str(fluids.LastMixResult)).is_equal("ShimmerBlock")
	assert_int(int(fluids.MixEvents)).is_equal(mix_before + 1)
	assert_int(int(world.MossSystem.BlockChangeVersion)).override_failure_message(
		"Liquid merge solidification should notify MossSystem block changes").is_greater(
		mix_version_before)
	assert_str(world.GetVoxelBlockId(same_cell)).override_failure_message(
		"Same-cell Water+Shimmer contact must place ShimmerBlock").is_equal("ShimmerBlock")
	assert_int(int(fluids.GetSimulationFluidTypeAt(_cell_to_world(world, same_cell)))).is_equal(0)

	# Tick-based contact for every merge pair (falling upper liquid into lower liquid).
	var pairs := [
		[1, 2, "Obsidian"],
		[1, 3, "HoneyBlock"],
		[2, 3, "CrispyHoneyBlock"],
		[1, 4, "ShimmerBlock"],
		[2, 4, "ShimmerBlock"],
		[3, 4, "ShimmerBlock"],
	]
	var idx := 0
	for pair in pairs:
		fluids.ClearSimulation()
		var target := _find_open_column(world, player, Vector3i(12 + idx * 2, 0, 12))
		idx += 1
		_set_block(world, tool, target + Vector3i.DOWN, "Stone")
		var before_mix := int(fluids.MixEvents)
		fluids.SetSimulationCell(target, int(pair[0]), 8)
		fluids.SetSimulationCell(target + Vector3i.UP, int(pair[1]), 8)
		fluids.RunSimulationSteps(1)
		assert_str(str(fluids.LastMixResult)).override_failure_message(
			"Expected merge result %s for pair %s" % [pair[2], str(pair)]).is_equal(str(pair[2]))
		assert_int(int(fluids.MixEvents)).is_equal(before_mix + 1)
		assert_str(world.GetVoxelBlockId(target)).override_failure_message(
			"Merge pair %s did not solidify target cell" % str(pair)).is_equal(str(pair[2]))

	# Shimmer simulation falling and type reporting.
	fluids.ClearSimulation()
	var fall_cell := _find_open_column(world, player, Vector3i(-10, 0, 10))
	assert_bool(bool(fluids.AddSimulationSource(_cell_to_world(world, fall_cell), 4, 8))).is_true()
	assert_int(int(fluids.GetSimulationFluidTypeAt(_cell_to_world(world, fall_cell)))).is_equal(4)
	fluids.RunSimulationSteps(1)
	assert_int(int(fluids.GetSimulationLevelAt(_cell_to_world(world, fall_cell)))).is_equal(0)
	assert_int(int(fluids.GetSimulationLevelAt(_cell_to_world(world, fall_cell + Vector3i.DOWN)))).is_equal(8)
	assert_int(int(fluids.SimulationTotalLevel)).is_equal(8)

	await Helper.dispose_world(self, world)

func test_flow_equalization_conservation_and_bucket_scoop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	var tool = world.Terrain.get_voxel_tool()

	# Open flat 9x9 stone floor in the sky.
	var center := _find_open_column(world, player, Vector3i(0, 0, -12), 22)
	for dx in range(-4, 5):
		for dz in range(-4, 5):
			_set_block(world, tool, Vector3i(center.x + dx, center.y - 1, center.z + dz), "Stone")
			for dy in range(0, 3):
				tool.set_voxel(Vector3i(center.x + dx, center.y + dy, center.z + dz), 0)
	await get_tree().process_frame
	var center_world := _cell_to_world(world, center)

	# Free flow / equalization / conservation for all four liquids.
	for fluid_type in [1, 2, 3, 4]:
		fluids.ClearSimulation()
		assert_bool(bool(fluids.AddSimulationSource(center_world, int(fluid_type), 8))).is_true()
		fluids.RunSimulationSteps(12)
		assert_int(int(fluids.SimulationTotalLevel)).override_failure_message(
			"Liquid volume was not conserved for type %d" % int(fluid_type)).is_equal(8)
		assert_int(int(fluids.SimulationCellCount)).override_failure_message(
			"Liquid type %d did not spread across the flat floor" % int(fluid_type)).is_greater_equal(5)
		assert_bool(int(fluids.GetSimulationLevelAt(center_world)) > 0).is_true()
		for dir in [Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
			var neighbor_world := _cell_to_world(world, center + dir)
			assert_int(int(fluids.GetSimulationFluidTypeAt(neighbor_world))).override_failure_message(
				"Liquid type %d did not spread symmetrically to %s" % [int(fluid_type), str(dir)]).is_equal(int(fluid_type))

	# Isolated two-cell basin: levels 8 + 1 must equalize to a <=1 difference (4 + 5).
	fluids.ClearSimulation()
	var basin := _find_open_column(world, player, Vector3i(22, 0, 22), 22)
	var basin_b := basin + Vector3i.RIGHT
	for dx in range(-1, 3):
		for dy in range(-1, 3):
			for dz in range(-1, 2):
				_set_block(world, tool, basin + Vector3i(dx, dy, dz), "Stone")
	tool.set_voxel(basin, 0)
	tool.set_voxel(basin_b, 0)
	await get_tree().process_frame
	fluids.SetSimulationCell(basin, 1, 8)
	fluids.SetSimulationCell(basin_b, 1, 1)
	fluids.RunSimulationSteps(20)
	var basin_world_a := _cell_to_world(world, basin)
	var basin_world_b := _cell_to_world(world, basin_b)
	var level_a := int(fluids.GetSimulationLevelAt(basin_world_a))
	var level_b := int(fluids.GetSimulationLevelAt(basin_world_b))
	assert_int(level_a + level_b).is_equal(9)
	assert_bool(absi(level_a - level_b) <= 1).override_failure_message(
		"Isolated liquid cells did not settle evenly (levels %d + %d)" % [level_a, level_b]).is_true()
	assert_bool(level_a > 0 and level_b > 0).is_true()

	# Empty Bucket scoop: total 3/8 is below the vanilla >100/255 threshold; 4/8 succeeds.
	fluids.ClearSimulation()
	fluids.SetSimulationCell(basin, 1, 1)
	fluids.SetSimulationCell(basin_b, 1, 2)
	assert_int(int(fluids.TryScoopLiquidAt(basin_world_a))).override_failure_message(
		"Tiny puddle should be too small to scoop into a bucket").is_equal(0)
	assert_int(int(fluids.GetSimulationLevelAt(basin_world_a) + fluids.GetSimulationLevelAt(basin_world_b))).is_equal(3)
	fluids.SetSimulationCell(basin_b, 1, 3)
	assert_int(int(fluids.TryScoopLiquidAt(basin_world_a))).is_equal(1)
	assert_int(int(fluids.SimulationTotalLevel)).override_failure_message(
		"Scooping a 4/8 puddle should drain the basin into the bucket").is_equal(0)
	assert_int(int(fluids.SimulationCellCount)).is_equal(0)

	# Shimmer is never bucketable, while Water/Lava/Honey static volumes are bucketable.
	fluids.SetSimulationCell(basin, 4, 8)
	assert_int(int(fluids.TryScoopLiquidAt(basin_world_a))).is_equal(0)
	assert_int(int(fluids.GetSimulationFluidTypeAt(basin_world_a))).is_equal(4)
	assert_int(int(fluids.GetSimulationLevelAt(basin_world_a))).is_equal(8)
	fluids.ClearSimulation()
	var lava_scoop_center := Vector3(340.0, 100.0, 200.0)
	fluids.AddFluidBox("ScoopLava", 2, lava_scoop_center, Vector3(4.0, 4.0, 4.0))
	assert_int(int(fluids.TryScoopLiquidAt(lava_scoop_center))).is_equal(2)
	var shimmer_scoop_center := Vector3(340.0, 100.0, 220.0)
	fluids.AddFluidBox("ScoopShimmer", 4, shimmer_scoop_center, Vector3(4.0, 4.0, 4.0))
	assert_int(int(fluids.TryScoopLiquidAt(shimmer_scoop_center))).is_equal(0)

	await Helper.dispose_world(self, world)

func test_player_breath_drowning_lava_and_bucket_logic() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	player.Health = 1000
	player.HealthMax = 1000
	player.Godmode = false
	player.InvincibilityTime = 0.0

	var water_center := Vector3(200.0, 100.0, 200.0)
	var lava_center := Vector3(240.0, 100.0, 200.0)
	var honey_center := Vector3(260.0, 100.0, 200.0)
	var shimmer_center := Vector3(280.0, 100.0, 200.0)
	fluids.AddFluidBox("LogicWater", 1, water_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("LogicLava", 2, lava_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("LogicHoney", 3, honey_center, Vector3(4.0, 4.0, 4.0))
	fluids.AddFluidBox("LogicShimmer", 4, shimmer_center, Vector3(4.0, 4.0, 4.0))

	# Breath: 1 per 7 ticks (4 breaths in 0.5s), air/Gills recovery, 2-HP drowning ticks.
	player.global_position = water_center + Vector3(0.0, 0.5, 0.0)
	player.Breath = 200.0
	fluids.ProcessPlayerFluid(player, 0.5)
	assert_bool(absf(float(player.Breath) - 196.0) <= 0.01).override_failure_message(
		"Submerged breath should drain 1 per 7 ticks (expected 196, got %f)" % float(player.Breath)).is_true()
	player.ApplyBuff("Gills", 100.0)
	player.Breath = 100.0
	fluids.ProcessPlayerFluid(player, 0.5)
	assert_bool(float(player.Breath) > 150.0).is_true()
	player.RemoveBuff("Gills")
	player.Breath = 1.0
	player.Health = 1000
	var drown_before := int(fluids.DrownDamageEvents)
	fluids.ProcessPlayerFluid(player, 0.5)
	assert_bool(float(player.Breath) <= 0.0).is_true()
	assert_int(int(fluids.DrownDamageEvents)).is_greater(drown_before)
	assert_int(int(player.Health)).override_failure_message(
		"Zero breath should deal direct 2-HP drowning damage each 7-tick interval").is_less(1000)

	# Shimmer never drowns and has its own FluidType 4.
	player.global_position = shimmer_center
	player.Breath = 150.0
	fluids.ProcessPlayerFluid(player, 0.5)
	assert_int(int(fluids.GetFluidTypeAt(shimmer_center))).is_equal(4)
	assert_bool(float(player.Breath) > 150.0).is_true()

	# Lava: vanilla lavaTime/lavaMax (no charm lavaMax 0), 80 contact damage, On Fire! 7s,
	# Lava immunity cooldown 40 ticks (0.667s), Obsidian Skin immunity.
	player.global_position = lava_center
	player.Health = 1000
	player.Breath = 200.0
	player.RemoveBuff("OnFire")
	player.ResetDamageInvincibilityForTest()
	player.ResetLavaProtectionForTest()
	var lava_before := int(fluids.LavaDamageEvents)
	fluids.ProcessPlayerFluid(player, 0.1)
	assert_int(int(fluids.LavaDamageEvents)).is_equal(lava_before + 1)
	assert_int(int(player.Health)).override_failure_message(
		"First lava contact should deal 80 vanilla damage").is_equal(920)
	assert_bool(player.HasBuff("OnFire")).is_true()
	fluids.ProcessPlayerFluid(player, 0.1)
	assert_int(int(player.Health)).override_failure_message(
		"Lava should not damage again inside the 40-tick Lava immunity cooldown").is_equal(920)
	assert_int(int(fluids.LavaDamageEvents)).is_equal(lava_before + 1)
	fluids.ProcessPlayerFluid(player, 0.7)
	assert_int(int(fluids.LavaDamageEvents)).is_equal(lava_before + 2)
	assert_int(int(player.Health)).override_failure_message(
		"Second lava damage after 40-tick cooldown should leave 840 HP").is_equal(840)
	player.ApplyBuff("ObsidianSkin", 60.0)
	player.Health = 1000
	fluids.ProcessPlayerFluid(player, 1.0)
	assert_int(int(player.Health)).is_equal(1000)
	player.RemoveBuff("ObsidianSkin")
	player.RemoveBuff("OnFire")
	player.ResetLavaProtectionForTest()
	fluids.ProcessPlayerFluid(player, 0.1)
	assert_int(int(player.Health)).is_equal(920)

	# Honey regeneration tick.
	player.global_position = honey_center
	player.Health = 500
	player.HealthMax = 1000
	player.RemoveBuff("OnFire")
	fluids.ProcessPlayerFluid(player, 0.5)
	assert_int(int(player.Health)).is_greater(500)

	# Bucket fill mappings for Water/Lava/Honey; Shimmer refuses a normal Empty Bucket.
	var cam: Camera3D = player.get_node("FollowPlayer")
	for entry in [["WaterBucket", water_center], ["LavaBucket", lava_center], ["HoneyBucket", honey_center]]:
		player.ClearMainInventory()
		player.GiveItem("EmptyBucket", 1)
		assert_bool(player.SelectItemById("EmptyBucket")).is_true()
		player.global_position = entry[1]
		cam.global_position = entry[1]
		cam.look_at(cam.global_position + Vector3(0.0, 0.0, -1.0), Vector3.UP)
		await get_tree().physics_frame
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
			"EmptyBucket did not fill into %s" % str(entry[0])).is_equal(1)
		assert_int(int(player.CountInventoryItem("EmptyBucket"))).is_equal(0)

	player.ClearMainInventory()
	player.GiveItem("EmptyBucket", 1)
	assert_bool(player.SelectItemById("EmptyBucket")).is_true()
	player.global_position = shimmer_center
	cam.global_position = shimmer_center
	cam.look_at(shimmer_center + Vector3(0.0, 0.0, -1.0), Vector3.UP)
	await get_tree().physics_frame
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EmptyBucket"))).override_failure_message(
		"Normal bucket must not scoop Shimmer").is_equal(1)

	# Pouring: Water Bucket creates simulated water and turns into Empty Bucket.
	player.ClearMainInventory()
	player.GiveItem("WaterBucket", 1)
	assert_bool(player.SelectItemById("WaterBucket")).is_true()
	fluids.ClearSimulation()
	var pour_look_dir := (Vector3(0.3, 100.5, -1.0) - Vector3(0.0, 100.0, 0.0)).normalized()
	player.global_position = Vector3(0.0, 100.0, 0.0) + pour_look_dir * 1.5
	cam.global_position = Vector3(0.0, 100.0, 0.0)
	cam.look_at(Vector3(0.3, 100.5, -1.0), Vector3.UP)
	await get_tree().physics_frame
	player.UseSelectedItem()
	assert_int(int(fluids.SimulationCellCount)).override_failure_message(
		"Pouring WaterBucket should create simulated water").is_greater(0)
	assert_int(int(player.CountInventoryItem("EmptyBucket"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("WaterBucket"))).is_equal(0)

	# Bottomless buckets pour without consuming themselves; Shimmer variant creates type 4.
	player.ClearMainInventory()
	player.GiveItem("BottomlessBucket", 1)
	assert_bool(player.SelectItemById("BottomlessBucket")).is_true()
	fluids.ClearSimulation()
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("BottomlessBucket"))).is_equal(1)
	assert_int(int(fluids.SimulationCellCount)).is_greater(0)
	player.ClearMainInventory()
	player.GiveItem("BottomlessShimmerBucket", 1)
	assert_bool(player.SelectItemById("BottomlessShimmerBucket")).is_true()
	fluids.ClearSimulation()
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("BottomlessShimmerBucket"))).is_equal(1)
	var forward := -cam.global_basis.z.normalized()
	var pour_probe := cam.global_position + forward * 2.5
	assert_int(int(fluids.GetSimulationFluidTypeAt(pour_probe))).override_failure_message(
		"Bottomless Shimmer Bucket should pour FluidType 4").is_equal(4)

	await Helper.dispose_world(self, world)

func _wait_ready_player(player: CharacterBody3D) -> void:
	for _i in range(120):
		if bool(player.Enable):
			break
		await get_tree().physics_frame
	assert_bool(bool(player.Enable)).is_true()
	Input.action_release("jump")


func test_player_water_jump_vanilla_grounded_and_no_hold_float() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	await _wait_ready_player(player)
	player.RemoveBuff("Flipper")
	player.Health = 100000
	player.HealthMax = 100000
	player.Breath = 200.0
	player.SpecialEquip.ClearAccessoriesForTest()
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	assert_bool(player.is_on_floor()).override_failure_message(
		"Player should settle on solid ground before submerged jump test").is_true()
	var rest_y := float(player.global_position.y)
	# Static water column from below the feet upward (keeps the body center wet through the jump).
	fluids.AddFluidBox("FloorSwimWater", 1, Vector3(player.global_position.x, rest_y + 2.5, player.global_position.z), Vector3(8.0, 8.0, 8.0))
	await get_tree().physics_frame
	assert_int(int(fluids.GetFluidTypeAt(player.global_position))).is_equal(1)

	# Vanilla wet jump (jumpSpeed 6.01, jumpHeight 30, gravity 0.2) folded with
	# WetCollision 0.5 displacement: first held tick velocity is
	# 6.01 * 1.875 * 0.5 - 0.2 * 112.5 * 0.5 / 60 = 5.447 m/s.
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var takeoff_vy := float(player.velocity.y)
	Input.action_release("jump")
	assert_bool(takeoff_vy > 5.2 and takeoff_vy < 5.8).override_failure_message(
		"Grounded water jump should use the vanilla wet jump arc (vy=%.2f)" % takeoff_vy).is_true()

	for _i in range(240):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.2:
			break
	assert_bool(player.is_on_floor()).override_failure_message(
		"Player should fall back to the pool floor after a water jump").is_true()

	# Holding jump gives one bounded jump; once landed, holding without releasing must not
	# auto-rebound or keep floating upward in water.
	rest_y = float(player.global_position.y)
	var peak_y := rest_y
	Input.action_press("jump")
	for _i in range(240):
		await get_tree().physics_frame
		peak_y = maxf(peak_y, float(player.global_position.y))
	var end_y := float(player.global_position.y)
	Input.action_release("jump")
	assert_bool(peak_y - rest_y > 0.8).override_failure_message(
		"A fresh jump from the pool floor should rise (rise=%.2f)" % (peak_y - rest_y)).is_true()
	assert_bool(end_y - rest_y < 0.9).override_failure_message(
		"Holding jump in water must not keep floating upward (end rise=%.2f peak=%.2f)" % [end_y - rest_y, peak_y - rest_y]).is_true()

	await Helper.dispose_world(self, world)


func test_player_water_midwater_requires_flipper_and_no_hold_float() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fluids = holder[2]
	await _wait_ready_player(player)
	player.RemoveBuff("Flipper")
	player.Health = 100000
	player.HealthMax = 100000
	player.Breath = 200.0
	player.SpecialEquip.ClearAccessoriesForTest()
	# Clear a guaranteed open air column near spawn so the mid-water pool has no catch floor/trees.
	var base_cell := _find_open_column(world, player, Vector3i(10, 0, 0), 20)
	var voxel_tool = world.Terrain.get_voxel_tool()
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			for dy in range(0, 16):
				voxel_tool.set_voxel(base_cell + Vector3i(dx, dy, dz), 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var pool_center: Vector3 = _cell_to_world(world, base_cell + Vector3i(0, 6, 0))
	fluids.AddFluidBox("SwimPool", 1, pool_center, Vector3(8.0, 10.0, 8.0))
	await get_tree().physics_frame
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(fluids.GetFluidTypeAt(player.global_position))).override_failure_message(
		"Player should be inside SwimPool at %s" % str(player.global_position)).is_equal(1)
	var sink_start := float(player.global_position.y)
	for _i in range(12):
		await get_tree().physics_frame
	assert_bool(float(player.global_position.y) < sink_start).override_failure_message(
		"Player should slowly sink in water without jump input").is_true()

	# No Flipper: mid-water jump press/hold must not start an upward stroke.
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	var no_flipper_start := float(player.global_position.y)
	Input.action_press("jump")
	for _i in range(40):
		await get_tree().physics_frame
	Input.action_release("jump")
	var no_flipper_rise := float(player.global_position.y) - no_flipper_start
	assert_bool(no_flipper_rise < 0.05).override_failure_message(
		"Mid-water jump without Flipper must not rise (rise=%.2f)" % no_flipper_rise).is_true()

	# Flipper (buff 109) enables a fresh mid-water kick, but holding jump does not sustain it.
	await get_tree().physics_frame
	player.ApplyBuff("Flipper", 480.0)
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var kick_vy := float(player.velocity.y)
	assert_bool(kick_vy > 8.5).override_failure_message(
		"Flipper mid-water kick should use the vanilla wet jump arc (vy=%.2f)" % kick_vy).is_true()
	for _i in range(60):
		await get_tree().physics_frame
	var held_vy := float(player.velocity.y)
	assert_bool(held_vy < 0.5).override_failure_message(
		"Holding jump with Flipper must not keep swimming upward (vy=%.2f after 1s)" % held_vy).is_true()
	Input.action_release("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var rekick_vy := float(player.velocity.y)
	Input.action_release("jump")
	assert_bool(rekick_vy > 8.5).override_failure_message(
		"Releasing and pressing jump again with Flipper should start a fresh kick (vy=%.2f)" % rekick_vy).is_true()
	player.RemoveBuff("Flipper")

	# Flipper accessory also sets accFlipper (without ignoreWater speed) in vanilla.
	await get_tree().physics_frame
	assert_bool(bool(player.HasFlipperSwim)).is_false()
	player.GiveItem("Flipper", 1)
	assert_bool(player.EquipAccessory("Flipper")).override_failure_message("Flipper accessory equip").is_true()
	assert_bool(bool(player.HasFlipperSwim)).is_true()
	assert_bool(absf(float(player.WaterMovementSpeedMultiplier) - 0.5) < 0.0001).override_failure_message(
		"Flipper accessory only sets accFlipper, not ignoreWater speed (vanilla water 0.5)").is_true()
	player.global_position = pool_center
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var accessory_kick_vy := float(player.velocity.y)
	Input.action_release("jump")
	assert_bool(accessory_kick_vy > 5.2 and accessory_kick_vy < 5.8).override_failure_message(
		"Flipper accessory mid-water kick should use the vanilla wet jump arc (vy=%.2f)" % accessory_kick_vy).is_true()

	await Helper.dispose_world(self, world)
