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

func test_angry_dandelion_ai119_downwind_volley_and_nonwindy_despawn() -> void:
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(1.0, 0.8)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.WorldEvents.IsWindyDay)).override_failure_message(
		"Test setup should be a happy windy day").is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_836.png")).override_failure_message(
		"missing vanilla Projectile_836.png").is_true()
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
	assert_bool(bool(dandelion.IsAi119Dandelion)).is_true()
	assert_bool(bool(dandelion.IsFlying)).is_false()
	assert_int(int(dandelion.Health.MaxHealth)).is_equal(50)
	assert_int(int(dandelion.Health.Defense)).is_equal(0)
	assert_int(int(dandelion.ContactDamage)).is_equal(15)
	var sprite = dandelion.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_628")
		assert_int(int(sprite.TotalFrames)).is_equal(17)

	# Player 6 m downwind (192 px < 600, dy 0): trigger at tick 1, shot at tick 41.
	player.global_position = arena + Vector3(6.0, -0.8, 0.0)
	dandelion.ResetAi119StateForTest()
	dandelion.AdvanceAi119ForTest(1)
	assert_float(float(dandelion.Ai119Ai0)).override_failure_message(
		"Downwind player within 600px should set ai[0]=1").is_equal(1.0)
	assert_int(int(dandelion.Ai119ShotsFired)).is_equal(0)
	dandelion.AdvanceAi119ForTest(39)
	assert_float(float(dandelion.Ai119LocalAi1)).is_equal_approx(39.0, 0.001)
	assert_int(int(dandelion.Ai119ShotsFired)).is_equal(0)
	dandelion.AdvanceAi119ForTest(1)
	assert_int(int(dandelion.Ai119ShotsFired)).override_failure_message(
		"localAI[1]==40 must fire one wind-blade volley").is_equal(1)
	var spawned_count := int(dandelion.Ai119ProjectilesSpawned)
	assert_bool(spawned_count >= 1 and spawned_count <= 3).override_failure_message(
		"Volley count should be 1-3, got %d" % spawned_count).is_true()
	var blades: Array = _projectiles_836()
	assert_int(blades.size()).is_equal(spawned_count)
	if blades.size() > 0:
		var blade: Node = blades[0]
		assert_int(int(blade.Damage)).is_equal(7)
		assert_int(int(blade.SpriteFrames)).is_equal(4)
		assert_float(blade.Velocity.x).override_failure_message(
			"Right-downwind blade should move +X").is_greater(0.0)
		var blade_sprite = blade.get_node_or_null("HazardSprite")
		assert_object(blade_sprite).is_not_null()

	# Wind reverses: player right becomes upwind, no new volley after 60 ticks.
	await _clear_projectiles()
	world.WorldEvents.SetWindForTest(-1.0, -0.8)
	dandelion.ResetAi119StateForTest()
	dandelion.AdvanceAi119ForTest(60)
	assert_float(float(dandelion.Ai119Ai0)).is_equal(0.0)
	assert_int(int(dandelion.Ai119ShotsFired)).is_equal(0)
	assert_int(_projectiles_836().size()).is_equal(0)

	# Losing happy windy day counts down 10 ticks and removes the Dandelion.
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	dandelion.ResetAi119StateForTest()
	dandelion.set_physics_process(true)
	for _i in range(15):
		await get_tree().physics_frame
	assert_bool(not is_instance_valid(dandelion) or dandelion.is_queued_for_deletion()).override_failure_message(
		"Dandelion should despawn after 10 ticks without a happy windy day").is_true()

	await _clear_projectiles()
	await Helper.dispose_world(self, world)
