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

func test_eater_of_souls_and_crimera_ai005() -> void:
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
	world.SpawnManager.SpawnMinion("EaterOfSouls", player.global_position + Vector3(0.0, 40.0, 0.0))
	var eater: Node = _find_enemy("EaterOfSouls")
	assert_object(eater).override_failure_message("Failed to spawn EaterOfSouls").is_not_null()
	if eater == null:
		await Helper.dispose_world(self, world)
		return
	eater.set_physics_process(false)
	assert_bool(bool(eater.IsEaterOfSouls)).is_true()
	assert_bool(bool(eater.IsEaterOfSoulsType)).is_true()
	assert_bool(bool(eater.IsFlying)).is_true()
	assert_int(int(eater.Health.MaxHealth)).is_equal(40)
	assert_int(int(eater.Health.Defense)).is_equal(8)
	assert_int(int(eater.ContactDamage)).is_equal(22)
	var sprite = eater.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("EaterOfSouls missing Hd2dSprite").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_6")
		assert_int(int(sprite.TotalFrames)).is_equal(2)
	var ai_node = eater.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Open-air chase: 120 ticks accelerate toward far target, wobble phase advances, speed capped.
	eater.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
	player.global_position = eater.global_position + Vector3(20.0, 0.0, 0.0)
	eater.ResetEaterOfSoulsStateForTest()
	var distance_before: float = eater.global_position.distance_to(player.global_position)
	eater.AdvanceEaterOfSoulsForTest(120)
	var distance_after: float = eater.global_position.distance_to(player.global_position)
	assert_float(float(eater.EaterOfSoulsPhase)).override_failure_message(
		"AI_005 wobble phase should advance above 100px").is_equal(120.0)
	var velocity_px: Vector3 = eater.EaterOfSoulsVelocityPx
	assert_float(velocity_px.length()).override_failure_message(
		"AI_005 speed must stay near 4 px/tick, got %f" % velocity_px.length()).is_between(0.5, 4.3)
	assert_bool(distance_after < distance_before).override_failure_message(
		"Eater of Souls should fly toward the player").is_true()
	assert_bool(velocity_px.x > 0.0).is_true()

	# Knockback is absorbed into AI velocity.
	eater.SetEaterOfSoulsVelocityForTest(Vector3.ZERO)
	eater.ResetEaterOfSoulsStateForTest()
	eater.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	var after_hit: Vector3 = eater.EaterOfSoulsVelocityPx
	assert_bool(after_hit.length() > 0.01).override_failure_message(
		"EaterOfSouls knockback should fold into AI velocity").is_true()

	# Crimera shares AI_005 with NPC 173 sprite/stats and no expert accel branch.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Crimera", player.global_position + Vector3(0.0, 40.0, 0.0))
	var crimera: Node = _find_enemy("Crimera")
	assert_object(crimera).override_failure_message("Failed to spawn Crimera").is_not_null()
	if crimera != null:
		crimera.set_physics_process(false)
		assert_bool(bool(crimera.IsEaterOfSouls)).is_true()
		assert_bool(bool(crimera.IsEaterOfSoulsType)).is_false()
		assert_int(int(crimera.Health.MaxHealth)).is_equal(40)
		assert_int(int(crimera.Health.Defense)).is_equal(8)
		assert_int(int(crimera.ContactDamage)).is_equal(22)
		var crimera_sprite = crimera.get_node_or_null("Hd2dSprite")
		assert_object(crimera_sprite).is_not_null()
		if crimera_sprite != null:
			assert_str(str(crimera_sprite.SpriteName)).is_equal("NPC_173")
			assert_int(int(crimera_sprite.TotalFrames)).is_equal(2)

	await Helper.dispose_world(self, world)
