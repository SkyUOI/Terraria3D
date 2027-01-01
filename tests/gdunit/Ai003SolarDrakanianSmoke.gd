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
	return 1.05

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"boss_projectile"]:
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

func test_solar_drakanian_518_ai003_speed_day_discouraged_night_chase_and_knockback() -> void:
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
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var drakanian = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakanian", floor_center + Vector3(-2.0, 0.9, 0.0),
		"SolarPillar")
	assert_object(drakanian).override_failure_message(
		"Failed to spawn SolarDrakanian 518").is_not_null()
	if drakanian == null:
		await Helper.dispose_world(self, world)
		return
	drakanian.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(drakanian) + 0.02, floor_center.z)
	drakanian.velocity = Vector3.ZERO
	assert_bool(bool(drakanian.IsLunarAi003Drakanian)).is_true()
	assert_bool(bool(drakanian.IsFlying)).is_false()
	assert_bool(bool(drakanian.LunarAi003DrakanianDoorPushAllowed)).is_true()
	assert_float(float(drakanian.LunarAi003DrakanianMaxSpeedPx)).is_equal_approx(5.0, 0.001)
	assert_int(int(drakanian.Health.MaxHealth)).is_equal(1000)
	assert_int(int(drakanian.Health.Defense)).is_equal(28)
	assert_int(int(drakanian.ContactDamage)).is_equal(80)
	assert_float(float(drakanian.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	var sprite = drakanian.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_518")
		assert_int(int(sprite.TotalFrames)).is_equal(10)

	# Day surface: 518 is not in the NotDiscouraged cases, so real
	# _PhysicsProcess sets DespawnEncouraged and does not target the player.
	drakanian.ResetLunarAi003DrakanianStateForTest()
	drakanian.set_physics_process(true)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(drakanian.LunarAi003DrakanianDespawnEncouraged)).override_failure_message(
		"SolarDrakanian should be day-discouraged on the surface").is_true()
	drakanian.set_physics_process(false)

	# Night: target branch runs and the 5/.1/.95 speed branch accelerates
	# toward the player.
	world.DayCycleNode.SetMinutes(60.0)
	drakanian.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(drakanian) + 0.02, floor_center.z)
	drakanian.velocity = Vector3.ZERO
	drakanian.ResetLunarAi003DrakanianStateForTest()
	var start_x: float = drakanian.global_position.x
	drakanian.set_physics_process(true)
	for _i in range(35):
		await get_tree().physics_frame
	var vpx: Vector3 = drakanian.LunarAi003DrakanianVelocityPx
	assert_bool(bool(drakanian.LunarAi003DrakanianDespawnEncouraged)).is_false()
	assert_float(vpx.x).override_failure_message(
		"SolarDrakanian should accelerate toward player at night").is_greater(2.5)
	assert_float(float(drakanian.LunarAi003DrakanianAi3)).is_between(0.0, 1.0)
	assert_float(drakanian.global_position.x).is_greater(start_x + 1.0)
	assert_bool(bool(drakanian.LunarAi003DrakanianGrounded)).is_true()
	drakanian.set_physics_process(false)

	# OnDamage folds knockback: vanilla knockBackResist .4 -> repo resistance
	# .6 -> kbScale .4 -> +2.0 world/s -> +1.0667 px/tick. Defense 28 reduces
	# 100 damage to 86.
	var hp_before: int = int(drakanian.Health.CurrentHealth)
	var vx_before: float = Vector3(drakanian.LunarAi003DrakanianVelocityPx).x
	drakanian.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(drakanian.LunarAi003DrakanianVelocityPx).x
	assert_int(hp_before - int(drakanian.Health.CurrentHealth)).is_equal(86)
	assert_float(vx_after - vx_before).override_failure_message(
		"SolarDrakanian knockback should fold +1.0667 px/tick").is_equal_approx(
			1.0666667, 0.03)
	await _clear_enemies()
	await Helper.dispose_world(self, world)
