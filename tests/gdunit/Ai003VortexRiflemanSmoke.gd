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
	return 0.8

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _collect_projectiles(sprite: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite:
			out.append(node)
	return out

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_vortex_rifleman_425_ai003_volley_projectile_577_hover_and_knockback() -> void:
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
	# Noon on the surface: 425 is NotDiscouraged (day-immune).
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
		"res://resources/images/Projectile_577.png")).override_failure_message(
		"missing vanilla Projectile_577.png").is_true()

	var rifleman = world.SpawnManager.SpawnLunarEnemy(
		"VortexRifleman", floor_center + Vector3(-2.0, 0.9, 0.0),
		"VortexPillar")
	assert_object(rifleman).override_failure_message(
		"Failed to spawn VortexRifleman 425").is_not_null()
	if rifleman == null:
		await Helper.dispose_world(self, world)
		return
	rifleman.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(rifleman) + 0.02, floor_center.z)
	rifleman.velocity = Vector3.ZERO
	assert_bool(bool(rifleman.IsLunarAi003Rifleman)).is_true()
	assert_bool(bool(rifleman.IsFlying)).is_false()
	assert_bool(bool(rifleman.LunarAi003RiflemanDoorPushAllowed)).is_false()
	assert_float(float(rifleman.LunarAi003RiflemanMaxSpeedPx)).is_equal_approx(6.0, 0.001)
	assert_int(int(rifleman.Health.MaxHealth)).is_equal(800)
	assert_int(int(rifleman.Health.Defense)).is_equal(40)
	assert_int(int(rifleman.ContactDamage)).is_equal(100)
	assert_float(float(rifleman.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	assert_float(float(rifleman.LunarAi003RiflemanAi3)).is_equal_approx(0.0, 0.001)
	assert_int(int(rifleman.LunarAi003RiflemanShotsFired)).is_equal(0)
	assert_int(int(rifleman.LunarAi003RiflemanProjectilesFired)).is_equal(0)
	var sprite = rifleman.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_425")
		assert_int(int(sprite.TotalFrames)).is_equal(13)

	# Real _PhysicsProcess: arm the vanilla ai3 timer at 29; at 29->30 the
	# aim gate holds and the same tick fires four Projectile 577 bolts
	# (ai3 becomes 31).
	rifleman.ResetLunarAi003RiflemanStateForTest()
	rifleman.SetLunarAi003RiflemanStateForTest(0, 0, 0, 29, Vector3.ZERO)
	rifleman.set_physics_process(true)
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(rifleman.LunarAi003RiflemanShotsFired)).override_failure_message(
		"VortexRifleman should fire at ai3==30").is_equal(1)
	assert_int(int(rifleman.LunarAi003RiflemanProjectilesFired)).is_equal(4)
	assert_float(float(rifleman.LunarAi003RiflemanAi3)).is_between(31.0, 35.0)
	assert_float(float(rifleman.LunarAi003RiflemanAi2)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(rifleman.LunarAi003RiflemanDespawnEncouraged)).is_false()
	var origin_px: Vector3 = rifleman.LunarAi003RiflemanLastShotOriginPx
	assert_float(origin_px.x).is_equal_approx(30.0, 0.01)
	assert_float(origin_px.y).is_equal_approx(-2.0, 0.01)
	assert_float(origin_px.z).is_equal_approx(0.0, 0.01)
	var projectiles := _collect_projectiles("Projectile_577")
	assert_int(projectiles.size()).override_failure_message(
		"expected four Projectile_577 hazards").is_equal(4)
	var fastest := 0.0
	var slowest := 100000.0
	for orb in projectiles:
		assert_int(int(orb.Damage)).is_equal(75)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(600.0 / 180.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(1)
		assert_float(float(orb.ArcGravity)).is_equal_approx(0.0, 0.0001)
		assert_str(str(orb.SpawnSoundName)).is_equal("Item_36")
		assert_str(str(orb.KillCueName)).is_equal("Item_10")
		var speed: float = orb.Velocity.length()
		fastest = maxf(fastest, speed)
		slowest = minf(slowest, speed)
	# Stationary chase base velocity is 10 px/update * 3 updates/tick *
	# .03125 world/px * 60 Hz = 56.25 world/s; jitter +-0.8 px/update spreads
	# the other three around it.
	assert_float(slowest).is_between(45.0, 56.3)
	assert_float(fastest).is_between(56.2, 70.0)
	if projectiles.size() > 0:
		var first = projectiles[0]
		assert_float(first.global_position.y).is_greater(floor_center.y)
	rifleman.set_physics_process(false)

	# OnDamage folds knockback: vanilla knockBackResist .4 -> repo resistance
	# .6 -> kbScale .4 -> +2.0 world/s -> 2.0/(.03125*60)=+1.0667 px/tick.
	var hp_before: int = int(rifleman.Health.CurrentHealth)
	var vx_before: float = Vector3(rifleman.LunarAi003RiflemanVelocityPx).x
	rifleman.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(rifleman.LunarAi003RiflemanVelocityPx).x
	assert_int(hp_before - int(rifleman.Health.CurrentHealth)).is_equal(80)
	assert_float(vx_after - vx_before).override_failure_message(
		"VortexRifleman knockback should fold +1.0667 px/tick").is_equal_approx(
			1.0666667, 0.03)

	# Clear fired volley, elevate target >128px, and let real
	# _PhysicsProcess trigger the jump and hover steering.
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p):
			p.queue_free()
	await get_tree().process_frame
	player.global_position = floor_center + Vector3(3.0, 5.5, 0.0)
	rifleman.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(rifleman) + 0.02, floor_center.z)
	rifleman.velocity = Vector3.ZERO
	rifleman.ResetLunarAi003RiflemanStateForTest()
	rifleman.SetLunarAi003RiflemanStateForTest(0, 0, 0, -100, Vector3.ZERO)
	var start_y: float = rifleman.global_position.y
	rifleman.set_physics_process(true)
	for _i in range(6):
		await get_tree().physics_frame
	var hover_v: Vector3 = rifleman.LunarAi003RiflemanVelocityPx
	assert_float(hover_v.y).override_failure_message(
		"Elevated target should trigger jump and hover ascent").is_greater(3.0)
	assert_float(float(rifleman.LunarAi003RiflemanAi2)).is_equal_approx(1.0, 0.001)
	assert_float(rifleman.global_position.y).is_greater(start_y + 0.3)
	assert_bool(bool(rifleman.LunarAi003RiflemanGrounded)).is_false()
	assert_bool(bool(rifleman.LunarAi003RiflemanHovering)).is_true()
	assert_int(int(rifleman.LunarAi003RiflemanShotsFired)).is_equal(0)
	rifleman.set_physics_process(false)
	await _clear_enemies()
	await Helper.dispose_world(self, world)
