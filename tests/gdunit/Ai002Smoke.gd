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

func test_floating_eyes_wandering_eye_hungry_ii_and_pigron_ai002() -> void:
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
	world.DayCycleNode.SetMinutes(60.0) # night
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	var is_night = world.DayCycleNode.IsNight
	assert_bool(bool(is_night)).override_failure_message("Test should start at night").is_true()

	# Demon Eye (2): generic AI_002, night chase, knockback fold, daytime discourage.
	world.SpawnManager.SpawnMinion("DemonEye", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var demon: Node = _find_enemy("DemonEye")
	assert_object(demon).override_failure_message("Failed to spawn DemonEye").is_not_null()
	if demon == null:
		await Helper.dispose_world(self, world)
		return
	demon.set_physics_process(false)
	assert_bool(bool(demon.IsAi002)).is_true()
	assert_int(int(demon.Ai002KindValue)).is_equal(0) # Generic
	assert_bool(bool(demon.IsFlying)).is_true()
	assert_int(int(demon.Health.MaxHealth)).is_equal(60)
	assert_int(int(demon.Health.Defense)).is_equal(2)
	var d_sprite = demon.get_node_or_null("Hd2dSprite")
	assert_object(d_sprite).is_not_null()
	if d_sprite != null:
		assert_str(str(d_sprite.SpriteName)).is_equal("NPC_2")
		assert_int(int(d_sprite.TotalFrames)).is_equal(2)
	var d_ai = demon.get_node_or_null("Ai")
	if d_ai != null:
		assert_bool(d_ai.is_physics_processing()).is_false()

	demon.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	demon.ResetAi002StateForTest()
	demon.SetAi002VelocityForTest(Vector3.ZERO)
	demon.SetAi002HeadingForTest(1.0, 0.0)
	demon.AdvanceAi002ForTest(1)
	assert_float(float(demon.Ai002VelocityPx.x)).override_failure_message(
		"Generic AI_002 X accel 0.1").is_equal_approx(0.1, 0.0005)
	assert_float(float(demon.Ai002VelocityPx.y)).override_failure_message(
		"Generic AI_002 vertical accel 0.04 toward above target").is_equal_approx(0.04, 0.0005)
	assert_int(int(demon.Ai002DirectionY)).is_equal(-1)
	assert_bool(bool(demon.Ai002Discouraged)).is_false()

	demon.ResetAi002StateForTest()
	demon.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_float(float(demon.Ai002VelocityPx.length())).override_failure_message(
		"DemonEye knockback should fold into AI velocity").is_greater(0.01)

	# Daytime above surface discourages classic eyes: directionY=-1, no target facing.
	world.DayCycleNode.SetMinutes(600.0)
	demon.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	demon.ResetAi002StateForTest()
	demon.SetAi002VelocityForTest(Vector3.ZERO)
	demon.SetAi002HeadingForTest(1.0, 0.0)
	demon.AdvanceAi002ForTest(1)
	assert_bool(bool(demon.Ai002Discouraged)).override_failure_message(
		"Demon Eye should be discouraged during daytime surface").is_true()
	assert_int(int(demon.Ai002DirectionY)).is_equal(-1)
	# Day/surface EncourageDespawn(10) is wired to vanilla CheckActive clock:
	# near player awake reset leaves 750-1=749 and clears the flag.
	assert_int(int(demon.AiDespawnTimeLeft)).override_failure_message(
		"Discouraged DemonEye awake tick must reset timeLeft to 749").is_equal(749)
	assert_bool(bool(demon.AiDespawnEncouraged)).is_false()
	# Outside awake (~31.5wu) but inside active 126wu: Encourage caps to 10 then -1 => 9.
	player.global_position = arena + Vector3(50.0, 0.0, 0.0)
	demon.AdvanceAi002ForTest(1)
	assert_bool(bool(demon.AiDespawnEncouraged)).override_failure_message(
		"Discouraged DemonEye outside awake should keep EncourageDespawn flag").is_true()
	assert_int(int(demon.AiDespawnTimeLeft)).override_failure_message(
		"EncourageDespawn(10) then CheckActive decrement should yield 9").is_equal(9)
	assert_bool(bool(demon.AiDespawnRemoved)).is_false()
	world.DayCycleNode.SetMinutes(60.0)

	# Wandering Eye (133): low-health threshold switches vertical accel 0.04 -> 0.1.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("WanderingEye", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var wandering: Node = _find_enemy("WanderingEye")
	assert_object(wandering).override_failure_message("Failed to spawn WanderingEye").is_not_null()
	if wandering != null:
		wandering.set_physics_process(false)
		assert_bool(bool(wandering.IsAi002)).is_true()
		assert_int(int(wandering.Ai002KindValue)).is_equal(1)
		assert_int(int(wandering.Health.MaxHealth)).is_equal(300)
		assert_int(int(wandering.Health.Defense)).is_equal(20)
		var w_sprite = wandering.get_node_or_null("Hd2dSprite")
		assert_object(w_sprite).is_not_null()
		if w_sprite != null:
			assert_str(str(w_sprite.SpriteName)).is_equal("NPC_133")
			assert_int(int(w_sprite.TotalFrames)).is_equal(4)
		wandering.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		wandering.ResetAi002StateForTest()
		wandering.SetAi002VelocityForTest(Vector3.ZERO)
		wandering.SetAi002HeadingForTest(1.0, 0.0)
		wandering.Health.CurrentHealth = 100 # below 50% of 300
		wandering.AdvanceAi002ForTest(1)
		assert_float(float(wandering.Ai002VelocityPx.y)).override_failure_message(
			"Wandering Eye low-health vertical accel should be 0.1").is_equal_approx(0.1, 0.0005)

	# The Hungry II (116): AI_002 Hungry tuning (max 6 X, reverse-adjust 0.2).
	await _clear_entities()
	world.SpawnManager.SpawnMinion("TheHungryII", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var hungry: Node = _find_enemy("TheHungryII")
	assert_object(hungry).override_failure_message("Failed to spawn TheHungryII").is_not_null()
	if hungry != null:
		hungry.set_physics_process(false)
		assert_bool(bool(hungry.IsAi002)).is_true()
		assert_int(int(hungry.Ai002KindValue)).is_equal(2)
		assert_int(int(hungry.Health.MaxHealth)).is_equal(80)
		assert_int(int(hungry.Health.Defense)).is_equal(6)
		var h_sprite = hungry.get_node_or_null("Hd2dSprite")
		assert_object(h_sprite).is_not_null()
		if h_sprite != null:
			assert_str(str(h_sprite.SpriteName)).is_equal("NPC_116")
			assert_int(int(h_sprite.TotalFrames)).is_equal(6)
		hungry.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		hungry.ResetAi002StateForTest()
		hungry.SetAi002VelocityForTest(Vector3(-1.0, 0.0, 0.0))
		hungry.SetAi002HeadingForTest(1.0, 0.0)
		hungry.AdvanceAi002ForTest(1)
		assert_float(float(hungry.Ai002VelocityPx.x)).override_failure_message(
			"Hungry II reverse acceleration from -1 should be -0.7").is_equal_approx(-0.7, 0.001)

	# Pigron (170): AI_002 Pigron branch with 32 px horizontal gap gate.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("PigronCorruption", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var pigron: Node = _find_enemy("PigronCorruption")
	assert_object(pigron).override_failure_message("Failed to spawn PigronCorruption").is_not_null()
	if pigron != null:
		pigron.set_physics_process(false)
		assert_bool(bool(pigron.IsAi002)).is_true()
		assert_int(int(pigron.Ai002KindValue)).is_equal(3) # Pigron
		assert_int(int(pigron.Health.MaxHealth)).is_equal(210)
		assert_int(int(pigron.Health.Defense)).is_equal(16)
		var p_sprite = pigron.get_node_or_null("Hd2dSprite")
		assert_object(p_sprite).is_not_null()
		if p_sprite != null:
			assert_str(str(p_sprite.SpriteName)).is_equal("NPC_170")
			assert_int(int(p_sprite.TotalFrames)).is_equal(14)
		pigron.global_position = arena
		player.global_position = arena + Vector3(10.0, 0.0, 0.0)
		pigron.ResetAi002StateForTest()
		pigron.SetAi002VelocityForTest(Vector3.ZERO)
		pigron.SetAi002HeadingForTest(1.0, 0.0)
		pigron.AdvanceAi002ForTest(1)
		assert_float(float(pigron.Ai002VelocityPx.x)).override_failure_message(
			"Pigron horizontal accel should be 0.08").is_equal_approx(0.08, 0.001)
		# Target center is 25.6 px above < 39 px vertical gap -> no vertical accel.
		assert_float(float(pigron.Ai002VelocityPx.y)).is_equal_approx(0.0, 0.001)
		assert_bool(bool(pigron.Ai002NoTileCollide)).is_false()

		# Below the 32 px horizontal gap: no horizontal acceleration.
		player.global_position = pigron.global_position + Vector3(1.0, 0.0, 0.0)
		pigron.ResetAi002StateForTest()
		pigron.SetAi002VelocityForTest(Vector3.ZERO)
		pigron.SetAi002HeadingForTest(1.0, 0.0)
		pigron.AdvanceAi002ForTest(1)
		assert_float(float(pigron.Ai002VelocityPx.x)).is_equal_approx(0.0, 0.001)

	await Helper.dispose_world(self, world)
