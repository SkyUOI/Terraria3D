extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_part", "boss_projectile", "dropped_item", "phantasmal_deathray"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _find_projectiles(kind: String) -> Array:
	var result: Array = []
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == kind:
			result.append(p)
	return result

func test_ai120_empress_intro_aurora_phase_transition_teleport_and_lance_spiral() -> void:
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
	world.DayCycleNode.SetMinutes(30.0) # night, calm
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await _clear_boss_stuff()

	var boss = world.SpawnManager.SpawnBossAt("EmpressOfLight",
		player.global_position + Vector3(0.0, 5.0, -11.0))
	assert_object(boss).override_failure_message("Empress did not spawn").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	# First AI tick: state 0 intro invulnerable and emits the 0-damage 874 intro aurora.
	var intro_deadline: int = Engine.get_physics_frames() + 5
	while Engine.get_physics_frames() < intro_deadline and int(boss.EmpressState) == 0 and not bool(boss.DamageImmune):
		await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(boss.EmpressState)).override_failure_message(
		"Empress should stay in 180-tick intro state 0").is_equal(0)
	assert_bool(bool(boss.DamageImmune)).is_true()
	assert_bool(bool(boss.EmpressEnraged)).is_false()
	var intro_auroras := _find_projectiles("Aurora")
	var saw_zero := false
	for aurora in intro_auroras:
		if is_instance_valid(aurora) and int(aurora.Damage) == 0:
			saw_zero = true
	assert_bool(saw_zero).override_failure_message(
		"AI_120 state 0 tick 0 should spawn a 0-damage 874 intro aurora").is_true()
	await _clear_boss_stuff()

	# Phase transition: state 10 teleports to target center + (0,-250px)=up 7.5 world
	# at ai[1]==90, changes ai[3] 0->1, sets defense 60 and phase index 1.
	boss = world.SpawnManager.SpawnBossAt("EmpressOfLight",
		player.global_position + Vector3(0.0, 5.0, -11.0))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	boss.ForceEmpressAttack("PhaseTransition")
	var ph_deadline: int = Engine.get_physics_frames() + 130
	while Engine.get_physics_frames() < ph_deadline and not bool(boss.EmpressPhase2):
		await get_tree().physics_frame
	assert_bool(bool(boss.EmpressPhase2)).override_failure_message(
		"State 10 should switch to phase 2 at tick 90").is_true()
	assert_str(str(boss.LastEmpressAttack)).is_equal("PhaseTransition")
	assert_int(int(boss.Health.Defense)).override_failure_message(
		"Phase 2 defense should be 50*1.2=60").is_equal(60)
	assert_int(int(boss.CurrentPhaseIndex)).is_equal(1)
	var expected_teleport: Vector3 = player.global_position + Vector3.UP * (0.9 + 250.0 * 0.03)
	assert_float((boss.global_position as Vector3).distance_to(expected_teleport)).override_failure_message(
		"State 10 tick 90 teleport should land at player center + 250px up").is_less_equal(0.5)

	# Lance Spiral (state 11) under phase 2 Classic: duration 105 (100 + 20 - 15),
	# fires every 3 ticks for ai1 <100 => 34 lances.
	var lances_before := int(boss.EmpressLancesSpawned)
	boss.ForceEmpressAttack("LanceSpiral")
	var spiral_deadline: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < spiral_deadline and int(boss.EmpressState) == 11:
		await get_tree().physics_frame
	assert_int(int(boss.EmpressLancesSpawned) - lances_before).override_failure_message(
		"Phase 2 Classic Lance Spiral should spawn 34 Projectile_919 lances").is_equal(34)
	await _clear_boss_stuff()

	# Genuinely day-enraged Empress despawns via state 13 fade when night falls.
	world.DayCycleNode.SetMinutes(600.0)
	boss = world.SpawnManager.SpawnBossAt("EmpressOfLight",
		player.global_position + Vector3(0.0, 5.0, -11.0))
	assert_object(boss).is_not_null()
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(boss.EmpressEnraged)).is_true()
		assert_int(int(boss.ContactDamage)).is_equal(9999)
		world.DayCycleNode.SetMinutes(30.0)
		var despawn_deadline: int = Engine.get_physics_frames() + 60
		while Engine.get_physics_frames() < despawn_deadline and is_instance_valid(boss):
			await get_tree().physics_frame
		await get_tree().process_frame
		assert_bool(not is_instance_valid(boss) or boss.is_queued_for_deletion()).override_failure_message(
			"Enraged Empress should deactivate via state 13 night-fade").is_true()

	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
