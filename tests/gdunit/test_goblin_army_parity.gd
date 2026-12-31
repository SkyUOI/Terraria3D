extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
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
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _spawn_goblin(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
	await get_tree().process_frame
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == type_id:
			enemy.set_physics_process(false)
			return enemy
	return null


func test_goblin_invasion_size_progress_spawn_rules_and_hud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var ui = world.get_node("MainGameUI")

	# NPC.cs invaders branch weights for invasionType 1.
	assert_int(int(events.GoblinInvasionKillWeight("GoblinPeon"))).is_equal(1)
	assert_int(int(events.GoblinInvasionKillWeight("GoblinSummoner"))).is_equal(10)
	assert_int(int(events.GoblinInvasionKillWeight("GoblinScout"))).is_equal(0)
	assert_str(str(events.SelectGoblinInvasionSpawn(true, 0, 1, 1, 1, 1))).is_equal("GoblinSummoner")
	assert_str(str(events.SelectGoblinInvasionSpawn(false, 0, 0, 1, 1, 1))).is_equal("GoblinSorcerer")
	assert_str(str(events.SelectGoblinInvasionSpawn(false, 1, 1, 0, 1, 1))).is_equal("GoblinPeon")
	assert_str(str(events.SelectGoblinInvasionSpawn(false, 1, 1, 1, 0, 1))).is_equal("GoblinArcher")
	assert_str(str(events.SelectGoblinInvasionSpawn(false, 1, 1, 1, 1, 0))).is_equal("GoblinThief")
	assert_str(str(events.SelectGoblinInvasionSpawn(false, 1, 1, 1, 1, 1))).is_equal("GoblinWarrior")

	# New goblin entries use vanilla health and the right sprite sheets.
	var expected_stats := {
		"GoblinPeon": [60, "NPC_26"],
		"GoblinThief": [80, "NPC_27"],
		"GoblinWarrior": [110, "NPC_28"],
		"GoblinArcher": [80, "NPC_111"],
		"GoblinSorcerer": [40, "NPC_29"],
		"GoblinSummoner": [2000, "NPC_471"],
	}
	for type_id in expected_stats:
		var goblin: Node = await _spawn_goblin(world, player, type_id)
		assert_object(goblin).override_failure_message("Failed to spawn " + type_id).is_not_null()
		var health = goblin.get_node("Health")
		assert_int(int(health.MaxHealth)).override_failure_message(
			"Unexpected vanilla health for " + type_id).is_equal(int(expected_stats[type_id][0]))
		var sprite_name := str(goblin.get_node("Hd2dSprite").SpriteName)
		assert_str(sprite_name).override_failure_message(
			"Unexpected sprite for " + type_id).is_equal(str(expected_stats[type_id][1]))
		goblin.queue_free()
		await get_tree().process_frame

	# Start: size = 80 + 40 * 1 = 120, HUD uses Extra_9 and LegacyInterface.88.
	events.StartInvasion("GoblinArmy")
	assert_str(str(events.ActiveInvasion)).is_equal("GoblinArmy")
	assert_int(int(events.InvasionSizeStart)).is_equal(120)
	assert_int(int(events.InvasionSize)).is_equal(120)
	assert_int(int(events.InvasionKills)).is_equal(0)
	assert_int(int(events.InvasionProgress)).is_equal(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Goblin Army should show invasion progress HUD").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.88")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_9.png")).override_failure_message(
		"Goblin HUD should use Extra_9 icon, got '%s'" % str(ui.InvasionProgressIconTexture)).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("0%")).is_true()

	events.RecordEnemyKill("GoblinPeon")
	assert_int(int(events.InvasionSize)).is_equal(119)
	assert_int(int(events.InvasionKills)).is_equal(1)
	assert_int(int(events.InvasionProgress)).is_equal(1)
	events.RecordEnemyKill("GoblinSummoner")
	assert_int(int(events.InvasionSize)).is_equal(109)
	assert_int(int(events.InvasionKills)).is_equal(11)
	assert_int(int(events.InvasionProgress)).is_equal(9)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressWaveText).contains("9%")).override_failure_message(
		"Goblin HUD should show 9%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(float(ui.InvasionProgressFraction) > 0.08).is_true()

	# AdvanceInvasion converts percent into size reduction and finishes at 100%.
	events.AdvanceInvasion(50)
	assert_int(int(events.InvasionSize)).is_equal(49)
	assert_int(int(events.InvasionProgress)).is_equal(59)
	events.AdvanceInvasion(100)
	assert_str(str(events.ActiveInvasion)).is_empty()
	assert_int(int(events.InvasionProgress)).is_equal(100)
	assert_bool(bool(events.LastInvasionLost)).is_false()
	await get_tree().create_timer(0.45).timeout
	assert_bool(bool(ui.InvasionProgressHudVisible)).is_false()

	# RecordEnemyKill on a non-invasion goblin scout does not start progress.
	events.RecordEnemyKill("GoblinScout")
	assert_str(str(events.ActiveInvasion)).is_empty()

	await Helper.dispose_world(self, world)
