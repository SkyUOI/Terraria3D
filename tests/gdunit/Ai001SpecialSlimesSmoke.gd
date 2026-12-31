extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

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
	return 0.4

func test_ai001_hoppin_jack_and_bound_town_slime_old_variants() -> void:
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
	var floor_y: float = ground_pos.y - 0.725

	world.SpawnManager.SpawnMinion("HoppinJack", ground_pos + Vector3(-2.0, 1.0, 0.0))
	world.SpawnManager.SpawnMinion("BoundTownSlimeOld", ground_pos + Vector3(-4.0, 1.0, 0.0))
	for _i in range(2):
		await get_tree().physics_frame
	var hoppin: Node = _find_enemy("HoppinJack")
	var bound: Node = _find_enemy("BoundTownSlimeOld")
	assert_object(hoppin).is_not_null()
	assert_object(bound).is_not_null()
	if hoppin == null or bound == null:
		await Helper.dispose_world(self, world)
		return
	hoppin.set_physics_process(false)
	bound.set_physics_process(false)

	assert_bool(bool(hoppin.IsAi001Slime)).is_true()
	assert_int(int(hoppin.Ai001Kind)).is_equal(18)
	assert_int(int(hoppin.Health.MaxHealth)).is_equal(175)
	assert_int(int(hoppin.Health.Defense)).is_equal(20)
	assert_int(int(hoppin.ContactDamage)).is_equal(80)
	var hs = hoppin.get_node_or_null("Hd2dSprite")
	assert_object(hs).is_not_null()
	if hs != null:
		assert_str(str(hs.SpriteName)).is_equal("NPC_304")
		assert_int(int(hs.TotalFrames)).is_equal(2)

	assert_bool(bool(bound.IsAi001Slime)).is_true()
	assert_int(int(bound.Ai001Kind)).is_equal(19)
	assert_int(int(bound.Health.MaxHealth)).is_equal(250)
	assert_int(int(bound.Health.Defense)).is_equal(10)
	var bs = bound.get_node_or_null("Hd2dSprite")
	assert_object(bs).is_not_null()
	if bs != null:
		assert_str(str(bs.SpriteName)).is_equal("NPC_685")
		assert_int(int(bs.TotalFrames)).is_equal(1)

	# Keep the player clear so manual ticks do not collide with the player body.
	player.global_position = Vector3(ground_pos.x + 22.0, ground_pos.y + 5.0, ground_pos.z)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Hoppin Jack grounded charge at half health: 1 + chase 1 + (1-0.5)*10 = 7.
	var hoppin_half := _collider_half_height(hoppin)
	hoppin.global_position = Vector3(ground_pos.x, floor_y + hoppin_half, ground_pos.z)
	hoppin.AdvanceAi001ForTest(2)
	hoppin.Health.CurrentHealth = int(hoppin.Health.MaxHealth / 2)
	hoppin.ResetAi001StateForTest(Vector3.RIGHT, -20.0, 1.0)
	hoppin.AdvanceAi001ForTest(1)
	var expected_bonus: float = (1.0 - float(int(hoppin.Health.MaxHealth / 2)) / float(hoppin.Health.MaxHealth)) * 10.0
	assert_float(float(hoppin.Ai001Ai0)).override_failure_message(
		"Hoppin Jack charge should include health-ratio bonus").is_equal_approx(-20.0 + 2.0 + expected_bonus, 0.01)
	assert_int(int(hoppin.Ai001Jumps)).is_equal(0)

	# Bound Town Slime Old band-1 hop: vy 6*0.5=3 then gravity 0.3 -> 2.7; horizontal +2*0.2=0.4.
	var bound_half := _collider_half_height(bound)
	bound.global_position = Vector3(ground_pos.x, floor_y + bound_half, ground_pos.z)
	bound.AdvanceAi001ForTest(2)
	bound.ResetAi001StateForTest(Vector3.RIGHT, -1.0, 1.0)
	bound.AdvanceAi001ForTest(1)
	assert_int(int(bound.Ai001Jumps)).is_equal(1)
	assert_int(int(bound.Ai001LastJumpBand)).is_equal(1)
	assert_float(float(bound.Ai001VelocityPx.y)).is_equal_approx(2.7, 0.01)
	assert_float(float(bound.Ai001VelocityPx.x)).is_equal_approx(0.4, 0.01)

	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
