extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_fairy_ai112_real_scene() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	var ground: Vector3 = player.global_position
	var sky: Vector3 = ground + Vector3(0.0, 30.0, 0.0)
	player.global_position = sky + Vector3(20.0, 0.0, 0.0)

	# All three fairy variants spawn through CritterCatalog AlternateForms with
	# vanilla catch items/sheets and AI_112 runtime.
	for variant in [["FairyCritterPink", "FairyCritterPink", "NPC_583"],
			["FairyCritterGreen", "FairyCritterGreen", "NPC_584"],
			["FairyCritterBlue", "FairyCritterBlue", "NPC_585"]]:
		var fairy = world.SpawnManager.SpawnAmbientCritterForTest(
			str(variant[0]), sky + Vector3(0.0, 1.0, 0.0))
		assert_object(fairy).override_failure_message(
			"%s should spawn via CritterCatalog alternate" % variant[0]).is_not_null()
		if fairy != null:
			fairy.set_physics_process(false)
			assert_str(str(fairy.TypeId)).is_equal(str(variant[0]))
			assert_str(str(fairy.CatchItemId)).is_equal(str(variant[1]))
			assert_bool(bool(fairy.IsAi112ForTest)).is_true()
			assert_int(int(fairy.Health.MaxHealth)).is_equal(5)
			assert_bool(bool(fairy.IsFlying)).is_true()
			var sprite = fairy.get_node_or_null("Hd2dSprite")
			assert_object(sprite).is_not_null()
			if sprite != null:
				assert_str(str(sprite.SpriteName)).is_equal(str(variant[2]))
				assert_int(int(sprite.TotalFrames)).is_equal(4)
			assert_object(fairy.get_node_or_null("Critter3dModel")).is_not_null()
			fairy.queue_free()
		await get_tree().process_frame

	# State0: first tick sets anchor ai0/ai1=center px and random velocity.
	var pink = world.SpawnManager.SpawnAmbientCritterForTest(
		"FairyCritterPink", sky)
	assert_object(pink).is_not_null()
	if pink == null:
		await Helper.dispose_world(self, world)
		return
	pink.set_physics_process(false)
	pink.global_position = sky
	player.global_position = sky + Vector3(20.0, 0.0, 0.0)
	pink.ResetAi112RuntimeForTest()
	pink.SetAi112StateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_float(float(pink.Ai112Ai0)).is_equal_approx(sky.x / 0.03125, 0.01)
	assert_float(float(pink.Ai112Ai1)).is_equal_approx(-sky.y / 0.03125, 0.01)
	var v0: Vector3 = pink.Ai112VelocityPx
	assert_float(v0.length()).is_greater(0.1)
	assert_int(int(pink.Ai112Ai2)).is_equal(0)

	# Player within 250 px (<=7.8125 world) triggers flee state1 away from player.
	player.global_position = sky + Vector3(4.0, 0.0, 0.0)
	pink.ResetAi112RuntimeForTest()
	pink.SetAi112StateForTest(sky.x / 0.03125, -sky.y / 0.03125, 0.0, 0.0, 1, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_int(int(pink.Ai112Ai2)).is_equal(1)
	assert_int(int(pink.Ai112Direction)).is_equal(-1)
	assert_float(float(pink.Ai112VelocityPx.x)).is_less(0.0)

	# State1 flight: open air accelerates x +.04/tick, column scan adds +.05 y;
	# screen +Y maps world -Y and screen +X maps world +X.
	pink.global_position = sky
	player.global_position = sky + Vector3(20.0, 0.0, 0.0)
	pink.ResetAi112RuntimeForTest()
	pink.SetAi112StateForTest(0.0, 0.0, 1.0, 0.0, 1, 0.0, 0.0)
	var before: Vector3 = pink.global_position
	pink.AdvanceAi112ForTest(10)
	v0 = pink.Ai112VelocityPx
	assert_float(v0.x).is_equal_approx(0.4, 0.01)
	assert_float(v0.y).is_equal_approx(0.5, 0.01)
	assert_bool(bool(pink.Ai112NoTileCollide)).is_false()
	assert_float(pink.global_position.x).is_greater(before.x)
	assert_float(pink.global_position.y).is_less(before.y)

	# ai2 > 1 is invulnerable; state1 is not.
	pink.global_position = sky
	pink.ResetAi112RuntimeForTest()
	pink.SetAi112StateForTest(50.0, 50.0, 2.0, 0.0, 1, 0.0, 0.0)
	player.global_position = sky + Vector3(20.0, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_int(int(pink.Ai112Ai2)).is_equal(2)
	assert_bool(bool(pink.Ai112Invulnerable)).is_true()
	pink.SetAi112StateForTest(0.0, 0.0, 1.0, 0.0, 1, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_bool(bool(pink.Ai112Invulnerable)).is_false()

	# Runtime treasure scan: place a LifeCrystalBlock in the fairy's Z slice,
	# then overlap the state2 player rect -> state3 with treasure tile coords.
	pink.global_position = sky
	pink.ResetAi112RuntimeForTest()
	var cell: Vector3i = Vector3i((pink.global_position / 0.5).floor())
	world.SetVoxelForTest(cell + Vector3i(2, 0, 0), "LifeCrystalBlock")
	player.global_position = pink.global_position + Vector3(0.5, -0.8, 0.0)
	pink.SetAi112StateForTest(0.0, 0.0, 2.0, 0.0, 1, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_int(int(pink.Ai112Ai2)).override_failure_message(
		"State2 treasure overlap should find LifeCrystalBlock and enter state3").is_equal(3)
	assert_int(int(pink.Ai112TreasureSearches)).is_greater(0)
	world.SetVoxelForTest(cell + Vector3i(2, 0, 0), "Air")

	# State5 ai3=200 -> >200 completes orbit and despawns via QueueFree.
	pink.SetAi112StateForTest(0.0, 0.0, 5.0, 200.0, 1, 0.0, 0.0)
	pink.AdvanceAi112ForTest(1)
	assert_int(int(pink.Ai112Despawns)).is_equal(1)
	assert_bool(pink.is_queued_for_deletion()).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
