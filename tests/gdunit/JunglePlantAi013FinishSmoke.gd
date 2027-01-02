extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _clear_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_ai013_finish_anchor_despawn_firing_gates_jitter_and_giant_aim() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_enemies()

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 10, fy - 1, cz - 7), Vector3i(cx + 10, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 14, cz + 7), 0)
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var anchor_cell := Vector3i(cx, fy, cz)
	var plant_pos: Vector3 = top_center + Vector3(0.0, 0.3, 0.0)

	# ---- Clinger 101: 120/100 firing gate, jitter, body/LOS/distance gates ----
	player.global_position = top_center + Vector3(2.0, 2.0, 1.0)
	world.SpawnManager.SpawnMinion("Clinger", plant_pos)
	var clinger: Node = _find_enemy("Clinger")
	assert_object(clinger).is_not_null()
	if clinger == null:
		await Helper.dispose_world(self, world)
		return
	clinger.set_physics_process(false)
	clinger.global_position = plant_pos
	assert_bool(bool(clinger.IsJunglePlant)).is_true()
	clinger.SetJunglePlantAnchorCellForTest(anchor_cell)
	clinger.SetJunglePlantAimJitterForTest(0.0, 0.0)
	clinger.ResetJunglePlantForTest()
	player.global_position = clinger.global_position + Vector3(10.0, 0.0, 0.0)
	clinger.AdvanceJunglePlantForTest(119)
	assert_int(int(clinger.JunglePlantShotsFired)).is_equal(0)
	assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(119.0, 0.001)
	clinger.AdvanceJunglePlantForTest(1)
	var shots_before := int(clinger.JunglePlantShotsFired)
	assert_int(shots_before).override_failure_message(
		"Clinger should fire Vile Spit at localAI[0] == 120").is_equal(1)
	assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(0.0, 0.001)
	var shot_velocity: Vector3 = clinger.JunglePlantLastShotVelocityPxPerTick
	assert_float(shot_velocity.length()).override_failure_message(
		"Clinger Vile Spit speed should be 10 px/tick").is_equal_approx(10.0, 0.001)
	assert_bool(shot_velocity.x > 0.0).is_true()
	var projectiles := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() > 0:
		assert_str(str(projectiles[0].SpriteName)).is_equal("Projectile_96")
	for node in projectiles:
		node.queue_free()
	await get_tree().process_frame

	# Body solid overlap blocks fire and sets retry 100.
	var body_cell_local: Vector3 = terrain.to_local(plant_pos + Vector3(0.0, 0.6, 0.0))
	var body_cell := Vector3i(floori(body_cell_local.x), floori(body_cell_local.y), floori(body_cell_local.z))
	tool.set_voxel(body_cell, stone)
	await get_tree().process_frame
	clinger.ResetJunglePlantForTest()
	clinger.global_position = plant_pos
	player.global_position = clinger.global_position + Vector3(2.0, 0.0, 0.0)
	clinger.SetJunglePlantShotCounterForTest(119.0)
	clinger.AdvanceJunglePlantForTest(1)
	assert_int(int(clinger.JunglePlantShotsFired)).is_equal(shots_before)
	assert_float(float(clinger.JunglePlantShotCounter)).override_failure_message(
		"Blocked Clinger fire should set localAI[0] = 100").is_equal_approx(100.0, 0.001)
	tool.set_voxel(Vector3i(floori(body_cell_local.x), floori(body_cell_local.y), floori(body_cell_local.z)), 0)
	await get_tree().process_frame

	# LOS wall blocks fire (20 ticks from retry 100 reaches 120).
	_fill_box(tool, Vector3i(cx + 2, fy + 1, cz - 1), Vector3i(cx + 2, fy + 5, cz + 1), stone)
	await get_tree().process_frame
	clinger.global_position = plant_pos
	player.global_position = clinger.global_position + Vector3(2.0, 0.0, 0.0)
	clinger.SetJunglePlantShotCounterForTest(119.0)
	clinger.AdvanceJunglePlantForTest(1)
	assert_int(int(clinger.JunglePlantShotsFired)).is_equal(shots_before)
	assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(100.0, 0.001)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, cz - 1), Vector3i(cx + 2, fy + 5, cz + 1), 0)
	await get_tree().process_frame

	# Out of 910x550 firing distance blocks fire.
	clinger.global_position = plant_pos
	player.global_position = clinger.global_position + Vector3(40.0, 0.0, 0.0)
	clinger.SetJunglePlantShotCounterForTest(119.0)
	clinger.AdvanceJunglePlantForTest(1)
	assert_int(int(clinger.JunglePlantShotsFired)).is_equal(shots_before)
	assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(100.0, 0.001)

	# Jitter sign check: screen +Y jitter tilts the shot downward (Godot -Y).
	clinger.global_position = plant_pos
	player.global_position = clinger.global_position + Vector3(2.0, 0.0, 0.0)
	clinger.SetJunglePlantAimJitterForTest(0.0, 10.0)
	clinger.SetJunglePlantShotCounterForTest(119.0)
	clinger.AdvanceJunglePlantForTest(1)
	assert_int(int(clinger.JunglePlantShotsFired)).is_equal(shots_before + 1)
	assert_float(float(clinger.JunglePlantLastShotVelocityPxPerTick.y)).override_failure_message(
		"Screen-screen +Y jitter should aim down").is_less(-0.5)
	clinger.ClearJunglePlantAimJitterForTest()

	# Anchor tile removed -> silent despawn without wait.
	tool.set_voxel(anchor_cell, 0)
	await get_tree().process_frame
	clinger.AdvanceJunglePlantForTest(1)
	assert_bool(bool(clinger.IsJunglePlant)).override_failure_message(
		"Lost anchor should deactivate the plant").is_false()
	assert_int(int(clinger.JunglePlantAnchorDespawns)).is_equal(1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(clinger) or clinger.is_queued_for_deletion()).is_true()
	tool.set_voxel(anchor_cell, stone)
	await get_tree().process_frame

	await _clear_enemies()

	# ---- Giant Fungi Bulb 260: 150/130 gate, num228 aim, 14 px/tick spore ----
	var giant_pos: Vector3 = top_center + Vector3(0.0, 0.3, 0.0)
	world.SpawnManager.SpawnMinion("GiantFungiBulb", giant_pos)
	var giant: Node = _find_enemy("GiantFungiBulb")
	assert_object(giant).is_not_null()
	if giant != null:
		giant.set_physics_process(false)
		giant.global_position = giant_pos
		giant.SetJunglePlantAnchorCellForTest(anchor_cell)
		giant.SetJunglePlantAimJitterForTest(0.0, 0.0)
		giant.ResetJunglePlantForTest()
		player.global_position = giant.global_position + Vector3(2.0, 0.0, 0.0)
		giant.AdvanceJunglePlantForTest(149)
		assert_int(int(giant.JunglePlantSporesSpawned)).is_equal(0)
		assert_float(float(giant.JunglePlantShotCounter)).is_equal_approx(149.0, 0.001)
		giant.AdvanceJunglePlantForTest(1)
		assert_int(int(giant.JunglePlantSporesSpawned)).override_failure_message(
			"Giant Fungi Bulb should spawn a Fungi Spore at localAI[0] == 150").is_equal(1)
		var giant_velocity: Vector3 = giant.JunglePlantLastShotVelocityPxPerTick
		assert_float(giant_velocity.length()).override_failure_message(
			"Giant Fungi Bulb spore speed should be 14 px/tick").is_equal_approx(14.0, 0.001)
		var spore: Node = _find_enemy("FungiSpore")
		assert_object(spore).is_not_null()
		if spore != null:
			var spore_velocity: Vector3 = spore.FungalSporeVelocityPxPerTick
			assert_float(spore_velocity.length()).is_equal_approx(14.0, 0.01)
			spore.queue_free()
		await get_tree().process_frame

		# Blocked LOS sets retry 130.
		_fill_box(tool, Vector3i(cx + 2, fy + 1, cz - 1), Vector3i(cx + 2, fy + 5, cz + 1), stone)
		await get_tree().process_frame
		giant.global_position = giant_pos
		player.global_position = giant.global_position + Vector3(2.0, 0.0, 0.0)
		giant.SetJunglePlantShotCounterForTest(149.0)
		giant.AdvanceJunglePlantForTest(1)
		assert_int(int(giant.JunglePlantSporesSpawned)).is_equal(1)
		assert_float(float(giant.JunglePlantShotCounter)).override_failure_message(
			"Blocked Giant Fungi Bulb fire should set localAI[0] = 130").is_equal_approx(130.0, 0.001)
		_fill_box(tool, Vector3i(cx + 2, fy + 1, cz - 1), Vector3i(cx + 2, fy + 5, cz + 1), 0)
		await get_tree().process_frame

		# Anchor loss also deactivates Giant Fungi Bulb.
		tool.set_voxel(anchor_cell, 0)
		await get_tree().process_frame
		giant.AdvanceJunglePlantForTest(1)
		assert_bool(bool(giant.IsJunglePlant)).is_false()
		assert_int(int(giant.JunglePlantAnchorDespawns)).is_equal(1)
		tool.set_voxel(anchor_cell, stone)
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
