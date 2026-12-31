extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_critters() -> void:
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_ai068_waterfowl_profiles_takeoff_flight_poop_and_landing_transform() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await _clear_critters()

	var sky: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	var roster := [
		["Duck2", 363, "Duck", 362],
		["DuckWhite2", 365, "DuckWhite", 364],
		["Seagull2", 603, "Seagull", 602],
		["Grebe2", 609, "Grebe", 608],
	]
	for row in roster:
		var type_id := str(row[0])
		var critter = world.SpawnManager.SpawnAmbientCritterForTest(type_id, sky)
		assert_object(critter).override_failure_message("Could not spawn " + type_id).is_not_null()
		if critter == null:
			continue
		critter.set_physics_process(false)
		assert_bool(bool(critter.IsAi068ForTest)).override_failure_message(
			type_id + " should run AI_068").is_true()
		assert_int(int(critter.Health.MaxHealth)).is_equal(5)
		var sp = critter.get_node_or_null("Hd2dSprite")
		assert_object(sp).is_not_null()
		if sp != null:
			assert_str(str(sp.SpriteName)).override_failure_message(type_id).is_equal("NPC_%d" % int(row[1]))
			assert_int(int(sp.TotalFrames)).override_failure_message(type_id).is_equal(15)
		critter.queue_free()
		await get_tree().process_frame
	# Base Grebe is registered with its own NPC_608 sheet and transforms to Grebe2.
	var grebe = world.SpawnManager.SpawnAmbientCritterForTest("Grebe", sky + Vector3(2.0, 0.0, 0.0))
	assert_object(grebe).override_failure_message("Could not spawn Grebe base").is_not_null()
	if grebe != null:
		grebe.set_physics_process(false)
		assert_str(str(grebe.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_608")
		assert_bool(bool(grebe.TryTransformForWaterOrFall(true, false))).is_true()
		assert_str(str(grebe.TypeId)).is_equal("Grebe2")
		assert_bool(bool(grebe.IsAi068ForTest)).is_true()
		assert_bool(bool(grebe.TryTransformForWaterOrFall(false, false))).is_true()
		assert_str(str(grebe.TypeId)).is_equal("Grebe")
		assert_bool(bool(grebe.IsAi068ForTest)).is_false()
		grebe.queue_free()
		await get_tree().process_frame

	# Dry mode 0 takeoff: direction flips, ai0 becomes 1, noGravity true.
	var flyer = world.SpawnManager.SpawnAmbientCritterForTest("Duck2", sky + Vector3(0.0, 6.0, 0.0))
	assert_object(flyer).is_not_null()
	if flyer != null:
		flyer.set_physics_process(false)
		flyer.global_position = sky + Vector3(10.0, 6.0, 0.0)
		flyer.SetAi068StateForTest(0, 0.0, 1, 0.0, 0.0, 0, false, false, 0.0, 0.0)
		flyer.AdvanceAi068ForTest(1)
		assert_int(int(flyer.Ai068Ai0)).is_equal(1)
		assert_int(int(flyer.Ai068Direction)).is_equal(-1)
		# Vanilla sets noGravity=false for ai0==0 before the dry takeoff return;
		# gravity applies this takeoff tick, then mode 1 sets noGravity=true.
		assert_bool(bool(flyer.Ai068NoGravity)).is_false()
		assert_float(float(flyer.Ai068VelocityYPx)).is_equal_approx(0.3, 0.001)
		# Next flight tick accelerates left and down (column below clear).
		var p0: Vector3 = flyer.global_position
		var vx0: float = float(flyer.Ai068VelocityXPx)
		flyer.AdvanceAi068ForTest(1)
		assert_bool(bool(flyer.Ai068NoGravity)).is_true()
		assert_float(float(flyer.Ai068VelocityXPx)).is_equal_approx(vx0 - 0.1, 0.001)
		assert_bool(flyer.global_position.x < p0.x).is_true()
		assert_float(float(flyer.Ai068VelocityYPx)).is_greater(0.0)
		flyer.queue_free()
		await get_tree().process_frame

	# Real BirdThatCanPoop: flying above player, overlap x/Top>Bottom, LOS,
	# forced roll 0 -> spawns Projectile 1080 once and latches localAI3=1.
	var pooper = world.SpawnManager.SpawnAmbientCritterForTest("Grebe2", sky)
	assert_object(pooper).is_not_null()
	if pooper != null:
		pooper.set_physics_process(false)
		pooper.global_position = player.global_position + Vector3(0.0, 1.2, 0.0)
		pooper.SetAi068PoopRollOverrideForTest(0)
		pooper.SetAi068StateForTest(1, 0.0, 1, 0.0, -0.3, 0, false, false, 0.0, 0.0)
		pooper.AdvanceAi068ForTest(1)
		assert_int(int(pooper.Ai068LocalAi3)).is_equal(1)
		assert_int(int(pooper.Ai068PoopShotsSpawned)).override_failure_message(
			"Grebe2 should spawn Projectile 1080 when flying over player").is_equal(1)
		pooper.AdvanceAi068ForTest(1)
		assert_int(int(pooper.Ai068PoopShotsSpawned)).is_equal(1)
		pooper.queue_free()
		await get_tree().process_frame

	# Landing after 300 flight ticks on dry ground transforms back to base type
	# (Grebe2 -> Grebe) with random ai2 200..399 and switches off AI_068.
	var lander = world.SpawnManager.SpawnAmbientCritterForTest("Grebe2", sky)
	assert_object(lander).is_not_null()
	if lander != null:
		lander.set_physics_process(false)
		lander.SetAi068StateForTest(1, 299.0, 1, 0.0, 0.0, 0, false, false, 0.0, 0.0)
		lander.AdvanceAi068ForTest(1)
		assert_str(str(lander.TypeId)).override_failure_message(
			"Grebe2 should land back to Grebe").is_equal("Grebe")
		assert_bool(bool(lander.IsAi068ForTest)).is_false()
		assert_int(int(lander.FormTransformCount)).is_equal(1)
		assert_int(int(lander.Ai068GroundTransforms)).is_equal(1)
		assert_float(float(lander.Ai068LastGroundAi2)).is_greater_equal(200.0)
		assert_float(float(lander.Ai068LastGroundAi2)).is_less(400.0)
		assert_str(str(lander.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_608")
		lander.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
