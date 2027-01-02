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

func test_herpling_derpling_and_chattering_teeth_ai041() -> void:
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
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	# Herpling (174): 220 HP / 26 DEF / 65 DMG, 5-frame sprite, normal hop.
	world.SpawnManager.SpawnMinion("Herpling", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var herpling: Node = _find_enemy("Herpling")
	assert_object(herpling).override_failure_message("Failed to spawn Herpling").is_not_null()
	if herpling == null:
		await Helper.dispose_world(self, world)
		return
	herpling.set_physics_process(false)
	assert_bool(bool(herpling.IsAi041)).is_true()
	assert_bool(bool(herpling.IsAi041Derpling)).is_false()
	assert_bool(bool(herpling.IsAi041Chattering)).is_false()
	assert_bool(bool(herpling.IsFlying)).is_false()
	assert_int(int(herpling.Health.MaxHealth)).is_equal(220)
	assert_int(int(herpling.Health.Defense)).is_equal(26)
	assert_int(int(herpling.ContactDamage)).is_equal(65)
	var h_sprite = herpling.get_node_or_null("Hd2dSprite")
	assert_object(h_sprite).is_not_null()
	if h_sprite != null:
		assert_str(str(h_sprite.SpriteName)).is_equal("NPC_174")
		assert_int(int(h_sprite.TotalFrames)).is_equal(5)
	var h_ai = herpling.get_node_or_null("Ai")
	if h_ai != null:
		assert_bool(h_ai.is_physics_processing()).is_false()

	# Force normal hop: JumpTimer 0, Cooldown 1, target 4 world units right.
	herpling.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	herpling.ResetAi041StateForTest()
	herpling.SetAi041VelocityForTest(Vector3.ZERO)
	herpling.SetAi041HeadingForTest(1.0, 0.0)
	herpling.SetAi041StateForTest(0.0, 0, 1.0)
	herpling.AdvanceAi041ForTest(1)
	assert_float(float(herpling.Ai041JumpTimer)).is_equal(-120.0)
	assert_int(int(herpling.Ai041JumpCycle)).is_equal(1)
	var h_vel: Vector3 = herpling.Ai041VelocityPx
	assert_float(h_vel.x).override_failure_message(
		"Herpling normal hop should keep +5 px/tick toward target, got %.3f" % h_vel.x).is_between(4.5, 5.1)
	assert_float(h_vel.y).override_failure_message(
		"Herpling normal hop vertical after gravity should be 4.7, got %.3f" % h_vel.y).is_between(4.4, 5.0)

	# Knockback folds into AI_041 velocity.
	herpling.ResetAi041StateForTest()
	herpling.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_float(float(herpling.Ai041VelocityPx.length())).override_failure_message(
		"Herpling knockback should fold into AI velocity").is_greater(0.01)

	# Derpling (177): 300 HP / 26 DEF / 80 DMG, 3-frame sprite, big hop at cycle 2.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Derpling", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var derpling: Node = _find_enemy("Derpling")
	assert_object(derpling).override_failure_message("Failed to spawn Derpling").is_not_null()
	if derpling != null:
		derpling.set_physics_process(false)
		assert_bool(bool(derpling.IsAi041)).is_true()
		assert_bool(bool(derpling.IsAi041Derpling)).is_true()
		assert_bool(bool(derpling.IsAi041Chattering)).is_false()
		assert_bool(bool(derpling.IsFlying)).is_false()
		assert_int(int(derpling.Health.MaxHealth)).is_equal(300)
		assert_int(int(derpling.Health.Defense)).is_equal(26)
		assert_int(int(derpling.ContactDamage)).is_equal(80)
		var d_sprite = derpling.get_node_or_null("Hd2dSprite")
		assert_object(d_sprite).is_not_null()
		if d_sprite != null:
			assert_str(str(d_sprite.SpriteName)).is_equal("NPC_177")
			assert_int(int(d_sprite.TotalFrames)).is_equal(3)
		derpling.global_position = arena
		player.global_position = arena + Vector3(10.0, 0.0, 0.0)
		derpling.ResetAi041StateForTest()
		derpling.SetAi041VelocityForTest(Vector3.ZERO)
		derpling.SetAi041HeadingForTest(1.0, 0.0)
		derpling.SetAi041StateForTest(0.0, 2, 1.0)
		derpling.AdvanceAi041ForTest(1)
		assert_float(float(derpling.Ai041JumpTimer)).is_equal(-200.0)
		assert_int(int(derpling.Ai041JumpCycle)).is_equal(0)
		assert_bool(bool(derpling.Ai041HasJumpAnchor)).override_failure_message(
			"Derpling special hop should set ai[3] jump anchor").is_true()
		var d_vel: Vector3 = derpling.Ai041VelocityPx
		var d_dist: float = (derpling.global_position - player.global_position).length()
		# 10 world units = 320 px, within 200..350 -> +1 extra => X=3, Y=11.2.
		assert_float(d_vel.y).override_failure_message(
			"Derpling big hop after gravity should be 11.2, got %.3f" % d_vel.y).is_between(10.8, 11.5)
		assert_float(d_vel.x).override_failure_message(
			"Derpling big hop in 200..350 px range should be 3 px/tick, got %.3f" % d_vel.x).is_between(2.5, 3.1)

	# Chattering Teeth Bomb (378): 200 HP / 30 DEF / 120 DMG, 4-frame sprite, self-destruct.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("ChatteringTeethBomb", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var bomb: Node = _find_enemy("ChatteringTeethBomb")
	assert_object(bomb).override_failure_message("Failed to spawn ChatteringTeethBomb").is_not_null()
	if bomb == null:
		await Helper.dispose_world(self, world)
		return
	bomb.set_physics_process(false)
	assert_bool(bool(bomb.IsAi041)).is_true()
	assert_bool(bool(bomb.IsAi041Chattering)).is_true()
	assert_bool(bool(bomb.IsAi041Derpling)).is_false()
	assert_int(int(bomb.Health.MaxHealth)).is_equal(200)
	assert_int(int(bomb.Health.Defense)).is_equal(30)
	assert_int(int(bomb.ContactDamage)).is_equal(120)
	var b_sprite = bomb.get_node_or_null("Hd2dSprite")
	assert_object(b_sprite).is_not_null()
	if b_sprite != null:
		assert_str(str(b_sprite.SpriteName)).is_equal("NPC_378")
		assert_int(int(b_sprite.TotalFrames)).is_equal(4)

	# Nose dust (NPC.cs 25207-25218): deterministic 1/3 roll hook, far (>64 px).
	bomb.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	bomb.ResetAi041StateForTest()
	bomb.Ai041NoseDustRollOverride = 0
	bomb.AdvanceAi041ForTest(1)
	assert_int(int(bomb.Ai041NoseDustSpawned)).override_failure_message(
		"Chattering Teeth Bomb nose dust should spawn when roll hits").is_equal(1)

	bomb.global_position = arena
	player.global_position = arena + Vector3(1.0, 0.0, 0.0)
	player.Health = 100000
	player.Godmode = false
	bomb.ResetAi041StateForTest()
	bomb.AdvanceAi041ForTest(1)
	assert_int(int(bomb.Ai041JumpCycle)).override_failure_message(
		"Chattering Teeth Bomb should arm within 64 px").is_equal(5)
	assert_float(float(bomb.Ai041Cooldown)).is_equal(10.0)
	assert_bool(bool(bomb.Ai041Invulnerable)).is_false()
	var health_before: int = int(player.Health)
	bomb.AdvanceAi041ForTest(1)
	assert_float(float(bomb.Ai041Cooldown)).is_equal(9.0)
	assert_bool(bool(bomb.Ai041Invulnerable)).is_true()
	assert_bool(bool(bomb.DamageImmune)).is_true()
	assert_bool(bool(bomb.Ai041Finished)).is_false()
	assert_int(int(player.Health)).override_failure_message(
		"Expanded 160 px bomb box should damage nearby player").is_less(health_before)
	assert_int(int(bomb.Ai041BlastDustTicks)).override_failure_message(
		"Armed ai[2]==9 blast tick should spawn dust 31/6 bursts").is_equal(1)
	assert_int(int(bomb.Ai041ExplosionSoundsPlayed)).override_failure_message(
		"Armed ai[2]==9 blast tick should play Item14 sound once").is_equal(1)
	# Invulnerable during the 9-tick fuse.
	var bomb_hp: int = int(bomb.Health.CurrentHealth)
	bomb.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(bomb.Health.CurrentHealth)).override_failure_message(
		"Vanilla dontTakeDamage should ignore hits during blast").is_equal(bomb_hp)
	# 8 more countdown ticks => ai[2] 9 -> 1 and life = -1 (finished/freed).
	bomb.AdvanceAi041ForTest(8)
	assert_int(int(bomb.Ai041BlastDustTicks)).override_failure_message(
		"Blast dust should also run at ai[2]==8 and stop at <=7").is_equal(2)
	assert_int(int(bomb.Ai041ExplosionSoundsPlayed)).is_equal(1)
	assert_bool(bool(bomb.Ai041Finished)).override_failure_message(
		"Bomb should finish after the 9-tick fuse").is_true()
	assert_bool(bomb.is_queued_for_deletion()).override_failure_message(
		"Finished bomb should queue free without loot death").is_true()

	await Helper.dispose_world(self, world)
