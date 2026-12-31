extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities_and_projectiles() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_frostburn_ichor_hud_effects_and_ai022_projectile_hits() -> void:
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
	await _clear_entities_and_projectiles()
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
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
	for buff_id in ["Chilled", "Frozen", "Warmth", "Frostburn", "Ichor"]:
		player.RemoveBuff(buff_id)
	await get_tree().process_frame

	# Frostburn: HUD icon Buff_44.png and 8 HP/s damage-over-time.
	player.Health = 1000
	player.ApplyBuff("Frostburn", 6.0)
	assert_bool(player.HasBuff("Frostburn")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var frost_icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(frost_icon).override_failure_message("Frostburn buff icon missing").is_not_null()
	if frost_icon != null:
		var frost_tex := frost_icon.find_child("Icon", true, false) as TextureRect
		assert_object(frost_tex).is_not_null()
		if frost_tex != null and frost_tex.texture != null:
			assert_str(str(frost_tex.texture.resource_path)).ends_with("Buff_44.png")
	player.RemoveBuff("Frostburn")
	await get_tree().process_frame

	# Ichor: HUD icon Buff_69.png and -15 defense effect.
	player.ApplyBuff("Ichor", 15.0)
	assert_bool(player.HasBuff("Ichor")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	var ichor_icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(ichor_icon).override_failure_message("Ichor buff icon missing").is_not_null()
	if ichor_icon != null:
		var ichor_tex := ichor_icon.find_child("Icon", true, false) as TextureRect
		assert_object(ichor_tex).is_not_null()
		if ichor_tex != null and ichor_tex.texture != null:
			assert_str(str(ichor_tex.texture.resource_path)).ends_with("Buff_69.png")
	assert_float(float(player.GetBuffRemainingTime("Ichor"))).is_between(14.0, 15.0)
	player.RemoveBuff("Ichor")
	await get_tree().process_frame

	# Ice Elemental Projectile 128: Cold damage 45, 1/3 Frostburn 6s; hit applies it.
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("IceElemental", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ice: Node = _find_enemy("IceElemental")
	assert_object(ice).override_failure_message("Failed to spawn IceElemental").is_not_null()
	if ice == null:
		await Helper.dispose_world(self, world)
		return
	ice.set_physics_process(false)
	ice.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	ice.ResetAi022StateForTest()
	ice.SetAi022CycleForTest(0.0)
	ice.SetAi022AnchorForTest(arena)
	ice.SetAi022VelocityForTest(Vector3.ZERO)
	ice.SetAi022Ai3ForTest(16.0)
	ice.AdvanceAi022ForTest(1)
	assert_int(int(ice.Ai022ShotsFired)).is_equal(1)
	var ice_shot: Node = null
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile) and str(projectile.SpriteName) == "Projectile_128":
			ice_shot = projectile
			break
	assert_object(ice_shot).override_failure_message("Projectile 128 not spawned").is_not_null()
	if ice_shot != null:
		assert_str(str(ice_shot.HitBuffId)).is_equal("Frostburn")
		assert_float(float(ice_shot.HitBuffDurationSeconds)).is_equal_approx(6.0, 0.001)
		assert_float(float(ice_shot.HitBuffChance)).is_equal_approx(1.0 / 3.0, 0.001)
		# Force the 1/3 roll for deterministic application test.
		ice_shot.HitBuffChance = 1.0
		ice_shot.Velocity = Vector3.ZERO
		ice_shot.global_position = player.global_position + Vector3(0.0, 0.7, 0.0)
		player.Health = 100000
		for _i in range(3):
			await get_tree().physics_frame
		assert_bool(player.HasBuff("Frostburn")).override_failure_message(
			"Projectile 128 hit should apply Frostburn").is_true()
		assert_int(100000 - int(player.Health)).override_failure_message(
			"Projectile 128 should deal 45 cold damage").is_equal(45)
		var frost_remaining := float(player.GetBuffRemainingTime("Frostburn"))
		assert_bool(frost_remaining > 5.0 and frost_remaining <= 6.0).override_failure_message(
			"Frostburn duration should be ~6s, got %f" % frost_remaining).is_true()
	player.RemoveBuff("Frostburn")
	player.RemoveBuff("Ichor")
	await get_tree().create_timer(0.8).timeout

	# Ichor Sticker Projectile 288: damage 40, guaranteed Ichor 15s on hit.
	await _clear_entities_and_projectiles()
	world.SpawnManager.SpawnMinion("IchorSticker", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ichor_enemy: Node = _find_enemy("IchorSticker")
	assert_object(ichor_enemy).override_failure_message("Failed to spawn IchorSticker").is_not_null()
	if ichor_enemy != null:
		ichor_enemy.set_physics_process(false)
		ichor_enemy.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		ichor_enemy.ResetAi022StateForTest()
		ichor_enemy.SetAi022CycleForTest(0.0)
		ichor_enemy.SetAi022AnchorForTest(arena)
		ichor_enemy.SetAi022VelocityForTest(Vector3.ZERO)
		ichor_enemy.SetAi022Ai3ForTest(118.0)
		for _i in range(20):
			ichor_enemy.AdvanceAi022ForTest(1)
			if int(ichor_enemy.Ai022ShotsFired) > 0:
				break
		assert_int(int(ichor_enemy.Ai022ShotsFired)).is_equal(1)
		var ichor_shot: Node = null
		for projectile in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(projectile) and str(projectile.SpriteName) == "Projectile_288":
				ichor_shot = projectile
				break
		assert_object(ichor_shot).override_failure_message("Projectile 288 not spawned").is_not_null()
		if ichor_shot != null:
			assert_str(str(ichor_shot.HitBuffId)).is_equal("Ichor")
			assert_float(float(ichor_shot.HitBuffDurationSeconds)).is_equal_approx(15.0, 0.001)
			assert_float(float(ichor_shot.HitBuffChance)).is_equal_approx(1.0, 0.001)
			ichor_shot.Velocity = Vector3.ZERO
			ichor_shot.global_position = player.global_position + Vector3(0.0, 0.7, 0.0)
			player.Health = 100000
			for _i in range(3):
				await get_tree().physics_frame
			assert_bool(player.HasBuff("Ichor")).override_failure_message(
				"Projectile 288 hit should apply Ichor").is_true()
			assert_int(100000 - int(player.Health)).override_failure_message(
				"Projectile 288 should deal 40 damage").is_equal(40)
			var ichor_remaining := float(player.GetBuffRemainingTime("Ichor"))
			assert_bool(ichor_remaining > 14.0 and ichor_remaining <= 15.0).override_failure_message(
				"Ichor duration should be ~15s, got %f" % ichor_remaining).is_true()
			assert_bool(player.HasBuff("Ichor")).is_true()

	await Helper.dispose_world(self, world)
