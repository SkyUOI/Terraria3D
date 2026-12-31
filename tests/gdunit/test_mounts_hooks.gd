extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COMBAT-MOUNTS-MINECARTS-HOOKS:
# - Vanilla Mount.Initialize stats, authentic mount sheets and toggle behavior
# - Slime/Pillion auto-bounce, Bee hover fuel/fatigue, Unicorn two-tier run acceleration,
#   UFO/Witch Broom infinite hover and flight speeds
# - Minecart rails (placeable voxel tracks, connection masks, persistence, auto-magnet snap,
#   centerline alignment, low-friction acceleration, Booster Track +4 impulse, Pressure Track
#   wiring pulse, jump-off detachment)
# - Multi-hook latch limits (default 3, WebSlinger 8), averaged anchor pull, per-hook reach,
#   support-loss release, jump release and mount dismount on hook use.


func _spawn_world(disable_player: bool = true) -> Array:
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
			npc.collision_layer = 0
			npc.collision_mask = 0
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	if disable_player:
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

func _feet_offset_local(player: CharacterBody3D) -> float:
	return float(player.FeetOffsetY) / 0.5

func _feet_cell_y(world: Node, player: CharacterBody3D) -> int:
	var local_y: float = world.Terrain.to_local(player.global_position).y
	return int(floor(local_y - _feet_offset_local(player)))

func _clear_lane_air(world: Node, player: CharacterBody3D, x_from: int = -6, x_to: int = 50) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var feet_y := _feet_cell_y(world, player)
	for x in range(x_from, x_to):
		for y in range(feet_y, feet_y + 9):
			for z in range(-1, 2):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _spawn_local_position(world: Node, player: CharacterBody3D) -> Vector3:
	return world.Terrain.to_global(Vector3(0.5, float(_feet_cell_y(world, player)) + _feet_offset_local(player) + 0.05, 0.5))

func _select_mount(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.ToggleMount()

func _mount_speed_ratio(player: CharacterBody3D, meters: float) -> float:
	return meters / maxf(float(player.EffectiveSpeed), 0.001)

func test_major_mount_stats_visuals_and_toggle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip

	var cases := [
		# item, kind, sprite, frames, visibility prop, expected run px/tick, dash, jump px/tick
		["SlimySaddle", "Slime", "Mount_Slime", 4, "SlimeMountVisible", 4.0, 4.0, 8.25],
		["HoneyedGoggles", "Bee", "Mount_Bee", 12, "BeeMountVisible", 2.0, 2.0, 4.0],
		["BlessedApple", "Unicorn", "Mount_Unicorn", 16, "UnicornMountVisible", 4.0, 12.0, 8.01],
		["CosmicCarKey", "UFO", "Mount_UFO", 8, "UfoMountVisible", 8.0, 8.0, 4.0],
		["BrainScrambler", "Scutlix", "Mount_Scutlix", 12, "ScutlixMountVisible", 8.0, 8.0, 10.01],
		["WallOfFleshGoatMountItem", "Goat", "Extra_169", 16, "GoatMountVisible", 4.0, 12.0, 8.01],
		["Minecart", "Minecart", "Mount_Minecart", 3, "MinecartMountVisible", 13.0, 13.0, 5.15],
	]
	for row in cases:
		assert_bool(_select_mount(player, str(row[0]))).override_failure_message(
			"Could not mount %s" % str(row[0])).is_true()
		assert_str(str(spec.ActiveMountKind)).is_equal(str(row[1]))
		assert_bool(bool(spec.get(str(row[4])))).override_failure_message(
			"Visible mount sprite missing for %s" % str(row[1])).is_true()
		var sprite_name := ""
		var frame_count := 0
		match str(row[1]):
			"Slime":
				sprite_name = str(spec.SlimeMountSpriteName); frame_count = int(spec.SlimeMountFrameCount)
			"Bee":
				sprite_name = str(spec.BeeMountSpriteName); frame_count = int(spec.BeeMountFrameCount)
				assert_bool(bool(spec.BeeWingsVisible)).is_true()
				assert_str(str(spec.BeeWingsSpriteName)).is_equal("Mount_BeeWings")
			"Unicorn":
				sprite_name = str(spec.UnicornMountSpriteName); frame_count = int(spec.UnicornMountFrameCount)
			"UFO":
				sprite_name = str(spec.UfoMountSpriteName); frame_count = int(spec.UfoMountFrameCount)
			"Scutlix":
				sprite_name = str(spec.ScutlixMountSpriteName); frame_count = int(spec.ScutlixMountFrameCount)
			"Goat":
				sprite_name = str(spec.GoatMountSpriteName); frame_count = int(spec.GoatMountFrameCount)
			"Minecart":
				sprite_name = str(spec.MinecartMountSpriteName); frame_count = int(spec.MinecartMountFrameCount)
		assert_str(sprite_name).is_equal(str(row[2]))
		assert_int(frame_count).is_equal(int(row[3]))
		var base_speed := float(player.EffectiveSpeed)
		assert_bool(absf(_mount_speed_ratio(player, float(spec.MountRunSpeedMeters(false))) - float(row[5]) / 3.0) < 0.01).override_failure_message(
			"%s run speed mismatch" % str(row[1])).is_true()
		assert_bool(absf(_mount_speed_ratio(player, float(spec.MountDashSpeedMeters(false))) - float(row[6]) / 3.0) < 0.01).override_failure_message(
			"%s dash speed mismatch" % str(row[1])).is_true()
		assert_bool(absf(float(spec.MountJumpScale) - float(row[7]) / 5.01) < 0.02).override_failure_message(
			"%s jump speed mismatch" % str(row[1])).is_true()
		assert_bool(player.ToggleMount()).is_false()
		assert_bool(bool(spec.IsMounted)).is_false()
		assert_bool(bool(spec.get(str(row[4])))).is_false()

	# Slime/Pillion bouncy traits, fall damage and extra safe fall distance.
	assert_bool(_select_mount(player, "SlimySaddle")).is_true()
	assert_bool(bool(spec.MountConstantJump)).is_true()
	assert_bool(absf(float(spec.MountFallDamageMultiplier) - 0.5) < 0.01).is_true()
	assert_int(int(spec.MountExtraFallBlocks)).is_equal(10)
	player.ToggleMount()
	assert_bool(_select_mount(player, "QueenSlimeMountSaddle")).is_true()
	assert_str(str(spec.ActiveMountKind)).is_equal("Pillion")
	assert_bool(bool(spec.PillionMountVisible)).is_true()
	assert_str(str(spec.PillionMountSpriteName)).is_equal("Extra_204")
	assert_int(int(spec.PillionMountFrameCount)).is_equal(8)
	player.ToggleMount()

	# Bee/UFO/Witch Broom/UFO flight stats and flags.
	assert_bool(_select_mount(player, "HoneyedGoggles")).is_true()
	assert_bool(bool(spec.IsHoverMount)).is_true()
	assert_bool(bool(spec.MountBlocksExtraJumps)).is_true()
	assert_bool(bool(spec.IsFlyingMount)).is_true()
	assert_bool(absf(float(spec.MountFallDamageMultiplier)) < 0.01).is_true()
	player.ToggleMount()
	assert_bool(_select_mount(player, "CosmicCarKey")).is_true()
	assert_bool(bool(spec.IsHoverMount)).is_true()
	assert_bool(bool(spec.IsUfoMount)).is_true()
	player.ToggleMount()
	assert_bool(_select_mount(player, "WitchBroom")).is_true()
	assert_str(str(spec.ActiveMountKind)).is_equal("WitchBroom")
	assert_bool(bool(spec.IsHoverMount)).is_true()
	assert_bool(bool(spec.IsFlyingMount)).is_true()
	assert_bool(bool(spec.WitchBroomMountVisible)).is_true()
	assert_str(str(spec.WitchBroomMountSpriteName)).is_equal("Extra_113")
	assert_bool(absf(_mount_speed_ratio(player, float(spec.MountRunSpeedMeters(false))) - 3.0) < 0.02).is_true()
	player.ToggleMount()

	await Helper.dispose_world(self, world)

func test_slime_auto_bounce_bee_hover_and_unicorn_dash_physics() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	_clear_lane_air(world, player)
	var spawn_pos := _spawn_local_position(world, player)
	await get_tree().physics_frame

	# Slime Mount: high auto-bounce while JUMP is held, with fall damage reduction.
	assert_bool(_select_mount(player, "SlimySaddle")).is_true()
	await get_tree().physics_frame
	var slime_start_y: float = player.global_position.y
	Input.action_press("jump")
	var takeoff_peak := 0.0
	for _i in range(4):
		await get_tree().physics_frame
		takeoff_peak = maxf(takeoff_peak, float(player.velocity.y))
	assert_bool(takeoff_peak > 10.5).override_failure_message(
		"Slime mount jump should be much stronger than base 8 m/s (got %.2f)" % takeoff_peak).is_true()
	assert_bool(player.global_position.y > slime_start_y + 0.15).is_true()
	var rebounced := false
	var airborne_frames := 0
	for _i in range(240):
		await get_tree().physics_frame
		airborne_frames += 1
		if airborne_frames > 20 and player.is_on_floor():
			rebounced = true
			break
	assert_bool(rebounced).override_failure_message("Slime mount never landed for auto-rebound").is_true()
	await get_tree().physics_frame
	assert_bool(player.velocity.y > 10.5).override_failure_message(
		"Slime mount should auto-bounce again while JUMP is held (vy=%.2f)" % float(player.velocity.y)).is_true()
	Input.action_release("jump")
	player.ToggleMount()
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await get_tree().physics_frame
		if player.is_on_floor():
			break

	# Bee Mount: 320-tick hover fuel, fatigue after exhaustion, slow descent.
	assert_bool(_select_mount(player, "HoneyedGoggles")).is_true()
	await get_tree().physics_frame
	var bee_start_y: float = player.global_position.y
	Input.action_press("jump")
	for _i in range(32):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > bee_start_y + 0.7).override_failure_message(
		"Bee hover did not ascend (start=%.2f now=%.2f)" % [bee_start_y, player.global_position.y]).is_true()
	assert_bool(bool(spec.MountHoverThrusting)).is_true()
	assert_bool(float(spec.PirateShipFlightTicks) < 314.0 and float(spec.PirateShipFlightTicks) > 280.0).override_failure_message(
		"Bee hover fuel should drain while thrusting (fuel=%.1f)" % float(spec.PirateShipFlightTicks)).is_true()
	Input.action_release("jump")
	var fuel_after_release := float(spec.PirateShipFlightTicks)
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > bee_start_y + 0.45).override_failure_message(
		"Bee should hover in place after releasing JUMP").is_true()
	assert_bool(absf(float(player.velocity.y)) < 0.8).is_true()
	assert_bool(absf(float(spec.PirateShipFlightTicks) - fuel_after_release) < 0.5).is_true()
	spec.SetMountFlightTicksForTest(1.0)
	Input.action_press("jump")
	for _i in range(12):
		await get_tree().physics_frame
	Input.action_release("jump")
	assert_bool(float(spec.PirateShipFlightTicks) <= 0.01).is_true()
	assert_bool(float(spec.MountFatigue) > 0.0).override_failure_message(
		"Bee should build fatigue after hover fuel runs out").is_true()
	assert_bool(bool(spec.MountHoverThrusting)).is_false()
	var exhausted_y: float = player.global_position.y
	for _i in range(20):
		await get_tree().physics_frame
	assert_bool(player.global_position.y < exhausted_y - 0.1).override_failure_message(
		"Exhausted Bee should slowly descend (%.2f -> %.2f)" % [exhausted_y, player.global_position.y]).is_true()
	player.ToggleMount()
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await get_tree().physics_frame
		if player.is_on_floor():
			break

	# Unicorn Mount: two-tier acceleration up to vanilla dash speed (12 px/tick -> 4x base).
	assert_bool(_select_mount(player, "BlessedApple")).is_true()
	await get_tree().physics_frame
	var unicorn_start_x: float = player.global_position.x
	Input.action_press("move_right")
	var early_speed := 0.0
	for i in range(75):
		await get_tree().physics_frame
		if i == 20:
			early_speed = Vector3(player.velocity.x, 0, player.velocity.z).length()
	var final_speed := Vector3(player.velocity.x, 0, player.velocity.z).length()
	Input.action_release("move_right")
	assert_bool(final_speed > 6.2).override_failure_message(
		"Unicorn mount did not accelerate past normal run speed (speed=%.2f)" % final_speed).is_true()
	assert_bool(final_speed > early_speed + 1.5).override_failure_message(
		"Unicorn secondary dash acceleration did not continue (early=%.2f final=%.2f)" % [early_speed, final_speed]).is_true()
	assert_bool(player.global_position.x > unicorn_start_x + 2.0).is_true()
	await Helper.dispose_world(self, world)

func test_ufo_and_witch_broom_hover_flight() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	_clear_lane_air(world, player)
	var spawn_pos := _spawn_local_position(world, player)
	await get_tree().physics_frame

	assert_bool(_select_mount(player, "CosmicCarKey")).is_true()
	await get_tree().physics_frame
	var start_y: float = player.global_position.y
	Input.action_press("jump")
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > start_y + 0.6).is_true()
	assert_bool(absf(float(spec.PirateShipFlightTicks) - 320.0) < 0.01).override_failure_message(
		"UFO hover must ignore fatigue/fuel like vanilla DoesHoverIgnoresFatigue").is_true()
	Input.action_release("jump")
	var hover_y: float = player.global_position.y
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(absf(player.global_position.y - hover_y) < 0.5).override_failure_message(
		"UFO should hold altitude after releasing JUMP (%.2f -> %.2f)" % [hover_y, player.global_position.y]).is_true()
	Input.action_press("move_right")
	for _i in range(65):
		await get_tree().physics_frame
	var ufo_speed := Vector3(player.velocity.x, 0, player.velocity.z).length()
	Input.action_release("move_right")
	assert_bool(ufo_speed > 6.5).override_failure_message(
		"UFO horizontal speed did not approach 8 px/tick (got %.2f)" % ufo_speed).is_true()
	player.ToggleMount()
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame

	assert_bool(_select_mount(player, "WitchBroom")).is_true()
	await get_tree().physics_frame
	var broom_y: float = player.global_position.y
	Input.action_press("jump")
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > broom_y + 0.6).is_true()
	assert_bool(absf(float(spec.PirateShipFlightTicks) - 320.0) < 0.01).is_true()
	assert_bool(bool(spec.WitchBroomTrinketVisible)).is_true()
	Input.action_release("jump")
	await Helper.dispose_world(self, world)

func test_minecart_tracks_snap_boost_pressure_and_jump_release() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	_clear_lane_air(world, player)
	var tool = world.Terrain.get_voxel_tool()
	var feet_y := _feet_cell_y(world, player)
	var track_z := 0

	# Build rails along the spawn flat lane via the real hotbar placement path:
	# x=3..7MinecartTrack, x=8 BoosterTrack, x=9 MinecartTrack, x=10 PressureTrack, x=11..14 Minecart.
	var layout := [
		[3, "MinecartTrack"], [4, "MinecartTrack"], [5, "MinecartTrack"],
		[6, "MinecartTrack"], [7, "MinecartTrack"], [8, "BoosterTrack"],
		[9, "MinecartTrack"], [10, "PressureTrack"], [11, "MinecartTrack"],
		[12, "MinecartTrack"], [13, "MinecartTrack"], [14, "MinecartTrack"],
	]
	for entry in layout:
		var id := str(entry[1])
		player.ClearMainInventory()
		player.GiveItem(id, 1)
		assert_bool(player.SelectItemById(id)).override_failure_message(
			"Could not select %s" % id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(Vector3i(int(entry[0]), feet_y, track_z))).override_failure_message(
			"Could not place track %s at x=%d" % [id, int(entry[0])]).is_true()
		assert_str(str(world.GetVoxelBlockId(Vector3i(int(entry[0]), feet_y, track_z)))).is_equal(id)

	# Connected neighbours switch from the isolated base mesh to mask variants.
	var base_track_model: int = int(world.GetBlockModel("MinecartTrack"))
	var mid_model: int = int(world.GetVoxelModel(Vector3i(5, feet_y, track_z)))
	assert_bool(mid_model > 0 and mid_model != base_track_model).override_failure_message(
		"Connected MinecartTrack did not receive a connection-mask model").is_true()
	var end_model: int = int(world.GetVoxelModel(Vector3i(3, feet_y, track_z)))
	assert_bool(end_model > 0 and end_model != mid_model).is_true()
	assert_bool(tool.get_voxel(Vector3i(5, feet_y, track_z)) > 0).is_true()

	# Rail voxel edits persist with their exact mask model ID.
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	var persisted_model := -1
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary and int(edit.get("X", 0)) == 5 and int(edit.get("Y", 0)) == feet_y and int(edit.get("Z", 0)) == track_z:
				persisted_model = int(edit.get("ModelId", -1))
	assert_int(persisted_model).override_failure_message(
		"Track VoxelEdit was not persisted with its mask model").is_equal(mid_model)

	# Mount the generic Minecart (Mount_Minecart) and teleport onto the first rail cell.
	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	assert_str(str(spec.ActiveMountKind)).is_equal("Minecart")
	assert_bool(bool(spec.IsMinecartMount)).is_true()
	assert_bool(bool(spec.MinecartMountVisible)).is_true()
	assert_str(str(spec.MinecartMountSpriteName)).is_equal("Mount_Minecart")

	var feet_off := _feet_offset_local(player)
	var start_center_local := Vector3(3.5, float(feet_y) + 0.145 + feet_off, float(track_z) + 0.5)
	player.global_position = world.Terrain.to_global(start_center_local)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	var snapped_local: Vector3 = world.Terrain.to_local(player.global_position)
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Cart did not auto-snap onto the rail cell").is_true()
	assert_bool(absf(snapped_local.z - 0.5) < 0.15).is_true()
	assert_bool(absf(snapped_local.y - (float(feet_y) + 0.145 + feet_off)) < 0.12).is_true()
	assert_int(int(spec.CurrentTrackCell.x)).is_equal(3)

	Input.action_press("move_right")
	var prev_speed := 0.0
	var boost_delta := 0.0
	var max_z_dev := 0.0
	var boosts_seen := 0
	for _i in range(150):
		await get_tree().physics_frame
		var speed_now := float(spec.TrackSpeed)
		if int(spec.TrackBoostsTriggered) > boosts_seen:
			boosts_seen = int(spec.TrackBoostsTriggered)
			boost_delta = maxf(boost_delta, speed_now - prev_speed)
		prev_speed = speed_now
		var cur: Vector3 = world.Terrain.to_local(player.global_position)
		max_z_dev = maxf(max_z_dev, absf(cur.z - 0.5))
		if boosts_seen >= 1 and int(spec.TrackPressurePulses) >= 1 and _i > 30:
			break
	Input.action_release("move_right")
	var end_local: Vector3 = world.Terrain.to_local(player.global_position)
	assert_int(int(spec.TrackBoostsTriggered)).override_failure_message(
		"Booster Track did not trigger a speed impulse").is_greater_equal(1)
	assert_int(int(spec.TrackPressurePulses)).override_failure_message(
		"Pressure Track did not pulse wiring").is_greater_equal(1)
	assert_bool(boost_delta > 2.0).override_failure_message(
		"Booster Track impulse was too small (delta=%.2f)" % boost_delta).is_true()
	assert_bool(max_z_dev < 0.2).override_failure_message(
		"Cart was not aligned to the rail centerline (max z deviation=%.2f)" % max_z_dev).is_true()
	assert_bool(end_local.x > 5.0).override_failure_message(
		"Cart did not accelerate along the rails (x=%.2f)" % end_local.x).is_true()
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()

	# Jumping off the rail detaches the cart and launches upward.
	Input.action_press("jump")
	var jumped_off := false
	for _i in range(4):
		await get_tree().physics_frame
		if not bool(spec.IsOnMinecartTrack) and player.velocity.y > 1.0:
			jumped_off = true
			break
	Input.action_release("jump")
	assert_bool(jumped_off).override_failure_message(
		"Jumping while riding rails did not detach with upward velocity").is_true()

	# Breaking a rail block drops MinecartTrack and refreshes the neighbour mask model.
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("IronPickaxe", 1)
	assert_bool(player.SelectItemById("IronPickaxe")).is_true()
	var before_drop: int = int(player.CountInventoryItem("MinecartTrack"))
	var break_cell := Vector3i(4, feet_y, track_z)
	var old_neighbor_model: int = int(world.GetVoxelModel(Vector3i(5, feet_y, track_z)))
	for _i in range(4):
		if int(world.GetVoxelModel(break_cell)) == 0:
			break
		player.HitVoxelWithTool(break_cell, "IronPickaxe")
	assert_int(int(world.GetVoxelModel(break_cell))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("MinecartTrack"))).override_failure_message(
		"Breaking a Minecart Track should drop a MinecartTrack item").is_equal(before_drop + 1)
	assert_int(int(world.GetVoxelModel(Vector3i(5, feet_y, track_z)))).override_failure_message(
		"Neighbour rail mask model should refresh after removing a connected rail").is_not_equal(old_neighbor_model)
	await Helper.dispose_world(self, world)

func test_multi_hook_pull_limits_support_release_and_mount_dismount() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var cam: Camera3D = get_tree().root.get_camera_3d()

	# Clear a sky pocket and build stone targets around the player.
	var base_cell := Vector3i(int(floor(terrain.to_local(player.global_position).x)), 60, 0)
	# Use cells loaded around the spawn columns.
	base_cell = Vector3i(10, 60, 10)
	for x in range(4, 17):
		for y in range(58, 68):
			for z in range(4, 17):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone: int = int(world.GetBlockModel("Stone"))
	var left_cell := Vector3i(7, 62, 10)
	var right_cell := Vector3i(13, 62, 10)
	tool.set_voxel(left_cell, stone)
	tool.set_voxel(right_cell, stone)
	player.global_position = terrain.to_global(Vector3(10.5, 62.0, 10.5))
	player.velocity = Vector3.ZERO
	await get_tree().process_frame

	# Hooks dismount non-skate mounts (vanilla MountID.Sets.CanUseHooks).
	player.ClearMainInventory()
	player.GiveItem("SlimySaddle", 1)
	assert_bool(player.SelectItemById("SlimySaddle")).is_true()
	assert_bool(player.ToggleMount()).is_true()
	assert_bool(bool(spec.IsMounted)).is_true()
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).override_failure_message(
		"Grappling Hook did not latch onto the sky target").is_true()
	assert_bool(bool(spec.IsMounted)).override_failure_message(
		"Using a hook should dismount non-skate mounts").is_false()
	assert_int(int(spec.ActiveHookCount)).is_equal(1)
	assert_str(str(spec.ActiveHookKind)).is_equal("Standard")
	assert_str(str(spec.ActiveHookItemId)).is_equal("GrapplingHook")
	spec.ReleaseHook()

	# Standard hooks keep up to 3 latches (oldest replaced on the 4th shot).
	var extra_cells := [Vector3i(10, 64, 10), Vector3i(7, 62, 12), Vector3i(13, 62, 8)]
	for cell in extra_cells:
		tool.set_voxel(cell, stone)
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	cam.look_at(terrain.to_global(Vector3(right_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	assert_int(int(spec.ActiveHookCount)).is_equal(2)
	cam.look_at(terrain.to_global(Vector3(extra_cells[0]) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	assert_int(int(spec.ActiveHookCount)).is_equal(3)
	cam.look_at(terrain.to_global(Vector3(extra_cells[1]) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	assert_int(int(spec.ActiveHookCount)).override_failure_message(
		"Default hooks should cap at 3 simultaneous latches").is_equal(3)

	# Web Slinger supports up to 8 simultaneous latches.
	spec.ReleaseHook()
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	for _i in range(9):
		assert_bool(bool(spec.TryFireHook(cam, terrain, "WebSlinger"))).is_true()
	assert_int(int(spec.ActiveHookCount)).override_failure_message(
		"Web Slinger should keep 8 latches").is_equal(8)
	spec.ReleaseHook()

	# Symmetric dual hooks pull toward the averaged anchor (centered upward pull).
	player.global_position = terrain.to_global(Vector3(10.5, 62.0, 10.5))
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	cam.look_at(terrain.to_global(Vector3(right_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	assert_int(int(spec.ActiveHookCount)).is_equal(2)
	var pull_start: Vector3 = player.global_position
	player.set_physics_process(true)
	for _i in range(24):
		await get_tree().physics_frame
	var pull_now: Vector3 = player.global_position
	var pull_delta := pull_now - pull_start
	assert_bool(pull_delta.y > 0.18).override_failure_message(
		"Averaged dual-hook pull should lift the player upward (dy=%.2f)" % pull_delta.y).is_true()
	assert_bool(absf(pull_delta.x) < 0.35).override_failure_message(
		"Symmetric dual hooks should not drift sideways (dx=%.2f)" % pull_delta.x).is_true()

	# Removing latched support blocks releases the hooks (can't remain attached to air).
	tool.set_voxel(left_cell, 0)
	tool.set_voxel(right_cell, 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.IsGrappling)).override_failure_message(
		"Hooks stayed latched after their support blocks were removed").is_false()
	assert_int(int(spec.ActiveHookCount)).is_equal(0)

	# JUMP while grappling releases all hooks and gives an upward launch.
	player.set_physics_process(false)
	player.global_position = terrain.to_global(Vector3(10.5, 62.0, 10.5))
	player.velocity = Vector3.ZERO
	tool.set_voxel(left_cell, stone)
	await get_tree().process_frame
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	player.set_physics_process(true)
	await get_tree().physics_frame
	Input.action_press("jump")
	var max_jump_vy := 0.0
	for _i in range(4):
		await get_tree().physics_frame
		max_jump_vy = maxf(max_jump_vy, float(player.velocity.y))
	Input.action_release("jump")
	assert_bool(bool(spec.IsGrappling)).override_failure_message(
		"JUMP did not release the grappling hook").is_false()
	assert_bool(max_jump_vy > 2.0).override_failure_message(
		"Grapple jump-off did not give upward velocity (vy=%.2f)" % max_jump_vy).is_true()

	# Latches expire when a support disappears even with player physics disabled.
	player.set_physics_process(false)
	tool.set_voxel(left_cell, stone)
	await get_tree().process_frame
	cam.look_at(terrain.to_global(Vector3(left_cell) + Vector3.ONE * 0.5), Vector3.UP)
	assert_bool(bool(spec.TryFireHook(cam, terrain, "GrapplingHook"))).is_true()
	assert_bool(bool(spec.IsGrappling)).is_true()
	tool.set_voxel(right_cell, stone)
	await get_tree().process_frame
	tool.set_voxel(right_cell, 0)
	tool.set_voxel(left_cell, 0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.IsGrappling)).is_false()

	await Helper.dispose_world(self, world)
