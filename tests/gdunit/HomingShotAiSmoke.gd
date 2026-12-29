extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROSTER := [
	["BurningSphere", "NPC_25", 5.0, 30, 0],
	["WaterSphere", "NPC_33", 6.0, 20, 0],
	["ChaosBall", "NPC_30", 6.0, 20, 0],
	["ChaosBallTim", "NPC_665", 6.0, 20, 0],
]

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_homing_shot_spheres_follow_vanilla_ai009() -> void:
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
	await _clear_entities()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	for entry in ROSTER:
		var type_id: String = str(entry[0])
		var expected_speed: float = float(entry[2])
		await _clear_entities()
		world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(4.0, 14.0, 3.0))
		for _i in range(4):
			await get_tree().physics_frame
		var sphere: Node = _find_enemy(type_id)
		assert_object(sphere).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if sphere == null:
			continue
		sphere.set_physics_process(false)
		assert_bool(bool(sphere.IsHomingShot)).is_true()
		assert_bool(bool(sphere.IsFlying)).is_true()
		assert_int(int(sphere.get("collision_mask"))).override_failure_message(
			type_id + " must ignore tiles (noTileCollide)").is_equal(0)
		assert_float(float(sphere.HomingShotSpeedPxPerTick)).is_equal(expected_speed)
		assert_int(int(sphere.Health.MaxHealth)).is_equal(1)
		assert_int(int(sphere.Health.Defense)).is_equal(0)
		assert_int(int(sphere.ContactDamage)).is_equal(int(entry[3]))
		var sprite = sphere.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(sprite.TotalFrames)).is_equal(1)

		# Position in open air away from contact: first tick aims at player center
		# with constant vanilla speed, then advances 1 tick = speed * 0.03125.
		player.global_position = sphere.global_position + Vector3(6.0, -0.2, 4.0)
		sphere.ResetHomingShotStateForTest()
		var start: Vector3 = sphere.global_position
		sphere.AdvanceHomingShotForTest(1)
		assert_bool(bool(sphere.HomingShotAimed)).is_true()
		var velocity: Vector3 = sphere.HomingShotVelocityPxPerTick
		assert_float(velocity.length()).override_failure_message(
			type_id + " AI_009 speed must be constant").is_equal_approx(expected_speed, 0.001)
		var target_center: Vector3 = player.global_position + Vector3.UP * 0.8
		var self_center: Vector3 = start + Vector3.UP * 0.5
		var expected_dir: Vector3 = (target_center - self_center).normalized()
		assert_float(absf(velocity.normalized().dot(expected_dir))).override_failure_message(
			type_id + " first tick must aim at player center").is_equal_approx(1.0, 0.001)
		var expected_delta: Vector3 = velocity * 0.03125
		assert_bool(sphere.global_position.is_equal_approx(start + expected_delta)).override_failure_message(
			"%s moved %s expected %s" % [type_id, str(sphere.global_position - start), str(expected_delta)]).is_true()
		var rotation_after_one: float = float(sphere.HomingShotRotationRadians)
		assert_float(rotation_after_one).is_equal_approx(0.4 if expected_dir.x >= 0.0 else -0.4, 0.001)

		# Vanilla AI_009 never re-aims after the initial acquisition: move player and
		# advance more ticks; velocity stays straight and distance scales linearly.
		var before_second: Vector3 = sphere.global_position
		player.global_position += Vector3(-50.0, 0.0, -50.0)
		sphere.AdvanceHomingShotForTest(4)
		assert_float(sphere.HomingShotVelocityPxPerTick.length()).is_equal_approx(expected_speed, 0.001)
		assert_bool(sphere.HomingShotVelocityPxPerTick.is_equal_approx(velocity)).override_failure_message(
			type_id + " must keep straight-line velocity").is_true()
		assert_bool(sphere.global_position.is_equal_approx(before_second + expected_delta * 4.0)).is_true()
		assert_float(float(sphere.HomingShotRotationRadians)).is_equal_approx(
			rotation_after_one * 5.0, 0.001)

	await Helper.dispose_world(self, world)
