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

func test_dungeon_spirit_ai056_homing() -> void:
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
	world.SpawnManager.SpawnMinion("DungeonSpirit", player.global_position + Vector3(0.0, 40.0, 0.0))
	var spirit: Node = _find_enemy("DungeonSpirit")
	assert_object(spirit).override_failure_message("Failed to spawn DungeonSpirit").is_not_null()
	if spirit == null:
		await Helper.dispose_world(self, world)
		return
	spirit.set_physics_process(false)
	assert_bool(bool(spirit.IsDungeonSpirit)).is_true()
	assert_bool(bool(spirit.IsFlying)).is_true()
	assert_int(int(spirit.get("collision_mask"))).is_equal(0)
	assert_int(int(spirit.Health.MaxHealth)).is_equal(200)
	assert_int(int(spirit.Health.Defense)).is_equal(30)
	assert_int(int(spirit.ContactDamage)).is_equal(70)
	var sprite = spirit.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("DungeonSpirit missing Hd2dSprite").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_288")
		assert_int(int(sprite.TotalFrames)).is_equal(3)
	var ai_node = spirit.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Far target on +X: first tick velocity = (12/101, 0, 0); after 500 ticks ~12 px/tick.
	spirit.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
	player.global_position = spirit.global_position + Vector3(300.0, -0.8, 0.0)
	player.velocity = Vector3.ZERO
	spirit.ResetDungeonSpiritStateForTest()
	var start_pos: Vector3 = spirit.global_position
	var distance_before: float = spirit.global_position.distance_to(player.global_position)
	spirit.AdvanceDungeonSpiritForTest(1)
	assert_float(float(spirit.DungeonSpiritVelocityPx.x)).is_equal_approx(12.0 / 101.0, 0.001)
	assert_float(float(spirit.DungeonSpiritVelocityPx.y)).is_equal_approx(0.0, 0.001)
	assert_float(float(spirit.DungeonSpiritRotationRadians)).is_equal_approx(-PI / 2.0, 0.01)
	var spirit_model = spirit.get_node_or_null("Enemy3dModel")
	assert_object(spirit_model).override_failure_message(
		"DungeonSpirit missing 3D model for AI_056 rotation").is_not_null()
	if spirit_model != null:
		assert_float(spirit_model.rotation.z).override_failure_message(
			"DungeonSpirit model roll should mirror -RotationRadians").is_equal_approx(PI / 2.0, 0.01)
	assert_float(spirit.global_position.x - start_pos.x).is_equal_approx(12.0 / 101.0 * 0.03125, 0.0001)
	spirit.AdvanceDungeonSpiritForTest(499)
	var velocity_px: Vector3 = spirit.DungeonSpiritVelocityPx
	assert_float(velocity_px.length()).override_failure_message(
		"AI_056 speed should converge near 12 px/tick").is_between(11.0, 12.001)
	assert_bool(velocity_px.x > 11.0).is_true()
	assert_float(spirit.global_position.distance_to(player.global_position)).is_less(distance_before - 50.0)

	# Per-tick vanilla dust 180: one noGravity puff per AI_056 tick.
	var dust_ticks_before = int(spirit.DungeonSpiritDustTicks)
	spirit.AdvanceDungeonSpiritWithDustForTest(1)
	assert_int(int(spirit.DungeonSpiritDustTicks)).is_equal(dust_ticks_before + 1)
	var dust_bursts = get_tree().get_nodes_in_group("dungeon_spirit_dust")
	assert_int(dust_bursts.size()).is_greater_equal(1)
	if dust_bursts.size() > 0:
		var burst = dust_bursts[dust_bursts.size() - 1]
		assert_int(int(burst.DustId)).is_equal(180)
		assert_bool(bool(burst.NoGravity)).is_true()
		assert_int(int(burst.PuffCount)).is_equal(1)

	# Knockback is folded into AI velocity state.
	spirit.ResetDungeonSpiritStateForTest()
	if spirit_model != null:
		assert_float(spirit_model.rotation.z).is_equal_approx(0.0, 0.001)
	spirit.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_bool(spirit.DungeonSpiritVelocityPx.length() > 0.01).override_failure_message(
		"DungeonSpirit knockback should fold into AI velocity").is_true()

	await Helper.dispose_world(self, world)
