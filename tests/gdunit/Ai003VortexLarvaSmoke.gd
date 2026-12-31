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
	return 0.5

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_vortex_larva_428_ai003_slow_chase_rotation_and_transform_space_gate() -> void:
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
	await _clear_enemies()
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

	# Flat stone arena with enough headroom for ground AI and roof-space tests.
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
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(2.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var larva = world.SpawnManager.SpawnLunarEnemy(
		"VortexLarva", floor_center + Vector3(-2.0, 0.8, 0.0), "VortexPillar")
	assert_object(larva).override_failure_message(
		"Failed to spawn VortexLarva 428").is_not_null()
	if larva == null:
		await Helper.dispose_world(self, world)
		return
	larva.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(larva) + 0.02, floor_center.z)
	larva.velocity = Vector3.ZERO
	assert_bool(bool(larva.IsLunarAi003Larva)).is_true()
	assert_bool(bool(larva.IsFlying)).is_false()
	assert_bool(bool(larva.LunarAi003LarvaNoJump)).is_true()
	assert_float(float(larva.LunarAi003LarvaMaxSpeedPx)).is_equal_approx(0.5, 0.001)
	assert_int(int(larva.Health.MaxHealth)).is_equal(200)
	assert_int(int(larva.Health.Defense)).is_equal(6)
	assert_int(int(larva.ContactDamage)).is_equal(50)
	assert_float(float(larva.Health.KnockbackResistance)).is_equal_approx(0.0, 0.001)
	var sprite = larva.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_428")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	# Real _PhysicsProcess: slow .03 accel to .5 px/tick chase toward player.
	assert_int(int(larva.LunarAi003LarvaLocalAi0)).is_equal(0)
	var x0: float = larva.global_position.x
	for _i in range(40):
		await get_tree().physics_frame
	assert_int(int(larva.LunarAi003LarvaLocalAi0)).is_greater_equal(35)
	assert_bool(bool(larva.LunarAi003LarvaGrounded)).is_true()
	var vpx: Vector3 = larva.LunarAi003LarvaVelocityPx
	assert_float(vpx.x).override_failure_message(
		"VortexLarva should accelerate to +.5 px/tick toward +X player").is_equal_approx(0.5, 0.05)
	assert_float(vpx.y).is_equal_approx(0.0, 0.001)
	assert_float(larva.global_position.x).override_failure_message(
		"VortexLarva should crawl toward the player").is_greater(x0 + 0.1)
	assert_float(float(larva.LunarAi003LarvaRotationRadians)).is_equal_approx(0.0, 0.001)

	# OnDamage folds full knockback (vanilla knockBackResist=1 -> repo
	# resistance 0): 5 world/s / (0.03125*60) = +2.6667 px/tick.
	var vx_before: float = Vector3(larva.LunarAi003LarvaVelocityPx).x
	larva.TakeDamage(10, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(larva.LunarAi003LarvaVelocityPx).x
	assert_float(vx_after - vx_before).override_failure_message(
		"VortexLarva knockback should fold +2.6667 px/tick").is_equal_approx(2.6667, 0.02)
	assert_bool(bool(larva.IsLunarAi003Larva)).is_true()
	larva.set_physics_process(false)

	# Deterministic airborne rotation uses pre-collision velocity.
	larva.ResetLunarAi003LarvaStateForTest()
	larva.global_position = floor_center + Vector3(0.0, 4.0, 0.0)
	larva.SetLunarAi003LarvaStateWithHeadingForTest(0, 0, 0, 0,
		Vector3(2.0, 2.0, 0.0), Vector3.RIGHT)
	larva.AdvanceLunarAi003LarvaForTest(1)
	assert_bool(bool(larva.LunarAi003LarvaGrounded)).is_false()
	assert_float(float(larva.LunarAi003LarvaRotationRadians)).is_greater(0.1)

	# Timer 299 -> 300 with a solid cell above center blocks Transform(427)
	# (3x2 tile clear-space gate); clearing the cell transforms to Hornet 427.
	var roof_pos: Vector3 = floor_center + Vector3(0.0, 3.25, 0.0)
	var local_roof: Vector3 = terrain.to_local(roof_pos)
	var roof_cell := Vector3i(floori(local_roof.x),
		floori(local_roof.y) + 1, floori(local_roof.z))
	tool.set_voxel(roof_cell, stone)
	for _f in range(6):
		await get_tree().physics_frame
	larva.ResetLunarAi003LarvaStateForTest()
	larva.global_position = roof_pos
	# Keep the roof cell adjacent to the 0.5m-radius sphere without
	# MoveAndCollide depenetrating the test larva out of the cell.
	larva.collision_mask = 0
	larva.SetLunarAi003LarvaStateForTest(0, 0, 0, 0, Vector3.ZERO)
	larva.SetLunarAi003LarvaTimerForTest(299.0)
	larva.AdvanceLunarAi003LarvaForTest(1)
	assert_bool(bool(is_instance_valid(larva))).is_true()
	assert_float(float(larva.LunarAi003LarvaLocalAi0)).is_equal_approx(300.0, 0.001)
	assert_int(int(larva.LunarAi003LarvaTransforms)).is_equal(0)
	var hornets := 0
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and node.TypeId == "VortexHornet" and not node.is_queued_for_deletion():
			hornets += 1
	assert_int(hornets).is_equal(0)

	var keep_pos: Vector3 = larva.global_position
	larva.AdvanceLunarAi003LarvaForTest(1)
	assert_float(float(larva.LunarAi003LarvaLocalAi0)).is_equal_approx(301.0, 0.001)
	assert_int(int(larva.LunarAi003LarvaTransforms)).is_equal(0)
	tool.set_voxel(roof_cell, 0)
	larva.AdvanceLunarAi003LarvaForTest(1)
	assert_int(int(larva.LunarAi003LarvaTransforms)).override_failure_message(
		"VortexLarva should transform at localAI[0]>=300 when 3x2 space clears").is_equal(1)
	assert_float(float(larva.LunarAi003LarvaLocalAi0)).is_equal_approx(0.0, 0.001)
	# Freeze the newly spawned Hornet before the next physics frame so the
	# transform spawn-position assertion is not affected by its live AI.
	var hornet: Node = null
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and node.TypeId == "VortexHornet" and not node.is_queued_for_deletion():
			hornet = node
			break
	assert_object(hornet).override_failure_message(
		"Transform(427) should spawn VortexHornet at larva position").is_not_null()
	if hornet != null:
		hornet.set_physics_process(false)
		assert_float(hornet.global_position.distance_to(keep_pos)).is_less(0.1)
		assert_str(str(hornet.PillarTypeId)).is_equal("VortexPillar")
		assert_int(int(hornet.Health.MaxHealth)).is_equal(500)
	await get_tree().process_frame
	assert_bool(is_instance_valid(larva)).is_false()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
