extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["lunar_enemy", "martian_enemy", "martian_probe", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_lunar_martian_and_probe_checkactive_despawn_clock() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await get_tree().process_frame
	await get_tree().process_frame
	await _clear_combat()

	var base: Vector3 = player.global_position

	# --- Lunar pillar enemy (Solar Drakanian 518, AI_003) ---
	var lunar: Node = world.SpawnManager.SpawnLunarEnemy(
		"SolarDrakanian", base + Vector3(0.0, 5.0, 0.0), "SolarPillar")
	assert_object(lunar).override_failure_message("Failed to spawn SolarDrakanian").is_not_null()
	if lunar != null:
		lunar.set_physics_process(false)
		lunar.global_position = base + Vector3(0.0, 5.0, 0.0)
		player.global_position = lunar.global_position + Vector3(50.0, 0.0, 0.0)
		lunar.ResetAiDespawnClockForTest()
		# Day surface AI_003 sets DespawnEncouraged, wired to EncourageDespawn(10).
		lunar.AdvanceLunarAi003DrakanianForTest(1)
		assert_bool(bool(lunar.LunarAi003DrakanianDespawnEncouraged)).override_failure_message(
			"Solar Drakanian daytime state should flag DespawnEncouraged").is_true()
		lunar.AdvanceAiDespawnClockForTest(1)
		assert_int(int(lunar.AiDespawnTimeLeft)).override_failure_message(
			"EncourageDespawn(10) then CheckActive decrement should yield 9").is_equal(9)
		assert_bool(bool(lunar.AiDespawnEncouraged)).is_true()
		assert_bool(bool(lunar.AiDespawnRemoved)).is_false()

		# Awake rectangle resets timeLeft to 750 and clears the flag.
		player.global_position = lunar.global_position + Vector3(1.0, 0.0, 0.0)
		lunar.SetAiDespawnClockForTest(10, true)
		lunar.AdvanceAiDespawnClockForTest(1)
		assert_int(int(lunar.AiDespawnTimeLeft)).override_failure_message(
			"Awake reset must set 750 then decrement to 749").is_equal(749)
		assert_bool(bool(lunar.AiDespawnEncouraged)).is_false()

		# timeLeft <= 0 inside active range (50wu) keeps the enemy alive.
		player.global_position = lunar.global_position + Vector3(50.0, 0.0, 0.0)
		lunar.SetAiDespawnClockForTest(0, true)
		lunar.AdvanceAiDespawnClockForTest(1)
		assert_bool(bool(lunar.AiDespawnRemoved)).is_false()
		# Outside 126wu active range with timeLeft <= 0 removes it.
		player.global_position = lunar.global_position + Vector3(140.0, 0.0, 0.0)
		lunar.SetAiDespawnClockForTest(0, true)
		lunar.AdvanceAiDespawnClockForTest(1)
		assert_bool(bool(lunar.AiDespawnRemoved)).override_failure_message(
			"Lunar enemy outside active range with timeLeft<=0 must despawn").is_true()
		assert_bool(lunar.is_queued_for_deletion()).is_true()
	await get_tree().process_frame

	# --- Martian Madness ground enemy (Gray Grunt 385, AI_003) ---
	var martian: Node = world.WorldEvents.SpawnMartianEnemyForTest(
		385, base + Vector3(0.0, 5.0, 0.0))
	assert_object(martian).override_failure_message("Failed to spawn Martian 385").is_not_null()
	if martian != null:
		martian.set_physics_process(false)
		martian.global_position = base + Vector3(0.0, 5.0, 0.0)
		player.global_position = martian.global_position + Vector3(50.0, 0.0, 0.0)
		martian.ResetAiDespawnClockForTest()
		martian.AdvanceAi003MartianForTest(1)
		martian.AdvanceAiDespawnClockForTest(1)
		assert_int(int(martian.AiDespawnTimeLeft)).override_failure_message(
			"Martian AI_003 daytime EncourageDespawn(10) should yield 9").is_equal(9)
		assert_bool(bool(martian.AiDespawnEncouraged)).is_true()
		player.global_position = martian.global_position + Vector3(140.0, 0.0, 0.0)
		martian.SetAiDespawnClockForTest(0, true)
		martian.AdvanceAiDespawnClockForTest(1)
		assert_bool(bool(martian.AiDespawnRemoved)).override_failure_message(
			"Martian enemy outside active range with timeLeft<=0 must despawn").is_true()
		assert_bool(martian.is_queued_for_deletion()).is_true()
	await get_tree().process_frame

	# --- Martian Scutlix Gunner 390 (AI_075) DiscourageDespawn(60) ---
	var gunner: Node = world.WorldEvents.SpawnMartianEnemyForTest(
		390, base + Vector3(0.0, 5.0, 0.0))
	assert_object(gunner).override_failure_message("Failed to spawn Martian 390").is_not_null()
	if gunner != null:
		gunner.set_physics_process(false)
		gunner.global_position = base + Vector3(0.0, 5.0, 0.0)
		player.global_position = gunner.global_position + Vector3(50.0, 0.0, 0.0)
		gunner.SetAiDespawnClockForTest(5, true)
		gunner.AdvanceAi075ForTest(1)
		gunner.AdvanceAiDespawnClockForTest(1)
		assert_int(int(gunner.AiDespawnTimeLeft)).override_failure_message(
			"AI_075 mounted DiscourageDespawn(60) should raise timeLeft then decrement to 59").is_equal(59)
		assert_bool(bool(gunner.AiDespawnEncouraged)).is_false()
		gunner.queue_free()
	await get_tree().process_frame

	# --- Martian Probe 399 (AI_080): scan/ascend keeps activeTime ---
	player.global_position = base
	var probe: Node = world.WorldEvents.SpawnMartianProbeForTest(
		player.global_position + Vector3(1.5, 6.0, 0.0))
	assert_object(probe).override_failure_message("Failed to spawn MartianProbe").is_not_null()
	if probe != null:
		probe.set_physics_process(false)
		probe.AdvanceProbeForTest(1.0 / 60.0)
		assert_int(int(probe.State)).override_failure_message(
			"Probe should enter scan state").is_equal(1)
		probe.SetAiDespawnClockForTest(0, true)
		probe.AdvanceProbeForTest(1.0 / 60.0)
		assert_int(int(probe.AiDespawnTimeLeft)).override_failure_message(
			"Probe ai0==1 scan must reset activeTime then decrement to 749").is_equal(749)
		assert_bool(bool(probe.AiDespawnRemoved)).is_false()
		probe.queue_free()
	await get_tree().process_frame

	# Idle patrol (ai0 == 0) outside active range with timeLeft<=0 despawns.
	player.global_position = base + Vector3(200.0, 0.0, 0.0)
	var idle_probe: Node = world.WorldEvents.SpawnMartianProbeForTest(
		base + Vector3(0.0, 8.0, 0.0))
	assert_object(idle_probe).override_failure_message("Failed to spawn idle probe").is_not_null()
	if idle_probe != null:
		idle_probe.set_physics_process(false)
		idle_probe.SetAiDespawnClockForTest(0, false)
		idle_probe.AdvanceProbeForTest(1.0 / 60.0)
		assert_int(int(idle_probe.State)).is_equal(0)
		assert_bool(bool(idle_probe.AiDespawnRemoved)).override_failure_message(
			"Idle probe outside active range with timeLeft<=0 must despawn").is_true()
		assert_bool(idle_probe.is_queued_for_deletion()).is_true()

	await _clear_combat()
	await Helper.dispose_world(self, world)
