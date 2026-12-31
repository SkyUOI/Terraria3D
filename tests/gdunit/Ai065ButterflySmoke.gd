extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const BUTTERFLY_ITEMS := [
	"MonarchButterfly", "PurpleEmperorButterfly", "RedAdmiralButterfly",
	"UlyssesButterfly", "SulphurButterfly", "TreeNymphButterfly",
	"ZebraSwallowtailButterfly", "JuliaButterfly",
]

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_combat() -> void:
	for group in ["ambient_critters", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_ai065_butterflies_styles_lights_avoidance_and_empress_fade() -> void:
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
	var sky: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = sky
	await get_tree().physics_frame

	# Butterfly 356: NPC_356 24-frame sheet with 3-frame style groups, style
	# roll/validation, catch item = 1994 + ai[2] - 1, 60x smoothed movement.
	var butterfly = world.SpawnManager.SpawnAmbientCritterForTest(
		"Butterfly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(butterfly).is_not_null()
	if butterfly != null:
		butterfly.set_physics_process(false)
		assert_bool(bool(butterfly.IsAi065ForTest)).is_true()
		assert_int(int(butterfly.Health.MaxHealth)).is_equal(5)
		var sprite = butterfly.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_356")
			assert_int(int(sprite.TotalFrames)).is_equal(24)
		butterfly.AdvanceAi065ForTest(1)
		var style := int(butterfly.Ai065Style)
		assert_int(style).is_greater_equal(1)
		assert_int(style).is_less_equal(8)
		assert_str(str(butterfly.CatchItemId)).is_equal(str(BUTTERFLY_ITEMS[style - 1]))
		if sprite != null:
			assert_int(int(sprite.WalkStartFrame)).is_equal((style - 1) * 3)
			assert_int(int(sprite.WalkFrameCount)).is_equal(3)
		assert_float(float(butterfly.Ai065Scale)).is_greater_equal(0.75)
		assert_float(float(butterfly.Ai065Scale)).is_less_equal(1.10)
		assert_int(int(butterfly.Ai065LocalAi0)).is_greater_equal(90)
		assert_int(int(butterfly.Ai065LocalAi0)).is_less_equal(239)
		assert_int(int(butterfly.Ai065LocalAi3)).is_equal(1)
		# Deterministic 20-tick +X steering from rest.
		butterfly.SetAi065StateForTest(60, 60, 4, 1, 1.0, 0.0, 1.0, 1, 0.0, 0.0, 1.0, false)
		var x0: float = butterfly.global_position.x
		butterfly.AdvanceAi065ForTest(20)
		assert_float(float(butterfly.Ai065VelocityXPx)).is_equal_approx(0.2854, 0.02)
		assert_float(float(butterfly.Ai065VelocityYPx)).is_equal_approx(0.0, 0.0001)
		assert_float(butterfly.global_position.x).is_greater(x0 + 0.04)
		assert_int(int(butterfly.Ai065Style)).is_equal(4)
		assert_str(str(butterfly.CatchItemId)).is_equal("UlyssesButterfly")
		if sprite != null:
			assert_int(int(sprite.WalkStartFrame)).is_equal(9)
		assert_bool(bool(butterfly.Ai065LightEmitting)).is_false()
		butterfly.queue_free()
		await get_tree().process_frame

	# GoldButterfly 444: first tick rolls ai[2] style 1..8; NPC_444 3 frames;
	# fixed catch item GoldButterfly; no light.
	var gold = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldButterfly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(gold).is_not_null()
	if gold != null:
		gold.set_physics_process(false)
		assert_bool(bool(gold.IsAi065ForTest)).is_true()
		var gsprite = gold.get_node_or_null("Hd2dSprite")
		assert_object(gsprite).is_not_null()
		if gsprite != null:
			assert_str(str(gsprite.SpriteName)).is_equal("NPC_444")
			assert_int(int(gsprite.TotalFrames)).is_equal(3)
		gold.AdvanceAi065ForTest(1)
		assert_int(int(gold.Ai065Style)).override_failure_message(
			"GoldButterfly should roll style 1..8 on first tick").is_between(1, 8)
		assert_float(float(gold.Ai065Scale)).is_greater_equal(0.75)
		assert_float(float(gold.Ai065Scale)).is_less_equal(1.10)
		assert_str(str(gold.CatchItemId)).is_equal("GoldButterfly")
		assert_bool(bool(gold.Ai065LightEmitting)).is_false()
		gold.queue_free()
		await get_tree().process_frame

	# HellButterfly 653: NPC_653 3 frames and fixed light (0.6, 0.3, 0.1).
	var hell = world.SpawnManager.SpawnAmbientCritterForTest(
		"HellButterfly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(hell).is_not_null()
	if hell != null:
		hell.set_physics_process(false)
		var hsprite = hell.get_node_or_null("Hd2dSprite")
		assert_object(hsprite).is_not_null()
		if hsprite != null:
			assert_str(str(hsprite.SpriteName)).is_equal("NPC_653")
			assert_int(int(hsprite.TotalFrames)).is_equal(3)
		hell.SetAi065StateForTest(60, 60, 4, 1, 0.0, 0.0, 1.0, 1, 0.0, 0.0, 1.0, false)
		hell.AdvanceAi065ForTest(1)
		assert_bool(bool(hell.Ai065LightEmitting)).is_true()
		assert_float(float(hell.Ai065LightR)).is_equal_approx(0.6, 0.0001)
		assert_float(float(hell.Ai065LightG)).is_equal_approx(0.3, 0.0001)
		assert_float(float(hell.Ai065LightB)).is_equal_approx(0.1, 0.0001)
		assert_bool(bool(hell.Ai065LightNodeVisible)).is_true()
		assert_str(str(hell.CatchItemId)).is_equal("HellButterfly")
		hell.queue_free()
		await get_tree().process_frame

	# EmpressButterfly 661 now spawns through catalog alternate. Outside Hallow
	# in Forest sky it fades ai[2] 0->60, gains immunity at 30, reaches opacity
	# 1/30 at 59, and despawns at 60 with rainbow light active.
	var empress = world.SpawnManager.SpawnAmbientCritterForTest(
		"EmpressButterfly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(empress).override_failure_message(
		"EmpressButterfly 661 should spawn through CritterCatalog alternate").is_not_null()
	if empress != null:
		empress.set_physics_process(false)
		assert_bool(bool(empress.IsAi065ForTest)).is_true()
		assert_str(str(empress.CatchItemId)).is_equal("EmpressButterfly")
		var esprite = empress.get_node_or_null("Hd2dSprite")
		assert_object(esprite).is_not_null()
		if esprite != null:
			assert_str(str(esprite.SpriteName)).is_equal("NPC_661")
			assert_int(int(esprite.TotalFrames)).is_equal(3)
		empress.SetAi065StateForTest(100, 10, 0, 1, 0.0, 0.0, 1.0, 1, 0.0, 0.0, 1.0, false)
		empress.AdvanceAi065ForTest(1)
		assert_int(int(empress.Ai065Style)).is_equal(1)
		assert_int(int(empress.Ai065LocalAi1)).is_equal(9)
		assert_int(int(empress.Ai065LocalAi0)).is_equal(99)
		assert_bool(bool(empress.Ai065DontTakeDamage)).is_false()
		assert_float(float(empress.Ai065Opacity)).is_equal_approx(1.0, 0.0001)
		assert_bool(bool(empress.Ai065LightEmitting)).is_true()
		assert_bool(bool(empress.Ai065LightNodeVisible)).is_true()
		assert_float(float(empress.Ai065LightR)).is_greater_equal(0.1)
		assert_float(float(empress.Ai065LightR)).is_less_equal(0.41)
		assert_float(float(empress.Ai065LightG)).is_greater_equal(0.1)
		assert_float(float(empress.Ai065LightB)).is_greater_equal(0.1)
		empress.AdvanceAi065ForTest(28)
		assert_int(int(empress.Ai065Style)).is_equal(29)
		assert_bool(bool(empress.Ai065DontTakeDamage)).is_false()
		assert_float(float(empress.Ai065Opacity)).is_equal_approx(1.0, 0.0001)
		empress.AdvanceAi065ForTest(1)
		assert_int(int(empress.Ai065Style)).is_equal(30)
		assert_bool(bool(empress.Ai065DontTakeDamage)).is_true()
		assert_float(float(empress.Ai065Opacity)).is_equal_approx(1.0, 0.0001)
		empress.AdvanceAi065ForTest(29)
		assert_int(int(empress.Ai065Style)).is_equal(59)
		assert_bool(bool(empress.Ai065Despawned)).is_false()
		assert_float(float(empress.Ai065Opacity)).is_equal_approx(1.0 / 30.0, 0.001)
		empress.AdvanceAi065ForTest(1)
		assert_int(int(empress.Ai065Style)).is_equal(60)
		assert_bool(bool(empress.Ai065Despawned)).is_true()
		assert_int(int(empress.Ai065DespawnCount)).is_equal(1)
		assert_bool(empress.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		await get_tree().process_frame

	# Real enemy avoidance for GoldButterfly: DemonEyeOwl 1m to the right
	# pushes velocity X to exactly -2 via summed DirectionFrom * 2, sets
	# localAI[1] = 15, and direction follows negative velocity.
	var shy = world.SpawnManager.SpawnAmbientCritterForTest(
		"GoldButterfly", sky + Vector3(0.0, 14.0, 0.0))
	assert_object(shy).is_not_null()
	if shy != null:
		shy.set_physics_process(false)
		var enemy_pos: Vector3 = shy.global_position + Vector3(1.0, 0.0, 0.0)
		world.SpawnManager.SpawnMinion("DemonEyeOwl", enemy_pos)
		var enemy = _find_enemy("DemonEyeOwl")
		assert_object(enemy).override_failure_message(
			"Spawned DemonEyeOwl should exist for butterfly avoidance").is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			shy.global_position = enemy.global_position - Vector3(1.0, 0.0, 0.0)
			shy.SetAi065StateForTest(50, 0, 4, 1, 0.0, 0.0, 1.0, 1, 0.0, 0.0, 1.0, false)
			shy.AdvanceAi065ForTest(1)
			assert_int(int(shy.Ai065LastAvoidCount)).is_equal(1)
			assert_int(int(shy.Ai065LocalAi1)).is_equal(15)
			assert_float(float(shy.Ai065VelocityXPx)).is_equal_approx(-2.0, 0.001)
			assert_int(int(shy.Ai065Direction)).is_equal(-1)
			assert_bool(bool(shy.Ai065LightEmitting)).is_false()
			enemy.queue_free()
		shy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# Real terrain collision/scan: Butterfly above surface cannot fall through
	# the floor while steering downward for 90 ticks.
	var ground_butterfly = world.SpawnManager.SpawnAmbientCritterForTest(
		"Butterfly", ground_player + Vector3(2.0, 1.5, 0.0))
	assert_object(ground_butterfly).is_not_null()
	if ground_butterfly != null:
		ground_butterfly.set_physics_process(false)
		ground_butterfly.SetAi065StateForTest(
			100, 100, 4, 1, 0.0, 1.0, 1.0, 1, 0.0, 1.0, 1.0, false)
		ground_butterfly.AdvanceAi065ForTest(90)
		var floor_y: float = ground_player.y - float(player.FeetOffsetY)
		assert_float(ground_butterfly.global_position.y).override_failure_message(
			"Butterfly fell through terrain floor y=%.2f floor=%.2f" % [
				ground_butterfly.global_position.y, floor_y]).is_greater(floor_y - 0.1)
		ground_butterfly.queue_free()
		await get_tree().process_frame

	# Real runtime physics loop: auto-simulated Butterfly advances AI_065 ticks
	# and moves along +X from deterministic manual state.
	player.global_position = sky
	var auto_butterfly = world.SpawnManager.SpawnAmbientCritterForTest(
		"Butterfly", sky + Vector3(0.0, 1.0, 0.0))
	assert_object(auto_butterfly).is_not_null()
	if auto_butterfly != null:
		auto_butterfly.SetAi065StateForTest(
			500, 500, 4, 1, 1.0, 0.0, 1.0, 1, 0.0, 0.0, 1.0, false)
		var auto_x0: float = auto_butterfly.global_position.x
		for _i in range(10):
			await get_tree().physics_frame
		assert_int(int(auto_butterfly.Ai065TicksProcessed)).is_greater(0)
		assert_float(float(auto_butterfly.Ai065VelocityXPx)).is_greater(0.0)
		assert_float(auto_butterfly.global_position.x).is_greater(auto_x0 + 0.005)
	await _clear_combat()
	await Helper.dispose_world(self, world)
