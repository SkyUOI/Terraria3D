extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROSTER := [
	["Skeleton", "NPC_21", 15, 60, 8, 20],
	["Hornet", "NPC_42", 3, 48, 12, 26],
	["Piranha", "NPC_58", 6, 30, 2, 25],
	["BlueJellyfish", "NPC_63", 7, 34, 4, 25],
	["Shark", "NPC_65", 4, 300, 2, 40],
	["Crab", "NPC_67", 8, 40, 10, 20],
	["WallCreeper", "NPC_164", 5, 80, 10, 30],
	["WallCreeperWall", "NPC_164", 5, 80, 10, 30],
	["UndeadViking", "NPC_167", 15, 70, 10, 24],
	["ArmedZombie", "NPC_430", 7, 45, 6, 14],
	["BoneThrowingSkeleton", "NPC_449", 19, 60, 8, 20],
	["BloodZombie", "NPC_489", 9, 75, 8, 20],
	["Drippler", "NPC_490", 8, 50, 14, 28],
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

func test_classic_statue_enemies_spawn_with_sprite_and_stats() -> void:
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
		var enemy: Node = _find_enemy(world, type_id)
		# Freeze immediately before physics ticks: in open air with localAI1==0,
		# WallCreeperWall AI_040 now reverse-transforms to WallCreeper.
		if enemy != null:
			enemy.set_physics_process(false)
		for _i in range(4):
			await get_tree().physics_frame
		if enemy == null:
			enemy = _find_enemy(world, type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if enemy == null:
			continue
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
		if ResourceLoader.exists("res://src/entities/enemies/models/%s.scn" % type_id):
			assert_object(enemy.get_node_or_null("Enemy3dModel")).override_failure_message(
				type_id + " missing Enemy3dModel").is_not_null()

	await Helper.dispose_world(self, world)
