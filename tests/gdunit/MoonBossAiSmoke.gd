extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_moon_bosses_ai57_to_61_run_vanilla_timers_and_spawn_hazards() -> void:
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
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200

	var base: Vector3 = player.global_position
	var offsets := {
		"MourningWood": Vector3(-8.0, 1.0, -8.0),
		"Everscream": Vector3(-3.0, 2.0, -8.0),
		"Pumpking": Vector3(2.0, 4.0, -8.0),
		"IceQueen": Vector3(7.0, 4.0, -8.0),
		"SantaNK1": Vector3(12.0, 2.0, -8.0),
	}
	var bosses := {}
	for boss_id in offsets.keys():
		var boss = world.SpawnManager.SpawnBossAt(str(boss_id), base + offsets[boss_id])
		assert_object(boss).override_failure_message("Could not spawn " + str(boss_id)).is_not_null()
		if boss == null:
			await Helper.dispose_world(self, world)
			return
		bosses[boss_id] = boss
	await get_tree().physics_frame
	assert_int(int(bosses["Pumpking"].MoonEventArmCount)).override_failure_message(
		"Pumpking should have two NPC_328 arms").is_equal(2)

	# Vanilla timers: MW/Everscream 300 ticks before entering attack state;
	# SantaNK1 300 ticks then machine-gun; Pumpking 30/60 tick cycles;
	# IceQueen aimed icicle cycle. Wait until every boss has spawned hazards.
	var all_fired := false
	for _frame in range(420):
		await get_tree().physics_frame
		all_fired = true
		for boss_id in bosses.keys():
			if int(bosses[boss_id].MoonEventHazardsSpawned) <= 0:
				all_fired = false
				break
		if all_fired:
			break
	var counts := []
	for boss_id in bosses.keys():
		counts.append([boss_id, int(bosses[boss_id].MoonEventHazardsSpawned)])
	assert_bool(all_fired).override_failure_message(
		"Moon bosses did not all spawn hazards via vanilla AI timers: " + str(counts)).is_true()
	for boss_id in bosses.keys():
		var boss = bosses[boss_id]
		assert_int(int(boss.MoonEventHazardsSpawned)).override_failure_message(
			str(boss_id) + " should spawn vanilla AI hazards").is_greater_equal(1)
	assert_int(int(bosses["MourningWood"].MoonEventAiPrimaryState)).override_failure_message(
		"MourningWood should enter attack state after 300 ticks").is_not_equal(0)
	assert_int(int(bosses["Everscream"].MoonEventAiPrimaryState)).override_failure_message(
		"Everscream should enter attack state after 300 ticks").is_not_equal(0)
	assert_int(int(bosses["SantaNK1"].MoonEventAiPrimaryState)).is_equal(1)
	assert_bool(float(bosses["IceQueen"].MoonEventAiTimer) > 0.0).is_true()
	var hazard_sprites := {}
	for proj in get_tree().get_nodes_in_group("moon_projectile"):
		if is_instance_valid(proj):
			hazard_sprites[str(proj.SpriteName)] = true
	assert_bool(hazard_sprites.size() >= 3).override_failure_message(
		"Expected multiple vanilla moon projectile sprites, got " + str(hazard_sprites.keys())).is_true()

	await Helper.dispose_world(self, world)
