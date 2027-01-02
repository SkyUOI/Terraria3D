extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_water_bolt_mimic_ai010_dormant_wake_and_water_sphere_summon() -> void:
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
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	world.SpawnManager.SpawnMinion("WaterBoltMimic", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var mimic: Node = _find_enemy("WaterBoltMimic")
	assert_object(mimic).override_failure_message("Failed to spawn WaterBoltMimic").is_not_null()
	if mimic == null:
		await Helper.dispose_world(self, world)
		return
	mimic.set_physics_process(false)
	assert_bool(bool(mimic.IsWaterBoltMimic)).is_true()
	assert_bool(bool(mimic.IsFlying)).is_true()
	assert_int(int(mimic.collision_mask)).is_equal(0)
	assert_int(int(mimic.Health.MaxHealth)).is_equal(60)
	assert_int(int(mimic.Health.Defense)).is_equal(4)
	assert_int(int(mimic.ContactDamage)).is_equal(20)
	var sprite = mimic.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_694")
		assert_int(int(sprite.TotalFrames)).is_equal(30)

	# Spawns dormant ai[3]==3; receives hit -> ai[3]=4 for 80 ticks -> active.
	# Vanilla AI_010 18424-18454: dormant/wake early-return before dontTakeDamage and
	# set knockBackResist 0 / 1; active sets knockBackResist 0.2 and immunity false.
	var health_node = mimic.get_node("Health")
	assert_float(float(mimic.WaterBoltMimicAi3)).override_failure_message(
		"Water Bolt Mimic must spawn dormant with ai[3]=3").is_equal(3.0)
	assert_bool(bool(mimic.DamageImmune)).is_false()
	# Dormant AI_010 tick applies knockBackResist 0 (resistance 1).
	mimic.AdvanceWaterBoltMimicForTest(1)
	assert_float(float(health_node.KnockbackResistance)).override_failure_message(
		"Dormant knockBackResist 0 => resistance 1").is_equal_approx(1.0, 0.001)
	mimic.TriggerWaterBoltMimicHitForTest()
	mimic.AdvanceWaterBoltMimicForTest(1)
	assert_float(float(mimic.WaterBoltMimicAi3)).is_equal(4.0)
	assert_bool(bool(mimic.DamageImmune)).override_failure_message(
		"Vanilla waking ai[3]=4 early-return is not damage immune").is_false()
	assert_float(float(health_node.KnockbackResistance)).override_failure_message(
		"Waking knockBackResist 1 => resistance 0").is_equal_approx(0.0, 0.001)
	assert_float(mimic.WaterBoltMimicVelocityPx.length()).is_equal(0.0)
	mimic.AdvanceWaterBoltMimicForTest(80)
	assert_float(float(mimic.WaterBoltMimicAi1)).is_equal_approx(80.0, 0.001)
	assert_float(float(mimic.WaterBoltMimicAi3)).is_equal(4.0)
	mimic.AdvanceWaterBoltMimicForTest(1)
	assert_float(float(mimic.WaterBoltMimicAi3)).override_failure_message(
		"After 80 wake ticks ai[3] should become active 0").is_equal(0.0)
	assert_float(float(mimic.WaterBoltMimicAi1)).is_equal(0.0)
	assert_bool(bool(mimic.DamageImmune)).is_false()
	assert_float(float(health_node.KnockbackResistance)).override_failure_message(
		"Active knockBackResist 0.2 => resistance 0.8").is_equal_approx(0.8, 0.001)

	# Player 400 px from attack center (+10 px down): only flag20 path -> ai3=1 at tick 121.
	player.global_position = mimic.global_position + Vector3(12.5, -1.1625, 0.0)
	mimic.ResetWaterBoltMimicStateForTest(false, 0.0, 0.0)
	mimic.AdvanceWaterBoltMimicForTest(121)
	assert_float(float(mimic.WaterBoltMimicAi3)).override_failure_message(
		"Windup 120 ticks should switch attack to ai[3]=1 weave").is_equal(1.0)
	assert_float(float(mimic.WaterBoltMimicAi2)).is_equal(0.0)
	assert_int(int(mimic.WaterBoltMimicWaterSpheresSpawned)).is_equal(0)
	mimic.AdvanceWaterBoltMimicForTest(16)
	assert_int(int(mimic.WaterBoltMimicWaterSpheresSpawned)).is_equal(0)
	mimic.AdvanceWaterBoltMimicForTest(1)
	assert_int(int(mimic.WaterBoltMimicWaterSpheresSpawned)).override_failure_message(
		"ai[2]==17 must spawn one NPC 33 WaterSphere").is_equal(1)
	assert_int(int(mimic.WaterBoltMimicCastSoundCount)).override_failure_message(
		"ai[2]==17 should play Item_8 cast sound").is_equal(1)
	var sphere_count := 0
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not enemy.is_queued_for_deletion() and str(enemy.TypeId) == "WaterSphere":
			sphere_count += 1
	assert_int(sphere_count).override_failure_message(
		"ai[2]==17 must spawn exactly one WaterSphere (vanilla NewNPC 33)").is_equal(1)
	var sphere: Node = _find_enemy("WaterSphere")
	assert_object(sphere).override_failure_message(
		"Water Bolt Mimic should spawn a WaterSphere enemy").is_not_null()
	if sphere != null:
		var expected: Vector3 = Vector3(mimic.global_position) + Vector3(0.0, -10.0 * 0.03125, 0.0)
		assert_float(sphere.global_position.distance_to(expected)).is_less(0.05)

	# Final state cleanup and world disposal.
	await _free_enemies()
	await Helper.dispose_world(self, world)
