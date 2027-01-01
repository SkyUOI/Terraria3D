extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_hazards() -> void:
	for group in ["pirate_projectile", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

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
	return 0.625

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _place(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func _find_projectile(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			return node
	return null

func test_pirate_deadeye_215_captain_216_ai003_ranged() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	await _clear_hazards()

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
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 8), Vector3i(cx + 12, fy, cz + 8), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 8), Vector3i(cx + 12, fy + 7, cz + 8), 0)
	# Let the threaded voxel mesher upload the arena floor collision before the AI
	# ground probe and line-of-sight raycasts run.
	for _f in range(60):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y

	var events = world.WorldEvents
	events.StartPirateInvasion()
	assert_str(str(events.ActiveInvasion)).is_equal("PirateInvasion")
	player.global_position = Vector3(base_x + 3.0, floor_y + 1.2, base_z)

	# Deadeye 214: stats/sprite/profile then AI start-attack -> fire Projectile_180.
	var deadeye = events.SpawnPirateEnemyForTest(214,
		Vector3(base_x - 1.0, floor_y + 1.0, base_z))
	assert_object(deadeye).override_failure_message("Failed to spawn Deadeye 214").is_not_null()
	if deadeye == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame
	deadeye.set_physics_process(false)
	assert_str(str(deadeye.TypeId)).is_equal("PirateEnemy_214")
	assert_int(int(deadeye.Health.MaxHealth)).is_equal(225)
	assert_int(int(deadeye.Health.Defense)).is_equal(14)
	assert_int(int(deadeye.ContactDamage)).is_equal(30)
	assert_int(int(deadeye.ShotDamage)).is_equal(25)
	assert_bool(bool(deadeye.IsAi003Fighter)).is_true()
	assert_bool(bool(deadeye.Ai003HasPirateRanged)).is_true()
	assert_int(int(deadeye.Ai003PirateRangedTypeId)).is_equal(214)
	assert_float(float(deadeye.Ai003BaseMaxSpeedPx)).is_equal_approx(2.0, 0.001)
	assert_bool(bool(deadeye.Ai003DoorPushAllowed)).is_false()
	assert_bool(bool(deadeye.Ai003PirateInvasionDayExempt)).is_true()
	var d_sprite = deadeye.get_node_or_null("Hd2dSprite")
	assert_object(d_sprite).is_not_null()
	if d_sprite != null:
		assert_str(str(d_sprite.SpriteName)).is_equal("NPC_214")
		assert_int(int(d_sprite.TotalFrames)).is_equal(20)
	_place(deadeye, base_x - 1.0, base_z, floor_y, Vector3.RIGHT)
	deadeye.AdvanceAi003FighterForTest(30)
	var p180 = _find_projectile("Projectile_180")
	assert_object(p180).override_failure_message(
		"Deadeye 214 should fire Projectile_180 via AI_003").is_not_null()
	if p180 != null:
		assert_int(int(p180.Damage)).is_equal(25)
	assert_int(int(deadeye.AttackCount)).is_greater_equal(1)

	# Crossbower 215: forced fire state -> Projectile_82 damage 35.
	await _clear_hazards()
	var crossbower = events.SpawnPirateEnemyForTest(215,
		Vector3(base_x - 1.0, floor_y + 1.0, base_z + 1.5))
	assert_object(crossbower).override_failure_message("Failed to spawn Crossbower 215").is_not_null()
	if crossbower != null:
		await get_tree().process_frame
		crossbower.set_physics_process(false)
		assert_int(int(crossbower.Health.MaxHealth)).is_equal(350)
		assert_int(int(crossbower.Health.Defense)).is_equal(20)
		assert_int(int(crossbower.ContactDamage)).is_equal(35)
		assert_bool(bool(crossbower.IsAi003Fighter)).is_true()
		assert_bool(bool(crossbower.Ai003HasPirateRanged)).is_true()
		assert_int(int(crossbower.Ai003PirateRangedTypeId)).is_equal(215)
		assert_float(float(crossbower.Ai003BaseMaxSpeedPx)).is_equal_approx(1.5, 0.001)
		var c_sprite = crossbower.get_node_or_null("Hd2dSprite")
		assert_object(c_sprite).is_not_null()
		if c_sprite != null:
			assert_str(str(c_sprite.SpriteName)).is_equal("NPC_215")
			assert_int(int(c_sprite.TotalFrames)).is_equal(20)
		_place(crossbower, base_x - 1.0, base_z + 1.5, floor_y, Vector3.RIGHT)
		crossbower.SetAi003FighterStateForTest(0.0, 46.0, 1.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		crossbower.AdvanceAi003FighterForTest(1)
		var p82 = _find_projectile("Projectile_82")
		assert_object(p82).override_failure_message(
			"Crossbower 215 should fire Projectile_82 at ai1=45").is_not_null()
		if p82 != null:
			assert_int(int(p82.Damage)).is_equal(35)

	# Captain 216: stats/sprite + heavy burst when localAI2>=20 -> Projectile_240 100.
	await _clear_hazards()
	var captain = events.SpawnPirateEnemyForTest(216,
		Vector3(base_x - 1.0, floor_y + 1.0, base_z - 1.5))
	assert_object(captain).override_failure_message("Failed to spawn Captain 216").is_not_null()
	if captain != null:
		await get_tree().process_frame
		captain.set_physics_process(false)
		assert_int(int(captain.Health.MaxHealth)).is_equal(3000)
		assert_int(int(captain.Health.Defense)).is_equal(30)
		assert_int(int(captain.ContactDamage)).is_equal(70)
		assert_int(int(captain.ShotDamage)).is_equal(30)
		assert_int(int(captain.HeavyShotDamage)).is_equal(100)
		assert_bool(bool(captain.IsAi003Fighter)).is_true()
		assert_bool(bool(captain.Ai003HasPirateRanged)).is_true()
		assert_int(int(captain.Ai003PirateRangedTypeId)).is_equal(216)
		assert_float(float(captain.Ai003BaseMaxSpeedPx)).is_equal_approx(1.0, 0.001)
		var cap_sprite = captain.get_node_or_null("Hd2dSprite")
		assert_object(cap_sprite).is_not_null()
		if cap_sprite != null:
			assert_str(str(cap_sprite.SpriteName)).is_equal("NPC_216")
			assert_int(int(cap_sprite.TotalFrames)).is_equal(20)
		_place(captain, base_x - 1.0, base_z - 1.5, floor_y, Vector3.RIGHT)
		captain.SetAi003LocalAiForTest(20.0, 0.0)
		captain.SetAi003FighterStateForTest(0.0, 91.0, 1.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
		captain.AdvanceAi003FighterForTest(1)
		var p240 = _find_projectile("Projectile_240")
		assert_object(p240).override_failure_message(
			"Captain 216 heavy fire at ai1=90 should spawn Projectile_240").is_not_null()
		if p240 != null:
			assert_int(int(p240.Damage)).is_equal(100)

	# Movement when player far beyond 700 px: 214 accelerates toward target.
	await _clear_hazards()
	player.global_position = Vector3(base_x + 35.0, floor_y + 1.2, base_z)
	_place(deadeye, base_x - 1.0, base_z, floor_y, Vector3.RIGHT)
	var start_x: float = deadeye.global_position.x
	deadeye.AdvanceAi003FighterForTest(20)
	assert_float(deadeye.global_position.x).is_greater(start_x + 0.05)

	await _clear_hazards()
	await Helper.dispose_world(self, world)
