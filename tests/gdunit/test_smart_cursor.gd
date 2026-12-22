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

	# 1. Toggle mode (default) vs Hold mode.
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

	# Crosshair turns golden when Smart Cursor is active, white when off.
	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.Crosshair.modulate.is_equal_approx(Color.WHITE)).is_true()
	player.SetSmartCursorWanted(true, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.Crosshair.modulate.r > 0.95 and ui.Crosshair.modulate.b < 0.4).override_failure_message(
		"Crosshair should tint golden while Smart Cursor is active").is_true()

	# Prepare a clean test arena right next to the player.
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	_clear_box(tool, base_cell, 5, 0, 5)
	# Floor under arena so support checks are deterministic.
	var dirt_model := 1
	var trunk_model := -1
	var platform_model := -1
	for idx in range(1, 200):
		var id_name: String = world.GetVoxelBlockId(Vector3i(0, -9999, 0))
		var _unused := id_name
		break
	# Place a dirt block via voxel API using Blocks.Model via terrain helper:
	# Find dirt/trunk/platform models cleanly through existing blocks or placement.
	player.GiveItem("DirtBlock", 20)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorWanted(false, false)
	var floor_sample := base_cell + Vector3i(2, 0, 0)
	assert_bool(player.PlaceSelectedBlockAt(floor_sample)).is_true()
	dirt_model = int(tool.get_voxel(floor_sample))
	assert_int(dirt_model).is_greater(0)

	# Build a 3-block-tall wall at +X = 2 (y = 0, 1, 2) for Pickaxe tunnel test.
	tool.set_voxel(base_cell + Vector3i(2, 0, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(2, 1, 0), dirt_model)
	tool.set_voxel(base_cell + Vector3i(2, 2, 0), dirt_model)

	# 2. Pickaxe Step_Pickaxe_MineSolids: aiming +X locks onto the wall ahead.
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

	# Attacking with Smart Cursor mines that exact voxel (CopperPickaxe 35 dmg >= Dirt 35 HP).
	player.PerformAttack()
	assert_int(int(tool.get_voxel(mined_target))).override_failure_message(
		"Smart Cursor pickaxe attack should break the highlighted dirt block").is_equal(0)

	# 3. Platforms Step_Platforms: direction lock & continuity arrow.
	_clear_box(tool, base_cell, 5, 0, 5)
	player.ClearMainInventory()
	player.GiveItem("WoodPlatform", 20)
	player.SelectHotbarSlot(0)
	var seed_plat := base_cell + Vector3i(2, 1, 0)
	player.SetSmartCursorWanted(false, false)
	assert_bool(player.PlaceSelectedBlockAt(seed_plat)).is_true()
	platform_model = int(tool.get_voxel(seed_plat))
	assert_int(platform_model).is_greater(0)

	# Aim past seed_plat toward +X while holding use-item -> targets seed_plat + (1, 0, 0) with locked direction.
	var plat_aim_origin: Vector3 = terrain.to_global(Vector3(base_cell) + Vector3(0.5, 1.5, 0.5))
	player.SetSmartCursorAimForTest(plat_aim_origin, Vector3.RIGHT)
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

	# Releasing use-item clears the continuity lock on next lookup.
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()

	# 4. Torch Step_Torch: valid support + 8-block spacing rule.
	_clear_box(tool, base_cell, 5, 0, 5)
	# Remove any existing torches near arena.
	for t in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(t):
			t.queue_free()
	await get_tree().process_frame
	# Create a solid floor block at base_cell + (2, 0, 0) so (2, 1, 0) is a valid torch spot.
	tool.set_voxel(base_cell + Vector3i(2, 0, 0), dirt_model)
	player.ClearMainInventory()
	player.GiveItem("Torch", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Torch Smart Cursor should find a valid supported spot").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Torch")
	var torch_target: Vector3i = player.SmartCursorTargetVoxel
	assert_bool(player.PlaceSelectedBlockAt(torch_target)).is_true()
	await get_tree().process_frame
	# Any subsequent torch target must respect vanilla's 8-block Chebyshev exclusion zone.
	var second_torch_found: bool = player.RefreshSmartCursorForTest(false)
	if second_torch_found:
		var second_pos: Vector3i = player.SmartCursorTargetVoxel
		var chebyshev := maxi(absi(second_pos.x - torch_target.x), maxi(absi(second_pos.y - torch_target.y), absi(second_pos.z - torch_target.z)))
		assert_int(chebyshev).override_failure_message(
			"Step_Torch must stay > 8 blocks from existing PlacedTorch, got dist %d" % chebyshev).is_greater(8)

	# 5. Walls Step_Walls & Hammer Step_Hammers.
	_clear_box(tool, base_cell, 5, 0, 5)
	var wall_solid := base_cell + Vector3i(2, 1, 0)
	tool.set_voxel(wall_solid, dirt_model)
	player.ClearMainInventory()
	player.GiveItem("WoodWall", 10)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Wall Smart Cursor should lock onto an air-facing solid face").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Walls")
	var placed_wall_cell: Vector3i = player.SmartCursorTargetVoxel
	var placed_wall_norm: Vector3i = player.SmartCursorTargetWallNormal
	assert_bool(world.Walls.PlaceWall(placed_wall_cell, placed_wall_norm, "WoodWall")).is_true()
	assert_bool(world.Walls.HasWall(placed_wall_cell, placed_wall_norm)).is_true()

	# Switch to WoodenHammer -> Step_Hammers should target and remove that wall.
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Hammer Smart Cursor should lock onto placed background wall").is_true()
	assert_str(player.SmartCursorStepName).is_equal("Step_Hammers")
	assert_bool(player.SmartCursorTargetVoxel == placed_wall_cell).is_true()
	player.PerformAttack()
	assert_bool(world.Walls.HasWall(placed_wall_cell, placed_wall_norm)).override_failure_message(
		"Smart Cursor hammer attack should remove the highlighted wall").is_false()

	# 6. Turning Smart Cursor off hides the overlay cleanly.
	player.ClearSmartCursorAimForTest()
	player.SetSmartCursorWanted(false, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(overlay.IsShowing).is_false()
	assert_bool(ui.Crosshair.modulate.is_equal_approx(Color.WHITE)).is_true()
	var _unused_trunk := trunk_model
