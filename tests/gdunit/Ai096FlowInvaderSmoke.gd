extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_orb() -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_539":
			return node
	return null

func _free_combat() -> void:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai096_flow_invader_hover_steering_and_projectile_539_spawn() -> void:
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
	await _free_combat()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_539.png")).override_failure_message(
		"missing vanilla Projectile_539.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	var invader = world.SpawnManager.SpawnLunarEnemy("StardustFlowInvader", arena, "StardustPillar")
	assert_object(invader).override_failure_message("Failed to spawn StardustFlowInvader").is_not_null()
	if invader == null:
		await Helper.dispose_world(self, world)
		return
	invader.set_physics_process(false)
	assert_bool(bool(invader.IsAi096FlowInvader)).is_true()
	assert_str(str(invader.TypeId)).is_equal("StardustFlowInvader")
	assert_str(str(invader.PillarTypeId)).is_equal("StardustPillar")
	assert_int(int(invader.Health.MaxHealth)).is_equal(1500)
	assert_int(int(invader.Health.Defense)).is_equal(38)
	assert_int(int(invader.ContactDamage)).is_equal(70)
	var sprite = invader.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_407")
		assert_int(int(sprite.TotalFrames)).is_equal(5)

	# Player center 96 px right, same height: desired=(96,250,0) normalized*5,
	# first tick accelerates +0.15 X/Y, rotates +0.015, and fires at ai[0]=70.
	player.global_position = invader.global_position + Vector3(3.0, -0.8, 0.0)
	invader.ResetLunarAi096StateForTest()
	invader.SetLunarAi096StateForTest(69.0, Vector3.ZERO)
	var start: Vector3 = invader.global_position
	invader.AdvanceLunarAi096ForTest(1)
	assert_float(float(invader.Ai096Ai0)).is_equal(0.0)
	assert_int(int(invader.Ai096ProjectilesFired)).override_failure_message(
		"Flow Invader should fire one Projectile 539 at ai[0]=70").is_equal(1)
	assert_float(invader.Ai096VelocityPx.x).is_equal_approx(0.15, 0.002)
	assert_float(invader.Ai096VelocityPx.y).is_equal_approx(0.15, 0.002)
	assert_float(invader.Ai096VelocityPx.z).is_equal_approx(0.0, 0.002)
	assert_float(invader.Ai096RotationRadians).is_equal_approx(0.015, 0.002)
	assert_float(invader.global_position.x).is_greater(start.x)
	var orb: Node = _find_orb()
	assert_object(orb).override_failure_message("Projectile_539 orb not spawned").is_not_null()
	if orb != null:
		assert_int(int(orb.Damage)).is_equal(60)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(4)
		assert_bool(bool(orb.VanillaProjectile539)).override_failure_message(
			"Projectile 539 should run vanilla AI_102 parent-follow/launch mode").is_true()
		assert_object(orb.ParentEntity).override_failure_message(
			"Projectile 539 must reference parent NPC 407").is_same(invader)
		assert_float(float(orb.HomingDelaySeconds)).is_equal_approx(0.0, 0.01)
		assert_float(float(orb.HomingTargetSpeed)).is_equal_approx(0.0, 0.05)
		assert_float(float(orb.HomingTurnRatePerSecond)).is_equal_approx(0.0, 0.1)
		assert_float(float(orb.ArcGravity)).is_equal_approx(0.0, 0.0001)
		assert_float(orb.Velocity.length()).is_greater(0.0)
		assert_float(orb.Velocity.y).is_less_equal(0.0001)

	# Running 69 more ticks should not fire again until the 70-tick cycle completes.
	invader.AdvanceLunarAi096ForTest(69)
	assert_int(int(invader.Ai096ProjectilesFired)).is_equal(1)
	assert_float(float(invader.Ai096Ai0)).is_equal(69.0)

	await _free_combat()
	await Helper.dispose_world(self, world)
