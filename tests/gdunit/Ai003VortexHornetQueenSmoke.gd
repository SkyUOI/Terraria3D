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
	return 1.25

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _orbit_projectiles(sprite: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite:
			out.append(node)
	return out

func _settle_voxels() -> void:
	# Voxel collision is remeshed on a worker thread; wait long enough that a loaded
	# host still uploads the arena floor before AI_003 ground probes run.
	for _f in range(60):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_vortex_hornet_queen_426_ai003_attack_projectile_581_and_hover() -> void:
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
	assert_bool(ResourceLoader.exists(
		"res://resources/images/Projectile_581.png")).override_failure_message(
		"missing vanilla Projectile_581.png").is_true()

	var queen = world.SpawnManager.SpawnLunarEnemy(
		"VortexHornetQueen", floor_center + Vector3(-2.0, 0.9, 0.0),
		"VortexPillar")
	assert_object(queen).override_failure_message(
		"Failed to spawn VortexHornetQueen 426").is_not_null()
	if queen == null:
		await Helper.dispose_world(self, world)
		return
	queen.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(queen) + 0.02, floor_center.z)
	queen.velocity = Vector3.ZERO
	assert_bool(bool(queen.IsLunarAi003HornetQueen)).is_true()
	assert_bool(bool(queen.IsFlying)).is_false()
	assert_bool(bool(queen.LunarAi003HornetQueenDoorPushAllowed)).is_false()
	assert_float(float(queen.LunarAi003HornetQueenMaxSpeedPx)).is_equal_approx(4.0, 0.001)
	assert_int(int(queen.Health.MaxHealth)).is_equal(1000)
	assert_int(int(queen.Health.Defense)).is_equal(44)
	assert_int(int(queen.ContactDamage)).is_equal(100)
	assert_float(float(queen.Health.KnockbackResistance)).is_equal_approx(0.7, 0.001)
	assert_int(int(queen.LunarAi003HornetQueenShotsFired)).is_equal(0)
	var sprite = queen.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_426")
		assert_int(int(sprite.TotalFrames)).is_equal(15)

	# Real _PhysicsProcess: visible target within 700px starts the 60-tick
	# attack cycle (ai1=60, ai2=3) and fires Projectile 581 at ai1==59.
	for _i in range(5):
		await get_tree().physics_frame
	assert_int(int(queen.LunarAi003HornetQueenShotsFired)).override_failure_message(
		"VortexHornetQueen should fire Projectile 581 at ai1==59").is_greater_equal(1)
	assert_float(float(queen.LunarAi003HornetQueenAi1)).is_between(54.0, 60.0)
	assert_float(float(queen.LunarAi003HornetQueenAi2)).is_equal_approx(3.0, 0.001)
	assert_bool(bool(queen.LunarAi003HornetQueenGrounded)).is_true()
	var shot_v: Vector3 = queen.LunarAi003HornetQueenLastShotVelocityPx
	assert_float(shot_v.length()).is_greater(6.0)
	assert_bool(is_instance_valid(queen)).is_true()
	var projectiles := _orbit_projectiles("Projectile_581")
	assert_array(projectiles).override_failure_message(
		"Projectile_581 hazard not spawned").is_not_empty()
	if projectiles.size() > 0:
		var orb = projectiles[0]
		assert_int(int(orb.Damage)).is_equal(60)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(60.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(1)
		assert_float(float(orb.ArcGravity)).is_equal_approx(0.0, 0.0001)
		assert_str(str(orb.SpawnSoundName)).is_equal("Item_17")
		assert_float(orb.Velocity.length()).is_greater(10.0)

	# OnDamage folds knockback: vanilla knockBackResist=.3 -> repo resistance
	# .7 -> kbScale .3 -> +1.5 world/s -> 1.5/(.03125*60)=+0.8 px/tick.
	var hp_before: int = int(queen.Health.CurrentHealth)
	var vx_before: float = Vector3(queen.LunarAi003HornetQueenVelocityPx).x
	queen.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(queen.LunarAi003HornetQueenVelocityPx).x
	assert_int(hp_before - int(queen.Health.CurrentHealth)).is_equal(78)
	assert_float(vx_after - vx_before).override_failure_message(
		"VortexHornetQueen knockback should fold +0.8 px/tick").is_equal_approx(0.8, 0.02)
	queen.set_physics_process(false)

	# Clear fired projectile, elevate target >131px, and let real
	# _PhysicsProcess trigger the jump and hover steering.
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p):
			p.queue_free()
	await get_tree().process_frame
	player.global_position = floor_center + Vector3(3.0, 5.5, 0.0)
	queen.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(queen) + 0.02, floor_center.z)
	queen.velocity = Vector3.ZERO
	queen.ResetLunarAi003HornetQueenStateForTest()
	queen.SetLunarAi003HornetQueenStateForTest(0, 0, 0, 0, Vector3.ZERO)
	var start_y: float = queen.global_position.y
	queen.set_physics_process(true)
	for _i in range(5):
		await get_tree().physics_frame
	var hover_v: Vector3 = queen.LunarAi003HornetQueenVelocityPx
	assert_float(hover_v.y).override_failure_message(
		"Elevated target should trigger jump and hover ascent").is_greater(4.0)
	assert_float(float(queen.LunarAi003HornetQueenAi1)).is_between(54.0, 60.0)
	assert_float(float(queen.LunarAi003HornetQueenAi2)).is_greater(0.0)
	assert_float(queen.global_position.y).is_greater(start_y + 0.5)
	assert_int(int(queen.LunarAi003HornetQueenShotsFired)).is_greater_equal(1)
	queen.set_physics_process(false)
	await _clear_enemies()
	await Helper.dispose_world(self, world)
