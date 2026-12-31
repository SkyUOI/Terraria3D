extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-RIDER-SLOPE-VISUAL:
# Third-person PlayerModel (PlayerHd2dQuad) rolls with the cart's wheel-sampled
# rail slope around the feet pivot, disables FixedY billboarding while tilted,
# and restores upright/billboard on flat rail and dismount.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _model_x(spec, frame: int) -> int:
	return int(spec.TrackFrameModelForTest("MinecartTrack", false, frame))

func _teleport(world: Node, player: CharacterBody3D, cell: Vector3i,
		feet_local_y: float, feet_off: float) -> void:
	player.global_position = world.Terrain.to_global(Vector3(
		float(cell.x) + 0.5, feet_local_y + feet_off, float(cell.z) + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_third_person_rider_tilts_with_minecart_and_restores_upright() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 20, 0)
	_clear_area(tool, base, 16, -4, 8, 10)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(base.x - 16, base.x + 17):
		for z in range(base.z - 10, base.z + 11):
			tool.set_voxel(Vector3i(x, base.y - 3, z), stone)

	# Frame 6 +X ramp connected to a flat approach; flat comparison rail further along Z.
	var slope := base
	tool.set_voxel(slope + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(slope, _model_x(spec, 6))
	var flat := base + Vector3i(0, 0, 6)
	tool.set_voxel(flat + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(flat, _model_x(spec, 1))

	player.SetThirdPersonView(true)
	await get_tree().physics_frame
	player.RefreshAppearance()
	await get_tree().physics_frame
	assert_bool(bool(player.PlayerModelVisible)).override_failure_message(
		"Third person player model should be visible").is_true()
	assert_bool(bool(player.ThirdPersonModelUpright)).is_true()

	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5

	await _teleport(world, player, slope, float(base.y) + 0.265, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Cart should snap onto connected frame 6 ramp").is_true()
	assert_bool(float(spec.TrackSlopeRadians) > 0.03).is_true()
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.MinecartVisualSlopeActive)).is_true()
	assert_bool(bool(spec.RiderVisualSlopeActive)).override_failure_message(
		"Third-person rider should enter sloped visual mode").is_true()
	assert_bool(not bool(spec.RiderVisualBillboardEnabled)).override_failure_message(
		"Tilted rider quad must disable FixedY billboarding").is_true()
	assert_float(float(spec.RiderVisualRollRadians)).override_failure_message(
		"Rider roll should match cart roll").is_equal_approx(float(spec.MinecartVisualRollRadians), 0.001)
	assert_bool(bool(player.ThirdPersonModelUpright)).override_failure_message(
		"Rider PlayerModel should no longer be upright while tilted").is_false()
	var tilted_rot: Vector3 = player.PlayerModelRotationDegrees
	assert_bool(tilted_rot.length() > 1.0).override_failure_message(
		"Rider PlayerModel should show non-zero tilt rotation (got %s)" % str(tilted_rot)).is_true()

	# Flat rail restores upright PlayerModel and FixedY billboard.
	await _teleport(world, player, flat, float(base.y) + 0.14, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.RiderVisualSlopeActive)).is_false()
	assert_bool(bool(spec.RiderVisualBillboardEnabled)).override_failure_message(
		"Flat rail should restore rider FixedY billboard").is_true()
	assert_float(absf(float(spec.RiderVisualRollRadians))).is_less(0.001)
	assert_bool(bool(player.ThirdPersonModelUpright)).override_failure_message(
		"Flat rail should restore upright PlayerModel").is_true()

	# Re-enter slope then dismount: rider restores upright/billboard.
	await _teleport(world, player, slope, float(base.y) + 0.265, feet_off)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.RiderVisualSlopeActive)).is_true()
	player.ToggleMount()
	await get_tree().physics_frame
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.RiderVisualSlopeActive)).is_false()
	assert_bool(bool(spec.RiderVisualBillboardEnabled)).is_true()
	assert_bool(bool(player.ThirdPersonModelUpright)).is_true()

	await Helper.dispose_world(self, world)
