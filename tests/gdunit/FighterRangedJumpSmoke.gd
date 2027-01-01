extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.95

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _wait_for_ray_hit(world: Node, from: Vector3, to: Vector3, want_hit: bool,
		max_ms: int = 20000) -> bool:
	var deadline := Time.get_ticks_msec() + max_ms
	while Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		var space: PhysicsDirectSpaceState3D = (world as Node3D).get_world_3d().direct_space_state
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
		if (hit.size() > 0) == want_hit:
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func _clear_combat() -> void:
	for group in ["enemy", "dropped_item", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not str(node.TypeId).begins_with("Guide"):
			continue
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai003_ranged_jump_step_wall_ledge_resthop_and_expert() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _clear_combat()

	# Flat stone arena high above the natural surface; voxel probes use the
	# same terrain API as runtime without relying on physics mesh settling.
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
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 7, cz + 7), 0)
	for _f in range(4):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x: float = top_center.x
	var base_z: float = top_center.z
	var floor_y: float = top_center.y
	var edge_x: float = base_x + 10.5 * 0.5
	var floor_probe := Vector3(base_x, floor_y + 1.0, base_z)
	assert_bool(await _wait_for_ray_hit(world, floor_probe,
		floor_probe - Vector3(0.0, 1.4, 0.0), true)).override_failure_message(
		"Arena floor collision mesh did not appear").is_true()

	world.SpawnManager.SpawnMinion("SkeletonArcher", Vector3(base_x, floor_y + 1.2, base_z))
	var archer: Node = _find_enemy("SkeletonArcher")
	assert_object(archer).override_failure_message("SkeletonArcher failed to spawn").is_not_null()
	if archer == null:
		await Helper.dispose_world(self, world)
		return
	archer.set_physics_process(false)
	if archer.has_node("Ai"):
		archer.get_node("Ai").set_physics_process(false)
	var half := _collider_half_height(archer)

	# Helper lambda-style placements are written inline to keep each case exact.
	# 1) One-voxel step: vanilla snap-up, no jump.
	var step_z0 := cz - 1
	var step_z1 := cz + 1
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 3, fy + 1, step_z1), stone)
	archer.global_position = Vector3(base_x + 0.25, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	player.global_position = archer.global_position + Vector3(25.0, 0.0, 0.0)
	archer.ForceFighterRangedGroundedForTest(true)
	archer.SetFighterRangedJitterForTest(0.0, 0.0, 0.0)
	archer.ResetFighterRangedStateForTest()
	archer.SetFighterRangedJumpStateForTest(Vector3(0.5, 0.0, 0.0), 0.0, 0.0)
	var step_start: Vector3 = archer.global_position
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedStepUps)).override_failure_message(
		"Ranged AI_003 should snap up a one-voxel step").is_greater_equal(1)
	assert_int(int(archer.FighterRangedJumps)).is_equal(0)
	assert_float(archer.global_position.y).is_greater(step_start.y + 0.4)
	assert_float(archer.global_position.x).is_greater(step_start.x + 0.05)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 3, fy + 1, step_z1), 0)
	await get_tree().process_frame

	# 2) Three-voxel wall: head cell blocked, above-head clear -> -7 + 0.3 = 6.7.
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), stone)
	archer.global_position = Vector3(base_x + 0.25, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	player.global_position = archer.global_position + Vector3(25.0, 0.0, 0.0)
	archer.ResetFighterRangedStateForTest()
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedJumps)).override_failure_message(
		"Ranged AI_003 should wall-jump").is_equal(1)
	assert_int(int(archer.FighterRangedLastJumpKind)).is_equal(2)
	assert_float(float(archer.FighterRangedVerticalVelocityPx)).override_failure_message(
		"3-voxel wall should produce 7 - 0.3 gravity").is_equal_approx(6.7, 0.05)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), 0)

	# 3) Four-voxel wall: above-head cell also blocked -> -8 + 0.3 = 7.7.
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 4, step_z1), stone)
	archer.global_position = Vector3(base_x + 0.25, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	player.global_position = archer.global_position + Vector3(25.0, 0.0, 0.0)
	archer.ResetFighterRangedStateForTest()
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedJumps)).is_equal(1)
	assert_int(int(archer.FighterRangedLastJumpKind)).is_equal(3)
	assert_float(float(archer.FighterRangedVerticalVelocityPx)).override_failure_message(
		"4-voxel wall should produce 8 - 0.3 gravity").is_equal_approx(7.7, 0.05)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 4, step_z1), 0)

	# 4) Ledge with target at/above feet: -8 and horizontal x1.5.
	archer.global_position = Vector3(edge_x - 0.42, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	player.global_position = archer.global_position + Vector3(25.0, 0.0, 0.0)
	archer.ResetFighterRangedStateForTest()
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedJumps)).override_failure_message(
		"Ranged AI_003 should ledge-jump at a drop-off").is_equal(1)
	assert_int(int(archer.FighterRangedLastJumpKind)).is_equal(5)
	assert_float(float(archer.FighterRangedVerticalVelocityPx)).is_equal_approx(7.7, 0.05)
	assert_float(float(archer.FighterRangedVelocityPxPerTick.x)).override_failure_message(
		"Ledge jump multiplies horizontal acceleration by 1.5").is_equal_approx(0.105, 0.01)

	# 5) Rest hop: tick started at rest, stuck counter increments 0 -> 1.
	archer.global_position = Vector3(base_x, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	player.global_position = archer.global_position + Vector3(25.0, 0.0, 0.0)
	archer.ResetFighterRangedStateForTest()
	archer.SetFighterRangedJumpStateForTest(Vector3.ZERO, 0.0, 0.0)
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedJumps)).override_failure_message(
		"Ranged AI_003 rest hop should fire at ai[3] == 1").is_equal(1)
	assert_int(int(archer.FighterRangedLastJumpKind)).is_equal(6)
	assert_float(float(archer.FighterRangedVerticalVelocityPx)).is_equal_approx(4.7, 0.05)

	# 6) Expert elevated-target jump 7.9 within 3 player widths / 6 tiles LOS.
	world.SetWorldDifficulty("Expert")
	archer.global_position = Vector3(base_x, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	archer.ResetFighterRangedStateForTest()
	archer.SetFighterRangedJumpStateForTest(Vector3(0.5, 0.0, 0.0), 0.0, 0.0)
	player.global_position = archer.global_position + Vector3(1.2, 2.0, 0.0)
	archer.AdvanceFighterRangedForTest(1)
	assert_int(int(archer.FighterRangedJumps)).override_failure_message(
		"Expert ranged AI_003 should jump toward an elevated target").is_equal(1)
	assert_int(int(archer.FighterRangedLastJumpKind)).is_equal(7)
	assert_float(float(archer.FighterRangedVerticalVelocityPx)).is_equal_approx(7.6, 0.05)
	world.SetWorldDifficulty("Classic")

	# 7) Real physics: wall jump state drives CharacterBody3D upward.
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), stone)
	archer.global_position = Vector3(base_x + 0.25, floor_y + half + 0.02, base_z)
	archer.velocity = Vector3.ZERO
	# Keep the player near enough for the VoxelViewer to keep arena floor
	# collision loaded, while the wall blocks line of fire.
	player.global_position = archer.global_position + Vector3(4.0, 0.0, 0.0)
	assert_bool(await _wait_for_ray_hit(world, floor_probe,
		floor_probe - Vector3(0.0, 1.4, 0.0), true)).override_failure_message(
		"Arena floor collision mesh did not reload").is_true()
	archer.ClearFighterRangedGroundedOverrideForTest()
	archer.ResetFighterRangedStateForTest()
	archer.SetFighterRangedJumpStateForTest(Vector3(0.5, 0.0, 0.0), 0.0, 0.0)
	var physics_start_y: float = archer.global_position.y
	archer.set_physics_process(true)
	var saw_jump := false
	for _f in range(60):
		await get_tree().physics_frame
		if int(archer.FighterRangedJumps) > 0:
			saw_jump = true
			break
	assert_bool(saw_jump).override_failure_message(
		"Real physics should trigger the wall jump").is_true()
	assert_float(archer.global_position.y).override_failure_message(
		"Physical wall jump should lift the archer").is_greater(physics_start_y + 0.05)
	archer.set_physics_process(false)
	_fill_box(tool, Vector3i(cx + 2, fy + 1, step_z0), Vector3i(cx + 2, fy + 3, step_z1), 0)

	await get_tree().process_frame
	await Helper.dispose_world(self, world)
