extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_moth_meteor_head_and_servant_ai005() -> void:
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
	await _clear_entities()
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
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200

	# Moth (205): wobble flyer, no close boost.
	world.SpawnManager.SpawnMinion("Moth", player.global_position + Vector3(0.0, 40.0, 0.0))
	var moth: Node = _find_enemy("Moth")
	assert_object(moth).override_failure_message("Failed to spawn Moth").is_not_null()
	if moth != null:
		moth.set_physics_process(false)
		assert_bool(bool(moth.IsEaterOfSouls)).is_true()
		assert_int(int(moth.Ai005FlightKindValue)).is_equal(3)
		assert_int(int(moth.Health.MaxHealth)).is_equal(1000)
		assert_int(int(moth.Health.Defense)).is_equal(28)
		assert_int(int(moth.ContactDamage)).is_equal(70)
		var sprite = moth.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_205")
			assert_int(int(sprite.TotalFrames)).is_equal(3)
		moth.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
		player.global_position = moth.global_position + Vector3(8.0, -0.8, 0.0)
		moth.ResetEaterOfSoulsStateForTest()
		moth.AdvanceEaterOfSoulsForTest(30)
		assert_float(float(moth.EaterOfSoulsPhase)).is_equal(30.0)
		var mv: Vector3 = moth.EaterOfSoulsVelocityPx
		assert_float(mv.x).is_equal_approx(0.54, 0.02)
		assert_float(absf(mv.z)).is_less(1.0)
		assert_int(int(moth.EaterOfSoulsSpriteDirection)).is_equal(1)
		assert_bool(int(moth.collision_mask) != 0).override_failure_message(
			"Moth must keep tile collision (vanilla noTileCollide=false)").is_true()

		# Moth wet branch applies in any liquid, not only Water: honey lift 0.5 cap 4.
		player.global_position = moth.global_position + Vector3(8.0, -0.8, 0.0)
		world.FluidSystem.AddFluidBox("Ai005Honey", 3,
			moth.global_position, Vector3(8.0, 8.0, 8.0))
		moth.ResetEaterOfSoulsStateForTest()
		moth.SetEaterOfSoulsVelocityForTest(Vector3(0.0, -1.0, 0.0))
		moth.AdvanceEaterOfSoulsForTest(1)
		# -1 wobble -0.023 -> steer +0.018 = -1.005 -> damp *0.95 + 0.5 = -0.45475.
		assert_float(float(moth.EaterOfSoulsVelocityPx.y)).override_failure_message(
			"Moth honey wet lift should match AI_005").is_equal_approx(-0.45475, 0.002)

	# Meteor Head (23): slow 1 px/tick homing, no wobble, noTileCollide.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("MeteorHead", player.global_position + Vector3(0.0, 40.0, 0.0))
	var meteor: Node = _find_enemy("MeteorHead")
	assert_object(meteor).override_failure_message("Failed to spawn MeteorHead").is_not_null()
	if meteor != null:
		meteor.set_physics_process(false)
		assert_bool(bool(meteor.IsEaterOfSouls)).is_true()
		assert_int(int(meteor.Ai005FlightKindValue)).is_equal(4)
		assert_int(int(meteor.Health.MaxHealth)).is_equal(26)
		assert_int(int(meteor.Health.Defense)).is_equal(6)
		assert_int(int(meteor.ContactDamage)).is_equal(40)
		var ms = meteor.get_node_or_null("Hd2dSprite")
		assert_object(ms).is_not_null()
		if ms != null:
			assert_str(str(ms.SpriteName)).is_equal("NPC_23")
			assert_int(int(ms.TotalFrames)).is_equal(2)
		meteor.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
		player.global_position = meteor.global_position + Vector3(8.0, -0.8, 0.0)
		assert_int(int(meteor.collision_mask)).override_failure_message(
			"Meteor Head must ignore tiles (vanilla noTileCollide=true)").is_equal(0)
		meteor.ResetEaterOfSoulsStateForTest()
		meteor.AdvanceEaterOfSoulsForTest(50)
		assert_float(float(meteor.EaterOfSoulsPhase)).is_equal(0.0)
		assert_float(float(meteor.EaterOfSoulsVelocityPx.x)).is_between(0.5, 1.03)
		assert_float(absf(float(meteor.EaterOfSoulsVelocityPx.y))).is_less(0.001)
		assert_bool(bool(meteor.EaterOfSoulsDespawnEncouraged)).is_false()

	# Servant of Cthulhu (5): speed 5 accel 0.03, flag5, daytime +0.06/tick ascent + despawn flag.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("ServantofCthulhu", player.global_position + Vector3(0.0, 40.0, 0.0))
	var servant: Node = _find_enemy("ServantofCthulhu")
	assert_object(servant).override_failure_message("Failed to spawn ServantofCthulhu").is_not_null()
	if servant != null:
		servant.set_physics_process(false)
		assert_bool(bool(servant.IsEaterOfSouls)).is_true()
		assert_int(int(servant.Ai005FlightKindValue)).is_equal(5)
		assert_int(int(servant.Health.MaxHealth)).is_equal(8)
		assert_int(int(servant.Health.Defense)).is_equal(0)
		assert_int(int(servant.ContactDamage)).is_equal(12)
		var ss = servant.get_node_or_null("Hd2dSprite")
		assert_object(ss).is_not_null()
		if ss != null:
			assert_str(str(ss.SpriteName)).is_equal("NPC_5")
			assert_int(int(ss.TotalFrames)).is_equal(2)
		assert_int(int(servant.collision_mask)).override_failure_message(
			"Servant of Cthulhu must ignore tiles (vanilla noTileCollide=true)").is_equal(0)
		servant.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
		player.global_position = servant.global_position + Vector3(8.0, -0.8, 0.0)
		servant.ResetEaterOfSoulsStateForTest()
		servant.AdvanceEaterOfSoulsForTest(10)
		assert_float(float(servant.EaterOfSoulsVelocityPx.x)).is_equal_approx(0.30, 0.03)
		assert_float(float(servant.EaterOfSoulsVelocityPx.y)).is_equal_approx(0.33, 0.05)
		assert_bool(bool(servant.EaterOfSoulsDespawnEncouraged)).override_failure_message(
			"Daytime Servant should call EncourageDespawn(10)").is_true()
		world.DayCycleNode.SetMinutes(60.0)
		servant.ResetEaterOfSoulsStateForTest()
		servant.AdvanceEaterOfSoulsForTest(5)
		assert_float(float(servant.EaterOfSoulsVelocityPx.y)).is_equal(0.0)
		assert_float(float(servant.EaterOfSoulsVelocityPx.x)).is_equal_approx(0.15, 0.02)
		assert_bool(bool(servant.EaterOfSoulsDespawnEncouraged)).is_false()

	await Helper.dispose_world(self, world)
