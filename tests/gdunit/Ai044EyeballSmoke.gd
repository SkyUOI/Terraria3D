extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_ai044_eyeball_flying_fish_spawn_fade_and_flight() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("EyeballFlyingFish",
		player.global_position + Vector3(0.0, 40.0, 0.0))
	for _i in range(2):
		await get_tree().physics_frame
	var fish: Node = _find_enemy("EyeballFlyingFish")
	assert_object(fish).override_failure_message("Failed to spawn EyeballFlyingFish").is_not_null()
	if fish == null:
		await Helper.dispose_world(self, world)
		return
	fish.set_physics_process(false)
	assert_bool(bool(fish.IsFlyingProwler)).is_true()
	assert_int(int(fish.FlyingProwlerKind)).is_equal(4)
	assert_bool(bool(fish.IsFlying)).is_true()
	assert_int(int(fish.Health.MaxHealth)).is_equal(300)
	assert_int(int(fish.Health.Defense)).is_equal(18)
	assert_int(int(fish.ContactDamage)).is_equal(35)

	# Keep the fish high above terrain so move/collide does not bounce it.
	fish.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
	player.global_position = fish.global_position + Vector3(8.0, -0.8, 0.0)
	player.velocity = Vector3.ZERO
	fish.ResetFlyingProwlerStateForTest()
	assert_float(float(fish.FlyingProwlerAlpha)).is_equal_approx(255.0, 0.001)
	fish.AdvanceFlyingProwlerForTest(1)
	assert_float(float(fish.FlyingProwlerAlpha)).override_failure_message(
		"Eyeball spawn fade should drop alpha 255 -> 240 on first tick").is_equal_approx(240.0, 0.001)
	assert_int(int(fish.FlyingProwlerLaunchBursts)).is_greater_equal(1)
	var velocity: Vector3 = fish.FlyingProwlerVelocityPx
	assert_float(absf(velocity.x)).is_less_equal(6.51)
	assert_float(absf(velocity.y)).is_less_equal(3.51)
	assert_float(absf(velocity.z)).is_less_equal(6.51)

	# Alpha reaches 0 after 17 total ticks (255 / 15 = 17 steps).
	fish.AdvanceFlyingProwlerForTest(16)
	assert_float(float(fish.FlyingProwlerAlpha)).override_failure_message(
		"Eyeball spawn fade should finish at alpha 0 after 17 ticks").is_equal_approx(0.0, 0.001)
	assert_int(int(fish.FlyingProwlerLaunchBursts)).is_equal(1)

	# Alpha does not replay launch after fade-out.
	var vel_before: Vector3 = fish.FlyingProwlerVelocityPx
	fish.AdvanceFlyingProwlerForTest(1)
	assert_float(float(fish.FlyingProwlerAlpha)).is_equal_approx(0.0, 0.001)
	assert_int(int(fish.FlyingProwlerLaunchBursts)).is_equal(1)
	assert_bool(fish.FlyingProwlerVelocityPx.distance_to(vel_before) < 10.0).is_true()

	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
