extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.625

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _place(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func test_pirate_deckhand_212_and_corsair_213_ai003_melee() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 10, fy - 1, cz - 7), Vector3i(cx + 10, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y

	var events = world.WorldEvents
	events.StartPirateInvasion()
	assert_str(str(events.ActiveInvasion)).is_equal("PirateInvasion")
	player.global_position = Vector3(base_x + 4.0, floor_y + 1.2, base_z)

	var deckhand = events.SpawnPirateEnemyForTest(212,
		Vector3(base_x - 1.0, floor_y + 1.0, base_z))
	assert_object(deckhand).override_failure_message("Failed to spawn Deckhand 212").is_not_null()
	if deckhand == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame
	deckhand.set_physics_process(false)
	assert_str(str(deckhand.TypeId)).is_equal("PirateEnemy_212")
	assert_int(int(deckhand.NpcId)).is_equal(212)
	assert_int(int(deckhand.Health.MaxHealth)).is_equal(300)
	assert_int(int(deckhand.Health.Defense)).is_equal(17)
	assert_int(int(deckhand.ContactDamage)).is_equal(35)
	assert_bool(bool(deckhand.IsAi003Fighter)).override_failure_message(
		"Deckhand 212 should use AI_003 fighter runtime").is_true()
	assert_float(float(deckhand.Ai003BaseMaxSpeedPx)).is_equal_approx(2.0, 0.001)
	assert_bool(bool(deckhand.Ai003DoorPushAllowed)).is_true()
	assert_bool(bool(deckhand.Ai003DayDiscouragedImmune)).is_false()
	assert_bool(bool(deckhand.Ai003PirateInvasionDayExempt)).is_true()
	assert_bool(bool(deckhand.Ai003HasLamiaSteering)).is_false()
	var d_sprite = deckhand.get_node_or_null("Hd2dSprite")
	assert_object(d_sprite).is_not_null()
	if d_sprite != null:
		assert_str(str(d_sprite.SpriteName)).is_equal("NPC_212")
		assert_int(int(d_sprite.TotalFrames)).is_equal(16)
	_place(deckhand, base_x - 1.0, base_z, floor_y, Vector3.RIGHT)
	var deck_start: float = deckhand.global_position.x
	deckhand.AdvanceAi003FighterForTest(30)
	assert_float(deckhand.global_position.x).is_greater(deck_start + 0.2)

	var corsair = events.SpawnPirateEnemyForTest(213,
		Vector3(base_x - 1.0, floor_y + 1.0, base_z + 1.5))
	assert_object(corsair).override_failure_message("Failed to spawn Corsair 213").is_not_null()
	if corsair != null:
		await get_tree().process_frame
		corsair.set_physics_process(false)
		assert_str(str(corsair.TypeId)).is_equal("PirateEnemy_213")
		assert_int(int(corsair.NpcId)).is_equal(213)
		assert_int(int(corsair.Health.MaxHealth)).is_equal(450)
		assert_int(int(corsair.Health.Defense)).is_equal(22)
		assert_int(int(corsair.ContactDamage)).is_equal(50)
		assert_bool(bool(corsair.IsAi003Fighter)).is_true()
		assert_float(float(corsair.Ai003BaseMaxSpeedPx)).is_equal_approx(3.0, 0.001)
		assert_bool(bool(corsair.Ai003DoorPushAllowed)).is_true()
		assert_bool(bool(corsair.Ai003PirateInvasionDayExempt)).is_true()
		assert_bool(bool(corsair.Ai003HasLamiaSteering)).is_true()
		var c_sprite = corsair.get_node_or_null("Hd2dSprite")
		assert_object(c_sprite).is_not_null()
		if c_sprite != null:
			assert_str(str(c_sprite.SpriteName)).is_equal("NPC_213")
			assert_int(int(c_sprite.TotalFrames)).is_equal(16)
		_place(corsair, base_x - 1.0, base_z + 1.5, floor_y, Vector3.RIGHT)
		var cor_start: float = corsair.global_position.x
		corsair.AdvanceAi003FighterForTest(30)
		assert_float(corsair.global_position.x).is_greater(cor_start + 0.2)

	await Helper.dispose_world(self, world)
