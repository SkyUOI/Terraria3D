extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	await _clear_enemies()
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
	await get_tree().process_frame
	var enemy = _find_enemy(type_id)
	if enemy != null:
		enemy.set_physics_process(false)
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
	return enemy

func test_difficulty_scaled_registry_enemies_match_vanilla() -> void:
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.SetHardmodeForTest(false)

	world.SetWorldDifficulty("Journey")
	var journey_slime = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(journey_slime).is_not_null()
	if journey_slime != null:
		assert_int(int(journey_slime.Health.MaxHealth)).is_equal(7)
		assert_int(int(journey_slime.Health.Defense)).is_equal(0)
		assert_int(int(journey_slime.ContactDamage)).is_equal(3)

	world.SetWorldDifficulty("Expert")
	var expert_slime = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(expert_slime).is_not_null()
	if expert_slime != null:
		assert_int(int(expert_slime.Health.MaxHealth)).is_equal(28)
		assert_int(int(expert_slime.Health.Defense)).is_equal(0)
		assert_int(int(expert_slime.ContactDamage)).is_equal(12)

	world.SetWorldDifficulty("Expert")
	world.SetHardmodeForTest(true)
	var hardmode_zombie = await _spawn_enemy(world, player, "Zombie")
	assert_object(hardmode_zombie).is_not_null()
	if hardmode_zombie != null:
		assert_int(int(hardmode_zombie.Health.MaxHealth)).is_equal(198)
		assert_int(int(hardmode_zombie.Health.Defense)).is_equal(12)
		assert_int(int(hardmode_zombie.ContactDamage)).is_equal(50)
	world.SetHardmodeForTest(false)

	world.SetWorldDifficulty("Master")
	var master_slime = await _spawn_enemy(world, player, "BlueSlime")
	assert_object(master_slime).is_not_null()
	if master_slime != null:
		assert_int(int(master_slime.Health.MaxHealth)).is_equal(75)
		assert_int(int(master_slime.Health.Defense)).is_equal(2)
		assert_int(int(master_slime.ContactDamage)).is_equal(21)

	world.SetWorldDifficulty("Legendary")
	var legendary_zombie = await _spawn_enemy(world, player, "Zombie")
	assert_object(legendary_zombie).is_not_null()
	if legendary_zombie != null:
		assert_int(int(legendary_zombie.Health.MaxHealth)).is_equal(180)
		assert_int(int(legendary_zombie.Health.Defense)).is_equal(6)
		assert_int(int(legendary_zombie.ContactDamage)).is_equal(74)

	# Town NPCs stay unscaled even in Master.
	world.SetWorldDifficulty("Master")
	var guide: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Guide":
			guide = npc
			break
	assert_object(guide).is_not_null()
	if guide != null:
		assert_int(int(guide.Health.MaxHealth)).is_equal(250)
		assert_int(int(guide.Health.Defense)).is_equal(30)

	await _clear_enemies()
	await Helper.dispose_world(self, world)
