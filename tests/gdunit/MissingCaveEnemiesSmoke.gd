extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROSTER := [
	["FireImp", "NPC_24", 10, 70, 16, 30],
	["CaveBat", "NPC_49", 5, 16, 2, 13],
	["Mimic", "NPC_85", 18, 500, 30, 80],
	["Medusa", "NPC_480", 25, 400, 20, 30],
	["GreekSkeleton", "NPC_481", 19, 70, 10, 22],
	["GraniteGolem", "NPC_482", 20, 110, 18, 30],
]

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_enemies() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_six_missing_cave_enemies_spawn_with_sprite_model_and_stats() -> void:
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
	await _clear_enemies()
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
	for entry in ROSTER:
		var type_id: String = str(entry[0])
		await _clear_enemies()
		world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(4.0, 14.0, 3.0))
		for _i in range(4):
			await get_tree().physics_frame
		var enemy: Node = _find_enemy(world, type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			type_id + " HP").is_equal(int(entry[3]))
		assert_int(int(enemy.Health.Defense)).override_failure_message(
			type_id + " DEF").is_equal(int(entry[4]))
		assert_int(int(enemy.ContactDamage)).override_failure_message(
			type_id + " DMG").is_equal(int(entry[5]))
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).override_failure_message(
				type_id + " sprite").is_equal(str(entry[1]))
			assert_int(int(sprite.TotalFrames)).override_failure_message(
				type_id + " frames").is_equal(int(entry[2]))
		# Clean baseline predates packed enemy .scn models; assert attachment when present.
		if ResourceLoader.exists("res://src/entities/enemies/models/%s.scn" % type_id):
			assert_object(enemy.get_node_or_null("Enemy3dModel")).override_failure_message(
				type_id + " missing Enemy3dModel").is_not_null()

	await Helper.dispose_world(self, world)
