extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(enemy: Node) -> float:
	var collider = enemy.get_node_or_null("HitCollider")
	if collider != null and collider.shape != null:
		var shape = collider.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.8

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_vortex_hornet_427_ai003_chase_hover_knockback_and_queen_transform() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_enemies()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	# Noon on the surface: 427 is NotDiscouraged (day-immune).
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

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
		Vector3i(cx + 12, fy + 16, cz + 12), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(5.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var hornet = world.SpawnManager.SpawnLunarEnemy(
		"VortexHornet", floor_center + Vector3(-5.0, 0.9, 0.0), "VortexPillar")
	assert_object(hornet).override_failure_message(
		"Failed to spawn VortexHornet 427").is_not_null()
	if hornet == null:
		await Helper.dispose_world(self, world)
		return
	hornet.global_position = Vector3(floor_center.x - 5.0,
		floor_center.y + _half_height(hornet) + 0.02, floor_center.z)
	hornet.velocity = Vector3.ZERO
	assert_bool(bool(hornet.IsLunarAi003Hornet)).is_true()
	assert_bool(bool(hornet.IsFlying)).is_false()
	assert_bool(bool(hornet.LunarAi003HornetDoorPushAllowed)).is_false()
	assert_float(float(hornet.LunarAi003HornetMaxSpeedPx)).is_equal_approx(6.0, 0.001)
	assert_int(int(hornet.Health.MaxHealth)).is_equal(500)
	assert_int(int(hornet.Health.Defense)).is_equal(20)
	assert_int(int(hornet.ContactDamage)).is_equal(75)
	assert_float(float(hornet.Health.KnockbackResistance)).is_equal_approx(0.5, 0.001)
	assert_bool(bool(hornet.LunarAi003HornetHovering)).is_false()
	assert_float(float(hornet.LunarAi003HornetRotation)).is_equal_approx(0.0, 0.001)
	assert_float(float(hornet.LunarAi003HornetLocalAi0)).is_equal_approx(0.0, 0.001)
	var sprite = hornet.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_427")
		assert_int(int(sprite.TotalFrames)).is_equal(9)

	# Real _PhysicsProcess: speed-6 ground chase in daylight, no hover trigger
	# because the player is not >114px above.
	var x0: float = hornet.global_position.x
	for _i in range(36):
		await get_tree().physics_frame
	var vpx: Vector3 = hornet.LunarAi003HornetVelocityPx
	assert_bool(bool(hornet.LunarAi003HornetGrounded)).is_true()
	assert_float(vpx.x).override_failure_message(
		"VortexHornet should accelerate to +6 px/tick in daylight").is_equal_approx(6.0, 0.1)
	assert_float(vpx.y).is_equal_approx(0.0, 0.001)
	assert_float(float(hornet.LunarAi003HornetAi2)).is_equal_approx(0.0, 0.001)
	assert_float(float(hornet.LunarAi003HornetRotation)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(hornet.LunarAi003HornetDespawnEncouraged)).is_false()
	assert_float(float(hornet.LunarAi003HornetLocalAi0)).is_greater(50.0)
	assert_float(hornet.global_position.x).override_failure_message(
		"VortexHornet should chase the player during daytime").is_greater(x0 + 2.0)

	# OnDamage folds knockback: vanilla knockBackResist=.5 -> repo resistance
	# .5 -> kbScale .5 -> +2.5 world/s -> 2.5/(.03125*60)=+1.3333 px/tick.
	var hp_before: int = int(hornet.Health.CurrentHealth)
	var vx_before: float = Vector3(hornet.LunarAi003HornetVelocityPx).x
	hornet.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(hornet.LunarAi003HornetVelocityPx).x
	assert_int(hp_before - int(hornet.Health.CurrentHealth)).is_equal(90)
	assert_float(vx_after - vx_before).override_failure_message(
		"VortexHornet knockback should fold +1.3333 px/tick").is_equal_approx(1.3333, 0.02)
	hornet.set_physics_process(false)

	# Place the player >114px above with center LOS: jump-up triggers,
	# ai2 becomes 1, hover steering/rotation and hover gravity run live.
	player.global_position = floor_center + Vector3(5.0, 5.0, 0.0)
	hornet.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(hornet) + 0.02, floor_center.z)
	hornet.velocity = Vector3.ZERO
	hornet.ResetLunarAi003HornetStateForTest()
	hornet.SetLunarAi003HornetStateForTest(0, 0, 0, 0, Vector3.ZERO)
	var y0: float = hornet.global_position.y
	hornet.set_physics_process(true)
	for _i in range(10):
		await get_tree().physics_frame
	var hov_v: Vector3 = hornet.LunarAi003HornetVelocityPx
	assert_float(float(hornet.LunarAi003HornetAi2)).override_failure_message(
		"Elevated LOS target should trigger hornet jump (ai2=1)").is_equal_approx(1.0, 0.001)
	assert_bool(bool(hornet.LunarAi003HornetHovering)).is_true()
	assert_float(hov_v.y).override_failure_message(
		"Hover vertical velocity should stay upward toward elevated player").is_greater(4.0)
	assert_float(float(hornet.LunarAi003HornetRotation)).is_greater(0.05)
	assert_float(hornet.global_position.y).is_greater(y0 + 0.5)
	hornet.set_physics_process(false)

	# localAI0 meta transform space gate: block in 5x5 cell area holds timer
	# at >=1200; clearing transforms into full-health VortexHornetQueen 426.
	# Offset 4.25m keeps the collider center away from a voxel cell boundary
	# so the tiny gravity move does not shift the 5x5 scan center cell.
	var roof_pos: Vector3 = floor_center + Vector3(0.0, 4.25, 0.0)
	var local_roof: Vector3 = terrain.to_local(roof_pos)
	var center_cell := Vector3i(floori(local_roof.x),
		floori(local_roof.y), floori(local_roof.z))
	var block_cell := center_cell + Vector3i(0, 1, 0)
	tool.set_voxel(block_cell, stone)
	await _settle_voxels()
	hornet.global_position = roof_pos
	hornet.velocity = Vector3.ZERO
	hornet.collision_mask = 0
	hornet.ResetLunarAi003HornetStateForTest()
	hornet.SetLunarAi003HornetStateForTest(0, 0, 0, 0, Vector3.ZERO)
	hornet.SetLunarAi003HornetTimerForTest(1199.0)
	hornet.AdvanceLunarAi003HornetForTest(1)
	assert_bool(bool(is_instance_valid(hornet))).is_true()
	assert_float(float(hornet.LunarAi003HornetLocalAi0)).is_equal_approx(1200.0, 0.001)
	assert_int(int(hornet.LunarAi003HornetTransforms)).is_equal(0)
	var queens := 0
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and node.TypeId == "VortexHornetQueen" and not node.is_queued_for_deletion():
			queens += 1
	assert_int(queens).is_equal(0)

	hornet.AdvanceLunarAi003HornetForTest(1)
	assert_float(float(hornet.LunarAi003HornetLocalAi0)).is_equal_approx(1201.1, 0.01)
	assert_int(int(hornet.LunarAi003HornetTransforms)).is_equal(0)
	var keep_pos: Vector3 = hornet.global_position
	tool.set_voxel(block_cell, 0)
	hornet.AdvanceLunarAi003HornetForTest(1)
	assert_int(int(hornet.LunarAi003HornetTransforms)).override_failure_message(
		"VortexHornet should transform at localAI0>=1200 with clear 5x5 space").is_equal(1)
	var queen: Node = null
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and node.TypeId == "VortexHornetQueen" and not node.is_queued_for_deletion():
			queen = node
			break
	assert_object(queen).override_failure_message(
		"Transform(426) should spawn VortexHornetQueen").is_not_null()
	if queen != null:
		assert_float(queen.global_position.distance_to(keep_pos)).is_less(0.01)
		assert_str(str(queen.PillarTypeId)).is_equal("VortexPillar")
		assert_int(int(queen.Health.MaxHealth)).is_equal(1000)
	await get_tree().process_frame
	assert_bool(is_instance_valid(hornet)).is_false()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
