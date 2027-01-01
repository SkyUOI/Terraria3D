extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_projectile() -> Node:
	for node in get_tree().get_nodes_in_group("bird_droppings_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null

func _clear_combat() -> void:
	for group in ["ambient_critters", "bird_droppings_projectile", "boss_projectile", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _spawn_critter(world: Node, type_id: String, pos: Vector3) -> Node:
	var critter = world.SpawnManager.SpawnAmbientCritterForTest(type_id, pos)
	if critter != null:
		critter.set_physics_process(false)
	return critter

func test_ai024_birds_owl_transform_flight_and_projectile1080_parity() -> void:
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
	await _clear_combat()

	# Put the player in open sky so AI_024 column scans are deterministic.
	var sky: Vector3 = player.global_position + Vector3(0.0, 40.0, 0.0)
	player.global_position = sky
	await get_tree().physics_frame

	# GoldBird 442 now spawns through the ambient catalog and starts flying
	# when the player is inside the 100 px expanded rectangle.
	var bird = _spawn_critter(world, "GoldBird", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(bird).override_failure_message(
		"GoldBird 442 should be spawnable via CritterCatalog alternate").is_not_null()
	if bird == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(bird.TypeId)).is_equal("GoldBird")
	assert_str(str(bird.CatchItemId)).is_equal("GoldBird")
	assert_bool(bool(bird.IsAi024ForTest)).is_true()
	assert_int(int(bird.Health.MaxHealth)).is_equal(5)
	var sprite = bird.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_442")
		assert_int(int(sprite.TotalFrames)).is_equal(6)
	bird.SetAi024StateForTest(0, 0, 1, 0.0, 0.0, 0)
	var start_y: float = bird.global_position.y
	bird.AdvanceAi024ForTest(1)
	# Perch -> inside 100 px: ai0=1, direction flips to -1, vy=-6 then
	# noGravity=false so gravity adds +0.3 -> -5.7; world Y rises 0.178.
	assert_int(int(bird.Ai024Ai0)).is_equal(1)
	assert_int(int(bird.Ai024Direction)).is_equal(-1)
	assert_float(float(bird.Ai024VelocityYPx)).is_equal_approx(-5.7, 0.01)
	assert_float(bird.global_position.y).is_greater(start_y + 0.1)
	var flight_x: float = bird.global_position.x
	bird.AdvanceAi024ForTest(5)
	assert_int(int(bird.Ai024Ai0)).is_equal(1)
	assert_float(float(bird.Ai024VelocityXPx)).is_equal_approx(-0.5, 0.02)
	assert_float(bird.global_position.x).is_less(flight_x)
	bird.queue_free()
	await get_tree().process_frame

	# ScarletMacaw 671/parrot family has 4 px/tick flight cap and NPC_671 sheet.
	var macaw = _spawn_critter(world, "ScarletMacaw", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(macaw).is_not_null()
	if macaw != null:
		var msprite = macaw.get_node_or_null("Hd2dSprite")
		assert_object(msprite).is_not_null()
		if msprite != null:
			assert_str(str(msprite.SpriteName)).is_equal("NPC_671")
			assert_int(int(msprite.TotalFrames)).is_equal(6)
		macaw.SetAi024StateForTest(1, 0, 1, 0.0, 0.0, 0)
		macaw.AdvanceAi024ForTest(45)
		assert_int(int(macaw.Ai024Ai0)).is_equal(1)
		assert_float(float(macaw.Ai024VelocityXPx)).is_equal_approx(4.0, 0.001)
		macaw.queue_free()
		await get_tree().process_frame

	# Owl 611 at day leaves perch immediately into flight.
	var owl = _spawn_critter(world, "Owl", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(owl).is_not_null()
	if owl != null:
		var osprite = owl.get_node_or_null("Hd2dSprite")
		assert_object(osprite).is_not_null()
		if osprite != null:
			assert_str(str(osprite.SpriteName)).is_equal("NPC_611")
			assert_int(int(osprite.TotalFrames)).is_equal(13)
		owl.SetAi024StateForTest(0, 0, 1, 0.0, 0.0, 0)
		owl.AdvanceAi024ForTest(1)
		assert_int(int(owl.Ai024Ai0)).is_equal(1)
		assert_int(int(owl.Ai024LocalAi0)).is_equal(1)
		assert_float(float(owl.Ai024VelocityXPx)).is_equal_approx(0.1, 0.001)
		owl.queue_free()
		await get_tree().process_frame

	# Day OwlMimic 689 does not transform; at night within 80 px with LOS it
	# transforms into DemonEyeOwl (NPC 317) enemy.
	var mimic = _spawn_critter(world, "OwlMimic", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(mimic).is_not_null()
	if mimic != null:
		mimic.AdvanceAi024ForTest(1)
		assert_bool(bool(mimic.Ai024TransformedToEnemy)).is_false()
		assert_bool(bool(mimic.IsAi024ForTest)).is_true()
		mimic.queue_free()
		await get_tree().process_frame
	world.DayCycleNode.SetMinutes(1320.0)
	var night_mimic = _spawn_critter(world, "OwlMimic", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(night_mimic).is_not_null()
	if night_mimic != null:
		# Spawn adds lift so vertical delta is ~65 px (<80) and x delta 0.
		night_mimic.AdvanceAi024ForTest(1)
		assert_bool(bool(night_mimic.Ai024TransformedToEnemy)).is_true()
		assert_str(str(night_mimic.LastTransformTo)).is_equal("DemonEyeOwl")
		await get_tree().process_frame
		await get_tree().process_frame
		var owl_eye = _find_enemy("DemonEyeOwl")
		assert_object(owl_eye).override_failure_message(
			"OwlMimic night transform should spawn DemonEyeOwl enemy 317").is_not_null()
		if owl_eye != null:
			owl_eye.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# Return to day; BirdThatCanPoop: GoldBird above the player at matching X
	# with LO S and forced bad-luck roll drops Projectile 1080 at player centerX
	# and bird centerY. It falls under 0.3 gravity and applies Stinky 600 ticks.
	world.DayCycleNode.SetMinutes(600.0)
	player.global_position = sky
	var pooper = _spawn_critter(world, "GoldBird", sky + Vector3(0.0, 2.0, 0.0))
	assert_object(pooper).is_not_null()
	if pooper != null:
		pooper.SetAi024PoopRollOverrideForTest(0)
		pooper.SetAi024StateForTest(1, 0, 1, 0.0, 0.0, 0)
		# Gravity in engine would move it; keep position and manually advance.
		pooper.AdvanceAi024ForTest(1)
		assert_int(int(pooper.Ai024LocalAi3)).is_equal(1)
		assert_int(int(pooper.Ai024PoopShotsSpawned)).is_equal(1)
		var drop = _find_projectile()
		assert_object(drop).override_failure_message(
			"GoldBird AI_024 should spawn Projectile 1080 BirdDroppings").is_not_null()
		if drop != null:
			drop.set_physics_process(false)
			assert_str(str(drop.SpriteName)).is_equal("Projectile_1080")
			assert_int(int(drop.TimeLeftTicks)).is_equal(3600)
			assert_float(drop.global_position.x).is_equal_approx(player.global_position.x, 0.001)
			assert_bool(player.HasBuff("Stinky")).is_false()
			drop.AdvanceForTest(80)
			if not bool(drop.StinkyApplied):
				# Player may have moved? It is frozen in sky, so retry via pure
				# gravity window only if drop still exists.
				pass
			assert_bool(bool(drop.StinkyApplied)).override_failure_message(
				"Projectile 1080 should overlap and apply Stinky to the player").is_true()
			assert_bool(player.HasBuff("Stinky")).is_true()
			assert_int(int(drop.TicksProcessed)).is_greater(0)
		pooper.AdvanceAi024ForTest(2)
		assert_int(int(pooper.Ai024PoopShotsSpawned)).is_equal(1)
		pooper.queue_free()
	await _clear_combat()

	# Bird family (74 Bird, 297 Blue Jay, 298 Cardinal) runs AI_024 through
	# ambient catalog/alternate entries with vanilla catch items/sheets.
	for variant in [["Bird", "Bird", "NPC_74"], ["BirdBlue", "BlueJay", "NPC_297"],
			["BirdRed", "Cardinal", "NPC_298"]]:
		var bbird = _spawn_critter(world, str(variant[0]), sky + Vector3(0.0, 1.0, 0.0))
		assert_object(bbird).override_failure_message(
			"%s should spawn through ambient catalog" % variant[0]).is_not_null()
		if bbird != null:
			assert_str(str(bbird.TypeId)).is_equal(str(variant[0]))
			assert_str(str(bbird.CatchItemId)).is_equal(str(variant[1]))
			assert_bool(bool(bbird.IsAi024ForTest)).is_true()
			assert_int(int(bbird.Health.MaxHealth)).is_equal(5)
			var bsprite = bbird.get_node_or_null("Hd2dSprite")
			assert_object(bsprite).is_not_null()
			if bsprite != null:
				assert_str(str(bsprite.SpriteName)).is_equal(str(variant[2]))
				assert_int(int(bsprite.TotalFrames)).is_equal(5)
			bbird.SetAi024StateForTest(0, 0, 1, 0.0, 0.0, 0)
			bbird.AdvanceAi024ForTest(1)
			assert_int(int(bbird.Ai024Ai0)).is_equal(1)
			assert_int(int(bbird.Ai024Direction)).is_equal(-1)
			assert_float(float(bbird.Ai024VelocityYPx)).is_equal_approx(-5.7, 0.01)
			bbird.queue_free()
		await get_tree().process_frame

	# Natural bird-pool spawn variant rolls: Next(4) 0->297, 1->298, 2/3->74.
	world.SpawnManager.BirdVariantRollOverrideForTest = 0
	assert_str(world.SpawnManager.PickBirdSpawnVariantForTest()).is_equal("BirdBlue")
	world.SpawnManager.BirdVariantRollOverrideForTest = 1
	assert_str(world.SpawnManager.PickBirdSpawnVariantForTest()).is_equal("BirdRed")
	world.SpawnManager.BirdVariantRollOverrideForTest = 2
	assert_str(world.SpawnManager.PickBirdSpawnVariantForTest()).is_equal("Bird")
	world.SpawnManager.BirdVariantRollOverrideForTest = -1

	# Real runtime physics loop: an auto-simulated ambient critter advances
	# AI_024 ticks and starts flying without manual Advance calls.
	var auto_bird = world.SpawnManager.SpawnAmbientCritterForTest(
		"BlueMacaw", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(auto_bird).is_not_null()
	if auto_bird != null:
		auto_bird.SetAi024StateForTest(0, 0, 1, 0.0, 0.0, 0)
		for _i in range(12):
			await get_tree().physics_frame
		assert_int(int(auto_bird.Ai024Ai0)).is_equal(1)
		assert_bool(int(auto_bird.Ai024TicksProcessed) > 0).is_true()
		# First takeoff flips direction, so horizontal speed is non-zero.
		assert_bool(abs(float(auto_bird.Ai024VelocityXPx)) > 0.0).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
