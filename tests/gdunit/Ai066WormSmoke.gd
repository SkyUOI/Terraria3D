extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_combat() -> void:
	for group in ["ambient_critters", "graveyard_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _settle_crawler(critter: Node, ticks: int = 12) -> void:
	critter.SetAi066StateForTest(0, 0, 500, 0, 0.0, 0.0, false)
	critter.AdvanceAi066ForTest(ticks)

func test_ai066_worms_speeds_glow_truffle_transform_and_maggot_graveyard_ai() -> void:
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
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	var floor_point: Vector3 = player.global_position - Vector3.UP * float(player.FeetOffsetY)
	var floor_y: float = floor_point.y
	var base_z: float = floor_point.z

	# Worm 357: grounded gravity/collision, first grounded tick toggles
	# ai[0] 0->1 with Next(600,1800), next tick selects player direction (-1)
	# and moves 0.2 px/tick (0.00625 m).
	var worm = world.SpawnManager.SpawnAmbientCritterForTest(
		"Worm", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(worm).is_not_null()
	if worm != null:
		worm.set_physics_process(false)
		assert_bool(bool(worm.IsAi066ForTest)).is_true()
		assert_bool(bool(worm.IsFlying)).is_false()
		var wsp = worm.get_node_or_null("Hd2dSprite")
		assert_object(wsp).is_not_null()
		if wsp != null:
			assert_str(str(wsp.SpriteName)).is_equal("NPC_357")
			assert_int(int(wsp.TotalFrames)).is_equal(2)
		_settle_crawler(worm, 12)
		assert_float(float(worm.Ai066VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_float(worm.global_position.y).is_greater(floor_y - 0.1)
		# First grounded tick toggles active.
		worm.SetAi066StateForTest(0, 0, 0, 0, 0.0, 0.0, false)
		worm.AdvanceAi066ForTest(1)
		assert_float(float(worm.Ai066Ai0)).is_equal(1.0)
		assert_int(int(worm.Ai066LocalAi1)).is_between(600, 1799)
		assert_float(float(worm.Ai066VelocityXPx)).is_equal_approx(0.0, 0.0001)
		# Next tick: TargetClosest is toward player (left), velocity -0.2.
		var x_before: float = worm.global_position.x
		worm.AdvanceAi066ForTest(1)
		assert_int(int(worm.Ai066Direction)).is_equal(-1)
		assert_float(float(worm.Ai066VelocityXPx)).is_equal_approx(-0.2, 0.0001)
		assert_float(float(worm.Ai066VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_float(worm.global_position.x).is_equal_approx(x_before - 0.2 * 0.03125, 0.002)
		worm.queue_free()
		await get_tree().process_frame

	# Ground crawler speeds: GoldWorm .2, EnchantedNightcrawler .2 + glow,
	# Grubby .25, Sluggy .325, Buggy .4, TruffleWorm .6 (0.2 * 3).
	var speed_cases := [
		["GoldWorm", "NPC_448", 2, 0.2],
		["EnchantedNightcrawler", "NPC_484", 2, 0.2],
		["Grubby", "NPC_485", 4, 0.25],
		["Sluggy", "NPC_486", 4, 0.325],
		["Buggy", "NPC_487", 4, 0.4],
		["TruffleWorm", "NPC_374", 4, 0.6],
	]
	for entry in speed_cases:
		var type_id := str(entry[0])
		var crawler = world.SpawnManager.SpawnAmbientCritterForTest(
			type_id, floor_point + Vector3(2.0, 0.0, 0.0))
		assert_object(crawler).override_failure_message("Could not spawn " + type_id).is_not_null()
		if crawler == null:
			continue
		crawler.set_physics_process(false)
		assert_bool(bool(crawler.IsAi066ForTest)).override_failure_message(type_id).is_true()
		var sp = crawler.get_node_or_null("Hd2dSprite")
		assert_object(sp).is_not_null()
		if sp != null:
			assert_str(str(sp.SpriteName)).override_failure_message(type_id).is_equal(str(entry[1]))
			assert_int(int(sp.TotalFrames)).override_failure_message(type_id).is_equal(int(entry[2]))
		_settle_crawler(crawler, 12)
		assert_float(float(crawler.Ai066VelocityYPx)).override_failure_message(
			type_id + " should settle on floor").is_equal_approx(0.0, 0.0001)
		crawler.SetAi066StateForTest(1, 0, 100, 1, 0.0, 0.0, false)
		var cx0: float = crawler.global_position.x
		crawler.AdvanceAi066ForTest(1)
		assert_float(float(crawler.Ai066VelocityXPx)).override_failure_message(type_id).is_equal_approx(
			float(entry[3]), 0.0001)
		assert_float(float(crawler.Ai066VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_int(int(crawler.Ai066LocalAi1)).is_equal(99)
		assert_float(crawler.global_position.x).is_greater(cx0 + float(entry[3]) * 0.02)
		if type_id == "EnchantedNightcrawler":
			assert_bool(bool(crawler.Ai066LightEmitting)).is_true()
			assert_float(float(crawler.Ai066LightR)).is_between(0.202, 0.248)
			assert_float(float(crawler.Ai066LightG)).is_between(0.067, 0.083)
			assert_float(float(crawler.Ai066LightB)).is_between(0.168, 0.207)
			assert_bool(bool(crawler.Ai066LightNodeVisible)).is_true()
			assert_float(float(crawler.Ai066LightB)).is_equal_approx(
				float(crawler.Ai066LightR) * (0.25 / 0.3), 0.001)
		else:
			assert_bool(bool(crawler.Ai066LightEmitting)).is_false()
		crawler.queue_free()
		await get_tree().process_frame

	# TruffleWorm 374 within 160 px reaches ai[1] 90, shifts down 16 px (0.5 m)
	# and transforms into TruffleWormDigger 375 enemy at the shifted position.
	var truffle = world.SpawnManager.SpawnAmbientCritterForTest(
		"TruffleWorm", floor_point + Vector3(1.5, 0.0, 0.0))
	assert_object(truffle).is_not_null()
	if truffle != null:
		truffle.set_physics_process(false)
		_settle_crawler(truffle, 12)
		truffle.SetAi066StateForTest(0, 89, 100, 1, 0.0, 0.0, false)
		var before_y: float = truffle.global_position.y
		truffle.AdvanceAi066ForTest(1)
		assert_int(int(truffle.Ai066Ai1)).is_equal(90)
		assert_bool(bool(truffle.Ai066TransformedToDigger)).is_true()
		assert_int(int(truffle.Ai066TransformCount)).is_equal(1)
		assert_str(str(truffle.LastTransformTo)).is_equal("TruffleWormDigger")
		assert_float(truffle.global_position.y).is_equal_approx(before_y - 16.0 * 0.03125, 0.001)
		assert_bool(truffle.is_queued_for_deletion()).is_true()
		var digger = _find_enemy("TruffleWormDigger")
		if digger != null:
			# Freeze immediately: AI_006 TruffleWormDigger now integrates flee
			# velocity on its first physics tick, which would shift this spawn
			# position assertion if left running during the frame awaits.
			digger.set_physics_process(false)
		await get_tree().process_frame
		await get_tree().process_frame
		if digger == null:
			digger = _find_enemy("TruffleWormDigger")
		assert_object(digger).override_failure_message(
			"TruffleWorm transform should spawn TruffleWormDigger enemy 375").is_not_null()
		if digger != null:
			assert_bool(bool(digger.IsAi006TruffleDigger)).is_true()
			assert_float(digger.global_position.y).is_equal_approx(before_y - 0.5, 0.05)
			digger.queue_free()
			await get_tree().process_frame

	# Maggot 606 shared AI_066 via GraveyardCritter route and catalog AmbientCritter.
	var maggot = world.SpawnManager.SpawnGraveyardCritter(
		"Maggot", floor_point + Vector3(1.5, 0.0, 0.0))
	assert_object(maggot).is_not_null()
	if maggot != null:
		maggot.set_physics_process(false)
		assert_bool(bool(maggot.IsAi066ForTest)).is_true()
		var msp = maggot.get_node_or_null("Hd2dSprite")
		assert_object(msp).is_not_null()
		if msp != null:
			assert_str(str(msp.SpriteName)).is_equal("NPC_606")
			assert_int(int(msp.TotalFrames)).is_equal(2)
		_settle_crawler(maggot, 24)
		assert_float(float(maggot.Ai066VelocityYPx)).override_failure_message(
			"Maggot should settle on modeled floor, y=%.3f floor=%.3f" % [
				maggot.global_position.y, floor_y]).is_equal_approx(0.0, 0.0001)
		maggot.SetAi066StateForTest(1, 0, 100, 1, 0.0, 0.0, false)
		var mx0: float = maggot.global_position.x
		maggot.AdvanceAi066ForTest(5)
		assert_float(float(maggot.Ai066VelocityXPx)).is_equal_approx(0.2, 0.0001)
		assert_int(int(maggot.Ai066LocalAi1)).is_equal(95)
		assert_float(maggot.global_position.x).is_equal_approx(mx0 + 5.0 * 0.2 * 0.03125, 0.002)
		maggot.queue_free()
		await get_tree().process_frame
	var ambient_maggot = world.SpawnManager.SpawnAmbientCritterForTest(
		"Maggot", floor_point + Vector3(1.5, 0.0, 0.0))
	assert_object(ambient_maggot).is_not_null()
	if ambient_maggot != null:
		ambient_maggot.set_physics_process(false)
		assert_bool(bool(ambient_maggot.IsAi066ForTest)).is_true()
		var amsp = ambient_maggot.get_node_or_null("Hd2dSprite")
		assert_object(amsp).is_not_null()
		if amsp != null:
			assert_str(str(amsp.SpriteName)).is_equal("NPC_606")
			assert_int(int(amsp.TotalFrames)).is_equal(2)
		ambient_maggot.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: automatic gravity/collision settles a worm
	# without manual Advance and it stays above the floor.
	var auto_worm = world.SpawnManager.SpawnAmbientCritterForTest(
		"Worm", floor_point + Vector3(2.0, 0.0, 0.0))
	assert_object(auto_worm).is_not_null()
	if auto_worm != null:
		for _i in range(24):
			await get_tree().physics_frame
		assert_int(int(auto_worm.Ai066TicksProcessed)).is_greater(0)
		assert_float(auto_worm.global_position.y).override_failure_message(
			"Auto Worm fell through terrain y=%.2f floor=%.2f" % [
				auto_worm.global_position.y, floor_y]).is_greater(floor_y - 0.1)
		assert_float(float(auto_worm.Ai066VelocityYPx)).is_equal_approx(0.0, 0.001)
	await _clear_combat()
	await Helper.dispose_world(self, world)
