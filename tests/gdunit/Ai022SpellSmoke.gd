extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_hazard(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and str(node.get("SpriteName")) == sprite_name:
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

func test_gastropod_ice_elemental_and_ichor_sticker_ai022_casters() -> void:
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
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	# Gastropod (122): 220 HP / 22 DEF / 60 DMG, 11-frame sprite, 8-tile scan.
	world.SpawnManager.SpawnMinion("Gastropod", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var gastro: Node = _find_enemy("Gastropod")
	assert_object(gastro).override_failure_message("Failed to spawn Gastropod").is_not_null()
	if gastro == null:
		await Helper.dispose_world(self, world)
		return
	gastro.set_physics_process(false)
	assert_bool(bool(gastro.IsAi022)).is_true()
	assert_int(int(gastro.Ai022KindValue)).is_equal(4)
	assert_bool(bool(gastro.Ai022NoTileCollide)).is_false()
	assert_int(int(gastro.Health.MaxHealth)).is_equal(220)
	assert_int(int(gastro.Health.Defense)).is_equal(22)
	assert_int(int(gastro.ContactDamage)).is_equal(60)
	var g_sprite = gastro.get_node_or_null("Hd2dSprite")
	assert_object(g_sprite).is_not_null()
	if g_sprite != null:
		assert_str(str(g_sprite.SpriteName)).is_equal("NPC_122")
		assert_int(int(g_sprite.TotalFrames)).is_equal(11)
	var g_ai = gastro.get_node_or_null("Ai")
	if g_ai != null:
		assert_bool(g_ai.is_physics_processing()).is_false()

	gastro.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	gastro.ResetAi022StateForTest()
	gastro.SetAi022CycleForTest(0.0)
	gastro.SetAi022AnchorForTest(arena)
	gastro.SetAi022VelocityForTest(Vector3.ZERO)
	gastro.SetAi022HeadingForTest(1.0, 0.0)
	gastro.SetAi022Ai3ForTest(0.0)
	gastro.SetAi022LocalAi1ForTest(120.0)
	gastro.AdvanceAi022ForTest(1)
	assert_float(float(gastro.Ai022Ai3)).override_failure_message(
		"Gastropod charge 121 should start ai[3]=1").is_equal(1.0)
	assert_float(float(gastro.Ai022LocalAi1)).is_equal(0.0)
	assert_int(int(gastro.Ai022ShotsFired)).is_equal(0)

	gastro.SetAi022Ai3ForTest(32.0)
	gastro.AdvanceAi022ForTest(1)
	assert_int(int(gastro.Ai022ShotsFired)).override_failure_message(
		"Gastropod ai[3]==32 should fire Projectile 84").is_equal(1)
	assert_str(str(gastro.Ai022LastShotSprite)).is_equal("Projectile_84")
	assert_int(int(gastro.Ai022LastShotDamage)).is_equal(25)
	var g_hazard: Node = _find_hazard("Projectile_84")
	assert_object(g_hazard).is_not_null()
	if g_hazard != null:
		assert_int(int(g_hazard.Damage)).is_equal(25)
		assert_float(float(g_hazard.LifeSeconds)).is_equal_approx(600.0 / 3.0 / 60.0, 0.01)
		var g_vel: Vector3 = g_hazard.Velocity
		var g_speed: float = g_vel.length()
		assert_float(g_speed).override_failure_message(
			"Projectile 84 effective speed 7*3 px/tick, got %f" % g_speed).is_equal_approx(21.0 * 0.03125 * 60.0, 0.5)

	# Ice Elemental (169): 200 HP / 20 DEF / 55 DMG, 4-frame sprite, 10-tile scan.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("IceElemental", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ice: Node = _find_enemy("IceElemental")
	assert_object(ice).override_failure_message("Failed to spawn IceElemental").is_not_null()
	if ice != null:
		ice.set_physics_process(false)
		assert_bool(bool(ice.IsAi022)).is_true()
		assert_int(int(ice.Ai022KindValue)).is_equal(5)
		assert_bool(bool(ice.Ai022NoTileCollide)).is_false()
		assert_int(int(ice.Health.MaxHealth)).is_equal(200)
		assert_int(int(ice.Health.Defense)).is_equal(20)
		assert_int(int(ice.ContactDamage)).is_equal(55)
		var i_sprite = ice.get_node_or_null("Hd2dSprite")
		assert_object(i_sprite).is_not_null()
		if i_sprite != null:
			assert_str(str(i_sprite.SpriteName)).is_equal("NPC_169")
			assert_int(int(i_sprite.TotalFrames)).is_equal(4)
		ice.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		ice.ResetAi022StateForTest()
		ice.SetAi022CycleForTest(0.0)
		ice.SetAi022AnchorForTest(arena)
		ice.SetAi022VelocityForTest(Vector3.ZERO)
		ice.SetAi022HeadingForTest(1.0, 0.0)
		ice.SetAi022Ai3ForTest(16.0)
		ice.AdvanceAi022ForTest(1)
		assert_int(int(ice.Ai022ShotsFired)).override_failure_message(
			"Ice Elemental ai[3]==16 should fire Projectile 128").is_equal(1)
		assert_str(str(ice.Ai022LastShotSprite)).is_equal("Projectile_128")
		assert_int(int(ice.Ai022LastShotDamage)).is_equal(45)
		var i_hazard: Node = _find_hazard("Projectile_128")
		assert_object(i_hazard).is_not_null()
		if i_hazard != null:
			assert_int(int(i_hazard.Damage)).is_equal(45)
			assert_int(int(i_hazard.HitDamageType)).is_equal(7) # DamageType.Cold
			assert_float(float(i_hazard.LifeSeconds)).is_equal_approx(60.0, 0.01)
			var i_vel: Vector3 = i_hazard.Velocity
			var i_speed: float = i_vel.length()
			assert_float(i_speed).is_equal_approx(5.0 * 0.03125 * 60.0, 0.3)

	# Ichor Sticker (268): 340 HP / 20 DEF / 55 DMG, 4-frame sprite, 6/12-tile scan.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("IchorSticker", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var ichor: Node = _find_enemy("IchorSticker")
	assert_object(ichor).override_failure_message("Failed to spawn IchorSticker").is_not_null()
	if ichor != null:
		ichor.set_physics_process(false)
		assert_bool(bool(ichor.IsAi022)).is_true()
		assert_int(int(ichor.Ai022KindValue)).is_equal(6)
		assert_bool(bool(ichor.Ai022NoTileCollide)).is_false()
		assert_int(int(ichor.Health.MaxHealth)).is_equal(340)
		assert_int(int(ichor.Health.Defense)).is_equal(20)
		assert_int(int(ichor.ContactDamage)).is_equal(55)
		var c_sprite = ichor.get_node_or_null("Hd2dSprite")
		assert_object(c_sprite).is_not_null()
		if c_sprite != null:
			assert_str(str(c_sprite.SpriteName)).is_equal("NPC_268")
			assert_int(int(c_sprite.TotalFrames)).is_equal(4)

		# Outside the 1820x1100 screen-space firing rectangle: timer resets, no shot.
		ichor.global_position = arena
		player.global_position = arena + Vector3(35.0, 0.0, 0.0) # 1120 px > 910
		ichor.ResetAi022StateForTest()
		ichor.SetAi022CycleForTest(0.0)
		ichor.SetAi022AnchorForTest(arena)
		ichor.SetAi022VelocityForTest(Vector3.ZERO)
		ichor.SetAi022Ai3ForTest(118.0)
		ichor.AdvanceAi022ForTest(1)
		assert_int(int(ichor.Ai022ShotsFired)).override_failure_message(
			"Ichor Sticker must not fire beyond firing distance").is_equal(0)
		assert_float(float(ichor.Ai022Ai3)).override_failure_message(
			"Threshold still resets ai[3] when out of range").is_equal(0.0)

		# In range: charge until 60+rand(60) threshold and fire Projectile 288.
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		ichor.ResetAi022StateForTest()
		ichor.SetAi022CycleForTest(0.0)
		ichor.SetAi022AnchorForTest(ichor.global_position)
		ichor.SetAi022VelocityForTest(Vector3.ZERO)
		ichor.SetAi022Ai3ForTest(59.0)
		for _i in range(80):
			ichor.AdvanceAi022ForTest(1)
			if int(ichor.Ai022ShotsFired) > 0:
				break
		assert_int(int(ichor.Ai022ShotsFired)).override_failure_message(
			"Ichor Sticker should fire within 80 ticks at worst-case threshold 119").is_equal(1)
		assert_str(str(ichor.Ai022LastShotSprite)).is_equal("Projectile_288")
		assert_int(int(ichor.Ai022LastShotDamage)).is_equal(40)
		var c_hazard: Node = _find_hazard("Projectile_288")
		assert_object(c_hazard).is_not_null()
		if c_hazard != null:
			assert_int(int(c_hazard.Damage)).is_equal(40)
			assert_float(float(c_hazard.ArcGravity)).is_equal_approx(0.075 * 3.0 * 0.03125 * 3600.0, 0.1)
			assert_float(float(c_hazard.LifeSeconds)).is_equal_approx(500.0 / 3.0 / 60.0, 0.02)
			var c_vel: Vector3 = c_hazard.Velocity
			var c_speed: float = c_vel.length()
			assert_float(c_speed).is_equal_approx(30.0 * 0.03125 * 60.0, 1.0)

	await Helper.dispose_world(self, world)
