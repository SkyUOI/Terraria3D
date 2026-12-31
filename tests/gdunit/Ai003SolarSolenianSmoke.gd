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
	return 0.75

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust"]:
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

func test_solar_solenian_419_ai003_chase_dash_trigger_reflect_multiplier_and_landing() -> void:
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
	# Noon on the surface: 419 is NotDiscouraged (day-immune).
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
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 12),
		Vector3i(cx + 12, fy, cz + 12), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 12),
		Vector3i(cx + 12, fy + 16, cz + 12), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(5.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var soldier = world.SpawnManager.SpawnLunarEnemy(
		"SolarSolenian", floor_center + Vector3(-5.0, 0.9, 0.0), "SolarPillar")
	assert_object(soldier).override_failure_message(
		"Failed to spawn SolarSolenian 419").is_not_null()
	if soldier == null:
		await Helper.dispose_world(self, world)
		return
	soldier.global_position = Vector3(floor_center.x - 5.0,
		floor_center.y + _half_height(soldier) + 0.02, floor_center.z)
	soldier.velocity = Vector3.ZERO
	assert_bool(bool(soldier.IsLunarAi003Solenian)).is_true()
	assert_bool(bool(soldier.IsFlying)).is_false()
	assert_bool(bool(soldier.LunarAi003SolenianDoorPushAllowed)).is_false()
	assert_float(float(soldier.LunarAi003SolenianMaxSpeedPx)).is_equal_approx(6.0, 0.001)
	assert_int(int(soldier.Health.MaxHealth)).is_equal(800)
	assert_int(int(soldier.Health.Defense)).is_equal(30)
	assert_int(int(soldier.ContactDamage)).is_equal(90)
	assert_float(float(soldier.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()
	assert_float(float(soldier.LunarAi003SolenianTakenDamageMultiplier)).is_equal_approx(1.0, 0.001)
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(1.0, 0.001)
	var sprite = soldier.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_419")
		assert_int(int(sprite.TotalFrames)).is_equal(17)

	# Keep ai2 cooldown high so real _PhysicsProcess exercises the normal
	# speed-6 day-immune chase without immediately triggering the dash.
	soldier.ResetLunarAi003SolenianStateForTest()
	soldier.SetLunarAi003SolenianStateForTest(
		0, 0, 200, 0, Vector3.ZERO)
	var x0: float = soldier.global_position.x
	for _i in range(46):
		await get_tree().physics_frame
	var vpx: Vector3 = soldier.LunarAi003SolenianVelocityPx
	assert_bool(bool(soldier.LunarAi003SolenianGrounded)).is_true()
	assert_float(vpx.x).override_failure_message(
		"Selenian should accelerate to +6 px/tick in daylight").is_equal_approx(6.0, 0.1)
	assert_float(vpx.y).is_equal_approx(0.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianDespawnEncouraged)).is_false()
	assert_int(int(soldier.LunarAi003SolenianDashTriggers)).is_equal(0)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()
	assert_float(soldier.global_position.x).override_failure_message(
		"Selenian should chase the player during daytime").is_greater(x0 + 2.0)

	soldier.set_physics_process(false)

	# Deterministic trigger -> 5 windup ticks -> 16 px/tick launch.
	soldier.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(soldier) + 0.02, floor_center.z)
	soldier.velocity = Vector3.ZERO
	soldier.ResetLunarAi003SolenianStateForTest()
	soldier.SetLunarAi003SolenianStateForTest(0, 0, 0, 0, Vector3.ZERO)
	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_int(int(soldier.LunarAi003SolenianDashTriggers)).override_failure_message(
		"Facing target + LOS at ai2==0 should trigger dash windup").is_equal(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(-1.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(1.0, 0.001)
	var windup_vx: float = Vector3(soldier.LunarAi003SolenianVelocityPx).x
	assert_float(windup_vx).is_greater(0.0)

	soldier.AdvanceLunarAi003SolenianForTest(5)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(-6.0, 0.001)
	assert_float(absf(Vector3(soldier.LunarAi003SolenianVelocityPx).x - windup_vx * pow(0.9, 5))).is_less(0.001)
	assert_int(int(soldier.LunarAi003SolenianDashLaunches)).is_equal(0)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()

	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(-7.0, 0.001)
	assert_int(int(soldier.LunarAi003SolenianDashLaunches)).override_failure_message(
		"Launch should fire at ai2==-6 toward player top -30px").is_equal(1)
	var launch_vpx: Vector3 = soldier.LunarAi003SolenianVelocityPx
	assert_float(launch_vpx.x).is_greater(10.0)
	assert_float(launch_vpx.y).is_greater(2.0)
	assert_float(launch_vpx.length()).is_equal_approx(16.0, 0.15)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(1.0, 0.001)

	# First dash tick: reflect=true and takenDamageMultiplier=3.
	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(-8.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_true()
	assert_float(float(soldier.LunarAi003SolenianTakenDamageMultiplier)).is_equal_approx(3.0, 0.001)
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(3.0, 0.001)

	# 100 raw damage against defense 30 -> 85 post-defense, x3 = 255.
	# OnDamage also folds knockback: vanilla knockBackResist=.4 -> repo
	# resistance .6 -> kbScale .4 -> +2.0 world/s -> +1.0667 px/tick.
	var hp_before: int = int(soldier.Health.CurrentHealth)
	var vx_before: float = Vector3(soldier.LunarAi003SolenianVelocityPx).x
	soldier.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var hp_after: int = int(soldier.Health.CurrentHealth)
	var vx_after: float = Vector3(soldier.LunarAi003SolenianVelocityPx).x
	assert_int(hp_before - hp_after).override_failure_message(
		"takenDamageMultiplier=3 should triple post-defense incoming damage").is_equal(255)
	assert_float(vx_after - vx_before).override_failure_message(
		"Selenian knockback should fold +1.0667 px/tick").is_equal_approx(1.0667, 0.02)
	assert_bool(bool(soldier.IsLunarAi003Solenian)).is_true()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(3.0, 0.001)

	# justHit during dash cancels to cooldown 60 (still reflect/3x that tick).
	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_int(int(soldier.LunarAi003SolenianDashJustHitStops)).override_failure_message(
		"justHit during dash should reset ai2 to 60").is_equal(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(60.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_true()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(3.0, 0.001)

	# Next tick is the normal cooldown tick: flags clear and ai2 becomes 59.
	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(59.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_false()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(1.0, 0.001)

	# Landing (vertical velocity 0 during dash) resets ai2 to 60 while still
	# exposing reflect/multiplier for that tick.
	soldier.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(soldier) + 0.02, floor_center.z)
	soldier.ResetLunarAi003SolenianStateForTest()
	soldier.SetLunarAi003SolenianStateForTest(0, 0, -8, 0,
		Vector3(8.0, 0.0, 0.0))
	soldier.AdvanceLunarAi003SolenianForTest(1)
	assert_int(int(soldier.LunarAi003SolenianDashLandingStops)).override_failure_message(
		"velocity.Y==0 during dash should set cooldown 60").is_equal(1)
	assert_float(float(soldier.LunarAi003SolenianAi2)).is_equal_approx(60.0, 0.001)
	assert_bool(bool(soldier.LunarAi003SolenianReflectsProjectiles)).is_true()
	assert_float(float(soldier.DamageTakenMultiplier)).is_equal_approx(3.0, 0.001)

	await _clear_enemies()
	await Helper.dispose_world(self, world)
