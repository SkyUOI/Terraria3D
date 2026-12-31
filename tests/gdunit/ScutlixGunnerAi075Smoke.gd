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
	return 0.65

func _find_projectile(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("martian_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			return node
	return null

func _clear_martian() -> void:
	for group in ["martian_enemy", "martian_projectile", "martian_force_bubble", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_scutlix_gunner_390_ai075_mount_chase_and_bolt() -> void:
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
	await _clear_martian()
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
	events.StartMartianMadness()
	events.set_process(false)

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
		Vector3i(cx + 12, fy + 8, cz + 12), 0)
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.1).timeout
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3.UP * 0.9
	await get_tree().physics_frame
	await get_tree().physics_frame

	var gunner = events.SpawnMartianEnemyForTest(390,
		floor_center + Vector3(-3.5, 1.0, 0.0))
	assert_object(gunner).override_failure_message(
		"Failed to spawn Scutlix Gunner 390").is_not_null()
	if gunner != null:
		gunner.global_position = Vector3(floor_center.x - 3.5,
			floor_center.y + _half_height(gunner) + 0.02, floor_center.z)
		gunner.velocity = Vector3.ZERO
		assert_bool(bool(gunner.IsAi075ScutlixGunner)).is_true()
		assert_float(float(gunner.Ai075MountBaseMaxSpeedPx)).is_equal_approx(5.0, 0.001)
		var x0: float = gunner.global_position.x
		var max_speed := 0.0
		for _i in range(6):
			await get_tree().physics_frame
			max_speed = maxf(max_speed,
				Vector3(gunner.Ai075MountVelocityPx).length())
		assert_float(gunner.global_position.x).override_failure_message(
			"Scutlix mount should chase toward the player").is_greater(x0 + 0.02)
		assert_float(max_speed).is_greater(0.8)
		assert_int(int(gunner.Ai075Ai1)).is_greater_equal(6)

		# Driver timer is already proven incrementing naturally; set 59 to
		# deterministically exercise the AI_075 firing tick and Projectile 438.
		gunner.SetAi075StateForTest(59.0, 0)
		var bolt: Node = null
		for _i in range(60):
			await get_tree().physics_frame
			bolt = _find_projectile("Projectile_438")
			if bolt != null:
				break
		assert_object(bolt).override_failure_message(
			"Scutlix Gunner should fire Projectile_438 at ai[1] == 60").is_not_null()
		assert_int(int(gunner.Ai075ShotsFired)).is_greater_equal(1)
		assert_int(int(gunner.Ai075LastShotDamage)).is_equal(30)
		assert_float(Vector3(gunner.Ai075LastShotVelocityPx).length()).is_equal_approx(7.0, 0.05)
		assert_int(int(gunner.Ai075Ai1)).is_less(0)
		if bolt != null:
			assert_int(int(bolt.Damage)).is_equal(30)
			assert_int(int(bolt.SpriteFrames)).is_equal(1)
			assert_str(str(bolt.SpriteName)).is_equal("Projectile_438")
			assert_float(Vector3(bolt.Velocity).length()).is_equal_approx(52.5, 1.0)

	await _clear_martian()
	await Helper.dispose_world(self, world)
