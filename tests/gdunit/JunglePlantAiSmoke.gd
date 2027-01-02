extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-MANEATER-SNATCHER-AI013-PLANT (NPC 43 / 56):
# anchored noGravity/noTileCollide plant head pulls toward the player within reach
# and springs back when the player crosses to the other side; Snatcher uses the same
# AI_013 with 150 px reach / 2 px/tick speed clamp.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_man_eater_and_snatcher_ai013_anchored_pull() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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
	world.SpawnManager.SpawnMinion("ManEater", player.global_position + Vector3(3.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var plant: Node = _find_enemy(world, "ManEater")
	assert_object(plant).is_not_null()
	if plant == null:
		await Helper.dispose_world(self, world)
		return
	plant.set_physics_process(false)
	assert_bool(bool(plant.IsJunglePlant)).is_true()
	assert_bool(bool(plant.IsManEater)).is_true()
	assert_int(int(plant.Health.MaxHealth)).is_equal(110)
	assert_int(int(plant.Health.Defense)).is_equal(10)
	assert_int(int(plant.ContactDamage)).is_equal(34)

	# Player within 250 px to the right: first tick accelerates at 0.035 px/tick +X.
	player.global_position = plant.global_position + Vector3(6.0, -0.2, 0.0)
	plant.ResetJunglePlantForTest()
	var anchor: Vector3 = plant.global_position
	plant.AdvanceJunglePlantForTest(1)
	var velocity: Vector3 = plant.JunglePlantVelocityPxPerTick
	assert_float(float(plant.JunglePlantPhase)).is_equal_approx(1.0, 0.0001)
	assert_float(float(velocity.x)).override_failure_message(
		"First plant tick should accelerate +X at 0.035 px/tick").is_equal_approx(0.035, 0.0001)
	assert_bool(plant.global_position.x > anchor.x).is_true()

	# Continue pulling toward the player and observe spring velocity growth.
	plant.AdvanceJunglePlantForTest(30)
	assert_float(float(plant.JunglePlantVelocityPxPerTick.x)).is_greater(0.5)
	assert_bool(plant.global_position.x > anchor.x + 0.05).is_true()

	# Move the player to the opposite side: the plant springs back across its anchor.
	player.global_position = plant.global_position + Vector3(-6.0, -0.2, 0.0)
	plant.AdvanceJunglePlantForTest(120)
	assert_float(float(plant.JunglePlantVelocityPxPerTick.x)).is_less(0.0)
	assert_bool(plant.global_position.x < anchor.x).override_failure_message(
		"Plant head should spring back to the opposite side of its anchor").is_true()

	# Snatcher uses the same AI_013 with 150 px reach / 2 px/tick clamp.
	world.SpawnManager.SpawnMinion("Snatcher", player.global_position + Vector3(3.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var snatcher: Node = _find_enemy(world, "Snatcher")
	assert_object(snatcher).is_not_null()
	if snatcher != null:
		snatcher.set_physics_process(false)
		assert_bool(bool(snatcher.IsJunglePlant)).is_true()
		assert_bool(bool(snatcher.IsManEater)).is_false()
		assert_int(int(snatcher.Health.MaxHealth)).is_equal(60)
		assert_int(int(snatcher.ContactDamage)).is_equal(25)
		player.global_position = snatcher.global_position + Vector3(10.0, -0.2, 0.0)
		snatcher.ResetJunglePlantForTest()
		snatcher.AdvanceJunglePlantForTest(100)
		assert_float(float(snatcher.JunglePlantVelocityPxPerTick.x)).override_failure_message(
			"Snatcher speed should clamp at 2 px/tick").is_equal_approx(2.0, 0.001)

	# Clear plants before Clinger / Angry Trapper checks.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	# Raise the player clear of natural terrain so the vanilla Clinger firing
	# gate (SolidCollision + CanHit LOS + firing distance) is satisfied.
	player.global_position += Vector3(0.0, 8.0, 0.0)
	# Clinger: 175 px reach, Vile Spit (Projectile_96) every 120 ticks, justHit resets timer.
	world.SpawnManager.SpawnMinion("Clinger", player.global_position + Vector3(4.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var clinger: Node = _find_enemy(world, "Clinger")
	assert_object(clinger).is_not_null()
	if clinger != null:
		clinger.set_physics_process(false)
		assert_bool(bool(clinger.IsJunglePlant)).is_true()
		assert_int(int(clinger.Health.MaxHealth)).is_equal(320)
		assert_int(int(clinger.Health.Defense)).is_equal(30)
		assert_int(int(clinger.ContactDamage)).is_equal(70)
		player.global_position = clinger.global_position + Vector3(4.0, -0.2, 0.0)
		clinger.ResetJunglePlantForTest()
		clinger.AdvanceJunglePlantForTest(119)
		assert_int(int(clinger.JunglePlantShotsFired)).is_equal(0)
		assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(119.0, 0.001)
		clinger.AdvanceJunglePlantForTest(1)
		assert_int(int(clinger.JunglePlantShotsFired)).override_failure_message(
			"Clinger should fire Vile Spit on localAI[0] == 120").is_equal(1)
		assert_float(float(clinger.JunglePlantShotCounter)).is_equal_approx(0.0, 0.001)
		# SpawnHostileProjectile adds the node synchronously; inspect before a delayed
		# process frame can let physics ticks carry it to the nearby player.
		var spice_projectiles := get_tree().get_nodes_in_group("boss_projectile")
		assert_int(spice_projectiles.size()).is_equal(1)
		if spice_projectiles.size() > 0:
			assert_str(str(spice_projectiles[0].SpriteName)).is_equal("Projectile_96")
		clinger.SetJunglePlantShotCounterForTest(50.0)
		clinger.OnDamage(1, Vector3(1.0, 0.0, 0.0), 0.0)
		assert_float(float(clinger.JunglePlantShotCounter)).override_failure_message(
			"justHit should clear Clinger localAI[0]").is_equal_approx(0.0, 0.001)

	# Angry Trapper: 500 px reach, 0.05 accel, 4 px/tick max speed.
	world.SpawnManager.SpawnMinion("AngryTrapper", player.global_position + Vector3(3.0, 0.2, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var trapper: Node = _find_enemy(world, "AngryTrapper")
	assert_object(trapper).is_not_null()
	if trapper != null:
		trapper.set_physics_process(false)
		assert_bool(bool(trapper.IsJunglePlant)).is_true()
		assert_int(int(trapper.Health.MaxHealth)).is_equal(300)
		assert_int(int(trapper.Health.Defense)).is_equal(30)
		assert_int(int(trapper.ContactDamage)).is_equal(100)
		player.global_position = trapper.global_position + Vector3(20.0, -0.2, 0.0)
		trapper.ResetJunglePlantForTest()
		trapper.AdvanceJunglePlantForTest(1)
		assert_float(float(trapper.JunglePlantVelocityPxPerTick.x)).override_failure_message(
			"Angry Trapper acceleration should be 0.05 px/tick").is_equal_approx(0.05, 0.0001)
		trapper.ResetJunglePlantForTest()
		trapper.AdvanceJunglePlantForTest(100)
		assert_float(float(trapper.JunglePlantVelocityPxPerTick.x)).override_failure_message(
			"Angry Trapper speed should clamp at 4 px/tick").is_equal_approx(4.0, 0.001)

	await Helper.dispose_world(self, world)
