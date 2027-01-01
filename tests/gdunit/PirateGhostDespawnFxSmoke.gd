extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _dust_puffs(group: String, dust_id: int) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group(group):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if int(node.DustId) == dust_id:
			total += int(node.PuffCount)
	return total

func test_ai122_pirategost_strike_no_interaction_despawn_audio_and_dust() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	var ghost = world.WorldEvents.SpawnPirateEnemyForTest(662, arena)
	assert_object(ghost).override_failure_message("PirateGhost 662 failed to spawn").is_not_null()
	if ghost == null:
		await Helper.dispose_world(self, world)
		return
	ghost.set_physics_process(false)
	ghost.ResetPirateGhostStateForTest()
	ghost.SetPirateGhostTargetForTest(null)
	ghost.SetPirateGhostVelocityForTest(Vector3(2.0, 0.0, 0.0))
	ghost.SetPirateGhostAlphaForTest(0.0)
	ghost.AdvancePirateGhostForTest(50)
	assert_float(float(ghost.GhostAlpha)).is_equal_approx(250.0, 0.001)
	assert_bool(bool(ghost.GhostDespawned)).is_false()
	assert_int(int(ghost.DeathSoundCount)).is_equal(0)

	ghost.AdvancePirateGhostForTest(1)
	assert_float(float(ghost.GhostAlpha)).is_equal_approx(255.0, 0.001)
	assert_bool(bool(ghost.GhostDespawned)).override_failure_message(
		"Alpha 255 without target triggers no-interaction strike despawn").is_true()
	assert_int(int(ghost.GhostDespawnHitSoundCount)).override_failure_message(
		"StrikeNPCNoInteraction plays NPC_Hit_1").is_equal(1)
	assert_int(int(ghost.DeathSoundCount)).override_failure_message(
		"checkDead plays NPC_Killed_6").is_equal(1)
	assert_int(int(ghost.DustBurstsSpawned)).override_failure_message(
		"HitEffect death branch spawns 50 dust 180").is_equal(1)
	assert_int(_dust_puffs("pirate_enemy_dust", 180)).is_equal(50)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(ghost) or ghost.is_queued_for_deletion()).is_true()
	await Helper.dispose_world(self, world)
