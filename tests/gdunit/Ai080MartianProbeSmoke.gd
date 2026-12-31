extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _clear_probes() -> void:
	for group in ["martian_probe", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _assert_color_approx(actual: Color, expected: Color, tol: float = 0.02) -> void:
	assert_float(actual.r).is_equal_approx(expected.r, tol)
	assert_float(actual.g).is_equal_approx(expected.g, tol)
	assert_float(actual.b).is_equal_approx(expected.b, tol)

func test_martian_probe_399_ai080_scan_ascend_and_collision() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_probes()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var events = world.WorldEvents
	events.set_process(false)
	world.MarkBossDefeated("Golem")
	assert_bool(bool(events.MartianMadnessActive)).is_false()

	# Small flat stone arena with 18 air cells of headroom; phase A spawns
	# above the player, phase B uses a constructed wall at floor+3 m.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 12),
		Vector3i(cx + 12, fy, cz + 12), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 12),
		Vector3i(cx + 12, fy + 18, cz + 12), 0)
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(0.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var skyblue := Color(135.0 / 255.0, 206.0 / 255.0, 235.0 / 255.0) * 0.65
	var red := Color(1.0, 0.0, 0.0) * 0.65

	# Phase A: probe 2 m right and 5 m above player triggers 60-tick scan,
	# then 180-tick accelerated ascent and Martian Madness start.
	var probe = events.SpawnMartianProbeForTest(
		player.global_position + Vector3(2.0, 5.0, 0.0))
	assert_object(probe).override_failure_message(
		"Failed to spawn Martian Probe 399").is_not_null()
	if probe != null:
		assert_int(int(probe.State)).is_equal(0)
		_assert_color_approx(probe.ProbeLightColor, skyblue)
		var frames := 0
		while int(probe.State) == 0 and frames < 10:
			await get_tree().physics_frame
			frames += 1
		assert_int(int(probe.State)).override_failure_message(
			"Probe should enter scan state when player is below within 352 px").is_equal(1)
		assert_int(int(probe.PatrolDirection)).override_failure_message(
			"Initial TargetClosest should face left toward player").is_equal(-1)
		assert_bool(bool(events.MartianMadnessActive)).is_false()
		_assert_color_approx(probe.ProbeLightColor, skyblue)
		frames = 0
		while int(probe.State) == 1 and frames < 120:
			await get_tree().physics_frame
			frames += 1
		assert_int(int(probe.State)).override_failure_message(
			"Probe should enter ascend state after 60 scan ticks").is_equal(2)
		# noTileCollide is assigned by the first state-2 AI tick.
		await get_tree().physics_frame
		assert_int(int(probe.State)).is_equal(2)
		assert_bool(bool(probe.NoTileCollide)).is_true()
		assert_int(int(probe.Ai3)).override_failure_message(
			"Player is left of probe, so ascend drift ai[3] should be +1").is_equal(1)
		_assert_color_approx(probe.ProbeLightColor, red)
		var y2: float = probe.global_position.y
		var x2: float = probe.global_position.x
		var saw_triggered := false
		for _i in range(120):
			await get_tree().physics_frame
			if not is_instance_valid(probe):
				saw_triggered = true
				break
			assert_int(int(probe.State)).is_equal(2)
			assert_bool(bool(probe.HasTriggeredInvasion)).override_failure_message(
				"Probe must not trigger early before 180 ascent ticks").is_false()
		assert_bool(saw_triggered).override_failure_message(
			"Probe triggered before the 180-tick ascent or 16 m rise threshold").is_false()
		assert_float(probe.global_position.y - y2).override_failure_message(
			"Probe ascent should exceed old simplified 16 m rise without triggering").is_greater(16.0)
		assert_float(probe.global_position.x - x2).override_failure_message(
			"Probe ascend horizontal drift should move right away from left-side player").is_greater(5.0)
		var vpx: Vector3 = probe.Ai080VelocityPx
		assert_float(vpx.y).is_equal_approx(10.0, 0.15)
		assert_float(vpx.x).is_equal_approx(4.0, 0.15)
		assert_bool(bool(events.MartianMadnessActive)).is_false()
		var extra := 0
		while is_instance_valid(probe) and extra < 120:
			await get_tree().physics_frame
			extra += 1
		await get_tree().process_frame
		assert_bool(bool(events.MartianMadnessActive)).override_failure_message(
			"Probe ascend completion should start Martian Madness").is_true()
		assert_bool(is_instance_valid(probe)).is_false()
		await get_tree().physics_frame

	# Phase B: wall collision flips patrol direction; <15 solid cells below
	# accelerates vertically upward; far player to the upper right avoids scan.
	var probe_b_pos: Vector3 = floor_center + Vector3(-4.0, 3.0, 0.0)
	player.global_position = probe_b_pos + Vector3(10.0, 10.0, 0.0)
	await get_tree().physics_frame
	var local_probe: Vector3 = terrain.to_local(probe_b_pos)
	var wcx := floori(local_probe.x) + 3
	var wcy := floori(local_probe.y)
	var wcz := floori(local_probe.z)
	_fill_box(tool, Vector3i(wcx, wcy - 3, wcz - 1),
		Vector3i(wcx, wcy + 3, wcz + 1), stone)
	for _f in range(12):
		await get_tree().process_frame
		await get_tree().physics_frame
	var wall_center: Vector3 = terrain.to_global(
		Vector3(wcx + 0.5, wcy + 0.5, wcz + 0.5))
	# Wait deterministically for the edited voxel chunk's physics collider
	# before spawning the probe that must collide with the wall.
	var space: PhysicsDirectSpaceState3D = terrain.get_world_3d().direct_space_state
	var wall_ready := false
	for _w in range(90):
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(
			probe_b_pos, wall_center))
		if not hit.is_empty() and hit["collider"] == terrain:
			wall_ready = true
			break
		await get_tree().physics_frame
	assert_bool(wall_ready).override_failure_message(
		"Voxel wall physics collider did not become ready").is_true()
	var probe_b = events.SpawnMartianProbeForTest(probe_b_pos)
	assert_object(probe_b).override_failure_message(
		"Failed to spawn phase B Martian Probe").is_not_null()
	if probe_b != null:
		var flipped := false
		var frames_b := 0
		while frames_b < 90:
			await get_tree().physics_frame
			frames_b += 1
			if int(probe_b.PatrolDirection) == -1:
				flipped = true
				break
		assert_bool(flipped).override_failure_message(
			"Probe should flip direction after colliding with the wall").is_true()
		assert_int(int(probe_b.State)).is_equal(0)
		assert_bool(bool(probe_b.HasTriggeredInvasion)).is_false()
		assert_float(probe_b.Ai080VelocityPx.y).override_failure_message(
			"Solid floor <15 cells below should accelerate probe upward").is_greater(0.1)
		assert_float(probe_b.global_position.x).override_failure_message(
			"Probe should stop on the left face of the wall").is_less(wall_center.x - 0.2)
		var x_flip: float = probe_b.global_position.x
		for _i in range(5):
			await get_tree().physics_frame
		assert_float(probe_b.global_position.x).override_failure_message(
			"After the flip probe should move left away from the wall").is_less(x_flip - 0.04)
	await _clear_probes()
	await Helper.dispose_world(self, world)
