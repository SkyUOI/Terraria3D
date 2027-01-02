extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FURNITURE-CHAIR-SITTING-FISHING-BONUS:
# - Vanilla PlayerSittingHelper right-click / Smart Interact chair seating
#   within 40 px (1.25 m 3D mapping), seated forward/facing +Z, camera drop.
# - Movement/jump/mount/removed chair stands up; fishing gets vanilla +5 skill.


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var terrain: VoxelTerrain = world.get_node("Terrarin")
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
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui, terrain]


func _build_arena(world: Node, terrain: VoxelTerrain, floor_cell: Vector3i) -> void:
	var tool := terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(floor_cell.x - 8, floor_cell.x + 9):
		for z in range(floor_cell.z - 8, floor_cell.z + 9):
			tool.set_voxel(Vector3i(x, floor_cell.y, z), stone)
			for y in range(floor_cell.y + 1, floor_cell.y + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)


func _place_chair(player: CharacterBody3D, item_id: String, cell: Vector3i) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Place " + item_id + " at " + str(cell)).is_true()
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	return null


func _place_player_beside_chair(player: CharacterBody3D, chair: Node3D, offset: Vector3) -> void:
	player.SitUp()
	player.rotation = Vector3.ZERO
	player.global_position = chair.global_position + Vector3(offset.x, float(player.FeetOffsetY), offset.z)
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	await get_tree().process_frame


func test_chair_sitting_smart_interact_and_right_click() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var terrain: VoxelTerrain = holder[3]
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var floor_cell := base + Vector3i(0, 3, 0)
	_build_arena(world, terrain, floor_cell)
	await get_tree().process_frame

	var chair_cell := floor_cell + Vector3i(2, 1, 2)
	var chair: Node3D = _place_chair(player, "WoodenChair", chair_cell)
	assert_object(chair).override_failure_message("WoodenChair placement missing").is_not_null()
	await get_tree().process_frame
	await _place_player_beside_chair(player, chair, Vector3(0.7, 0.0, 0.0))

	assert_bool(bool(player.IsSitting)).is_false()
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(0.4, 0.001)

	# Smart Interact exposes the chair as a Seat target with 1x2 highlight cells.
	var seat_center: Vector3 = chair.global_position + Vector3(0.0, 0.5, 0.0)
	var aim_origin: Vector3 = player.global_position + Vector3(0.0, 0.45, 0.0)
	player.SetSmartCursorAimForTest(aim_origin, (seat_center - aim_origin).normalized())
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartInteractForTest(false)).override_failure_message(
		"Smart Interact should find WoodenChair").is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Seat")
	assert_str(str(player.SmartInteractTargetId)).is_equal("WoodenChair")
	assert_int(int(player.SmartInteractCellCount)).is_equal(2)
	ui.RefreshMechanicalHudForTest()
	var overlay = ui.SmartInteractOverlayNode
	assert_object(overlay).override_failure_message("SmartInteract overlay missing").is_not_null()
	if overlay != null:
		assert_bool(overlay.IsShowing).is_true()
		assert_str(str(overlay.ActiveKindName)).is_equal("Seat")
		assert_int(int(overlay.HighlightedCellCount)).is_equal(2)

	assert_bool(player.TryActivateSmartInteract()).override_failure_message(
		"Smart Interact activation should sit on the chair").is_true()
	assert_bool(bool(player.IsSitting)).is_true()
	assert_bool(bool(player.IsSittingOnSeat)).is_true()
	assert_bool(bool(player.SittingOnToilet)).is_false()
	assert_object(player.SittingChair).is_same(chair)
	var seat_pos: Vector3 = chair.global_position
	assert_float(float(player.global_position.x - seat_pos.x)).is_equal_approx(0.0, 0.001)
	assert_float(float(player.global_position.z - seat_pos.z)).is_equal_approx(0.0, 0.001)
	assert_float(float(player.global_position.y - float(player.FeetOffsetY) - seat_pos.y)).is_equal_approx(0.0, 0.001)
	# Vanilla chair faces +Z (backrest at -Z): player forward (-basis.z) points +Z.
	assert_float((-player.global_transform.basis.z).dot(Vector3.BACK)).is_greater(0.99)
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(0.4 - 0.28, 0.001)

	# Third-person camera drop and 3D seated leg pose.
	player.SetThirdPersonView(true)
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(1.15 - 0.28, 0.001)
	var leg_l := player.get_node_or_null("PlayerModel/Character_Root/Leg_L") as Node3D
	var leg_r := player.get_node_or_null("PlayerModel/Character_Root/Leg_R") as Node3D
	assert_object(leg_l).override_failure_message("Player voxel Leg_L missing").is_not_null()
	assert_object(leg_r).override_failure_message("Player voxel Leg_R missing").is_not_null()
	if leg_l != null and leg_r != null:
		assert_bool(absf(leg_l.rotation_degrees.x) > 45.0).override_failure_message(
			"Seated Leg_L should bend forward").is_true()
		assert_bool(absf(leg_r.rotation_degrees.x) > 45.0).override_failure_message(
			"Seated Leg_R should bend forward").is_true()
	player.SetThirdPersonView(false)
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(0.4 - 0.28, 0.001)

	# Activating the same chair again stands up and restores standing view.
	player.SetSmartCursorAimForTest(aim_origin, (seat_center - aim_origin).normalized())
	assert_bool(player.RefreshSmartInteractForTest(false)).is_true()
	assert_str(str(player.SmartInteractKindName)).is_equal("Seat")
	assert_bool(player.TryActivateSmartInteract()).is_true()
	assert_bool(bool(player.IsSitting)).is_false()
	assert_bool(bool(player.IsSittingOnSeat)).is_false()
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(0.4, 0.001)
	assert_float((-player.global_transform.basis.z).dot(Vector3.BACK)).is_greater(0.99)
	player.SetThirdPersonView(true)
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(1.15, 0.001)
	if leg_l != null and leg_r != null:
		assert_float(absf(leg_l.rotation_degrees.x)).override_failure_message(
			"Standing up should restore Leg_L rest rotation").is_less(5.0)
		assert_float(absf(leg_r.rotation_degrees.x)).override_failure_message(
			"Standing up should restore Leg_R rest rotation").is_less(5.0)
	player.SetThirdPersonView(false)

	# Right-click use-tile path (vanilla Player.LookForTileInteractions): aim at chair.
	player.SetSmartCursorWanted(false, false)
	player.global_position = Vector3(seat_pos.x, seat_pos.y + float(player.FeetOffsetY), seat_pos.z + 0.85)
	player.rotation = Vector3.ZERO
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	await get_tree().process_frame
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).override_failure_message("Player camera should be current").is_not_null()
	if camera != null:
		var click_point: Vector2 = camera.unproject_position(seat_center)
		assert_bool(player.TryUseChairAt(click_point)).override_failure_message(
			"Right-click chair should seat the player").is_true()
		assert_bool(bool(player.IsSitting)).is_true()
		assert_object(player.SittingChair).is_same(chair)
		# Clicking the chair again toggles back to standing.
		var click_point2: Vector2 = camera.unproject_position(seat_center)
		assert_bool(player.TryUseChairAt(click_point2)).override_failure_message(
			"Right-click seated chair should stand up").is_true()
		assert_bool(bool(player.IsSitting)).is_false()

	# Toilet seat flag (vanilla ExtraSeatInfo.IsAToilet for tile 15 frame / 497).
	var toilet_cell := floor_cell + Vector3i(-2, 1, 2)
	var toilet: Node3D = _place_chair(player, "GoldenToilet", toilet_cell)
	assert_object(toilet).is_not_null()
	if toilet != null:
		await _place_player_beside_chair(player, toilet, Vector3(0.6, 0.0, 0.0))
		assert_bool(player.TrySitOnChair(toilet)).override_failure_message(
			"GoldenToilet should be sittable").is_true()
		assert_bool(bool(player.SittingOnToilet)).is_true()
		assert_bool(player.TrySitOnChair(toilet)).is_true()
		assert_bool(bool(player.IsSitting)).is_false()

	player.ClearSmartCursorAimForTest()
	player.SetSmartCursorWanted(false, false)
	await Helper.dispose_world(self, world)


func test_chair_sitting_fishing_bonus_and_standup_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = holder[3]
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var floor_cell := base + Vector3i(0, 3, 0)
	_build_arena(world, terrain, floor_cell)
	await get_tree().process_frame

	var chair_cell := floor_cell + Vector3i(2, 1, 2)
	var chair: Node3D = _place_chair(player, "WoodenChair", chair_cell)
	var far_cell := floor_cell + Vector3i(-3, 1, 2)
	await get_tree().process_frame

	# Vanilla GetFishingConditions sitting.TryGetSittingBlock +5 fishing skill:
	# GoldenFishingRod 50 + MasterBait 50 = 100; midday *0.8 = 80; seated (105)*0.8 = 84.
	var fishing = world.Fishing
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 20)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	player.LuckOverrideForTest = 0.0
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Standing forest fishing level should be 80").is_equal(80)

	await _place_player_beside_chair(player, chair, Vector3(0.7, 0.0, 0.0))
	assert_bool(player.TrySitOnChair(chair)).is_true()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Sitting should add vanilla +5 fishing skill (80 -> 84)").is_equal(84)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(player.global_position + Vector3(0.0, 0.2, -3.0))
	assert_bool(bool(fishing.ReelIn(player))).override_failure_message(
		"ReelIn should resolve sitting bonus").is_true()
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"ReelIn LastFishingLevel should include sitting +5").is_equal(84)

	# Movement input stands up (vanilla controlLeft/Right/Up/Down/Jump).
	Input.action_press("move_left")
	player.UpdateSittingForTest()
	Input.action_release("move_left")
	assert_bool(bool(player.IsSitting)).override_failure_message(
		"Pressing a movement key must stand up").is_false()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Standing up removes sitting bonus").is_equal(80)

	# Jump stands up.
	assert_bool(player.TrySitOnChair(chair)).is_true()
	Input.action_press("jump")
	player.UpdateSittingForTest()
	Input.action_release("jump")
	assert_bool(bool(player.IsSitting)).override_failure_message(
		"Jumping must stand up").is_false()

	# Distance > 40 px (1.25 m) rejects sitting; place a chair 3 tiles away (1.5 m).
	player.ClearMainInventory()
	player.GiveItem("WoodenChair", 2)
	player.SelectItemById("WoodenChair")
	assert_bool(player.PlaceSelectedBlockAt(far_cell)).is_true()
	var far_chair: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WoodenChair" and node.VoxelPos == far_cell:
			far_chair = node
			break
	assert_object(far_chair).is_not_null()
	if far_chair != null:
		player.global_position = Vector3(chair.global_position.x, chair.global_position.y + float(player.FeetOffsetY), chair.global_position.z + 0.7)
		assert_bool(player.TrySitOnChair(far_chair)).override_failure_message(
			"Chair 1.5 m away must be outside the 1.25 m snap range").is_false()
		assert_bool(bool(player.IsSitting)).is_false()

	# Removing the chair while seated stands the player up on the next sitting tick.
	player.global_position = chair.global_position + Vector3(0.7, float(player.FeetOffsetY), 0.0)
	assert_bool(player.TrySitOnChair(chair)).is_true()
	# Mine the chair through the real pickaxe route (small furniture accumulates 100 HitTile damage).
	for _strike in range(4):
		if not is_instance_valid(chair) or chair.is_queued_for_deletion():
			break
		assert_bool(player.HitVoxelWithTool(chair_cell, "CopperPickaxe")).is_true()
		await get_tree().process_frame
	assert_bool(not is_instance_valid(chair) or chair.is_queued_for_deletion()).override_failure_message(
		"Mined WoodenChair should be removed").is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	player.UpdateSittingForTest()
	assert_bool(bool(player.IsSitting)).override_failure_message(
		"Removed chair support must clear sitting state").is_false()
	assert_float(float(player.CameraEyeHeightForTest)).is_equal_approx(0.4, 0.001)

	await Helper.dispose_world(self, world)
