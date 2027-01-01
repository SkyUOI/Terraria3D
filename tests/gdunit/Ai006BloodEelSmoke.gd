extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai006_blood_eel_head_alpha_fixed_plane_link_follow_and_day_despawn() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1300.0)
	world.WorldEvents.set_process(false)
	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])

	var events = world.WorldEvents
	var spawn_pos: Vector3 = player.global_position + Vector3(2.0, 1.5, 0.0)
	var eel = events.SpawnBloodMoonFishingEnemyForTest(621, spawn_pos)
	assert_object(eel).override_failure_message("Blood Eel 621 should spawn").is_not_null()
	if eel == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(eel.IsAi006BloodEel)).is_true()
	assert_bool(bool(eel.IsBloodEelHead)).is_true()
	assert_int(int(eel.EelSegmentCount)).is_equal(16)
	assert_float(float(eel.Ai006EelHeadAlpha)).is_equal(255.0)
	assert_float(float(eel.Ai006EelHeadCenterXPx)).is_equal_approx(spawn_pos.x / 0.03125, 0.01)
	var body = eel.get_node("EelBody_0") as Node3D
	var tail = eel.get_node("EelTail") as Node3D
	assert_object(body).is_not_null()
	assert_object(tail).is_not_null()
	var body_start: Vector3 = body.global_position if body != null else Vector3.ZERO

	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(int(eel.Ai006EelTicksProcessed) >= 1).is_true()
	assert_float(float(eel.Ai006EelHeadAlpha)).override_failure_message(
		"AI_006 type621 alpha should fade 255->0 at 42/tick").is_less(255.0)
	assert_bool(is_finite(float(eel.Ai006EelHeadVelocityXPx)) and
		is_finite(float(eel.Ai006EelHeadVelocityYScreenPx))).is_true()
	# Fixed-Z side-view mapping keeps spawn Z on head and linked segments.
	assert_float(absf(eel.global_position.z - spawn_pos.z)).is_less(0.001)
	for _i in range(28):
		await get_tree().physics_frame
	assert_float(eel.global_position.z - spawn_pos.z).is_equal_approx(0.0, 0.001)
	assert_float(float(eel.Ai006EelHeadAlpha)).is_equal_approx(0.0, 0.001)
	assert_float(eel.global_position.distance_to(spawn_pos)).override_failure_message(
		"AI_006 head should advance toward target at up to 15 px/tick").is_greater(0.5)
	if body != null:
		assert_float(body.global_position.distance_to(body_start)).override_failure_message(
			"Body segment should follow head link-point movement").is_greater(0.1)
		assert_float(body.global_position.z).is_equal_approx(spawn_pos.z, 0.001)
		var link: float = body.global_position.distance_to(eel.global_position)
		assert_float(link).override_failure_message(
			"Body 0 link spacing should converge near 24 px = 0.75 m").is_between(0.15, 1.5)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust"])

	# Daytime AI_006: velocity.Y += 1 (screen down) and EncourageDespawn(60).
	world.DayCycleNode.SetMinutes(600.0)
	var day_eel = events.SpawnBloodMoonFishingEnemyForTest(621,
		player.global_position + Vector3(2.0, 1.5, 0.0))
	assert_object(day_eel).override_failure_message("Day Blood Eel should spawn").is_not_null()
	if day_eel != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(day_eel.Ai006EelDayDespawnRequested)).override_failure_message(
			"Blood Eel 621 daytime should request EncourageDespawn(60)").is_true()
		assert_float(float(day_eel.Ai006EelHeadVelocityYScreenPx)).is_greater(0.0)

	await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
