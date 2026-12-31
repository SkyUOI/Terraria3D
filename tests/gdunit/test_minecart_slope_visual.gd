extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-SLOPE-VISUAL:
# The wheel-sampled rail slope is applied as a camera-aligned visible cart roll
# while riding sloped rails, and the sprite returns to FixedY billboarding off-rail.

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
		surface: float, feet_off: float) -> void:
	player.global_position = world.Terrain.to_global(Vector3(
		float(cell.x) + 0.5, float(cell.y) + surface + feet_off, float(cell.z) + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_minecart_sprite_rolls_on_wheel_slope_and_restores_billboard() -> void:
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

	# Build a frame 6 +X ramp with a flat approach at the same height; frame 6's
	# high right connection rises toward an upper cell, so no same-level right neighbor.
	var slope := base
	tool.set_voxel(slope + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(slope, _model_x(spec, 6))
	# Flat comparison track further along Z.
	var flat := base + Vector3i(0, 0, 5)
	tool.set_voxel(flat + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(flat, _model_x(spec, 1))
	tool.set_voxel(flat + Vector3i.RIGHT, _model_x(spec, 1))

	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5

	await _teleport(world, player, slope, 0.2025, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	assert_bool(float(spec.TrackSlopeRadians) > 0.03).override_failure_message(
		"Wheel slope should be positive on frame 6 (got %.4f)" % float(spec.TrackSlopeRadians)).is_true()
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.MinecartVisualSlopeActive)).override_failure_message(
		"Visible cart should enter sloped roll mode on a ramp").is_true()
	assert_bool(not bool(spec.MinecartVisualBillboardEnabled)).override_failure_message(
		"Slope roll requires non-billboard screen-aligned cart orientation").is_true()
	var roll := float(spec.MinecartVisualRollRadians)
	assert_bool(absf(roll) > 0.015).override_failure_message(
		"Visible cart roll should follow wheel slope magnitude (roll=%.4f)" % roll).is_true()
	assert_bool(signf(roll) == signf(float(spec.TrackSlopeRadians))).override_failure_message(
		"Cart roll sign should match the wheel slope sign when the +X rail points screen-right").is_true()

	# Pure helper projection: camera right +X sees the full X-axis slope.
	var identity_cam := Basis.IDENTITY
	assert_bool(absf(float(spec.MinecartScreenRollForTest(0.4, 1, identity_cam))) > 0.3).is_true()
	# Camera yawed 90 degrees: track X runs along view depth -> no visible roll.
	var yawed := Basis(Vector3.UP, PI / 2.0)
	assert_bool(absf(float(spec.MinecartScreenRollForTest(0.4, 1, yawed))) < 0.05).override_failure_message(
		"Rail axis parallel to camera view should not roll the cart").is_true()
	# Z-axis track under the same yaw projects along camera right with opposite sign.
	assert_bool(absf(float(spec.MinecartScreenRollForTest(0.4, 2, yawed))) > 0.3).is_true()

	# Flat track restores FixedY billboard and resets roll/basis.
	await _teleport(world, player, flat, 0.14, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.MinecartVisualSlopeActive)).is_false()
	assert_bool(bool(spec.MinecartVisualBillboardEnabled)).override_failure_message(
		"Flat rail should restore FixedY billboard").is_true()
	assert_float(absf(float(spec.MinecartVisualRollRadians))).is_less(0.001)

	# Dismount / detach also restores billboard.
	await _teleport(world, player, slope, 0.2025, feet_off)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.MinecartVisualSlopeActive)).is_true()
	player.ToggleMount()
	await get_tree().physics_frame
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(spec.MinecartVisualSlopeActive)).is_false()
	assert_bool(bool(spec.MinecartVisualBillboardEnabled)).is_true()
	await Helper.dispose_world(self, world)
