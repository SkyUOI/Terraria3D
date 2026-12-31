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

func test_martian_walker_520_ai003_ranged_runtime() -> void:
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

	# Flat stone arena: 30 cells (+-15 world units) along X and 12 cells
	# (+-6 world units) along Z, with 18 air cells of headroom so the 110 px
	# tall Martian Walker capsule fits.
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
	_fill_box(tool, Vector3i(cx - 30, fy - 1, cz - 12),
		Vector3i(cx + 30, fy, cz + 12), stone)
	_fill_box(tool, Vector3i(cx - 30, fy + 1, cz - 12),
		Vector3i(cx + 30, fy + 18, cz + 12), 0)
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.1).timeout
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	# Player 8 units right, walker 8 units left: 512 px apart, inside the
	# 700 px AI_003 start-attack range and outside the 400 px close drag.
	player.global_position = floor_center + Vector3(8.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var walker = events.SpawnMartianEnemyForTest(520,
		floor_center + Vector3(-8.0, 1.0, 0.0))
	assert_object(walker).override_failure_message(
		"Failed to spawn Martian Walker 520").is_not_null()
	if walker == null:
		await Helper.dispose_world(self, world)
		return
	walker.global_position = Vector3(floor_center.x - 8.0,
		floor_center.y + _half_height(walker) + 0.02, floor_center.z)
	walker.velocity = Vector3.ZERO
	assert_bool(bool(walker.IsAi003Martian)).is_true()
	assert_bool(bool(walker.IsAi003MartianRanged)).is_true()
	assert_float(float(walker.Ai003MartianBaseMaxSpeedPx)).is_equal_approx(4.0, 0.001)
	assert_float(float(walker.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
	var x0: float = walker.global_position.x
	var max_speed := 0.0
	var saw_attack_aim := false
	var bolt592: Node = null
	for _i in range(120):
		await get_tree().physics_frame
		max_speed = maxf(max_speed,
			Vector3(walker.Ai003MartianVelocityPx).length())
		if float(walker.Ai003MartianAi2) > 0.0:
			saw_attack_aim = true
		bolt592 = _find_projectile("Projectile_592")
		if bolt592 != null:
			break
	assert_bool(saw_attack_aim).override_failure_message(
		"Martian Walker should enter AI_003 attack state 15-tick cycle").is_true()
	assert_float(walker.global_position.x).override_failure_message(
		"Martian Walker should accelerate/move toward the player").is_greater(x0 + 0.4)
	assert_float(max_speed).override_failure_message(
		"Martian Walker flag17 movement should reach 4 px/tick").is_greater_equal(3.9)
	assert_object(bolt592).override_failure_message(
		"Martian Walker did not fire Projectile_592 at ai[1] == 7").is_not_null()
	assert_int(int(walker.Ai003MartianRangedShots)).is_greater_equal(1)
	assert_int(int(walker.Ai003MartianLastRangedShotDamage)).is_equal(35)
	var vpx: Vector3 = walker.Ai003MartianLastRangedShotVelocityPx
	assert_float(vpx.length()).is_equal_approx(8.0, 0.05)
	var origin: Vector3 = walker.Ai003MartianLastRangedShotOrigin
	assert_float(origin.y - walker.global_position.y).override_failure_message(
		"Shot origin should include +35 px muzzle and one velocity step").is_equal_approx(
			(35.0 + vpx.y) * 0.03125, 0.03)
	if bolt592 != null:
		assert_int(int(bolt592.Damage)).is_equal(35)
		assert_int(int(bolt592.SpriteFrames)).is_equal(1)
		assert_str(str(bolt592.SpriteName)).is_equal("Projectile_592")
		# Projectile 592 AI_001: extraUpdates=3 => 4 updates/tick, speed
		# 8 px/update = 8*4*0.03125*60 = 60 world units/s.
		assert_float(Vector3(bolt592.Velocity).length()).is_equal_approx(60.0, 1.5)
		assert_float(float(bolt592.LifeSeconds)).is_equal_approx(60.0, 0.001)
	assert_bool(walker.is_in_group("martian_projectile")).is_false()
	var aim_timer := float(walker.Ai003MartianWalkerAimTimer)
	assert_bool(aim_timer >= 0.0 and aim_timer < 6.0).is_true()
	assert_float(float(walker.Ai003MartianWalkerAimAngle)).override_failure_message(
		"Walker aim timer should refresh angle from +35 px muzzle every 6 ticks").is_greater(0.05)

	# Difficulty scaling: 520 is outside 381..392 x0.8 remap, so Expert
	# damage is 35*2=70 and life is 2000*2=4000.
	world.SetWorldDifficulty("Expert")
	var expert_walker = events.SpawnMartianEnemyForTest(520,
		floor_center + Vector3(-4.0, 1.0, 0.0))
	assert_object(expert_walker).override_failure_message(
		"Failed to spawn Expert Martian Walker 520").is_not_null()
	if expert_walker != null:
		expert_walker.set_physics_process(false)
		assert_int(int(expert_walker.Health.MaxHealth)).is_equal(4000)
		assert_int(int(expert_walker.ShotDamage)).is_equal(70)
		assert_bool(bool(expert_walker.IsAi003MartianRanged)).is_true()
	await _clear_martian()
	await Helper.dispose_world(self, world)
