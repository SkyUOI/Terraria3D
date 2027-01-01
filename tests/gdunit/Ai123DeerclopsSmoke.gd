extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai123_deerclops_pure_state_integration_close_sequence_fade_and_timeleft() -> void:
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
	await _clear_boss_stuff()

	# Natural close-range state 0: ForwardSpikes increments localAI[1] 0->1,
	# second ForwardSpikes 1->2, then BothSidesSpikes consumes localAI[1].
	var boss = world.SpawnManager.SpawnBossAt("Deerclops",
		player.global_position + Vector3(2.8, 2.8, -0.5))
	assert_object(boss).override_failure_message("Deerclops did not spawn").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	var deadline: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsState) != 1:
		await get_tree().physics_frame
	assert_int(int(boss.DeerclopsState)).override_failure_message(
		"Close player should select ForwardSpikes state 1").is_equal(1)
	assert_int(int(boss.DeerclopsCloseSpikeCount)).is_equal(1)
	assert_str(str(boss.LastDeerclopsAttack)).is_equal("ForwardSpikes")
	assert_float(float(boss.DeerclopsTimeLeftTicks)).is_less_equal(86399.0)

	var saw_both_sides := false
	var seq_deadline: int = Engine.get_physics_frames() + 520
	while Engine.get_physics_frames() < seq_deadline and not saw_both_sides:
		await get_tree().physics_frame
		if int(boss.DeerclopsState) == 4:
			saw_both_sides = true
	assert_bool(saw_both_sides).override_failure_message(
		"Close-spike counter should produce BothSidesSpikes state 4 by the third attack").is_true()
	assert_str(str(boss.LastDeerclopsAttack)).is_equal("BothSidesSpikes")
	assert_int(int(boss.DeerclopsAttackCount)).is_equal(3)
	assert_int(int(boss.DeerclopsCloseSpikeCount)).is_equal(0)

	# Fade charge/localAI[3] immunity threshold at 30 ticks when player >= 450px away.
	await _clear_boss_stuff()
	boss = world.SpawnManager.SpawnBossAt("Deerclops",
		player.global_position + Vector3(0.0, 2.8, -9.0))
	assert_object(boss).is_not_null()
	if boss != null:
		await get_tree().physics_frame
		var time_before: float = float(boss.DeerclopsTimeLeftTicks)
		boss.ForceDeerclopsFadeCharge(29.0)
		player.global_position = boss.global_position + Vector3(20.0, 0.0, 0.0)
		for _i in range(4):
			await get_tree().physics_frame
		assert_float(float(boss.DeerclopsTimeLeftTicks)).override_failure_message(
			"AI_123 timeLeft should decrement by one per fixed tick").is_less(time_before - 2.0)
		assert_float(float(boss.DeerclopsFadeCharge)).override_failure_message(
			"Fade charge should build to 30 while target is far").is_greater_equal(30.0)
		assert_bool(bool(boss.DamageImmune)).override_failure_message(
			"Fade charge >= 30 should make Deerclops immune").is_true()
		player.global_position = boss.global_position + Vector3(1.5, 0.0, 0.0)
		for _i in range(4):
			await get_tree().physics_frame
		assert_float(float(boss.DeerclopsFadeCharge)).override_failure_message(
			"Fade charge should decay while player is near").is_less(30.0)
		assert_bool(bool(boss.DamageImmune)).override_failure_message(
			"Fade charge below 30 should clear immunity").is_false()

	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
