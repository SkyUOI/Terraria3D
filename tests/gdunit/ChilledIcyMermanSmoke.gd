extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_chilled_icon_and_icy_merman_cold_breath() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_entities()
	player.Health = 100000
	player.HealthMax = 100000
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	for buff_id in ["Chilled", "Frozen", "Warmth"]:
		player.RemoveBuff(str(buff_id))
	await get_tree().process_frame

	# Chilled buff: 0.75x speed, HUD icon Buff_46.png in slot 0.
	var base_speed := float(player.EffectiveSpeed)
	player.ApplyBuff("Chilled", 25.0)
	assert_bool(player.HasBuff("Chilled")).is_true()
	assert_float(float(player.EffectiveSpeed)).override_failure_message(
		"Chilled should reduce movement speed to 75%").is_equal_approx(base_speed * 0.75, 0.001)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).override_failure_message("Chilled buff icon missing").is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_46.png")
	player.RemoveBuff("Chilled")
	await get_tree().process_frame

	# Spawn Icy Merman in open-air lane; fire one Icewater Spit.
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("IcyMerman", player.global_position + Vector3(0.0, 60.0, 0.0))
	var merman: Node = _find_enemy("IcyMerman")
	assert_object(merman).override_failure_message("Failed to spawn IcyMerman").is_not_null()
	if merman == null:
		await Helper.dispose_world(self, world)
		return
	merman.set_physics_process(false)
	merman.global_position = player.global_position + Vector3(0.0, 60.0, 0.0)
	player.global_position = merman.global_position + Vector3(3.0, 0.1375, 0.0)
	merman.ForceFighterRangedGroundedForTest(true)
	merman.SetFighterRangedJitterForTest(0.0, 0.0, 0.0)
	merman.ResetFighterRangedStateForTest()
	merman.AdvanceFighterRangedForTest(25)
	assert_int(int(merman.FighterRangedShotsFired)).is_equal(0)
	merman.AdvanceFighterRangedForTest(1)
	assert_int(int(merman.FighterRangedShotsFired)).is_equal(1)
	var projectiles := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() > 0:
		var shot: Node = projectiles[0]
		assert_int(int(shot.HitDamageType)).override_failure_message(
			"Icewater Spit must deal Cold damage (7)").is_equal(7)
		assert_str(str(shot.HitBuffId)).is_equal("Chilled")
		assert_float(float(shot.HitBuffDurationSeconds)).is_equal_approx(25.0, 0.001)
		assert_float(float(shot.HitBuffChance)).is_equal_approx(1.0, 0.001)
		assert_str(str(shot.SecondaryHitBuffId)).is_equal("Frozen")
		assert_float(float(shot.SecondaryHitBuffDurationSeconds)).is_equal_approx(1.25, 0.01)
		assert_float(float(shot.SecondaryHitBuffChance)).is_equal_approx(0.1, 0.001)
		shot.Velocity = Vector3.ZERO
		shot.global_position = player.global_position + Vector3(0.0, 0.7, 0.0)
		for _i in range(3):
			await get_tree().physics_frame
		assert_bool(player.HasBuff("Chilled")).override_failure_message(
			"Icewater Spit hit must apply Chilled").is_true()
		assert_int(100000 - int(player.Health)).override_failure_message(
			"Cold hit without Warmth should deal 37 damage").is_equal(37)
		var remaining := float(player.GetBuffRemainingTime("Chilled"))
		assert_bool(remaining > 24.0 and remaining <= 25.0).override_failure_message(
			"Chilled duration should be ~25s, got %f" % remaining).is_true()

	# Warmth: cold damage x0.7 (37 -> 25), Chilled duration quartered (25s -> 6.25s).
	await get_tree().create_timer(0.8).timeout
	player.ApplyBuff("Warmth", 900.0)
	player.RemoveBuff("Chilled")
	player.RemoveBuff("Frozen")
	player.Health = 100000
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	merman.ResetFighterRangedStateForTest()
	merman.AdvanceFighterRangedForTest(25)
	merman.AdvanceFighterRangedForTest(1)
	assert_int(int(merman.FighterRangedShotsFired)).is_equal(1)
	var second_shots := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(second_shots.size()).is_equal(1)
	if second_shots.size() > 0:
		var shot2: Node = second_shots[0]
		shot2.Velocity = Vector3.ZERO
		shot2.global_position = player.global_position + Vector3(0.0, 0.7, 0.0)
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(100000 - int(player.Health)).override_failure_message(
			"Warmth should reduce 37 cold damage to 25").is_equal(25)
		var warm_remaining := float(player.GetBuffRemainingTime("Chilled"))
		assert_bool(warm_remaining > 5.0 and warm_remaining <= 6.3).override_failure_message(
			"Warmth should quarter Chilled to ~6.25s, got %f" % warm_remaining).is_true()

	player.RemoveBuff("Warmth")
	player.RemoveBuff("Chilled")
	player.RemoveBuff("Frozen")
	await Helper.dispose_world(self, world)
