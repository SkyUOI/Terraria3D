extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_orb() -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_574":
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

func test_ai097_nebula_brain_orb_spawn_teleport_and_vanish() -> void:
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
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_574.png")).override_failure_message(
		"missing vanilla Projectile_574.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	var brain = world.SpawnManager.SpawnLunarEnemy("NebulaBrain", arena, "NebulaPillar")
	assert_object(brain).override_failure_message("Failed to spawn NebulaBrain").is_not_null()
	if brain == null:
		await Helper.dispose_world(self, world)
		return
	brain.set_physics_process(false)
	assert_bool(bool(brain.IsAi097NebulaBrain)).is_true()
	assert_str(str(brain.TypeId)).is_equal("NebulaBrain")
	assert_str(str(brain.PillarTypeId)).is_equal("NebulaPillar")
	assert_int(int(brain.Health.MaxHealth)).is_equal(1300)
	assert_int(int(brain.Health.Defense)).is_equal(20)
	assert_int(int(brain.ContactDamage)).is_equal(75)
	var sprite = brain.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_420")
		assert_int(int(sprite.TotalFrames)).is_equal(6)

	# localAI2 59 -> 60 spawns one Projectile 574 orb.
	player.global_position = arena + Vector3(0.0, -0.8, 0.0)
	brain.global_position = arena
	brain.ResetLunarAi097StateForTest()
	brain.SetLunarAi097StateForTest(0.0, 0.0, 59.0, Vector3.ZERO, 1)
	brain.AdvanceLunarAi097ForTest(1)
	assert_float(float(brain.Ai097LocalAi2)).is_equal(60.0)
	assert_int(int(brain.Ai097OrbsSpawned)).override_failure_message(
		"localAI2=60 should spawn one Projectile 574 orb").is_equal(1)
	var orb: Node = _find_orb()
	assert_object(orb).override_failure_message("Projectile_574 orb not spawned").is_not_null()
	if orb != null:
		assert_int(int(orb.Damage)).is_equal(65)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(2)
		assert_bool(bool(orb.VanillaProjectile574)).override_failure_message(
			"Projectile 574 should run vanilla AI_102 follow/fire mode").is_true()
		assert_object(orb.ParentEntity).override_failure_message(
			"Projectile 574 must reference parent Nebula Brain 420").is_same(brain)
		assert_float(float(orb.HomingDelaySeconds)).is_equal_approx(0.0, 0.01)
		assert_float(float(orb.HomingTargetSpeed)).is_equal_approx(0.0, 0.05)
		assert_float(float(orb.HomingTurnRatePerSecond)).is_equal_approx(0.0, 0.1)
		assert_bool(bool(orb.DisableTerrainCollision)).is_true()
		assert_float(orb.Velocity.length()).is_greater(0.0)
		assert_float(orb.Velocity.y).is_less_equal(0.0001)

	# ai0 479 -> 480 schedules a teleport; next runtime tick applies it.
	player.global_position = arena + Vector3(0.0, -0.8, 0.0)
	brain.global_position = arena + Vector3(2.0, 0.0, 0.0)
	brain.SetLunarAi097StateForTest(479.0, 0.0, 180.0, Vector3.ZERO, 1)
	var before_tp: Vector3 = brain.global_position
	brain.AdvanceLunarAi097ForTest(1)
	assert_int(int(brain.Ai097TeleportsScheduled)).override_failure_message(
		"Nebula Brain should schedule teleport at ai0=480").is_equal(1)
	assert_int(int(brain.Ai097TeleportsPerformed)).is_equal(0)
	brain.AdvanceLunarAi097ForTest(1)
	assert_int(int(brain.Ai097TeleportsPerformed)).override_failure_message(
		"Nebula Brain should perform scheduled teleport next tick").is_equal(1)
	assert_float(brain.global_position.distance_to(before_tp)).is_greater(0.2)

	# ai1=1 vanish fade lasts 3 ticks then queues free.
	brain.SetLunarAi097StateForTest(0.0, 1.0, 180.0, Vector3.ZERO, 1)
	brain.AdvanceLunarAi097ForTest(2)
	assert_bool(brain.is_queued_for_deletion()).is_false()
	brain.AdvanceLunarAi097ForTest(1)
	assert_bool(brain.is_queued_for_deletion()).override_failure_message(
		"ai1=1 vanish should despawn after 3 ticks").is_true()
	assert_int(int(brain.Ai097Despawns)).is_equal(1)

	await _free_combat()
	await Helper.dispose_world(self, world)
