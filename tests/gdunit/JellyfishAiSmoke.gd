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

func test_jellyfish_ai018_swim_charge_out_of_water_and_shock() -> void:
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
	world.SpawnManager.SpawnMinion("BlueJellyfish", player.global_position + Vector3(0.0, 40.0, 0.0))
	var jelly: Node = _find_enemy("BlueJellyfish")
	assert_object(jelly).override_failure_message("Failed to spawn BlueJellyfish").is_not_null()
	if jelly == null:
		await Helper.dispose_world(self, world)
		return
	jelly.set_physics_process(false)
	assert_bool(bool(jelly.IsJellyfish)).is_true()
	assert_int(int(jelly.JellyfishKind)).is_equal(1)
	assert_bool(bool(jelly.IsFlying)).is_true()
	assert_int(int(jelly.Health.MaxHealth)).is_equal(34)
	assert_int(int(jelly.Health.Defense)).is_equal(4)
	assert_int(int(jelly.ContactDamage)).is_equal(25)
	var sprite = jelly.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_63")
		assert_int(int(sprite.TotalFrames)).is_equal(7)
	var ai_node = jelly.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Water volume around jellyfish and wet player: first tick charges at 7 px/tick +X.
	var water_center: Vector3 = player.global_position + Vector3(0.0, 40.0, 0.0)
	world.FluidSystem.AddFluidBox("TestJellyWater", 1, water_center, Vector3(20.0, 10.0, 20.0))
	jelly.global_position = water_center
	player.global_position = water_center + Vector3(3.0, -0.8, 0.0)
	player.velocity = Vector3.ZERO
	jelly.ResetJellyfishStateForTest()
	jelly.SetJellyfishFacingForTest(1.0, 0.0)
	var start_x: float = jelly.global_position.x
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishChasingPlayer)).override_failure_message(
		"Wet player in line of sight should trigger charge").is_true()
	assert_float(float(jelly.JellyfishVelocityPx.x)).is_equal_approx(7.0, 0.001)
	assert_float(jelly.global_position.x - start_x).is_equal_approx(7.0 * 0.03125, 0.001)

	# Dry player: water drift +0.02/tick facing direction and vertical bob -0.01.
	player.global_position = water_center + Vector3(100.0, 0.0, 0.0)
	jelly.ResetJellyfishStateForTest()
	jelly.SetJellyfishFacingForTest(1.0, 0.0)
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishChasingPlayer)).is_false()
	assert_float(float(jelly.JellyfishVelocityPx.x)).is_equal_approx(0.02, 0.001)
	assert_float(float(jelly.JellyfishVelocityPx.y)).is_equal_approx(-0.01, 0.001)

	# Honey (type 3) is also wet in vanilla: drift and wet-player charge work there.
	var honey_center: Vector3 = water_center + Vector3(50.0, 0.0, 0.0)
	world.FluidSystem.AddFluidBox("TestJellyHoney", 3, honey_center, Vector3(20.0, 10.0, 20.0))
	jelly.global_position = honey_center
	player.global_position = honey_center + Vector3(100.0, 0.0, 0.0)
	jelly.ResetJellyfishStateForTest()
	jelly.SetJellyfishFacingForTest(1.0, 0.0)
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishChasingPlayer)).is_false()
	assert_float(float(jelly.JellyfishVelocityPx.x)).override_failure_message(
		"Honey wet drift should add +0.02/tick, not dry fall gravity").is_equal_approx(0.02, 0.001)
	assert_float(float(jelly.JellyfishVelocityPx.y)).is_equal_approx(-0.01, 0.001)
	player.global_position = honey_center + Vector3(3.0, -0.8, 0.0)
	jelly.ResetJellyfishStateForTest()
	jelly.SetJellyfishFacingForTest(1.0, 0.0)
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishChasingPlayer)).override_failure_message(
		"Player wet in honey should trigger Jellyfish charge").is_true()
	assert_float(float(jelly.JellyfishVelocityPx.x)).is_equal_approx(7.0, 0.001)

	# Outside water: gravity -0.2 down and BobDirection=1.
	jelly.global_position = water_center + Vector3(0.0, 100.0, 0.0)
	jelly.ResetJellyfishStateForTest()
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishChasingPlayer)).is_false()
	assert_float(float(jelly.JellyfishVelocityPx.y)).is_equal_approx(-0.2, 0.01)
	assert_int(int(jelly.JellyfishBobDirection)).is_equal(1)

	# Expert shock: armed in water -> DamageImmune, velocity frozen, hit ignored.
	world.SetWorldDifficulty("Expert")
	jelly.global_position = water_center
	player.global_position = water_center + Vector3(2.0, -0.8, 0.0)
	jelly.ResetJellyfishStateForTest()
	jelly.SetJellyfishStateForTest(0, Vector3.ZERO, true, 0.0)
	jelly.AdvanceJellyfishForTest(1)
	assert_bool(bool(jelly.JellyfishShockInvulnerable)).is_true()
	assert_bool(bool(jelly.DamageImmune)).is_true()
	assert_float(jelly.JellyfishVelocityPx.length()).is_equal(0.0)
	jelly.TakeDamage(5, Vector3.ZERO, 0.0, 0)
	assert_int(int(jelly.Health.CurrentHealth)).override_failure_message(
		"Expert shock state must block damage").is_equal(34)
	world.SetWorldDifficulty("Classic")

	# Other AI_018 variants: stats/sprite/kind mapping.
	var roster := [
		["PinkJellyfish", "NPC_64", 7, 2, 70, 6, 30],
		["GreenJellyfish", "NPC_103", 7, 3, 120, 30, 80],
		["BloodJelly", "NPC_242", 7, 4, 150, 20, 75],
		["Squid", "NPC_221", 8, 5, 30, 2, 20],
		["FungoFish", "NPC_256", 4, 6, 140, 20, 90],
	]
	for entry in roster:
		await _clear_entities()
		world.SpawnManager.SpawnMinion(str(entry[0]), player.global_position + Vector3(0.0, 40.0, 0.0))
		var mob: Node = _find_enemy(str(entry[0]))
		assert_object(mob).override_failure_message("Failed to spawn " + str(entry[0])).is_not_null()
		if mob == null:
			continue
		mob.set_physics_process(false)
		assert_bool(bool(mob.IsJellyfish)).is_true()
		assert_int(int(mob.JellyfishKind)).is_equal(int(entry[3]))
		assert_int(int(mob.Health.MaxHealth)).is_equal(int(entry[4]))
		assert_int(int(mob.Health.Defense)).is_equal(int(entry[5]))
		assert_int(int(mob.ContactDamage)).is_equal(int(entry[6]))
		var s = mob.get_node_or_null("Hd2dSprite")
		assert_object(s).is_not_null()
		if s != null:
			assert_str(str(s.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(s.TotalFrames)).is_equal(int(entry[2]))

	await Helper.dispose_world(self, world)
