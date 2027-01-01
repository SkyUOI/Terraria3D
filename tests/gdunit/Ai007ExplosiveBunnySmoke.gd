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

func _freeze(enemy: Node) -> void:
	if enemy == null or not is_instance_valid(enemy):
		return
	enemy.set_physics_process(false)
	var ai_node = enemy.get_node_or_null("Ai")
	if ai_node != null:
		ai_node.set_physics_process(false)
		ai_node.set_process(false)

func _place_on_floor(enemy: Node, x: float, z: float, floor_y: float) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO

func test_ai007_explosive_bunny_runtime_threat_speed_and_death_explosion() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 24.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 8), Vector3i(cx + 14, fy, cz + 8), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 8), Vector3i(cx + 14, fy + 7, cz + 8), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	player.global_position = Vector3(base_x, floor_y + 1.2, base_z + 6.0)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Spawn Explosive Bunny 614 with vanilla stats/sprite and AI_007 runtime.
	world.SpawnManager.SpawnMinion("ExplosiveBunny", Vector3(base_x, floor_y + 1.2, base_z))
	var bunny: Node = _find_enemy("ExplosiveBunny")
	assert_object(bunny).override_failure_message("Failed to spawn ExplosiveBunny").is_not_null()
	if bunny == null:
		await Helper.dispose_world(self, world)
		return
	_freeze(bunny)
	_place_on_floor(bunny, base_x, base_z, floor_y)
	assert_bool(bool(bunny.IsAi007CritterForTest)).is_true()
	assert_bool(bool(bunny.Ai007CritterIsExplosiveBunny)).override_failure_message(
		"ExplosiveBunny should use IsCritter614 AI_007 profile").is_true()
	assert_int(int(bunny.Health.MaxHealth)).is_equal(5)
	assert_int(int(bunny.Health.Defense)).is_equal(0)
	assert_int(int(bunny.ContactDamage)).is_equal(0)
	assert_bool(bool(bunny.IsFlying)).is_false()
	var bunny_sprite = bunny.get_node_or_null("Hd2dSprite")
	assert_object(bunny_sprite).is_not_null()
	if bunny_sprite != null:
		assert_str(str(bunny_sprite.SpriteName)).is_equal("NPC_614")
		assert_int(int(bunny_sprite.TotalFrames)).is_equal(7)

	# No threat: default critter speed 1/.07 -> vx +0.07 per tick.
	bunny.ResetAi007CritterForTest(1)
	bunny.StartAi007CritterWalkForTest(1)
	bunny.AdvanceAi007CritterForTest(1)
	assert_bool(bool(bunny.Ai007CritterThreatNearby)).is_false()
	assert_float(float(bunny.Ai007CritterVelocityXPx)).override_failure_message(
		"No-threat ExplosiveBunny accel should be 0.07").is_equal_approx(0.07, 0.01)

	# Nearby hostile enemy in the 200 px danger range: type 614 threat speed
	# max 1.5 / accel 0.1 -> vx +0.1.
	world.SpawnManager.SpawnMinion("Zombie",
		Vector3(bunny.global_position.x + 2.0, floor_y + 1.2, base_z))
	var zombie: Node = _find_enemy("Zombie")
	assert_object(zombie).override_failure_message("Failed to spawn threat Zombie").is_not_null()
	if zombie != null:
		_freeze(zombie)
		zombie.global_position = Vector3(bunny.global_position.x + 2.0,
			floor_y + _collider_half_height(zombie) + 0.02, base_z)
		await get_tree().physics_frame
	bunny.StartAi007CritterWalkForTest(1)
	bunny.AdvanceAi007CritterForTest(1)
	assert_bool(bool(bunny.Ai007CritterThreatNearby)).override_failure_message(
		"ExplosiveBunny should detect hostile Zombie within 200px").is_true()
	assert_float(float(bunny.Ai007CritterVelocityXPx)).override_failure_message(
		"Threat ExplosiveBunny accel should be 0.1 -> vx 0.1").is_equal_approx(0.1, 0.015)

	# Removing the threat returns to default 1/.07.
	if zombie != null:
		zombie.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	bunny.StartAi007CritterWalkForTest(1)
	bunny.AdvanceAi007CritterForTest(1)
	assert_bool(bool(bunny.Ai007CritterThreatNearby)).is_false()
	assert_float(float(bunny.Ai007CritterVelocityXPx)).is_equal_approx(0.07, 0.01)

	# Death Projectile 281 explosion: 128 px box radius = 2 m, 175 Classic damage
	# to a player inside radius, dust burst spawned, no normal death sound.
	world.SetWorldDifficulty("Classic")
	player.global_position = bunny.global_position + Vector3(1.0, 0.0, 0.0)
	player.velocity = Vector3.ZERO
	player.Health = 1000
	player.HealthMax = 1000
	await get_tree().physics_frame
	var hp_before: int = int(player.Health)
	bunny.Health.Kill()
	assert_int(int(bunny.ExplosiveBunnyExplosions)).override_failure_message(
		"ExplosiveBunny death should spawn one Projectile 281 blast").is_equal(1)
	assert_int(int(bunny.ExplosiveBunnyLastExplosionDamage)).is_equal(175)
	assert_bool(bool(bunny.ExplosiveBunnyLastExplosionHitPlayer)).is_true()
	assert_int(int(player.Health)).is_less(hp_before)
	assert_int(get_tree().get_nodes_in_group("explosive_bunny_burst").size()).is_greater_equal(1)
	await get_tree().process_frame

	# Statue-spawned ExplosiveBunny explosion damage is 0 and leaves player unhurt.
	world.SpawnManager.SpawnMinion("ExplosiveBunny",
		Vector3(base_x + 3.0, floor_y + 1.2, base_z))
	var statue_bunny: Node = _find_enemy("ExplosiveBunny")
	assert_object(statue_bunny).override_failure_message(
		"Failed to spawn statue ExplosiveBunny").is_not_null()
	if statue_bunny != null:
		_freeze(statue_bunny)
		_place_on_floor(statue_bunny, base_x + 3.0, base_z, floor_y)
		statue_bunny.SpawnedFromStatue = true
		player.global_position = statue_bunny.global_position + Vector3(1.0, 0.0, 0.0)
		await get_tree().physics_frame
		# Clear the previous hit invincibility window via a fresh health value;
		# damage 0 must not change health regardless.
		player.Health = 1000
		var hp_statue: int = int(player.Health)
		statue_bunny.Health.Kill()
		assert_int(int(statue_bunny.ExplosiveBunnyExplosions)).is_equal(1)
		assert_int(int(statue_bunny.ExplosiveBunnyLastExplosionDamage)).is_equal(0)
		assert_bool(bool(statue_bunny.ExplosiveBunnyLastExplosionHitPlayer)).is_false()
		assert_int(int(player.Health)).is_equal(hp_statue)

	for group in ["enemy", "explosive_bunny_burst"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
