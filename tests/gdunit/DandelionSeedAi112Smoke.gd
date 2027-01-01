extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _projectiles_836() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_836":
			result.append(node)
	return result

func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai112_dandelion_seed_wind_steering_frame_dust_and_lifetime() -> void:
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(1.0, 0.8)
	await get_tree().process_frame
	await get_tree().process_frame
	await _clear_projectiles()

	# Volley integration: AI_119 fires 1-3 Projectile_836 with vanilla 3600-tick
	# (60 s) lifetime and switches them to AI_112 wind mode instead of homing.
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	world.SpawnManager.SpawnMinion("Dandelion", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var dandelion: Node = _find_enemy("Dandelion")
	assert_object(dandelion).override_failure_message("Failed to spawn Dandelion").is_not_null()
	if dandelion == null:
		await Helper.dispose_world(self, world)
		return
	dandelion.set_physics_process(false)
	player.global_position = arena + Vector3(6.0, -0.8, 0.0)
	dandelion.ResetAi119StateForTest()
	dandelion.AdvanceAi119ForTest(41)
	var blades := _projectiles_836()
	assert_int(blades.size()).is_equal(int(dandelion.Ai119ProjectilesSpawned))
	assert_bool(blades.size() >= 1).is_true()
	if blades.size() > 0:
		var blade = blades[0]
		assert_bool(bool(blade.VanillaProjectile836)).override_failure_message(
			"Projectile 836 should run AI_112 mode").is_true()
		assert_float(float(blade.LifeSeconds)).override_failure_message(
			"Projectile 836 default timeLeft is 3600 ticks = 60 seconds").is_equal(60.0)
		assert_int(int(blade.Damage)).is_equal(7)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(blade.Vanilla836FirstTickDust)).override_failure_message(
			"AI_112 localAI[0] first tick should flag the 3-dust spawn").is_true()
		assert_int(int(blade.Vanilla836SpriteDirection)).is_equal(1)
		assert_int(int(blade.Vanilla836Direction)).is_equal(1)
	# Clear the dandelion before the isolated direct AI_112 steering test.
	dandelion.queue_free()
	await _clear_projectiles()

	# Direct projectile high above and left of the player with right wind:
	# same-direction wind adds +X acceleration and target-below adds +Y screen accel.
	var px := 0.03125
	var origin: Vector3 = player.global_position + Vector3(-4.0, 5.0, -2.0)
	var proj = world.SpawnManager.SpawnHostileProjectile(
		origin, Vector3.ZERO, Color(0.85, 0.95, 1.0), 7, 0.22, 60.0, player,
		"Projectile_836", 4, px, 10.0, false, "Dandelion", null)
	assert_object(proj).is_not_null()
	if proj != null:
		proj.VanillaProjectile836 = true
		var snap_deadline: int = Engine.get_physics_frames() + 8
		while Engine.get_physics_frames() < snap_deadline and float(proj.Vanilla836VelocityXPx) <= 0.0:
			await get_tree().physics_frame
		assert_float(float(proj.Vanilla836VelocityXPx)).override_failure_message(
			"AI_112 wind should accelerate +X for rightward wind").is_greater(0.0)
		assert_float(float(proj.Vanilla836VelocityYScreenPx)).override_failure_message(
			"Target below seed center should accelerate screen +Y").is_greater(0.0)
		assert_int(int(proj.Vanilla836SpriteDirection)).is_equal(1)
		assert_int(int(proj.Vanilla836Direction)).is_equal(1)
		assert_float(float(proj.Vanilla836Rotation)).is_equal_approx(
			float(proj.Vanilla836VelocityXPx) * 0.125, 0.001)
		assert_float(float(proj.LifeSeconds)).is_equal(60.0)

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
