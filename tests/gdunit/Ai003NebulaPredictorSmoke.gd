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

func test_nebula_predictor_424_ai003_fan_projectile_573_charge_fire_and_knockback() -> void:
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
	# Noon on the surface: 424 is NotDiscouraged (day-immune).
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
		"res://resources/images/Projectile_573.png")).override_failure_message(
		"missing vanilla Projectile_573.png").is_true()

	var predictor = world.SpawnManager.SpawnLunarEnemy(
		"NebulaPredictor", floor_center + Vector3(-2.0, 0.9, 0.0),
		"NebulaPillar")
	assert_object(predictor).override_failure_message(
		"Failed to spawn NebulaPredictor 424").is_not_null()
	if predictor == null:
		await Helper.dispose_world(self, world)
		return
	predictor.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(predictor) + 0.02, floor_center.z)
	predictor.velocity = Vector3.ZERO
	assert_bool(bool(predictor.IsLunarAi003Predictor)).is_true()
	assert_bool(bool(predictor.IsFlying)).is_false()
	assert_bool(bool(predictor.LunarAi003PredictorDoorPushAllowed)).is_false()
	assert_float(float(predictor.LunarAi003PredictorMaxSpeedPx)).is_equal_approx(1.0, 0.001)
	assert_int(int(predictor.Health.MaxHealth)).is_equal(700)
	assert_int(int(predictor.Health.Defense)).is_equal(30)
	assert_int(int(predictor.ContactDamage)).is_equal(80)
	assert_float(float(predictor.Health.KnockbackResistance)).is_equal_approx(0.4, 0.001)
	assert_float(float(predictor.LunarAi003PredictorAi1)).is_equal_approx(0.0, 0.001)
	assert_float(float(predictor.LunarAi003PredictorAi2)).is_equal_approx(0.0, 0.001)
	assert_int(int(predictor.LunarAi003PredictorShotsFired)).is_equal(0)
	assert_int(int(predictor.LunarAi003PredictorProjectilesFired)).is_equal(0)
	var sprite = predictor.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_424")
		assert_int(int(sprite.TotalFrames)).is_equal(12)

	# Real _PhysicsProcess: grounded visible target triggers ai1=180/ai2 code
	# on tick 1 and fires four Projectile 573 orbs at ai1==179 on tick 2.
	predictor.ResetLunarAi003PredictorStateForTest()
	predictor.set_physics_process(true)
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(int(predictor.LunarAi003PredictorShotsFired)).override_failure_message(
		"NebulaPredictor should fire 4x Projectile 573 on ai1==179").is_equal(1)
	assert_int(int(predictor.LunarAi003PredictorProjectilesFired)).is_equal(4)
	assert_float(float(predictor.LunarAi003PredictorAi1)).is_between(176.0, 180.0)
	assert_float(float(predictor.LunarAi003PredictorAi2)).is_between(1.0, 5.0)
	assert_bool(bool(predictor.LunarAi003PredictorDespawnEncouraged)).is_false()
	var origin_px: Vector3 = predictor.LunarAi003PredictorLastShotOriginPx
	assert_float(origin_px.x).is_equal_approx(4.0, 0.05)
	assert_float(origin_px.y).is_equal_approx(-6.0, 0.05)
	assert_float(origin_px.z).is_equal_approx(0.0, 0.05)

	var projectiles := _collect_projectiles("Projectile_573")
	assert_int(projectiles.size()).override_failure_message(
		"expected four Projectile_573 hazards").is_equal(4)
	for orb in projectiles:
		assert_int(int(orb.Damage)).is_equal(60)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(1)
		assert_bool(bool(orb.VanillaProjectile573)).is_true()
		assert_bool(bool(orb.Vanilla573Fired)).is_false()
		assert_bool(orb.Vanilla573Owner == predictor).is_true()
		assert_float(float(orb.Vanilla573Ai0)).is_between(0.0, 12.0)
		assert_float(orb.Velocity.length()).is_less(3.0)
		var hazard_sprite = orb.get_node_or_null("HazardSprite")
		assert_object(hazard_sprite).is_not_null()
		if hazard_sprite != null:
			assert_bool(bool(hazard_sprite.visible)).is_false()
	predictor.set_physics_process(false)

	# OnDamage folds knockback: vanilla knockBackResist .6 -> repo resistance
	# .4 -> kbScale .6 -> +3.0 world/s -> 3.0/(.03125*60)=+1.6 px/tick.
	var hp_before: int = int(predictor.Health.CurrentHealth)
	var vx_before: float = Vector3(predictor.LunarAi003PredictorVelocityPx).x
	predictor.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(predictor.LunarAi003PredictorVelocityPx).x
	assert_int(hp_before - int(predictor.Health.CurrentHealth)).is_equal(85)
	assert_float(vx_after - vx_before).override_failure_message(
		"NebulaPredictor knockback should fold +1.6 px/tick").is_equal_approx(
			1.6, 0.03)

	# Advance the real _PhysicsProcess projectile AI through its 90-tick
	# charge; each Projectile 573 then aims with +-50 jitter/0.8..1.2 axis
	# scales and flies straight at 20 px/tick = 37.5 world/s.
	var all_fired := false
	for _i in range(120):
		await get_tree().physics_frame
		var live := _collect_projectiles("Projectile_573")
		if live.size() == 4:
			all_fired = true
			for orb in live:
				if not bool(orb.Vanilla573Fired):
					all_fired = false
					break
			if all_fired:
				break
	assert_bool(all_fired).override_failure_message(
		"Projectile 573 did not finish its 90-tick charge and fire").is_true()
	var live_orbs := _collect_projectiles("Projectile_573")
	assert_int(live_orbs.size()).is_equal(4)
	for orb in live_orbs:
		assert_bool(bool(orb.Vanilla573Fired)).is_true()
		assert_float(float(orb.Vanilla573Ai0)).is_between(90.0, 110.0)
		assert_float(orb.Velocity.length()).override_failure_message(
			"fired Projectile 573 should fly at 20 px/tick = 37.5 world/s"
			).is_equal_approx(37.5, 0.01)
		assert_bool(orb.Vanilla573Owner == predictor).is_true()
		assert_int(int(orb.Damage)).is_equal(60)
		var hazard_sprite = orb.get_node_or_null("HazardSprite")
		assert_object(hazard_sprite).is_not_null()
		if hazard_sprite != null:
			assert_bool(bool(hazard_sprite.visible)).is_true()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
