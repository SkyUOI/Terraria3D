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

func _find_martian_enemy(npc_id: int) -> Node:
	for node in get_tree().get_nodes_in_group("martian_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and int(node.NpcId) == npc_id:
			return node
	return null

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

func _spawn_on_floor(events: Node, npc_id: int, x: float, z: float, floor_center: Vector3) -> Node:
	var enemy = events.SpawnMartianEnemyForTest(npc_id, floor_center + Vector3(x, 1.0, z))
	if enemy == null:
		return null
	enemy.global_position = Vector3(floor_center.x + x,
		floor_center.y + _half_height(enemy) + 0.02, floor_center.z + z)
	enemy.velocity = Vector3.ZERO
	return enemy

func test_martian_ai003_ground_roster_runtime() -> void:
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

	# Flat stone arena 20 m above the surface so every Martian has known ground.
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

	# 381 Brain Scrambler: AI_003 ranged cycle fires Projectile 436
	# (4 frames, 24 dmg, Confused 3/5 for 300 ticks).
	var scrambler = _spawn_on_floor(events, 381, -3.0, -1.0, floor_center)
	assert_object(scrambler).override_failure_message(
		"Failed to spawn Brain Scrambler 381").is_not_null()
	if scrambler != null:
		assert_bool(bool(scrambler.IsAi003Martian)).is_true()
		assert_bool(bool(scrambler.IsAi003MartianRanged)).is_true()
		var bolt436: Node = null
		for _i in range(240):
			await get_tree().physics_frame
			bolt436 = _find_projectile("Projectile_436")
			if bolt436 != null:
				break
		assert_object(bolt436).override_failure_message(
			"Brain Scrambler did not fire Projectile_436 via AI_003 80-tick cycle").is_not_null()
		assert_int(int(scrambler.Ai003MartianRangedShots)).is_greater_equal(1)
		assert_int(int(scrambler.Ai003MartianLastRangedShotDamage)).is_equal(24)
		assert_float(Vector3(scrambler.Ai003MartianLastRangedShotVelocityPx).length()).is_equal_approx(11.0, 0.05)
		if bolt436 != null:
			assert_int(int(bolt436.Damage)).is_equal(24)
			assert_int(int(bolt436.SpriteFrames)).is_equal(4)
			assert_str(str(bolt436.HitBuffId)).is_equal("Confused")
			assert_float(float(bolt436.HitBuffDurationSeconds)).is_equal_approx(5.0, 0.001)
			assert_float(float(bolt436.HitBuffChance)).is_equal_approx(0.6, 0.001)
	await _clear_martian()

	# 382 Ray Gunner: AI_003 ranged cycle fires Projectile 438
	# (1 frame, 30 dmg, 4 updates/tick via extraUpdates=3).
	var gunner = _spawn_on_floor(events, 382, -3.0, -1.0, floor_center)
	assert_object(gunner).override_failure_message(
		"Failed to spawn Ray Gunner 382").is_not_null()
	if gunner != null:
		assert_bool(bool(gunner.IsAi003MartianRanged)).is_true()
		var bolt438: Node = null
		for _i in range(240):
			await get_tree().physics_frame
			bolt438 = _find_projectile("Projectile_438")
			if bolt438 != null:
				break
		assert_object(bolt438).override_failure_message(
			"Ray Gunner did not fire Projectile_438 via AI_003 80-tick cycle").is_not_null()
		assert_int(int(gunner.Ai003MartianRangedShots)).is_greater_equal(1)
		assert_int(int(gunner.Ai003MartianLastRangedShotDamage)).is_equal(30)
		assert_float(Vector3(gunner.Ai003MartianLastRangedShotVelocityPx).length()).is_equal_approx(7.0, 0.05)
		if bolt438 != null:
			assert_int(int(bolt438.Damage)).is_equal(30)
			assert_int(int(bolt438.SpriteFrames)).is_equal(1)
			assert_float(Vector3(bolt438.Velocity).length()).is_greater(30.0)
	await _clear_martian()

	# 385 Gray Grunt: close-range 100x50 px jump when moving >=1 px/tick.
	var grunt = _spawn_on_floor(events, 385, -2.0, 0.0, floor_center)
	assert_object(grunt).override_failure_message(
		"Failed to spawn Gray Grunt 385").is_not_null()
	if grunt != null:
		assert_bool(bool(grunt.IsAi003Martian)).is_true()
		for _i in range(120):
			await get_tree().physics_frame
			if int(grunt.Ai003MartianJumps) >= 1:
				break
		assert_int(int(grunt.Ai003MartianJumps)).override_failure_message(
			"Gray Grunt should close-jump within 100x50 px").is_greater_equal(1)
	await _clear_martian()

	# 386 Martian Engineer: ai[2] timer reaches 30 and deploys Tesla Turret 387
	# outside the inner 2-tile square on the flat arena.
	var engineer = _spawn_on_floor(events, 386, -2.0, 1.0, floor_center)
	assert_object(engineer).override_failure_message(
		"Failed to spawn Martian Engineer 386").is_not_null()
	if engineer != null:
		assert_bool(bool(engineer.IsAi003Martian)).is_true()
		var deployed := false
		for _i in range(360):
			await get_tree().physics_frame
			if int(engineer.Ai003MartianEngineerTurrets) >= 1 and int(engineer.TurretsDeployed) >= 1:
				deployed = true
				break
		assert_bool(deployed).override_failure_message(
			"Martian Engineer should deploy Tesla Turret at ai[2] == 30").is_true()
		var turret = _find_martian_enemy(387)
		assert_object(turret).override_failure_message(
			"Engineer deployment did not spawn NPC 387").is_not_null()
		if turret != null:
			assert_bool(bool(turret.DamageImmune)).override_failure_message(
				"Deployed Tesla Turret starts invulnerable during deploy").is_true()
	await _clear_martian()

	# 389 Gigazapper: state timer 19 -> 20 fires Projectile 437; test hook
	# sets the timer for deterministic runtime coverage (normal movement also
	# exercises the vanilla flag8 door-reset path).
	var giga = _spawn_on_floor(events, 389, -2.5, 0.0, floor_center)
	assert_object(giga).override_failure_message(
		"Failed to spawn Gigazapper 389").is_not_null()
	if giga != null:
		assert_bool(bool(giga.IsAi003Martian)).is_true()
		giga.SetAi003MartianStateForTest(0.0, 19.0, Vector3.ZERO)
		var spear: Node = null
		for _i in range(30):
			await get_tree().physics_frame
			spear = _find_projectile("Projectile_437")
			if spear != null:
				break
		assert_object(spear).override_failure_message(
			"Gigazapper should fire Projectile_437 at ai[2] == 20").is_not_null()
		assert_int(int(giga.Ai003MartianGigaShots)).is_greater_equal(1)
		if spear != null:
			assert_int(int(spear.Damage)).is_equal(25)
			assert_int(int(spear.SpriteFrames)).is_equal(1)
			assert_str(str(spear.HitBuffId)).is_equal("Electrified")
			assert_float(Vector3(spear.Velocity).length()).is_equal_approx(33.75, 0.5)
	await _clear_martian()

	# 391 Scutlix: custom max 5 / accel .25 / drag .7 movement branch.
	var scutlix = _spawn_on_floor(events, 391, -2.0, 0.5, floor_center)
	assert_object(scutlix).override_failure_message(
		"Failed to spawn Scutlix 391").is_not_null()
	if scutlix != null:
		assert_bool(bool(scutlix.IsAi003Martian)).is_true()
		assert_float(float(scutlix.Ai003MartianBaseMaxSpeedPx)).is_equal_approx(5.0, 0.001)
		var x0: float = scutlix.global_position.x
		var max_speed := 0.0
		for _i in range(8):
			await get_tree().physics_frame
			max_speed = maxf(max_speed,
				Vector3(scutlix.Ai003MartianVelocityPx).length())
		assert_float(scutlix.global_position.x).override_failure_message(
			"Scutlix should chase/accelerate toward the player").is_greater(x0 + 0.05)
		assert_float(max_speed).is_greater(1.0)
	await _clear_martian()

	# 383 Martian Officer: AI_003 speed 1 profile + existing Force Bubble spawn.
	var officer = _spawn_on_floor(events, 383, -2.0, -0.5, floor_center)
	assert_object(officer).override_failure_message(
		"Failed to spawn Martian Officer 383").is_not_null()
	if officer != null:
		assert_bool(bool(officer.IsAi003Martian)).is_true()
		assert_float(float(officer.Ai003MartianBaseMaxSpeedPx)).is_equal_approx(1.0, 0.001)
		for _i in range(10):
			await get_tree().physics_frame
			if bool(officer.HasForceBubble):
				break
		assert_bool(bool(officer.HasForceBubble)).override_failure_message(
			"Martian Officer should maintain its vanilla Force Bubble").is_true()
		assert_bool(bool(officer.DamageImmune)).is_true()
	await _clear_martian()

	await Helper.dispose_world(self, world)
