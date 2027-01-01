extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _clear_entities() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "boss_projectile",
			"stardust_mark"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func _markers() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("stardust_mark"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func test_milkyway_weaver_402_ai006_and_stardust_mark_540() -> void:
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
	await _clear_entities()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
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
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 14),
		Vector3i(cx + 14, fy, cz + 14), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 14),
		Vector3i(cx + 14, fy + 20, cz + 14), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(3.0, 2.5, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_402.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://resources/images/Projectile_540.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/StardustWormHead.scn")).is_true()

	# --- Spawn StardustMilkywayWeaver 402 and verify stats/presentation ---
	var worm = world.SpawnManager.SpawnLunarEnemy(
		"StardustMilkywayWeaver", floor_center + Vector3(-4.0, 3.0, 0.0),
		"StardustPillar")
	assert_object(worm).override_failure_message(
		"Failed to spawn StardustMilkywayWeaver 402").is_not_null()
	if worm == null:
		await Helper.dispose_world(self, world)
		return
	worm.set_physics_process(false)
	worm.global_position = Vector3(floor_center.x - 4.0,
		floor_center.y + 3.0, floor_center.z)
	worm.velocity = Vector3.ZERO
	assert_bool(bool(worm.IsLunarAi006MilkywayWeaver)).is_true()
	assert_bool(bool(worm.IsFlying)).is_true()
	assert_int(int(worm.Health.MaxHealth)).is_equal(1200)
	assert_int(int(worm.Health.Defense)).is_equal(10)
	assert_int(int(worm.ContactDamage)).is_equal(80)
	assert_float(float(worm.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
	var sprite = worm.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_402")
		assert_int(int(sprite.TotalFrames)).is_equal(1)
	assert_object(worm.get_node_or_null("Enemy3dModel")).is_not_null()
	assert_object(worm.get_node_or_null("Trail_0")).is_not_null()
	assert_object(worm.get_node_or_null("Trail_6")).is_not_null()

	# Runtime movement: 30 ticks at ai2 0 -> ai2 30, velocity builds and
	# position integrates toward the player.
	worm.ResetLunarAi006MilkywayStateForTest()
	worm.SetLunarAi006MilkywayStateWithHeadingForTest(
		0.0, Vector3.ZERO, 0.0, Vector3.RIGHT)
	var start_pos: Vector3 = worm.global_position
	worm.AdvanceLunarAi006MilkywayForTest(30)
	assert_float(float(worm.LunarAi006Ai2)).is_equal_approx(30.0, 0.001)
	var velocity_px: Vector3 = worm.LunarAi006VelocityPx
	assert_float(velocity_px.length()).is_greater(0.1)
	assert_float(velocity_px.length()).is_less(10.0)
	assert_float(worm.global_position.distance_to(start_pos)).is_greater(0.01)
	assert_bool(is_finite(float(worm.LunarAi006RotationRadians))).is_true()
	assert_float(worm.global_position.x).is_greater(start_pos.x - 0.01)

	# ai2 600 resets to 0 on the next tick.
	worm.SetLunarAi006MilkywayStateWithHeadingForTest(
		599.0, Vector3.ZERO, 0.0, Vector3.RIGHT)
	worm.AdvanceLunarAi006MilkywayForTest(1)
	assert_float(float(worm.LunarAi006Ai2)).is_equal(0.0)

	# --- ai2 570 mark burst spawns Projectile 540 markers ---
	await _clear_entities()
	worm = world.SpawnManager.SpawnLunarEnemy(
		"StardustMilkywayWeaver", floor_center + Vector3(-4.0, 3.0, 0.0),
		"StardustPillar")
	assert_object(worm).is_not_null()
	if worm == null:
		await Helper.dispose_world(self, world)
		return
	worm.set_physics_process(false)
	worm.global_position = Vector3(floor_center.x - 4.0,
		floor_center.y + 3.0, floor_center.z)
	worm.ResetLunarAi006MilkywayStateForTest()
	worm.SetLunarAi006MilkywayStateWithHeadingForTest(
		569.0, Vector3(8.0, 0.0, 0.0), 0.0, Vector3.RIGHT)
	var marks_before := _markers().size()
	worm.AdvanceLunarAi006MilkywayForTest(1)
	assert_float(float(worm.LunarAi006Ai2)).is_equal_approx(570.0, 0.001)
	assert_int(int(worm.LunarAi006MarkBursts)).is_equal(1)
	var spawned_marks := int(worm.LunarAi006MarkProjectilesSpawned)
	assert_int(spawned_marks).is_greater(0)
	var selected_type := str(worm.LunarAi006LastMarkEnemyType)
	assert_bool(selected_type in [
		"StardustCellBig", "StardustMilkywayWeaver",
		"StardustFlowInvader"]).override_failure_message(
			"Unexpected selected Stardust Mark enemy: " + selected_type).is_true()
	var markers := _markers()
	assert_int(markers.size()).is_equal(marks_before + spawned_marks)
	for marker in markers:
		marker.set_physics_process(false)
	var selected_marker = null
	var selected_count := 0
	for marker in markers:
		if str(marker.SpawnEnemyTypeId) != "":
			selected_count += 1
			selected_marker = marker
		assert_float(float(marker.MarkerAi0)).is_less_equal(0.0)
		assert_float(float(marker.MarkerAi1Scale)).is_between(0.5, 0.9999)
	assert_int(selected_count).is_equal(1)
	assert_object(selected_marker).is_not_null()
	if selected_marker != null:
		assert_str(str(selected_marker.SpawnEnemyTypeId)).is_equal(selected_type)
		assert_float(float(selected_marker.MarkerAlpha)).is_equal_approx(255.0, 0.001)
		assert_bool(bool(selected_marker.MarkerDead)).is_false()
		# Advance the selected marker until it spawns its enemy.
		var guard := 0
		while int(selected_marker.SpawnedEnemyCount) == 0 and guard < 120:
			selected_marker.AdvanceTicksForTest(1)
			guard += 1
		assert_int(int(selected_marker.SpawnedEnemyCount)).override_failure_message(
			"Stardust Mark 540 did not spawn its selected NPC").is_equal(1)
		assert_str(str(selected_marker.SpawnedEnemyTypeId)).is_equal(selected_type)
		var spawned_enemy = selected_marker.SpawnedEnemy
		assert_object(spawned_enemy).is_not_null()
		if spawned_enemy != null:
			assert_str(str(spawned_enemy.TypeId)).is_equal(selected_type)
			var npc_id := int(selected_marker.SpawnEnemyNpcId)
			var height_px := 32.0
			if npc_id == 405:
				height_px = 44.0
			elif npc_id == 407:
				height_px = 60.0
			var offset_y := (height_px * 0.5 - 10.0) * 0.03125
			var expected_pos: Vector3 = selected_marker.global_position + Vector3.UP * offset_y
			assert_float(spawned_enemy.global_position.distance_to(expected_pos)).is_less(0.08)
			spawned_enemy.set_physics_process(false)
		# Marker continues its alpha fade and dies at ai[0]>=30 fade.
		selected_marker.AdvanceTicksForTest(80)
		assert_bool(bool(selected_marker.MarkerDead)).is_true()
		assert_float(float(selected_marker.MarkerAlpha)).is_greater_equal(250.0)

	# --- Real _PhysicsProcess movement and trail update ---
	await _clear_entities()
	var real_worm = world.SpawnManager.SpawnLunarEnemy(
		"StardustMilkywayWeaver", floor_center + Vector3(-4.0, 3.0, 0.0),
		"StardustPillar")
	assert_object(real_worm).is_not_null()
	if real_worm != null:
		player.global_position = floor_center + Vector3(3.0, 2.5, 0.0)
		await get_tree().physics_frame
		var real_start: Vector3 = real_worm.global_position
		for _i in range(10):
			await get_tree().physics_frame
		assert_float(real_worm.global_position.distance_to(real_start)).is_greater(0.001)
		assert_float(float(real_worm.LunarAi006Ai2)).is_greater(0.0)
		var trail0 = real_worm.get_node_or_null("Trail_0")
		assert_object(trail0).is_not_null()
		if trail0 != null:
			assert_float(trail0.global_position.distance_to(
				real_worm.global_position)).is_greater(0.01)
		real_worm.set_physics_process(false)

	await _clear_entities()
	await Helper.dispose_world(self, world)
