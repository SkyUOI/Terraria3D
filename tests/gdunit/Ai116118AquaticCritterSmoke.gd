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

func test_ai116_118_water_striders_and_seahorses_dry_wet_swim_and_waterline() -> void:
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

	var ground_player: Vector3 = player.global_position
	var floor_point: Vector3 = ground_player - Vector3.UP * float(player.FeetOffsetY)
	var floor_y: float = floor_point.y
	var water_center: Vector3 = ground_player + Vector3(0.0, 8.0, 0.0)
	world.FluidSystem.AddFluidBox("TestAquaticCritters", 1, water_center,
		Vector3(6.0, 2.0, 6.0))
	await get_tree().physics_frame

	# WaterStrider 612: catalog alternate, NPC_612 5 frames. Inside water the
	# waterline pushes upward (-.8) and gravity adds .3, so it rises toward
	# the surface without falling through the water box.
	var strider = world.SpawnManager.SpawnAmbientCritterForTest(
		"WaterStrider", water_center)
	assert_object(strider).override_failure_message(
		"WaterStrider 612 should spawn via catalog alternate").is_not_null()
	if strider != null:
		strider.set_physics_process(false)
		assert_bool(bool(strider.IsAi116ForTest)).is_true()
		assert_int(int(strider.Health.MaxHealth)).is_equal(5)
		var wsp = strider.get_node_or_null("Hd2dSprite")
		assert_object(wsp).is_not_null()
		if wsp != null:
			assert_str(str(wsp.SpriteName)).is_equal("NPC_612")
			assert_int(int(wsp.TotalFrames)).is_equal(5)
		var y0: float = strider.global_position.y
		strider.SetAi116StateForTest(0, 0.0, 0.0, 0.0, false, false)
		strider.AdvanceAi116ForTest(30)
		assert_int(int(strider.Ai116TicksProcessed)).is_equal(30)
		assert_float(strider.global_position.y).override_failure_message(
			"WaterStrider should rise through waterline logic y0=%.3f y1=%.3f" % [
				y0, strider.global_position.y]).is_greater(y0 + 0.1)
		strider.queue_free()
		await get_tree().process_frame

	# GoldWaterStrider 613: catalog alternate, NPC_613 5 frames, dry land
	# gravity collision settles above floor with velocity.Y == 0.
	var gold_strider = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldWaterStrider", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(gold_strider).is_not_null()
	if gold_strider != null:
		gold_strider.set_physics_process(false)
		assert_bool(bool(gold_strider.IsAi116ForTest)).is_true()
		var gsp = gold_strider.get_node_or_null("Hd2dSprite")
		assert_object(gsp).is_not_null()
		if gsp != null:
			assert_str(str(gsp.SpriteName)).is_equal("NPC_613")
			assert_int(int(gsp.TotalFrames)).is_equal(5)
		gold_strider.SetAi116StateForTest(0, 0.0, 0.0, 0.0, false, false)
		gold_strider.AdvanceAi116ForTest(24)
		assert_float(gold_strider.global_position.y).override_failure_message(
			"Dry WaterStrider fell through terrain").is_greater(floor_y - 0.15)
		assert_float(float(gold_strider.Ai116VelocityYPx)).is_equal_approx(0.0, 0.0001)
		gold_strider.queue_free()
		await get_tree().process_frame

	# Seahorse 626 in water: NPC_626 6 frames; wet sets noGravity true and
	# swims with .06 acceleration, .95 damping under speed <=3, and clamps X
	# to +/-3, randomizing timer 450..599 and angle 0..2pi.
	var seahorse = world.SpawnManager.SpawnAmbientCritterForTest(
		"Seahorse", water_center)
	assert_object(seahorse).override_failure_message(
		"Seahorse 626 should spawn via catalog alternate").is_not_null()
	if seahorse != null:
		seahorse.set_physics_process(false)
		assert_bool(bool(seahorse.IsAi118ForTest)).is_true()
		assert_int(int(seahorse.Health.MaxHealth)).is_equal(5)
		var ssp = seahorse.get_node_or_null("Hd2dSprite")
		assert_object(ssp).is_not_null()
		if ssp != null:
			assert_str(str(ssp.SpriteName)).is_equal("NPC_626")
			assert_int(int(ssp.TotalFrames)).is_equal(6)
		seahorse.SetAi118StateForTest(0.0, 0.0, 0.0, 0.0, false, false, 0.0)
		seahorse.AdvanceAi118ForTest(1)
		assert_bool(bool(seahorse.Ai118NoGravity)).is_true()
		assert_float(float(seahorse.Ai118Timer)).is_equal_approx(-1.0, 0.001)
		assert_float(float(seahorse.Ai118VelocityXPx)).is_equal_approx(0.057, 0.001)
		assert_float(float(seahorse.Ai118Rotation)).is_equal_approx(0.0057, 0.001)
		# Fast path: 3.5 + .06 = 3.56 > 3 -> X clamped to 3 and timer/angle roll.
		var sx0: float = seahorse.global_position.x
		seahorse.SetAi118StateForTest(0.0, 0.0, 3.5, 0.0, false, false, 0.0)
		seahorse.AdvanceAi118ForTest(1)
		assert_float(float(seahorse.Ai118VelocityXPx)).is_equal_approx(3.0, 0.0001)
		assert_int(int(seahorse.Ai118Timer)).is_between(450, 599)
		assert_float(float(seahorse.Ai118Rotation)).is_equal_approx(0.3, 0.0001)
		assert_float(float(seahorse.Ai118Angle)).is_greater_equal(0.0)
		assert_float(float(seahorse.Ai118Angle)).is_less(6.2832)
		assert_float(seahorse.global_position.x).is_greater(sx0 + 0.08)
		assert_bool(bool(seahorse.Ai118NoGravity)).is_true()
		seahorse.queue_free()
		await get_tree().process_frame

	# GoldSeahorse 627: catalog alternate, NPC_627 6 frames. Dry gravity
	# (noGravity false) settles on the real floor without falling through.
	var gold_seahorse = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldSeahorse", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(gold_seahorse).is_not_null()
	if gold_seahorse != null:
		gold_seahorse.set_physics_process(false)
		assert_bool(bool(gold_seahorse.IsAi118ForTest)).is_true()
		var gss = gold_seahorse.get_node_or_null("Hd2dSprite")
		assert_object(gss).is_not_null()
		if gss != null:
			assert_str(str(gss.SpriteName)).is_equal("NPC_627")
			assert_int(int(gss.TotalFrames)).is_equal(6)
		gold_seahorse.SetAi118StateForTest(0.0, 0.0, 0.0, 0.0, false, false, 0.0)
		gold_seahorse.AdvanceAi118ForTest(24)
		assert_bool(bool(gold_seahorse.Ai118NoGravity)).is_false()
		assert_float(gold_seahorse.global_position.y).override_failure_message(
			"Dry Seahorse fell through terrain").is_greater(floor_y - 0.2)
		assert_float(float(gold_seahorse.Ai118VelocityYPx)).is_equal_approx(0.0, 0.001)
		gold_seahorse.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto-simulated Seahorse in water advances
	# AI_118 ticks and stays noGravity/wet through actual physics frames.
	var auto_horse = world.SpawnManager.SpawnAmbientCritterForTest(
		"Seahorse", water_center)
	assert_object(auto_horse).is_not_null()
	if auto_horse != null:
		for _i in range(10):
			await get_tree().physics_frame
		assert_int(int(auto_horse.Ai118TicksProcessed)).is_greater(0)
		assert_bool(bool(auto_horse.Ai118NoGravity)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
