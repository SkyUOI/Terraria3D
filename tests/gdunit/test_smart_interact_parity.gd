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

func _aim_player_at(player: CharacterBody3D, target_world: Vector3) -> void:
	var origin: Vector3 = player.global_position + Vector3(0.0, 0.45, 0.0)
	var dir: Vector3 = target_world - origin
	if dir.length_squared() < 0.001:
		dir = Vector3.FORWARD
	player.SetSmartCursorAimForTest(origin, dir.normalized())

func _stone_floor(world: Node, tool: VoxelTool, origin: Vector3i, width: int, depth: int) -> void:
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(origin.x, origin.x + width):
		for z in range(origin.z, origin.z + depth):
			tool.set_voxel(Vector3i(x, origin.y, z), stone)

func _find_storage_chest(origin: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and node.VoxelPos == origin:
			return node
	return null

func test_smart_interact_settings_ruler_and_crosshair_style() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var saved_toggle: bool = player.SmartCursorModeIsToggleForTest
	var saved_hold_release: bool = player.SmartCursorHoldCanReleaseMidUseForTest
	var saved_block_crosshair: bool = player.BlockCrosshairForTest

	# --- Cursor settings page: SmartCursorHoldCanReleaseMidUse toggle and Block Crosshair style. ---
	player.ClearMainInventory()
	player.SetSmartCursorWanted(false, false)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var settings_btn := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if settings_btn == null:
		settings_btn = ui.get("Settings") as BaseButton
	assert_object(settings_btn).override_failure_message("Settings button missing").is_not_null()
	settings_btn.emit_signal("pressed")
	await get_tree().process_frame
	var cursor_tab := ui.find_child("Category_3", true, false) as BaseButton
	assert_object(cursor_tab).override_failure_message("Cursor settings category missing").is_not_null()
	if cursor_tab != null:
		cursor_tab.emit_signal("pressed")
	await get_tree().process_frame
	var options_view = ui.find_child("IngameOptionsView", true, false)
	assert_object(options_view).override_failure_message("Custom IngameOptions view missing").is_not_null()
	if options_view != null:
		# Vanilla 1.4.6.2 Cursor page rows: Lock On, Smart Blocks, Smart Cursor Mode, Smart Axe Priority.
		assert_str(str(options_view.RowTextForTest(11))).is_equal(
			str(TranslationServer.translate("Legacy.LegacyMenu.234")))
		assert_str(str(options_view.RowTextForTest(12))).is_equal(
			str(TranslationServer.translate("Legacy.LegacyMenu.216")))
		assert_str(str(options_view.RowTextForTest(13))).is_equal(
			str(TranslationServer.translate("Legacy.LegacyMenu.121")))
		assert_str(str(options_view.RowTextForTest(14))).is_equal(
			str(TranslationServer.translate("Legacy.LegacyMenu.213")))
		# Project-only legacy toggles are no longer fake rows in the vanilla panel;
		# their behavior stays tested through the Player bridges below.
		var block_row := ui.find_child("BlockCrosshair", true, false)
		var release_row := ui.find_child("SmartCursorHoldRelease", true, false)
		assert_object(block_row).is_null()
		assert_object(release_row).is_null()

	var before_style: bool = player.BlockCrosshairForTest
	player.BlockCrosshairForTest = not before_style
	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.BlockCrosshairStyleApplied).override_failure_message(
		"Block crosshair frame should enable with the setting").is_equal(player.BlockCrosshairForTest)
	assert_object(ui.Crosshair.find_child("BlockCrosshairFrame", false, false)).is_not_null()
	player.BlockCrosshairForTest = before_style
	ui.RefreshMechanicalHudForTest()
	assert_bool(ui.BlockCrosshairStyleApplied).is_false()

	var before_release: bool = player.SmartCursorHoldCanReleaseMidUseForTest
	player.SmartCursorHoldCanReleaseMidUseForTest = not before_release
	assert_bool(player.SmartCursorHoldCanReleaseMidUseForTest).is_equal(not before_release)
	player.SmartCursorHoldCanReleaseMidUseForTest = before_release
	assert_bool(player.SmartCursorHoldCanReleaseMidUseForTest).is_equal(before_release)

	# Vanilla Interface page Tile Grid row toggles the 3D grid overlay.
	# (Runs with the settings modal still open; RulerGridOverlay updates on refresh.)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.find_child("VanillaSettingsButton", true, false).emit_signal("pressed")
	await get_tree().process_frame
	options_view = ui.find_child("IngameOptionsView", true, false)
	var grid_overlay = ui.RulerGridOverlayNode
	var player_voxel0: Vector3 = world.Terrain.to_local(player.global_position)
	player.SetRulerGridTargetForTest(Vector3i(player_voxel0.floor() + Vector3(0.0, 2.0, 0.0)), Vector3i.UP)
	player.ClearMainInventory()
	ui.RefreshMechanicalHudForTest()
	assert_bool(grid_overlay.visible).override_failure_message("Tile grid should start off").is_false()
	options_view.TriggerLeft(1)
	options_view.ClickRightRowForTest(4)
	await get_tree().process_frame
	assert_bool(bool(ui.MouseShowBuildingGridForTest)).is_true()
	ui.RefreshMechanicalHudForTest()
	assert_bool(grid_overlay.visible).override_failure_message(
		"Tile Grid option must show the 3D ruler grid without a Ruler item").is_true()
	options_view.ClickRightRowForTest(4)
	await get_tree().process_frame
	ui.RefreshMechanicalHudForTest()
	assert_bool(grid_overlay.visible).override_failure_message("Tile Grid off must hide grid").is_false()
	player.ClearRulerGridTargetForTest()

	var resume_btn := ui.find_child("ResumeBtn", true, false) as BaseButton
	if resume_btn != null:
		resume_btn.emit_signal("pressed")
	await get_tree().process_frame

	# --- SmartCursorHoldCanReleaseMidUse behavior in Hold mode. ---
	player.SmartCursorModeIsToggleForTest = false
	player.SmartCursorHoldCanReleaseMidUseForTest = false
	player.SetSmartCursorWanted(false, false)
	player.HandleSmartCursorKey(true, false, true)
	assert_bool(player.SmartCursorWanted).is_true()
	player.HandleSmartCursorKey(false, false, true)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"Hold mode must keep Smart Cursor active while using an item when HoldCanReleaseMidUse is off").is_true()
	player.RefreshSmartCursorForTest(false)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"Hold mode should drop Smart Cursor after item use ends when HoldCanReleaseMidUse is off").is_false()

	player.SmartCursorHoldCanReleaseMidUseForTest = true
	player.HandleSmartCursorKey(true, false, true)
	assert_bool(player.SmartCursorWanted).is_true()
	player.HandleSmartCursorKey(false, false, true)
	assert_bool(player.SmartCursorWanted).override_failure_message(
		"HoldCanReleaseMidUse should let Ctrl release end Smart Cursor during item use").is_false()
	player.SmartCursorModeIsToggleForTest = saved_toggle
	player.SmartCursorHoldCanReleaseMidUseForTest = saved_hold_release
	player.BlockCrosshairForTest = saved_block_crosshair
	ui.RefreshMechanicalHudForTest()

	# --- Mechanical Ruler grid hides while Smart Cursor is active. ---
	player.ClearMainInventory()
	player.GiveItem("LaserRuler", 1)
	var player_voxel: Vector3 = world.Terrain.to_local(player.global_position)
	player.SetRulerGridTargetForTest(Vector3i(player_voxel.floor() + Vector3(0.0, 2.0, 0.0)), Vector3i.UP)
	player.SetSmartCursorWanted(false, false)
	ui.RefreshMechanicalHudForTest()
	var grid = ui.RulerGridOverlayNode
	assert_object(grid).is_not_null()
	assert_bool(grid.visible).override_failure_message(
		"Mechanical Ruler grid should be visible with Smart Cursor off").is_true()
	player.SetSmartCursorWanted(true, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(grid.visible).override_failure_message(
		"MouseShowBuildingGrid && !SmartCursorIsUsed: grid must hide while Smart Cursor is on").is_false()
	player.SetSmartCursorWanted(false, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(grid.visible).is_true()
	player.ClearRulerGridTargetForTest()
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_smart_interact_cyan_highlight_and_targets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base_cell := Vector3i(terrain.to_local(player.global_position).floor())
	_clear_box(tool, base_cell + Vector3i(5, 0, 0), 5, -1, 6)
	# Keep one town NPC for the NPC interaction case; park it far away during
	# object targeting so the nearest genuine candidate is unambiguous.
	var npc_keeper: Node3D = null
	for node in get_tree().get_nodes_in_group("npc"):
		if not is_instance_valid(node):
			continue
		if npc_keeper == null:
			npc_keeper = node
			npc_keeper.global_position = Vector3(60.0, 40.0, 60.0)
			npc_keeper.set_physics_process(false)
		else:
			node.queue_free()
	await get_tree().process_frame
	player.ClearMainInventory()
	ui.RefreshMechanicalHudForTest()
	var si = ui.SmartInteractOverlayNode
	assert_object(si).is_not_null()
	assert_bool(si.IsShowing).is_false()
	player.SetSmartCursorAimForTest(player.global_position + Vector3(0.6, 0.45, 0.0), Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)

	# 1. Storage chest: 2x2x2 footprint cyan highlight + open activation.
	var chest_origin := base_cell + Vector3i(4, 1, 0)
	_stone_floor(world, tool, chest_origin + Vector3i(-1, -1, -1), 3, 4)
	_clear_box(tool, chest_origin + Vector3i(0, 1, 0), 1, 0, 2)
	player.GiveItem("IceChest", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.PlaceSelectedBlockAt(chest_origin)).override_failure_message(
		"Chest placement failed in arena").is_true()
	var chest := _find_storage_chest(chest_origin)
	assert_object(chest).is_not_null()
	_aim_player_at(player, chest.global_position + Vector3.UP * 0.5)
	assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
		"Smart Interact should lock onto visible IceChest").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Chest")
	assert_str(str(player.SmartInteractTargetId)).is_equal("IceChest")
	assert_int(int(player.SmartInteractCellCount)).is_equal(8)
	ui.RefreshMechanicalHudForTest()
	assert_bool(si.IsShowing).override_failure_message(
		"Smart Interact outline overlay should be visible").is_true()
	assert_int(int(si.HighlightedCellCount)).is_equal(8)
	assert_bool(si.UsesBoxOverlay).override_failure_message(
		"Smart Interact on 3D IceChest must use silhouette outline, never a wrapping box").is_false()
	assert_int(int(si.OutlineMeshCount)).override_failure_message(
		"Smart Interact should emit >=1 silhouette outline mesh for IceChest").is_greater(0)
	assert_bool(si.OutlineColor.r > 0.95 and si.OutlineColor.g > 0.90 and si.OutlineColor.b < 0.45).override_failure_message(
		"SmartInteract selected outline should be vanilla golden-yellow (1.0,0.98,0.33), got %s" % str(si.OutlineColor)).is_true()
	assert_bool(si.SecondaryOutlineColor.r > 0.45 and si.SecondaryOutlineColor.b > 0.45).override_failure_message(
		"SmartInteract nearby outline should be vanilla silver-white, got %s" % str(si.SecondaryOutlineColor)).is_true()
	assert_str(str(si.ActiveKindName)).is_equal("Chest")
	# Direct aim at a chest with a pickaxe held must suppress Smart Cursor mining (DisableSmartCursor).
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectHotbarSlot(0)
	_aim_player_at(player, chest.global_position + Vector3.UP * 0.5)
	assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
		"Aiming directly at a chest should block Smart Cursor mining").is_false()
	player.ClearMainInventory()
	assert_bool(player.RefreshSmartInteractForTest(false)).is_true()
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Activating Smart Interact chest should open it").is_true()
	assert_bool(ui.PlayerInventoryOpen).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	# 2. Door: 2x3 footprint cells + toggles open/closed.
	var door_origin := base_cell + Vector3i(4, 1, -4)
	var stone: int = int(world.GetBlockModel("Stone"))
	tool.set_voxel(door_origin + Vector3i(0, -1, 0), stone)
	tool.set_voxel(door_origin + Vector3i(1, -1, 0), stone)
	tool.set_voxel(door_origin + Vector3i(0, 3, 0), stone)
	tool.set_voxel(door_origin + Vector3i(1, 3, 0), stone)
	_clear_box(tool, door_origin, 2, 0, 2)
	var door_id := ""
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if file.ends_with("Door.res"):
			door_id = file.get_basename()
			break
	assert_str(door_id).is_not_empty()
	player.ClearMainInventory()
	player.GiveItem(door_id, 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.PlaceSelectedBlockAt(door_origin)).override_failure_message(
		"Door placement failed in arena").is_true()
	var door = get_tree().get_nodes_in_group("placed_doors").back()
	_aim_player_at(player, door.global_position + Vector3(0.25, 0.75, 0.0))
	assert_bool(player.RefreshSmartInteractForTest(false)).is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Door")
	assert_int(int(player.SmartInteractCellCount)).is_equal(6)
	ui.RefreshMechanicalHudForTest()
	assert_int(int(si.HighlightedCellCount)).is_equal(6)
	assert_bool(si.UsesBoxOverlay).is_false()
	assert_int(int(si.OutlineMeshCount)).is_greater(0)
	assert_int(int(si.NearbyOutlineCount)).override_failure_message(
		"Nearby unselected IceChest should receive a secondary silver-white outline").is_greater(0)
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact door should open").is_true()
	assert_bool(door.IsOpen).is_true()
	player.RefreshSmartInteractForTest(false)
	assert_bool(player.TryActivateSmartInteract()).is_true()
	assert_bool(door.IsOpen).is_false()

	# 3. Wiring switch: single-cell target and TriggerAt activation.
	var switch_cell := base_cell + Vector3i(4, 2, 2)
	world.Wiring.AddDeviceColored(switch_cell, "Switch", 0)
	var switch_state_before: bool = bool(world.Wiring.GetDeviceStateAt(switch_cell))
	_aim_player_at(player, terrain.to_global(Vector3(switch_cell) + Vector3.ONE * 0.5))
	assert_bool(player.RefreshSmartInteractForTest(false)).is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Switch")
	assert_int(int(player.SmartInteractCellCount)).is_equal(1)
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact switch should trigger wiring").is_true()
	assert_bool(bool(world.Wiring.GetDeviceStateAt(switch_cell))).is_equal(not switch_state_before)

	# 4. Teleportation Pylon: 3-cell base highlight and opens Pylon panel.
	var pylon_cell := base_cell + Vector3i(4, 1, 4)
	tool.set_voxel(pylon_cell + Vector3i.DOWN, stone)
	player.ClearMainInventory()
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.PlaceSelectedBlockAt(pylon_cell)).override_failure_message(
		"Pylon placement failed in arena").is_true()
	var pylon = get_tree().get_nodes_in_group("placed_pylon").back()
	_aim_player_at(player, pylon.global_position + Vector3.UP * 0.85)
	player.RefreshSmartInteractForTest(false)
	if not player.SmartInteractShowing:
		# Pylon model center can sit slightly above the first aim; aim at its upper crystal.
		player.SetSmartCursorAimForTest(player.global_position + Vector3(0.0, 0.45, 0.0),
			(pylon.global_position + Vector3(0.0, 1.2, 0.0) - (player.global_position + Vector3(0.0, 0.45, 0.0))).normalized())
		player.RefreshSmartInteractForTest(false)
	assert_bool(player.SmartInteractShowing).override_failure_message(
		"Smart Interact should find placed Pylon").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Pylon")
	assert_str(str(player.SmartInteractTargetId)).is_equal("Purity")
	assert_int(int(player.SmartInteractCellCount)).is_equal(3)
	ui.RefreshMechanicalHudForTest()
	assert_bool(si.UsesBoxOverlay).is_false()
	assert_int(int(si.OutlineMeshCount)).is_greater(0)
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact pylon should open pylon panel").is_true()
	assert_bool(ui.PylonMenuOpen).is_true()
	ui.ClosePylonPanel()

	# 4b. Plain WoodenChest ("Chest") and personal Bank ("PiggyBank") must both be Smart Interact targets.
	var plain_chest_origin := base_cell + Vector3i(4, 1, -2)
	_stone_floor(world, tool, plain_chest_origin + Vector3i(-1, -1, -1), 3, 4)
	_clear_box(tool, plain_chest_origin + Vector3i(0, 1, 0), 1, 0, 2)
	player.ClearMainInventory()
	player.GiveItem("Chest", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.PlaceSelectedBlockAt(plain_chest_origin)).override_failure_message(
		"Plain WoodenChest placement failed").is_true()
	var plain_chest: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and node.VoxelPos == plain_chest_origin:
			plain_chest = node
			break
	assert_object(plain_chest).is_not_null()
	player.ClearMainInventory()
	_aim_player_at(player, plain_chest.global_position + Vector3.UP * 0.5)
	assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
		"Plain WoodenChest should be targeted by Smart Interact").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Chest")

	var piggy_cell := base_cell + Vector3i(-2, 1, 3)
	_stone_floor(world, tool, piggy_cell + Vector3i(-1, -1, -1), 3, 3)
	_clear_box(tool, piggy_cell, 1, 0, 2)
	player.ClearMainInventory()
	player.GiveItem("PiggyBank", 1)
	player.SelectHotbarSlot(0)
	var piggy_placed: bool = bool(player.PlaceSelectedBlockAt(piggy_cell))
	if piggy_placed:
		var piggy: Node3D = null
		for node in get_tree().get_nodes_in_group("placed_furniture"):
			if is_instance_valid(node) and str(node.FurnitureId) == "PiggyBank" and node.VoxelPos == piggy_cell:
				piggy = node
				break
		assert_object(piggy).is_not_null()
		player.ClearMainInventory()
		_aim_player_at(player, piggy.global_position + Vector3.UP * 0.25)
		assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
			"PiggyBank should be targeted by Smart Interact").is_true()
		assert_str(str(player.SmartInteractKindName)).is_equal("Bank")
		ui.RefreshMechanicalHudForTest()
		assert_bool(si.UsesBoxOverlay).is_false()
		assert_int(int(si.OutlineMeshCount)).is_greater(0)
		piggy.queue_free()
		await get_tree().process_frame

	# 5. Potion of Return home gate: cyan highlight and activation returns once.
	player.ClearMainInventory()
	player.SetSmartCursorWanted(false, false)
	player.GiveItem("PotionOfReturn", 1)
	player.SelectHotbarSlot(0)
	var original_pos: Vector3 = player.global_position
	player.UseSelectedItem()
	player.AdvancePotionUseForTest(0.2)
	await get_tree().process_frame
	var home_portal: Node3D = null
	for node in get_tree().get_nodes_in_group("potion_of_return_portal"):
		if is_instance_valid(node) and node.IsHomePortal:
			home_portal = node
			break
	assert_object(home_portal).is_not_null()
	player.SetSmartCursorWanted(true, false)
	var portal_center: Vector3 = home_portal.global_position
	player.SetSmartCursorAimForTest(portal_center + Vector3(0.0, 0.2, 1.2), Vector3(0.0, 0.0, -1.0))
	player.RefreshSmartInteractForTest(false)
	if not player.SmartInteractShowing:
		var near_origin: Vector3 = portal_center + Vector3(0.6, 0.2, 0.8)
		player.SetSmartCursorAimForTest(near_origin, (portal_center - near_origin).normalized())
		player.RefreshSmartInteractForTest(false)
	assert_bool(player.SmartInteractShowing).is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("PotionOfReturn")
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact return gate should return the player").is_true()
	assert_bool(bool(player.PotionOfReturnActive)).is_false()
	assert_int(int(player.PotionOfReturnReturns)).is_equal(1)
	assert_bool(player.global_position.distance_to(original_pos) < 0.5).is_true()

	# 6. Town NPC: cyan bounds highlight and conversation activation.
	var npc: Node3D = npc_keeper
	assert_object(npc).override_failure_message("Expected a town NPC for Smart Interact").is_not_null()
	player.global_position = base_cell
	npc.global_position = player.global_position + Vector3(0.0, 0.0, 2.0)
	var npc_center: Vector3 = npc.global_position + Vector3.UP * 0.45
	var npc_origin: Vector3 = npc_center + Vector3.UP * 1.2
	player.global_position = npc.global_position
	player.SetSmartCursorAimForTest(npc_origin, Vector3.DOWN)
	player.ClearMainInventory()
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
		"Smart Interact should select town NPC").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Npc")
	ui.RefreshMechanicalHudForTest()
	assert_bool(si.IsShowing).is_true()
	assert_int(int(si.HighlightedCellCount)).is_equal(0)
	assert_bool(si.UsesBoxOverlay).override_failure_message(
		"NPC Smart Interact must use sprite silhouette outline, never a box").is_false()
	assert_int(int(si.OutlineMeshCount)).is_greater(0)
	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact NPC should start conversation").is_true()
	assert_bool(ui.IsTalking).is_true()

	ui.RefreshMechanicalHudForTest()
	player.SetSmartCursorWanted(false, false)
	ui.RefreshMechanicalHudForTest()
	assert_bool(si.IsShowing).is_false()
	player.ClearSmartCursorAimForTest()
	await Helper.dispose_world(self, world)
