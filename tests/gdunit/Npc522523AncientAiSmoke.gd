extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_hazard(sprite_name: String) -> Node:
	for hazard in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(hazard) and not hazard.is_queued_for_deletion() and str(hazard.SpriteName) == sprite_name:
			return hazard
	return null

func _count_hazards(sprite_name: String) -> int:
	var count := 0
	for hazard in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(hazard) and not hazard.is_queued_for_deletion() and str(hazard.SpriteName) == sprite_name:
			count += 1
	return count

func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "phantasmal_deathray",
			"cultist_ritual", "lunar_enemy", "summon_minion", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai100_ai101_cultist_ancient_light_and_doom_runtime() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_593.png")).override_failure_message(
		"Missing vanilla Projectile_593 Ancient Doom shot sprite").is_true()
	var boss = world.SpawnManager.SpawnBossAt("LunaticCultist",
		player.global_position + Vector3(0.0, 5.0, -12.0))
	assert_object(boss).override_failure_message("Failed to spawn LunaticCultist").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	await get_tree().physics_frame

	# AI_100 Ancient Light 522 spawns from Cultist state 7 (Action 5): 5-fan
	# 8 px/tick; runtime ticks vanilla rotation after ai[0] > 60.
	boss.ForceCultistActionForTest(5)
	var orb: Node = null
	for _i in range(100):
		await get_tree().physics_frame
		orb = _find_hazard("NPC_522")
		if orb != null:
			break
	assert_object(orb).override_failure_message(
		"AncientLight state should spawn NPC_522 hazard").is_not_null()
	if orb != null:
		assert_bool(bool(orb.VanillaNpc522)).is_true()
		assert_float(float(orb.Npc522HitboxWidthPx)).is_equal(26.0)
		assert_float(float(orb.Npc522HitboxHeightPx)).is_equal(26.0)
		assert_int(int(orb.Damage)).is_equal(120)
		var model = orb.get_node_or_null("HazardSprite")
		assert_object(model).is_not_null()
		if model != null:
			assert_object(model.get_node_or_null("Enemy3dModel")).override_failure_message(
				"NPC_522 hazard should use AncientLight 3D model").is_not_null()
		await get_tree().physics_frame
		assert_bool(float(orb.Npc522Ai0) >= 1.0).is_true()
		assert_float(float(orb.Npc522LocalAi0)).is_equal(1.0)
		assert_int(int(orb.Npc522InitialDustBursts)).is_greater_equal(1)
		# Deterministic AI_100 spin check after 60 ticks.
		orb.set_physics_process(false)
		orb.SetNpc522StateForTest(0.0, 0.05, 5.0, -3.0)
		orb.AdvanceNpc522ForTest(61)
		var expected_x := 5.0 * cos(0.05) - (-3.0) * sin(0.05)
		var expected_y := 5.0 * sin(0.05) + (-3.0) * cos(0.05)
		assert_float(float(orb.Npc522Ai0)).override_failure_message(
			"AI_100 ai[0] should be 61 after 61 ticks").is_equal(61.0)
		assert_float(float(orb.Npc522VelocityXPx)).is_equal_approx(expected_x, 0.01)
		assert_float(float(orb.Npc522VelocityYScreenPx)).is_equal_approx(expected_y, 0.01)
		# Zero vertical velocity enters ai[0] = -1 and vanishes after 5 fade ticks.
		orb.SetNpc522StateForTest(10.0, 0.0, 4.0, 0.0)
		orb.AdvanceNpc522ForTest(1)
		assert_float(float(orb.Npc522Ai0)).is_equal(-1.0)
		orb.AdvanceNpc522ForTest(5)
		assert_bool(orb.Npc522Finished).is_true()
		assert_bool(orb.is_queued_for_deletion()).is_true()
	await _clear_boss_stuff()

	# AI_101 Ancient Doom 523: re-spawn boss, start state 8, wait for stationary
	# NPC_523 links to owner; accelerate near 420 and verify 4 Projectile_593 shots.
	boss = world.SpawnManager.SpawnBossAt("LunaticCultist",
		player.global_position + Vector3(0.0, 5.0, -12.0))
	assert_object(boss).override_failure_message("Failed to respawn LunaticCultist").is_not_null()
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		boss.ForceCultistActionForTest(6)
		var doom: Node = null
		for _i in range(100):
			await get_tree().physics_frame
			doom = _find_hazard("NPC_523")
			if doom != null:
				break
		assert_object(doom).override_failure_message(
			"AncientDoom state should spawn NPC_523 hazard").is_not_null()
		if doom != null:
			assert_bool(bool(doom.VanillaNpc523)).is_true()
			assert_bool(bool(doom.Npc523OwnerLinked)).is_true()
			assert_int(int(doom.Damage)).is_equal(30)
			var dmodel = doom.get_node_or_null("HazardSprite")
			assert_object(dmodel).is_not_null()
			if dmodel != null:
				assert_object(dmodel.get_node_or_null("Enemy3dModel")).override_failure_message(
					"NPC_523 hazard should use AncientDoom 3D model").is_not_null()
			await get_tree().physics_frame
			assert_bool(float(doom.Npc523Ai1) >= 1.0).is_true()
			assert_float(float(doom.Npc523Scale)).is_greater(0.0)
			assert_float(float(doom.Npc523Alpha)).is_less(255.0)
			# Stationary (vanilla AI_101 sets no movement velocity).
			assert_float(doom.Velocity.length()).is_equal_approx(0.0, 0.001)
			# Advance from ai[1]=419 with full-health cultist owner (rate 1) to
			# 420: spawn 4 cross Projectile_593 shots and despawn.
			doom.set_physics_process(false)
			doom.SetNpc523Ai1ForTest(419.0)
			doom.AdvanceNpc523ForTest(1)
			assert_float(float(doom.Npc523Ai1)).is_equal(420.0)
			assert_bool(doom.Npc523Finished).is_true()
			assert_int(int(doom.Npc523ProjectileSpawns)).is_equal(4)
			assert_bool(doom.is_queued_for_deletion()).is_true()
			# Four Projectile_593 hazards spawn synchronously during the runtime tick.
			assert_int(_count_hazards("Projectile_593")).override_failure_message(
				"Ancient Doom should spawn four Projectile_593 hazards").is_equal(4)
			var shot := _find_hazard("Projectile_593")
			assert_object(shot).is_not_null()
			if shot != null:
				assert_int(int(shot.Damage)).is_equal(30)
				assert_int(int(shot.SpriteFrames)).is_equal(4)
				assert_str(str(shot.SpawnSoundName)).is_equal("Item_11")
				assert_float(shot.Velocity.length()).is_equal_approx(7.5, 0.01)

	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
