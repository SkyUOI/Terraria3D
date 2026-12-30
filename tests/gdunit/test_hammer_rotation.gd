extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HAMMER-ROTATE-MECHANISMS:
# Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile hammer rotation for
# tile 137 traps, tile 424 wire pipe/junction box and tile 442 projectile pressure
# pad, including trap firing direction, mining cache clear, persistence and
# host-authoritative snapshot frame sync.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _reset_state() -> void:
	var path := _state_path()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)

func _spawn_world(clear_state: bool = true) -> Array:
	if clear_state:
		_reset_state()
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
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func _cell_center(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)

func test_hammer_rotates_traps_pipes_and_pressure_pad() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 18, 5)
	_clear_box(tool, base, 24, -3, 8, 5)

	# 1. All six tile-137 trap styles use exact vanilla frameX cycles and retain FrameY.
	_select(player, "WoodenHammer")
	var trap_specs := {
		"DartTrap": [0, [36, 72, 18, 54, 90, 0]],
		"SuperDartTrap": [1, [36, 72, 18, 54, 90, 0]],
		"FlameTrap": [2, [36, 72, 18, 54, 90, 0]],
		"SpikyBallTrap": [3, [54, 36, 72, 0]],
		"SpearTrap": [4, [54, 36, 72, 0]],
		"VenomDartTrap": [5, [36, 72, 18, 54, 90, 0]],
	}
	var idx := 0
	for trap_type in trap_specs:
		var spec: Array = trap_specs[trap_type]
		var cell := base + Vector3i(idx * 3, 0, 0)
		idx += 1
		assert_bool(wiring.AddDevice(cell, str(trap_type))).is_true()
		assert_int(int(wiring.GetDeviceFrameXAt(cell))).is_equal(0)
		assert_int(int(wiring.GetDeviceFrameYAt(cell))).is_equal(int(spec[0]) * 18)
		assert_bool(bool(wiring.HasDeviceMarkerForTest(cell))).override_failure_message(
			"Rotatable trap must create orientation marker").is_true()
		var marker0: Vector3 = wiring.GetDeviceMarkerPositionForTest(cell)
		var expected_frames: Array = spec[1]
		for step in range(expected_frames.size()):
			var ok := false
			if step % 2 == 0:
				ok = bool(player.HammerVoxelAt(cell))
			else:
				# Also exercise the ray/hit dispatch path used by TryMineOrChop.
				ok = bool(player.HitVoxelWithTool(cell, "WoodenHammer"))
			assert_bool(ok).override_failure_message(
				"%s hammer step %d should rotate" % [str(trap_type), step]).is_true()
			assert_int(int(wiring.GetDeviceFrameXAt(cell))).override_failure_message(
				"%s step %d frameX" % [str(trap_type), step]).is_equal(int(expected_frames[step]))
			assert_int(int(wiring.GetDeviceFrameYAt(cell))).is_equal(int(spec[0]) * 18)
			assert_bool(bool(wiring.HasDeviceAt(cell, str(trap_type)))).is_true()
		# Full cycle returns to frameX 0 and marker back to the initial offset.
		assert_bool(wiring.GetDeviceMarkerPositionForTest(cell).is_equal_approx(marker0)).is_true()
		wiring.RemoveDeviceAt(cell)
		assert_bool(bool(wiring.HasDeviceMarkerForTest(cell))).is_false()

	# 2. Tile 424 WirePipe/JunctionBox cycles 0 -> 18 -> 36 -> 0.
	var pipe := base + Vector3i(0, 2, 0)
	assert_bool(wiring.PlaceDeviceItem(pipe, "WirePipe")).is_true()
	assert_str(str(wiring.GetDeviceTypeAt(pipe))).is_equal("JunctionBox")
	for expected in [18, 36, 0]:
		assert_bool(bool(player.HammerVoxelAt(pipe))).is_true()
		assert_int(int(wiring.GetDeviceFrameXAt(pipe))).is_equal(int(expected))
		assert_bool(bool(wiring.HasDeviceMarkerForTest(pipe))).is_true()

	# 3. Tile 442 ProjectilePressurePad picks supported orientations from 3D neighbors.
	var pad := base + Vector3i(6, 2, 0)
	var neighbors := [
		Vector3i.RIGHT, Vector3i.LEFT, Vector3i.UP, Vector3i.DOWN,
		Vector3i.LEFT + Vector3i.UP, Vector3i.LEFT + Vector3i.DOWN,
		Vector3i.RIGHT + Vector3i.UP, Vector3i.RIGHT + Vector3i.DOWN,
	]
	assert_bool(wiring.AddDevice(pad, "ProjectilePressurePad")).is_true()
	var stone := int(world.GetBlockModel("Stone"))
	# Only right support: 0 -> 66 (right); second hammer keeps 66.
	tool.set_voxel(pad + Vector3i.RIGHT, stone)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(66)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(66)
	tool.set_voxel(pad + Vector3i.RIGHT, 0)
	# Only down support: 66 -> 0 (down).
	tool.set_voxel(pad + Vector3i.DOWN, stone)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)
	tool.set_voxel(pad + Vector3i.DOWN, 0)
	# Only left support: 0 -> 44 (left).
	tool.set_voxel(pad + Vector3i.LEFT, stone)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(44)
	tool.set_voxel(pad + Vector3i.LEFT, 0)
	# Only up support: 44 -> 22 (up).
	tool.set_voxel(pad + Vector3i.UP, stone)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(22)
	tool.set_voxel(pad + Vector3i.UP, 0)
	# Half-brick left neighbor is not a valid support; orientation stays.
	tool.set_voxel(pad + Vector3i.LEFT, int(world.GetBlockModel("Stone", 1)))
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(22)
	tool.set_voxel(pad + Vector3i.LEFT, 0)
	# Tree bridge needs left + left-up + left-down tree trunks.
	# Up support alone does not move frame 22 (already stable up); start from 0.
	wiring.SetDeviceFrameForTest(pad, 0)
	var trunk := int(world.GetBlockModel("Trunk"))
	tool.set_voxel(pad + Vector3i.LEFT, trunk)
	tool.set_voxel(pad + Vector3i.LEFT + Vector3i.UP, trunk)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)
	tool.set_voxel(pad + Vector3i.LEFT + Vector3i.DOWN, trunk)
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(44)
	for offset in [Vector3i.LEFT, Vector3i.LEFT + Vector3i.UP, Vector3i.LEFT + Vector3i.DOWN]:
		tool.set_voxel(pad + offset, 0)

	# Non-rotatable mechanisms are rejected by the hammer path.
	var sw := base + Vector3i(12, 2, 0)
	assert_bool(wiring.AddDevice(sw, "Switch")).is_true()
	assert_bool(bool(player.HammerVoxelAt(sw))).is_false()
	assert_bool(wiring.HasDeviceAt(sw, "Switch")).is_true()

	# Hammer rotation clears partial pick damage on the mechanism cache.
	var cache_trap := base + Vector3i(15, 4, 0)
	assert_bool(wiring.AddDevice(cache_trap, "DartTrap")).is_true()
	player.HitVoxelWithTool(cache_trap, "CopperPickaxe")
	assert_int(int(world.MiningSystem.GetDeviceDamage(cache_trap))).is_greater(0)
	_select(player, "WoodenHammer")
	assert_bool(bool(player.HammerVoxelAt(cache_trap))).is_true()
	assert_int(int(world.MiningSystem.GetDeviceDamage(cache_trap))).is_equal(0)
	assert_bool(wiring.HasDeviceAt(cache_trap, "DartTrap")).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(cache_trap))).is_equal(36)

	await Helper.dispose_world(self, world)

func test_trap_frame_controls_firing_direction_and_state_roundtrips() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 18, 5)
	_clear_box(tool, base, 18, -3, 8, 5)

	# Tile 137 DartTrap frameX 0/18/36/72 fires left/right/up/down (Terraria screen Y
	# flipped to 3D: frameY 36..54 points up, 72+ points down).
	var trap := base + Vector3i(0, 1, 0)
	var sw := base + Vector3i(-2, 1, 0)
	wiring.AddDeviceColored(sw, "Switch", 0)
	wiring.PlaceWireColor(base + Vector3i(-1, 1, 0), 0)
	wiring.AddDeviceColored(trap, "DartTrap", 0)
	var cases := [
		[0, Vector3(-1, 0, 0)],
		[18, Vector3(1, 0, 0)],
		[36, Vector3(0, 1, 0)],
		[72, Vector3(0, -1, 0)],
	]
	for entry in cases:
		wiring.SetDeviceFrameForTest(trap, int(entry[0]))
		wiring.AdvanceMechanismsForTest(4.0)
		wiring.TriggerAtColor(sw, 0)
		await get_tree().process_frame
		var expected: Vector3 = entry[1]
		var actual: Vector3 = wiring.GetDeviceLastTrapDirection(trap)
		assert_bool(actual.is_equal_approx(expected)).override_failure_message(
			"DartTrap frameX %d expected %s got %s" % [int(entry[0]), str(expected), str(actual)]).is_true()
		for p in get_tree().get_nodes_in_group("magic_projectile"):
			if is_instance_valid(p):
				p.queue_free()
		await get_tree().process_frame

	# Prepare frame states on every rotatable family, then verify JSON snapshot fields
	# and save/load restoration.
	var pipe := base + Vector3i(3, 1, 0)
	var pad := base + Vector3i(6, 1, 0)
	var sw2 := base + Vector3i(9, 1, 0)
	wiring.AddDevice(pipe, "JunctionBox")
	wiring.AddDevice(pad, "ProjectilePressurePad")
	wiring.AddDevice(sw2, "SuperDartTrap")
	tool.set_voxel(pad + Vector3i.UP, int(world.GetBlockModel("Stone")))
	wiring.SetDeviceFrameForTest(trap, 0)
	_select(player, "WoodenHammer")
	assert_bool(bool(player.HammerVoxelAt(trap))).is_true() # 0 -> 36
	assert_bool(bool(player.HammerVoxelAt(trap))).is_true() # 36 -> 72
	assert_bool(bool(player.HammerVoxelAt(trap))).is_true() # 72 -> 18
	assert_bool(bool(player.HammerVoxelAt(pipe))).is_true() # 0 -> 18
	assert_bool(bool(player.HammerVoxelAt(pipe))).is_true() # 18 -> 36
	assert_bool(bool(player.HammerVoxelAt(pad))).is_true() # 0 -> 22 (up support)
	assert_bool(bool(player.HammerVoxelAt(sw2))).is_true() # 0 -> 36
	assert_int(int(wiring.GetDeviceFrameXAt(trap))).is_equal(18)
	assert_int(int(wiring.GetDeviceFrameXAt(pipe))).is_equal(36)
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(22)
	assert_int(int(wiring.GetDeviceFrameXAt(sw2))).is_equal(36)
	assert_int(int(wiring.GetDeviceFrameYAt(sw2))).is_equal(18)

	var snapshot_json := str(world.Network.CaptureWiringSnapshotForTest())
	var parsed = JSON.parse_string(snapshot_json)
	assert_object(parsed).is_not_null()
	var net_frames := {}
	if parsed is Dictionary:
		for entry in parsed.get("Devices", []):
			net_frames[Vector3i(int(entry.get("X", 0)), int(entry.get("Y", 0)), int(entry.get("Z", 0)))] = [
				int(entry.get("FrameX", -1)), int(entry.get("FrameY", -1))]
	assert_int(int(net_frames.get(trap, [-1, -1])[0])).is_equal(18)
	assert_int(int(net_frames.get(pipe, [-1, -1])[0])).is_equal(36)
	assert_int(int(net_frames.get(pad, [-1, -1])[0])).is_equal(22)
	assert_int(int(net_frames.get(sw2, [-1, -1])[0])).is_equal(36)
	assert_int(int(net_frames.get(sw2, [-1, -1])[1])).is_equal(18)

	# Network snapshot applied in client mode restores all frame states exactly.
	wiring.SetDeviceFrameForTest(trap, 0)
	wiring.SetDeviceFrameForTest(pipe, 0)
	world.Network.SetForceClientModeForTest(true)
	world.Network.ClientWiringSnapshot(snapshot_json)
	assert_int(int(wiring.GetDeviceFrameXAt(trap))).is_equal(18)
	assert_int(int(wiring.GetDeviceFrameXAt(pipe))).is_equal(36)
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(22)
	assert_int(int(wiring.GetDeviceFrameXAt(sw2))).is_equal(36)
	assert_int(int(wiring.GetDeviceFrameYAt(sw2))).is_equal(18)
	world.Network.SetForceClientModeForTest(false)

	world.SaveAllState()
	await get_tree().process_frame
	var state_text := FileAccess.get_file_as_string(_state_path())
	assert_bool(state_text.contains("FrameX")).override_failure_message(
		"Saved WiringDevices must include FrameX/FrameY").is_true()
	assert_bool(state_text.contains("FrameY")).is_true()
	await Helper.dispose_world(self, world)

	var reloaded_holder: Array = await _spawn_world(false)
	var world2: Node = reloaded_holder[0]
	var wiring2 = world2.Wiring
	assert_int(int(wiring2.GetDeviceFrameXAt(trap))).override_failure_message(
		"Reloaded DartTrap frameX").is_equal(18)
	assert_int(int(wiring2.GetDeviceFrameXAt(pipe))).is_equal(36)
	assert_int(int(wiring2.GetDeviceFrameXAt(pad))).is_equal(22)
	assert_int(int(wiring2.GetDeviceFrameXAt(sw2))).is_equal(36)
	assert_int(int(wiring2.GetDeviceFrameYAt(sw2))).is_equal(18)
	assert_bool(bool(wiring2.HasDeviceMarkerForTest(trap))).is_true()

	# Old saves without FrameX/FrameY default FrameY from the tile 137 style.
	# Strip those two JSON properties as raw text so all integer formatting stays
	# deserializable by System.Text.Json (Godot JSON reserializes numbers as floats).
	var state_path := _state_path()
	if FileAccess.file_exists(state_path):
		var raw_state := FileAccess.get_file_as_string(state_path)
		var strip_x := RegEx.new()
		strip_x.compile(",\"FrameX\":-?\\d+")
		raw_state = strip_x.sub(raw_state, "", true)
		var strip_y := RegEx.new()
		strip_y.compile(",\"FrameY\":-?\\d+")
		raw_state = strip_y.sub(raw_state, "", true)
		var f := FileAccess.open(state_path, FileAccess.WRITE)
		f.store_string(raw_state)
		f.close()
	await Helper.dispose_world(self, world2)
	var legacy_holder: Array = await _spawn_world(false)
	var world3: Node = legacy_holder[0]
	assert_int(int(world3.Wiring.GetDeviceFrameXAt(trap))).is_equal(0)
	assert_int(int(world3.Wiring.GetDeviceFrameYAt(sw2))).is_equal(18)
	await Helper.dispose_world(self, world3)
	_reset_state()
