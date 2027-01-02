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

func test_smart_cursor_toggle_hold_and_targeting_steps() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	var saved_smart_blocks: bool = player.SmartBlocksEnabledForTest

	# 0. Verify player collider fits 2x2x3 blocks (1.0m x 1.0m x 1.5m world units).
	assert_bool(player.BodyShape != null and player.BodyShape.shape is CapsuleShape3D).is_true()
	var cap: CapsuleShape3D = player.BodyShape.shape
	assert_bool(absf(cap.radius - 0.45) < 0.01 and absf(cap.height - 1.45) < 0.01).override_failure_message(
		"Expected 2x2x3 player capsule (r=0.45, h=1.45), got r=%.3f h=%.3f" % [cap.radius, cap.height]).is_true()

	# 1. Toggle mode (default) & crosshair tint.
	assert_bool(player.SmartCursorWanted).is_false()
	player.HandleSmartCursorKey(true, false, false)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"Ctrl press in Toggle mode should activate Smart Cursor").is_true()
	player.HandleSmartCursorKey(false, false, false)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"Ctrl release in Toggle mode should keep Smart Cursor active").is_true()
	player.HandleSmartCursorKey(true, false, false)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"Second Ctrl press in Toggle mode should deactivate Smart Cursor").is_false()

	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.Crosshair.modulate.is_equal_approx(Color.WHITE)).is_true()
	player.SetSmartCursorWanted(true, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.Crosshair.modulate.r > 0.95 and ui.Crosshair.modulate.b < 0.4).override_failure_message(
		"Crosshair should tint golden while Smart Cursor is active").is_true()

	# Prepare a clean test arena around the player.
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	_clear_box(tool, base_cell, 6, 0, 5)

	player.GiveItem("DirtBlock", 20)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorWanted(false, false)
	var floor_sample := base_cell + Vector3i(2, 0, 0)
	assert_bool(player.PlaceSelectedBlockAt(floor_sample)).is_true()
	var dirt_model := int(tool.get_voxel(floor_sample))
	assert_int(dirt_model).is_greater(0)

	# 2. Pickaxe Step_Pickaxe_MineSolids: 3-block-tall horizontal wall ahead.
	tool.set_voxel(base_cell + Vector3i(2, 0, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(2, 1, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(2, 2, 0), dirt_model)

	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectHotbarSlot(0)
	var aim_origin: Vector3 = terrain.to_global(Vector3(base_cell) + Vector3(0.5, 1.5, 0.5))
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Pickaxe Smart Cursor should lock onto solid wall ahead").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Pickaxe_MineSolids")
	var mined_target: Vector3i = player.SmartCursorTargetVoxel
	assert_int(mined_target.x).is_equal(base_cell.x + 2)
	assert_int(mined_target.z).is_equal(base_cell.z)

	# Overlay should be visible at the locked voxel.
	ui.RefreshMechanicalHudForTest()
	var overlay = ui.SmartCursorOverlayNode
	assert_object(overlay).is_not_null()
	assert_bool(overlay.IsShowing).is_true()
	assert_bool(overlay.HighlightedCell == mined_target).is_true()

	# Attacking with Smart Cursor mines that exact voxel. Dirt (soft tile 0) takes two
	# CopperPickaxe hits under vanilla 100-point accumulation (70 damage per hit).
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(tool.get_voxel(mined_target))).override_failure_message(
		"First Smart Cursor pickaxe hit should crack (not break) the dirt block").is_not_equal(0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(tool.get_voxel(mined_target))).override_failure_message(
		"Second Smart Cursor pickaxe attack should break the highlighted dirt block").is_equal(0)

	# 2b. True 3D DDA diagonal mining: looking down-right hits closer corner voxel without skipping it.
	_clear_box(tool, base_cell, 5, -2, 5)
	tool.set_voxel(base_cell + Vector3i(1, 0, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(1, 1, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(2, -1, 0), dirt_model)
	player.SetSmartCursorAimForTest(aim_origin, Vector3(1.0, -1.0, 0.0).normalized())
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Pickaxe_MineSolids")
	var diag_target: Vector3i = player.SmartCursorTargetVoxel
	assert_int(diag_target.x).override_failure_message(
		"3D DDA diagonal sweep must hit the closer corner (x+1) before jumping to x+2, got %s" % str(diag_target)).is_equal(base_cell.x + 1)

	# 2c. 2x2 vertical shaft straight down (under true FeetY for 2x2x3 capsule).
	var player_local_y: float = terrain.to_local(player.global_position).y
	var feet_y: int = int(floor(player_local_y - (cap.height * 0.5) / 0.5 + 0.05))
	var floor_y: int = feet_y - 1
	_clear_box(tool, base_cell, 5, -4, 5)
	tool.set_voxel(Vector3i(base_cell.x, floor_y, base_cell.z), dirt_model)
	tool.set_voxel(Vector3i(base_cell.x + 1, floor_y, base_cell.z), dirt_model)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.DOWN)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Pickaxe_MineSolids")
	assert_int(player.SmartCursorTargetVoxel.y).is_equal(floor_y)

	# 2d. User-reported screenshot regression: looking down at a close dirt step directly under the
	# crosshair with a distant block visible in an upper gap must lock the close step, NEVER jump far.
	_clear_box(tool, base_cell, 6, -4, 5)
	var close_step := Vector3i(base_cell.x + 1, feet_y, base_cell.z)
	var far_upper_gap := Vector3i(base_cell.x + 4, feet_y + 2, base_cell.z)
	tool.set_voxel(close_step, dirt_model)
	tool.set_voxel(far_upper_gap, dirt_model)
	var eye_origin: Vector3 = terrain.to_global(Vector3(base_cell.x + 0.5, player_local_y + 0.8, base_cell.z + 0.5))
	var close_step_world: Vector3 = terrain.to_global(Vector3(close_step) + Vector3.ONE * 0.5)
	player.SetSmartCursorAimForTest(eye_origin, (close_step_world - eye_origin).normalized())
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Pickaxe_MineSolids")
	assert_bool(player.SmartCursorTargetVoxel == close_step).override_failure_message(
		"Smart Cursor must lock the close step %s under crosshair, not jump to distant %s (got %s)" % [
			str(close_step), str(far_upper_gap), str(player.SmartCursorTargetVoxel)]).is_true()

	# 3. Platforms Step_Platforms: direction lock & continuity arrow.
	_clear_box(tool, base_cell, 6, 0, 5)
	player.ClearMainInventory()
	player.GiveItem("WoodPlatform", 20)
	player.SelectHotbarSlot(0)
	var seed_plat := base_cell + Vector3i(2, 1, 0)
	player.SetSmartCursorWanted(false, false)
	assert_bool(player.PlaceSelectedBlockAt(seed_plat)).is_true()
	var platform_model := int(tool.get_voxel(seed_plat))
	assert_int(platform_model).is_greater(0)

	# Aim slightly past seed_plat toward +X (aiming above it so direct hit doesn't hit seed_plat itself).
	var plat_origin: Vector3 = terrain.to_global(Vector3(base_cell) + Vector3(0.5, 1.9, 0.5))
	var plat_look_pt: Vector3 = terrain.to_global(Vector3(seed_plat + Vector3i(1, 0, 0)) + Vector3(0.5, 0.5, 0.5))
	player.SetSmartCursorAimForTest(plat_origin, (plat_look_pt - plat_origin).normalized())
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(true)).override_failure_message(
		"Platform Smart Cursor should target next cell along aim direction").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Platforms")
	assert_bool(player.SmartCursorTargetVoxel == seed_plat + Vector3i(1, 0, 0)).override_failure_message(
		"Expected platform target %s, got %s" % [str(seed_plat + Vector3i(1, 0, 0)), str(player.SmartCursorTargetVoxel)]).is_true()
	assert_bool(player.SmartCursorLockedDirection == Vector3i(1, 0, 0)).is_true()

	ui.RefreshMechanicalHudForTest()
	assert_bool(overlay.ArrowVisible).override_failure_message(
		"Smart Cursor overlay should display direction-lock arrow for platforms").is_true()
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()

	# 4. Torch Step_Torch: FOV/LOS occlusion, fluid avoidance, and 8-block Chebyshev spacing.
	_clear_box(tool, base_cell, 6, 0, 5)
	for t in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(t):
			t.queue_free()
	world.FluidSystem.ClearSimulation()
	await get_tree().process_frame

	# First test FOV rejection: put a valid floor block ONLY behind the player (-X), aim +X -> any target must be strictly in front (+X), never behind (-X).
	_clear_box(tool, base_cell, 6, -4, 5)
	tool.set_voxel(base_cell + Vector3i(-3, 0, 0), dirt_model)
	player.ClearMainInventory()
	player.GiveItem("Torch", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	var behind_hit: bool = player.RefreshSmartCursorForTest(false)
	if behind_hit:
		assert_int(player.SmartCursorTargetVoxel.x).override_failure_message(
			"3D FOV gate must NOT lock Torch behind camera (-X while looking +X), got %s" % str(player.SmartCursorTargetVoxel)).is_greater(base_cell.x)

	# Test 3D LOS occlusion: solid 3x3 wall at x+2 blocks LOS to a wall mounted on its far (+X) backface.
	_clear_box(tool, base_cell, 6, -1, 5)
	for dy in range(0, 3):
		for dz in range(-1, 2):
			tool.set_voxel(base_cell + Vector3i(2, dy, dz), dirt_model)
	var hidden_wall_solid := base_cell + Vector3i(2, 1, 0)
	assert_bool(world.Walls.PlaceWall(hidden_wall_solid, Vector3i.RIGHT, "WoodWall")).is_true()
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	if player.RefreshSmartCursorForTest(false):
		assert_bool(not (player.SmartCursorStepName == "Step_Hammers" and player.SmartCursorTargetVoxel == hidden_wall_solid and player.SmartCursorTargetWallNormal == Vector3i.RIGHT)).override_failure_message(
			"3D LOS + front-face check must never hammer an occluded backface wall behind solid blocks").is_true()
	world.Walls.RemoveWall(hidden_wall_solid, Vector3i.RIGHT)

	# Now put a valid floor block ahead (+X) AND submerge its top cell in simulated Water -> normal Torch must skip it.
	_clear_box(tool, base_cell, 6, -1, 5)
	tool.set_voxel(base_cell + Vector3i(2, 0, 0), dirt_model)
	var submerged_cell := base_cell + Vector3i(2, 1, 0)
	world.FluidSystem.SetSimulationCell(submerged_cell, 1, 8)
	player.ClearMainInventory()
	player.GiveItem("Torch", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	var torch_on_water: bool = player.RefreshSmartCursorForTest(false)
	if torch_on_water:
		assert_bool(player.SmartCursorTargetVoxel != submerged_cell).override_failure_message(
			"Non-water Torch must not lock onto a submerged water cell").is_true()

	# Clear water -> Torch locks onto (2, 1, 0) (or adjacent visible supported cell), places, then enforces >8-block spacing.
	world.FluidSystem.ClearSimulation()
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Torch Smart Cursor should find a valid visible supported spot").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Torch")
	var torch_target: Vector3i = player.SmartCursorTargetVoxel
	assert_bool(player.PlaceSelectedBlockAt(torch_target)).is_true()
	await get_tree().process_frame
	var second_torch_found: bool = player.RefreshSmartCursorForTest(false)
	if second_torch_found:
		var second_pos: Vector3i = player.SmartCursorTargetVoxel
		var chebyshev := maxi(absi(second_pos.x - torch_target.x), maxi(absi(second_pos.y - torch_target.y), absi(second_pos.z - torch_target.z)))
		assert_int(chebyshev).override_failure_message(
			"Step_Torch must stay > 8 blocks from existing PlacedTorch, got dist %d" % chebyshev).is_greater(8)

	# 5. Step_EmptyBuckets: scoops valid water pool (>100/255 volume) directly via Smart Cursor.
	_clear_box(tool, base_cell, 6, 0, 5)
	world.FluidSystem.ClearSimulation()
	var pool_cell := base_cell + Vector3i(2, 1, 0)
	world.FluidSystem.SetSimulationCell(pool_cell, 1, 8)
	player.ClearMainInventory()
	player.GiveItem("EmptyBucket", 1)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"EmptyBucket Smart Cursor should target scoopable Water cell").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_EmptyBuckets")
	assert_bool(player.SmartCursorTargetVoxel == pool_cell).is_true()
	player.UseSelectedItem()
	assert_str(player.SelectedItemIdForTest).override_failure_message(
		"Using EmptyBucket with Smart Cursor should scoop Water into WaterBucket").is_equal("WaterBucket")
	world.FluidSystem.ClearSimulation()

	# 6. Walls Step_Walls & Hammer Step_Hammers (front-facing + LOS + edge-first).
	_clear_box(tool, base_cell, 6, 0, 5)
	var wall_solid := base_cell + Vector3i(2, 1, 0)
	tool.set_voxel(wall_solid, dirt_model)
	player.ClearMainInventory()
	player.GiveItem("WoodWall", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Wall Smart Cursor should lock onto a front-facing air side").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Walls")
	var placed_wall_cell: Vector3i = player.SmartCursorTargetVoxel
	var placed_wall_norm: Vector3i = player.SmartCursorTargetWallNormal
	# Normal must point toward camera (-X), never the occluded backface (+X).
	assert_int(placed_wall_norm.x).override_failure_message(
		"Wall normal should face the camera (-1), got %s" % str(placed_wall_norm)).is_equal(-1)
	assert_bool(world.Walls.PlaceWall(placed_wall_cell, placed_wall_norm, "WoodWall")).is_true()

	# Switch to WoodenHammer -> Step_Hammers should target and remove that wall.
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Hammer Smart Cursor should lock onto visible front-facing wall").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Hammers")
	assert_bool(player.SmartCursorTargetVoxel == placed_wall_cell).is_true()
	# WoodenHammer PickWall damage 37: three Smart Cursor strikes break the house wall.
	for _hammer_hit in range(3):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
	assert_bool(world.Walls.HasWall(placed_wall_cell, placed_wall_norm)).override_failure_message(
		"Smart Cursor hammer attacks should remove the highlighted wall after accumulation").is_false()

	# 7. Step_BlocksLines: respects SmartBlocksEnabled toggle and places visible adjacent block.
	_clear_box(tool, base_cell, 6, 0, 5)
	tool.set_voxel(base_cell + Vector3i(3, 1, 0), dirt_model)
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	player.SmartBlocksEnabledForTest = false
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Common block Smart Cursor must stay off when SmartBlocksEnabled is false").is_false()
	player.SmartBlocksEnabledForTest = true
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Step_BlocksLines should lock onto visible cell adjacent to solid block when enabled").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_BlocksLines")
	var placed_block_pos: Vector3i = player.SmartCursorTargetVoxel
	player.UseSelectedItem()
	assert_int(int(tool.get_voxel(placed_block_pos))).override_failure_message(
		"Smart Cursor block placement should place DirtBlock at highlighted cell").is_greater(0)

	# 8. 2-wide x 3-tall horizontal tunneling (matches 2x2x3 capsule footprint).
	_clear_box(tool, base_cell, 6, -3, 5)
	var player_local_x: float = terrain.to_local(player.global_position).x
	var player_local_z: float = terrain.to_local(player.global_position).z
	var off_z: int = 1 if (player_local_z - float(base_cell.z)) >= 0.5 else -1
	var col_a_cell := Vector3i(base_cell.x + 2, feet_y + 1, base_cell.z)
	var col_b_cell := Vector3i(base_cell.x + 2, feet_y + 1, base_cell.z + off_z)
	for dy in range(0, 3):
		tool.set_voxel(Vector3i(base_cell.x + 2, feet_y + dy, base_cell.z), dirt_model)
		tool.set_voxel(Vector3i(base_cell.x + 2, feet_y + dy, base_cell.z + off_z), dirt_model)
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	# Clear column A; Smart Cursor must clear column B at x+2 before jumping deeper.
	for dy in range(0, 3):
		tool.set_voxel(Vector3i(base_cell.x + 2, feet_y + dy, base_cell.z), 0)
	# Also place a deeper block behind column A to prove column B wins.
	tool.set_voxel(Vector3i(base_cell.x + 3, feet_y + 1, base_cell.z), dirt_model)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"2-wide Smart Cursor tunnel should lock onto second width column").is_true()
	assert_int(player.SmartCursorTargetVoxel.z).override_failure_message(
		"Expected second tunnel column z=%d before deeper block, got %s" % [
			base_cell.z + off_z, str(player.SmartCursorTargetVoxel)]).is_equal(base_cell.z + off_z)

	# 9. Symmetric ±Z diagonal down DDA: must hit closer horizontal step (z+1) before floor underfoot (z).
	_clear_box(tool, base_cell, 6, -3, 5)
	tool.set_voxel(Vector3i(base_cell.x, feet_y, base_cell.z + 1), dirt_model)
	tool.set_voxel(Vector3i(base_cell.x, feet_y + 1, base_cell.z + 1), dirt_model)
	tool.set_voxel(Vector3i(base_cell.x, feet_y - 1, base_cell.z), dirt_model)
	player.SetSmartCursorAimForTest(aim_origin, Vector3(0.0, -1.0, 1.0).normalized())
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_int(player.SmartCursorTargetVoxel.z).override_failure_message(
		"±Z diagonal down must hit closer horizontal step z+1 instead of digging straight down, got %s" % str(player.SmartCursorTargetVoxel)).is_equal(base_cell.z + 1)

	# 10. Mining-damage sticky priority: cracked block beats equidistant undamaged neighbor.
	_clear_box(tool, base_cell, 6, -3, 5)
	var intact_cell := Vector3i(base_cell.x + 2, feet_y + 2, base_cell.z)
	var cracked_cell := Vector3i(base_cell.x + 2, feet_y + 1, base_cell.z + off_z)
	tool.set_voxel(intact_cell, dirt_model)
	tool.set_voxel(cracked_cell, dirt_model)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	# First hit cracks (not breaks) the dirt block, so HitVoxelWithTool returns false and HasBlockDamage is true.
	player.HitVoxelWithTool(cracked_cell, "CopperPickaxe")
	assert_bool(world.MiningSystem.HasBlockDamage(cracked_cell)).override_failure_message(
		"Expected first pickaxe hit to crack target block").is_true()
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_bool(player.SmartCursorTargetVoxel == cracked_cell).override_failure_message(
		"Smart Cursor should stick to partially cracked block %s, got %s" % [
			str(cracked_cell), str(player.SmartCursorTargetVoxel)]).is_true()

	# 11. Step_Pickaxe_MineShinies recognizes LifeCrystalBlock.
	_clear_box(tool, base_cell, 6, -3, 5)
	var life_crystal_model: int = int(world.GetBlockModel("LifeCrystalBlock"))
	if life_crystal_model > 0:
		var lc_cell := Vector3i(base_cell.x + 3, feet_y + 1, base_cell.z)
		tool.set_voxel(base_cell + Vector3i(2, 1, 0), dirt_model)
		tool.set_voxel(lc_cell, life_crystal_model)
		player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
		assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
		assert_str(player.SmartCursorStepName).override_failure_message(
			"LifeCrystalBlock should trigger Step_Pickaxe_MineShinies").is_equal("Step_Pickaxe_MineShinies")
		assert_bool(player.SmartCursorTargetVoxel == lc_cell).is_true()

	# 12. Step_Axe targets CactusBlock columns from the bottom up.
	_clear_box(tool, base_cell, 6, -3, 5)
	var cactus_model: int = int(world.GetBlockModel("CactusBlock"))
	if cactus_model > 0:
		var cactus_base := Vector3i(base_cell.x + 2, feet_y, base_cell.z)
		tool.set_voxel(cactus_base, cactus_model)
		tool.set_voxel(cactus_base + Vector3i.UP, cactus_model)
		tool.set_voxel(cactus_base + Vector3i.UP * 2, cactus_model)
		player.ClearMainInventory()
		player.GiveItem("CopperAxe", 1)
		player.SelectHotbarSlot(0)
		player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
		assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
		assert_str(player.SmartCursorStepName).is_equal("Step_Axe")
		assert_bool(player.SmartCursorTargetVoxel == cactus_base).override_failure_message(
			"Step_Axe should target lowest reachable CactusBlock %s, got %s" % [
				str(cactus_base), str(player.SmartCursorTargetVoxel)]).is_true()

	# 13. Auto-Select (Shift / SmartSelectLookup): pickaxe, axe, torch from backpack, and release.
	_clear_box(tool, base_cell, 6, -3, 5)
	player.ClearMainInventory()
	player.SetSmartCursorWanted(false, false)
	# Keep hotbar slot 0 empty/different; place tools in backpack slots (10+).
	player.GiveItem("DirtBlock", 10)
	player.GiveItem("CopperPickaxe", 1)
	player.GiveItem("CopperAxe", 1)
	player.GiveItem("Torch", 5)
	player.SelectHotbarSlot(0)
	var dirt_ahead := Vector3i(base_cell.x + 2, feet_y + 1, base_cell.z)
	var dirt_ahead_world: Vector3 = terrain.to_global(Vector3(dirt_ahead) + Vector3.ONE * 0.5)
	tool.set_voxel(dirt_ahead, dirt_model)
	player.SetSmartCursorAimForTest(aim_origin, (dirt_ahead_world - aim_origin).normalized())
	player.HandleAutoSelectKey(true)
	assert_bool(player.AutoSelectActive).override_failure_message("Auto-Select should activate on Shift").is_true()
	assert_str(player.SelectedItemIdForTest).override_failure_message(
		"Aiming at dirt with Shift held should auto-select CopperPickaxe").is_equal("CopperPickaxe")
	# Aim at trunk -> CopperAxe.
	var trunk_model: int = int(world.GetBlockModel("Trunk"))
	if trunk_model > 0:
		tool.set_voxel(dirt_ahead, trunk_model)
		assert_bool(player.RefreshAutoSelectForTest()).is_true()
		assert_str(player.SelectedItemIdForTest).override_failure_message(
			"Aiming at trunk with Shift held should auto-select CopperAxe").is_equal("CopperAxe")
	# Aim into air -> Torch.
	tool.set_voxel(dirt_ahead, 0)
	assert_bool(player.RefreshAutoSelectForTest()).is_true()
	assert_str(player.SelectedItemIdForTest).override_failure_message(
		"Aiming into empty air near player with Shift held should auto-select Torch").is_equal("Torch")
	# Release Shift -> restores original hotbar item.
	player.HandleAutoSelectKey(false)
	assert_bool(player.AutoSelectActive).is_false()
	assert_str(player.SelectedItemIdForTest).is_equal("DirtBlock")
	# Unused lint guard:
	var _unused_x := player_local_x
	var _unused_col_a := col_a_cell
	var _unused_col_b := col_b_cell

	# Restore settings & turn off cleanly.
	player.SmartBlocksEnabledForTest = saved_smart_blocks
	player.ClearSmartCursorAimForTest()
	player.SetSmartCursorWanted(false, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(overlay.IsShowing).is_false()
	assert_bool(ui.Crosshair.modulate.is_equal_approx(Color.WHITE)).is_true()
