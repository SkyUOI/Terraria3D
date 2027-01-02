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
	await get_tree().process_frame
	await get_tree().process_frame

func test_pixie_floaty_gross_ghost_and_reaper_ai022() -> void:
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
	await _clear_entities()
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.HardmodeOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	# Pixie (75): 150 HP / 20 DEF / 55 DMG, 4-frame sprite, tile-colliding AI_022.
	world.SpawnManager.SpawnMinion("Pixie", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var pixie: Node = _find_enemy("Pixie")
	assert_object(pixie).override_failure_message("Failed to spawn Pixie").is_not_null()
	if pixie == null:
		await Helper.dispose_world(self, world)
		return
	pixie.set_physics_process(false)
	assert_bool(bool(pixie.IsAi022)).is_true()
	assert_int(int(pixie.Ai022KindValue)).is_equal(0) # Pixie
	assert_bool(bool(pixie.IsFlying)).is_true()
	assert_int(int(pixie.Health.MaxHealth)).is_equal(150)
	assert_int(int(pixie.Health.Defense)).is_equal(20)
	assert_int(int(pixie.ContactDamage)).is_equal(55)
	assert_bool(bool(pixie.Ai022NoTileCollide)).is_false()
	var p_sprite = pixie.get_node_or_null("Hd2dSprite")
	assert_object(p_sprite).is_not_null()
	if p_sprite != null:
		assert_str(str(p_sprite.SpriteName)).is_equal("NPC_75")
		assert_int(int(p_sprite.TotalFrames)).is_equal(4)
	var p_ai = pixie.get_node_or_null("Ai")
	if p_ai != null:
		assert_bool(p_ai.is_physics_processing()).is_false()

	pixie.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	pixie.ResetAi022StateForTest()
	pixie.SetAi022CycleForTest(0.0)
	pixie.SetAi022AnchorForTest(arena)
	pixie.SetAi022VelocityForTest(Vector3.ZERO)
	pixie.SetAi022HeadingForTest(1.0, 0.0)
	pixie.AdvanceAi022ForTest(1)
	assert_float(float(pixie.Ai022Cycle)).is_equal(1.0)
	assert_bool(bool(pixie.Ai022NoSolidAhead)).override_failure_message(
		"Open air scan should report no solid ahead").is_true()
	assert_float(float(pixie.Ai022VelocityPx.x)).is_equal_approx(0.1, 0.001)
	assert_float(float(pixie.Ai022VelocityPx.y)).override_failure_message(
		"Pixie open-air fall+steer should be -0.19 with target above, got %f" % float(pixie.Ai022VelocityPx.y)).is_equal_approx(-0.19, 0.001)

	# Knockback folds into AI_022 velocity and resets cycle.
	pixie.SetAi022CycleForTest(40.0)
	pixie.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_float(float(pixie.Ai022Cycle)).is_equal(0.0)
	assert_float(float(pixie.Ai022VelocityPx.length())).is_greater(0.01)

	# Floaty Gross (182): 240 HP / 18 DEF / 65 DMG, 5-frame sprite, noTileCollide.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("FloatyGross", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var floaty: Node = _find_enemy("FloatyGross")
	assert_object(floaty).override_failure_message("Failed to spawn FloatyGross").is_not_null()
	if floaty != null:
		floaty.set_physics_process(false)
		assert_bool(bool(floaty.IsAi022)).is_true()
		assert_int(int(floaty.Ai022KindValue)).is_equal(1)
		assert_int(int(floaty.Health.MaxHealth)).is_equal(240)
		assert_int(int(floaty.Health.Defense)).is_equal(18)
		assert_int(int(floaty.ContactDamage)).is_equal(65)
		assert_bool(bool(floaty.Ai022NoTileCollide)).is_true()
		var f_sprite = floaty.get_node_or_null("Hd2dSprite")
		assert_object(f_sprite).is_not_null()
		if f_sprite != null:
			assert_str(str(f_sprite.SpriteName)).is_equal("NPC_182")
			assert_int(int(f_sprite.TotalFrames)).is_equal(5)
		floaty.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		floaty.ResetAi022StateForTest()
		floaty.SetAi022CycleForTest(0.0)
		floaty.SetAi022AnchorForTest(arena)
		floaty.SetAi022VelocityForTest(Vector3.ZERO)
		floaty.SetAi022HeadingForTest(1.0, 0.0)
		floaty.AdvanceAi022ForTest(1)
		assert_float(float(floaty.Ai022Cycle)).is_equal(1.0)
		assert_float(float(floaty.Ai022VelocityPx.x)).is_equal_approx(0.1, 0.001)
		assert_float(float(floaty.Ai022VelocityPx.y)).is_equal_approx(-0.09, 0.001)

	# Ghost (316): 50 HP / 4 DEF / 15 DMG, 4-frame sprite, near/far target branches.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Ghost", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ghost: Node = _find_enemy("Ghost")
	assert_object(ghost).override_failure_message("Failed to spawn Ghost").is_not_null()
	if ghost != null:
		ghost.set_physics_process(false)
		assert_bool(bool(ghost.IsAi022)).is_true()
		assert_int(int(ghost.Ai022KindValue)).is_equal(2)
		assert_int(int(ghost.Health.MaxHealth)).is_equal(50)
		assert_int(int(ghost.Health.Defense)).is_equal(4)
		assert_int(int(ghost.ContactDamage)).is_equal(15)
		assert_bool(bool(ghost.Ai022NoTileCollide)).is_true()
		var g_sprite = ghost.get_node_or_null("Hd2dSprite")
		assert_object(g_sprite).is_not_null()
		if g_sprite != null:
			assert_str(str(g_sprite.SpriteName)).is_equal("NPC_316")
			assert_int(int(g_sprite.TotalFrames)).is_equal(4)
		ghost.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		ghost.ResetAi022StateForTest()
		ghost.SetAi022CycleForTest(0.0)
		ghost.SetAi022AnchorForTest(arena)
		ghost.SetAi022VelocityForTest(Vector3.ZERO)
		ghost.SetAi022HeadingForTest(1.0, 0.0)
		ghost.AdvanceAi022ForTest(1)
		assert_float(float(ghost.Ai022Cycle)).is_equal(1.0)
		assert_bool(bool(ghost.Ai022Flag30)).is_false()
		assert_float(float(ghost.Ai022VelocityPx.x)).is_equal_approx(0.1, 0.001)
		assert_float(float(ghost.Ai022VelocityPx.y)).is_equal_approx(-0.09, 0.001)
		# > 3000 px target triggers Ghost far branch (EncourageDespawn approximation).
		player.global_position = arena + Vector3(0.0, 0.0, 100.0)
		ghost.ResetAi022StateForTest()
		ghost.SetAi022CycleForTest(0.0)
		ghost.SetAi022AnchorForTest(ghost.global_position)
		ghost.SetAi022VelocityForTest(Vector3.ZERO)
		ghost.AdvanceAi022ForTest(1)
		assert_bool(bool(ghost.Ai022Flag30)).override_failure_message(
			"Ghost far branch should set flag30").is_true()
		assert_bool(bool(ghost.Ai022Idle)).override_failure_message(
			"Ghost far branch should set idle flag31").is_true()
		assert_bool(bool(ghost.Ai022NoSolidAhead)).is_true()

	# Reaper (253): 700 HP / 22 DEF / 80 DMG, 3-frame sprite, eclipse-gated idle.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Reaper", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var reaper: Node = _find_enemy("Reaper")
	assert_object(reaper).override_failure_message("Failed to spawn Reaper").is_not_null()
	if reaper != null:
		reaper.set_physics_process(false)
		assert_bool(bool(reaper.IsAi022)).is_true()
		assert_int(int(reaper.Ai022KindValue)).is_equal(3)
		assert_int(int(reaper.Health.MaxHealth)).is_equal(700)
		assert_int(int(reaper.Health.Defense)).is_equal(22)
		assert_int(int(reaper.ContactDamage)).is_equal(80)
		assert_bool(bool(reaper.Ai022NoTileCollide)).is_true()
		var r_sprite = reaper.get_node_or_null("Hd2dSprite")
		assert_object(r_sprite).is_not_null()
		if r_sprite != null:
			assert_str(str(r_sprite.SpriteName)).is_equal("NPC_253")
			assert_int(int(r_sprite.TotalFrames)).is_equal(3)
		world.WorldEvents.StopEclipse()
		assert_bool(bool(world.WorldEvents.IsSolarEclipse)).is_false()
		reaper.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		reaper.ResetAi022StateForTest()
		reaper.SetAi022CycleForTest(0.0)
		reaper.SetAi022AnchorForTest(arena)
		reaper.SetAi022VelocityForTest(Vector3.ZERO)
		reaper.SetAi022HeadingForTest(1.0, 0.0)
		reaper.AdvanceAi022ForTest(1)
		assert_bool(bool(reaper.Ai022Idle)).override_failure_message(
			"Reaper outside eclipse should set idle flag31").is_true()
		assert_float(float(reaper.Ai022Cycle)).is_equal(0.0)
		# All AI_022 kinds run CheckActive clock: awake near player => 749.
		assert_int(int(reaper.AiDespawnTimeLeft)).is_equal(749)
		# During eclipse Reaper runs the normal anchor cycle.
		world.WorldEvents.HardmodeOverrideForTest = 1
		assert_bool(world.WorldEvents.StartEclipse()).is_true()
		reaper.ResetAi022StateForTest()
		reaper.SetAi022CycleForTest(0.0)
		reaper.SetAi022AnchorForTest(arena)
		reaper.SetAi022VelocityForTest(Vector3.ZERO)
		reaper.SetAi022HeadingForTest(1.0, 0.0)
		reaper.AdvanceAi022ForTest(1)
		assert_bool(bool(reaper.Ai022Idle)).is_false()
		assert_float(float(reaper.Ai022Cycle)).is_equal(1.0)
		# Move outside active 126wu with timeLeft<=0 -> Reaper is removed.
		player.global_position = reaper.global_position + Vector3(140.0, 0.0, 0.0)
		reaper.SetAiDespawnClockForTest(0, true)
		reaper.AdvanceAi022ForTest(1)
		assert_bool(bool(reaper.AiDespawnRemoved)).override_failure_message(
			"Reaper outside active range with timeLeft<=0 must despawn").is_true()
		assert_bool(reaper.is_queued_for_deletion()).is_true()

	await Helper.dispose_world(self, world)
