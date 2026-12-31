extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-TRACKCOLLISION-PARITY:
# Vanilla TrackCollision behaviors: paired Front/Back layer selection with follow
# Down/Up input, regular bumper (-1), bouncy bumper (-2), 45-degree ramp launch (-3),
# open-end detach (-4), wheel-derived slope, and wire switch layer flip.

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

func _release_movement() -> void:
	for action in ["move_left", "move_right", "move_forward", "move_back", "jump"]:
		Input.action_release(action)

func _model_x(spec, frame: int) -> int:
	return int(spec.TrackFrameModelForTest("MinecartTrack", false, frame))

func _teleport_to_track(world: Node, player: CharacterBody3D, cell: Vector3i,
		surface: float, feet_off: float) -> void:
	_release_movement()
	player.global_position = world.Terrain.to_global(Vector3(
		float(cell.x) + 0.5, float(cell.y) + surface + feet_off, float(cell.z) + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_paired_layers_end_markers_ramp_slope_and_wire_switch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 20, 0)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 24, base.y - 4, base.z - 12), Vector3(48, 14, 24))):
			break
		await get_tree().physics_frame
	_clear_area(tool, base, 22, -4, 8, 10)
	var stone := int(world.GetBlockModel("Stone"))
	# Solid floor row far below so detached carts do not fall forever during the assertions.
	for x in range(base.x - 22, base.x + 23):
		for z in range(base.z - 10, base.z + 11):
			tool.set_voxel(Vector3i(x, base.y - 3, z), stone)

	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5

	# ── 1. Paired Track layer selection follows vanilla TrackCollision: at
	# shared columns 4/5 both frames have TileHeight 6 and state is OnTrack;
	# moving left into column 3 with Down selects lower Back (frame 1 P6)
	# while Up selects higher Front (frame 7 P4).
	var paired := base
	tool.set_voxel(paired + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(paired, int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 7, 1)))
	await _teleport_to_track(world, player, paired, 0.14, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Cart should snap onto paired track shared column").is_true()
	assert_bool(bool(spec.IsOnBackTrackLayer)).override_failure_message(
		"Paired track should start on FrontTrack by default").is_false()
	Input.action_press("move_left")
	Input.action_press("move_back")
	for _i in range(40):
		await get_tree().physics_frame
		if bool(spec.IsOnBackTrackLayer):
			break
	Input.action_release("move_back")
	Input.action_release("move_left")
	assert_bool(bool(spec.IsOnBackTrackLayer)).override_failure_message(
		"Moving left into the branch column while holding Down should select BackTrack").is_true()
	var down_feet: float = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(down_feet).override_failure_message(
		"BackTrack frame 1 at column 3 should sit at +0.14").is_equal_approx(float(base.y) + 0.14, 0.03)

	await _teleport_to_track(world, player, paired, 0.14, feet_off)
	Input.action_press("move_left")
	Input.action_press("move_forward")
	for _i in range(40):
		await get_tree().physics_frame
		if bool(spec.IsOnMinecartTrack) and not bool(spec.IsOnBackTrackLayer):
			var lf: Vector3 = world.Terrain.to_local(player.global_position)
			if lf.y - feet_off > float(base.y) + 0.2:
				break
	Input.action_release("move_forward")
	Input.action_release("move_left")
	assert_bool(bool(spec.IsOnBackTrackLayer)).override_failure_message(
		"Holding Up into the branch column should select the higher FrontTrack layer").is_false()
	var up_feet: float = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(up_feet).override_failure_message(
		"FrontTrack frame 7 at column 3 (TileHeight P4) should sit at +0.265").is_equal_approx(float(base.y) + 0.265, 0.035)

	# ── 2. Wheel-derived slope: frame 6 rises toward +X.
	var slope_cell := base + Vector3i(0, 0, 6)
	tool.set_voxel(slope_cell + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(slope_cell, _model_x(spec, 6))
	await _teleport_to_track(world, player, slope_cell, 0.2025, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	assert_bool(float(spec.TrackSlopeRadians) > 0.03).override_failure_message(
		"Frame 6 +X ramp should produce positive wheel slope (got %.4f)" % float(spec.TrackSlopeRadians)).is_true()

	# ── 3. Regular bumper (-1): frame 10 stops at the bumper run and remains on track.
	var bumper_z := base.z - 6
	var bumper := Vector3i(base.x, base.y, bumper_z)
	tool.set_voxel(bumper + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(bumper, _model_x(spec, 10))
	await _teleport_to_track(world, player, bumper + Vector3i.LEFT, 0.14, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	var bumper_hits := int(spec.TrackRegularBumperHits)
	Input.action_press("move_right")
	var hit_bumper := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(spec.TrackRegularBumperHits) > bumper_hits:
			hit_bumper = true
			break
	Input.action_release("move_right")
	assert_bool(hit_bumper).override_failure_message(
		"Cart should hit regular bumper frame 10").is_true()
	assert_bool(bool(spec.TrackBumperStoppedThisTick)).is_true()
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Regular bumper should keep cart on track").is_true()
	assert_float(absf(player.velocity.x)).override_failure_message(
		"Regular bumper should stop horizontal motion (vx=%.3f)" % player.velocity.x).is_less(0.15)
	var bumper_local: Vector3 = world.Terrain.to_local(player.global_position)
	assert_float(bumper_local.x).override_failure_message(
		"Cart should stop at bumper threshold, not pass through").is_less(float(bumper.x) + 0.3)

	# ── 4. Bouncy bumper (-2): frame 25 reflects +X velocity back to -X while staying on track.
	var bounce_z := base.z - 2
	var bounce := Vector3i(base.x, base.y, bounce_z)
	tool.set_voxel(bounce + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(bounce, _model_x(spec, 25))
	await _teleport_to_track(world, player, bounce + Vector3i.LEFT, 0.14, feet_off)
	var bounce_hits := int(spec.TrackBouncyBumperHits)
	Input.action_press("move_right")
	var bounced := false
	for _i in range(180):
		await get_tree().physics_frame
		if int(spec.TrackBouncyBumperHits) > bounce_hits:
			bounced = true
			break
	Input.action_release("move_right")
	assert_bool(bounced).override_failure_message(
		"Cart should hit bouncy bumper frame 25").is_true()
	assert_bool(bool(spec.TrackBumperBouncedThisTick)).is_true()
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Bouncy bumper should keep cart on track").is_true()
	assert_bool(player.velocity.x < -0.05).override_failure_message(
		"Bouncy bumper should reverse +X velocity (got vx=%.3f)" % player.velocity.x).is_true()

	# ── 5. Ramp (-3): frame 16 launches cart upward at 45 deg and detaches it.
	if int(spec.TrackBouncyBumperHits) > 0:
		# Wait out any remaining motion / cooldown before staging the ramp.
		for _i in range(3):
			await get_tree().physics_frame
	var ramp_z := base.z + 2
	var ramp := Vector3i(base.x, base.y, ramp_z)
	tool.set_voxel(ramp + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(ramp, _model_x(spec, 16))
	await _teleport_to_track(world, player, ramp + Vector3i.LEFT, 0.14, feet_off)
	var ramp_count := int(spec.TrackRampLaunches)
	Input.action_press("move_right")
	var launched := false
	for _i in range(220):
		await get_tree().physics_frame
		if int(spec.TrackRampLaunches) > ramp_count:
			launched = true
			break
	Input.action_release("move_right")
	assert_bool(launched).override_failure_message(
		"Cart should launch from ramp frame 16").is_true()
	assert_bool(bool(spec.TrackRampLaunchedThisTick)).is_true()
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Ramp launch should detach cart from track").is_false()
	assert_bool(player.velocity.y > 0.05).override_failure_message(
		"Ramp frame 16 approached from its low left conn 2 should launch upward (vy=%.3f)" % player.velocity.y).is_true()
	assert_bool(player.velocity.x > 0.05).is_true()
	# Let the post-launch reattach cooldown expire before staging the next rail.
	for _i in range(20):
		await get_tree().physics_frame

	# ── 6. Open end (-4): frame 14 detaches when moving out its open left end.
	var open_z := base.z + 6
	var open_cell := Vector3i(base.x, base.y, open_z)
	tool.set_voxel(open_cell, _model_x(spec, 14))
	tool.set_voxel(open_cell + Vector3i.RIGHT, _model_x(spec, 1))
	await _teleport_to_track(world, player, open_cell + Vector3i.RIGHT, 0.14, feet_off)
	# Frame 14 open end is on the left; start on its right neighbor and push left.
	var open_count := int(spec.TrackOpenEndsLeft)
	Input.action_press("move_left")
	var left_open := false
	for _i in range(200):
		await get_tree().physics_frame
		if int(spec.TrackOpenEndsLeft) > open_count:
			left_open = true
			break
	Input.action_release("move_left")
	assert_bool(left_open).override_failure_message(
		"Cart should leave frame 14 open end").is_true()
	assert_bool(bool(spec.IsOnMinecartTrack)).is_false()

	# ── 7. Wire pulse switch: paired normal track swaps Front <-> Back via WiringSystem.
	var switch_cell := base + Vector3i(8, 0, 0)
	tool.set_voxel(switch_cell, int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 1, 4)))
	assert_bool(world.Wiring.PlaceWireColor(switch_cell, 0)).is_true()
	world.Wiring.TriggerAt(switch_cell)
	assert_int(spec.TrackFrameAtForTest(switch_cell)).override_failure_message(
		"Wire pulse should swap paired FrontTrack/BackTrack").is_equal(4)
	assert_int(spec.TrackBackFrameAtForTest(switch_cell)).is_equal(1)
	world.Wiring.TriggerAt(switch_cell)
	assert_int(spec.TrackFrameAtForTest(switch_cell)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(switch_cell)).is_equal(4)

	_release_movement()
	tool = null
	await Helper.dispose_world(self, world)
