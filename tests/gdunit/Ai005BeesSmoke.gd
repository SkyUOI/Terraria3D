extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_stingers() -> Array:
	var result := []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_55":
			result.append(node)
	return result

func _free_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai005_hornets_moss_hornets_and_bees_runtime() -> void:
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
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_55.png")).override_failure_message(
		"missing vanilla Projectile_55.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, -12.0)

	world.SpawnManager.SpawnMinion("Hornet", arena)
	world.SpawnManager.SpawnMinion("HornetFatty", arena + Vector3(0.0, 0.0, 2.0))
	world.SpawnManager.SpawnMinion("MossHornet", arena + Vector3(0.0, 0.0, 4.0))
	world.SpawnManager.SpawnMinion("Bee", arena + Vector3(0.0, 0.0, 6.0))
	world.SpawnManager.SpawnMinion("BeeSmall", arena + Vector3(0.0, 0.0, 8.0))
	await get_tree().process_frame
	var hornet = _find_enemy("Hornet")
	var fatty = _find_enemy("HornetFatty")
	var moss = _find_enemy("MossHornet")
	var bee = _find_enemy("Bee")
	var bee_small = _find_enemy("BeeSmall")
	assert_object(hornet).override_failure_message("Failed to spawn Hornet").is_not_null()
	assert_object(fatty).override_failure_message("Failed to spawn HornetFatty").is_not_null()
	assert_object(moss).override_failure_message("Failed to spawn MossHornet").is_not_null()
	assert_object(bee).override_failure_message("Failed to spawn Bee").is_not_null()
	assert_object(bee_small).override_failure_message("Failed to spawn BeeSmall").is_not_null()
	if hornet == null or fatty == null or moss == null or bee == null or bee_small == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	for enemy in [hornet, fatty, moss, bee, bee_small]:
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsAi005BeesActive)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_true()
	assert_bool(bool(hornet.IsAi005Hornet)).is_true()
	assert_bool(bool(fatty.IsAi005Hornet)).is_true()
	assert_bool(bool(moss.IsAi005MossHornet)).is_true()
	assert_bool(bool(bee.IsAi005Bee)).is_true()
	assert_bool(bool(bee_small.IsAi005Bee)).is_true()
	assert_int(int(hornet.Health.MaxHealth)).is_equal(48)
	assert_int(int(hornet.Health.Defense)).is_equal(12)
	assert_int(int(hornet.ContactDamage)).is_equal(26)
	assert_int(int(fatty.Health.MaxHealth)).is_equal(50)
	assert_int(int(fatty.Health.Defense)).is_equal(16)
	assert_int(int(fatty.ContactDamage)).is_equal(22)
	assert_int(int(moss.Health.MaxHealth)).is_equal(220)
	assert_int(int(moss.Health.Defense)).is_equal(22)
	assert_int(int(moss.ContactDamage)).is_equal(70)
	assert_int(int(bee.Health.MaxHealth)).is_equal(20)
	assert_int(int(bee.Health.Defense)).is_equal(5)
	assert_int(int(bee.ContactDamage)).is_equal(20)
	assert_int(int(bee_small.Health.MaxHealth)).is_equal(10)
	assert_int(int(bee_small.Health.Defense)).is_equal(2)
	assert_int(int(bee_small.ContactDamage)).is_equal(15)
	for pair in [[hornet, "NPC_42", 3], [fatty, "NPC_231", 3], [moss, "NPC_176", 2], [bee, "NPC_210", 4], [bee_small, "NPC_211", 4]]:
		var sprite = pair[0].get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(pair[1])
			assert_int(int(sprite.TotalFrames)).is_equal(pair[2])

	# Hornet fires one 10-damage Projectile 55 at ai[1] >= 130 and resets to 101.
	hornet.global_position = arena
	player.global_position = hornet.global_position + Vector3(3.0, -0.8, 0.0)
	hornet.ResetAi005BeeStateForTest()
	hornet.SetAi005BeeStateForTest(0.0, 129.6, Vector3(2.0, 0.0, 0.0), 1)
	hornet.AdvanceAi005BeesForTest(1)
	assert_int(int(hornet.Ai005HornetStingersFired)).override_failure_message(
		"Hornet should fire Projectile 55 at timer >= 130").is_equal(1)
	assert_float(float(hornet.Ai005BeeTimer)).is_equal(101.0)
	var stingers: Array = _find_stingers()
	assert_int(stingers.size()).is_equal(1)
	if stingers.size() == 1:
		var stinger = stingers[0]
		assert_int(int(stinger.Damage)).is_equal(10)
		assert_float(float(stinger.LifeSeconds)).is_equal_approx(5.0, 0.01)
		assert_int(int(stinger.SpriteFrames)).is_equal(1)
		assert_float(float(stinger.ArcGravity)).is_equal_approx(0.0, 0.0001)
		assert_float(stinger.Velocity.length()).is_equal_approx(15.0, 0.4)
	await _free_combat()

	# MossHornet rolls the timer twice, fires a 30-damage stinger, then refire tick resets.
	world.SpawnManager.SpawnMinion("MossHornet", arena)
	await get_tree().process_frame
	moss = _find_enemy("MossHornet")
	assert_object(moss).is_not_null()
	if moss != null:
		moss.set_physics_process(false)
		moss.global_position = arena
		player.global_position = moss.global_position + Vector3(3.0, -0.8, 0.0)
		moss.ResetAi005BeeStateForTest()
		moss.SetAi005BeeStateForTest(0.0, 129.1, Vector3(2.0, 0.0, 0.0), 1)
		moss.AdvanceAi005BeesForTest(1)
		assert_int(int(moss.Ai005HornetStingersFired)).is_equal(1)
		assert_float(float(moss.Ai005BeeTimer)).is_equal(101.0)
		var moss_stingers: Array = _find_stingers()
		assert_int(moss_stingers.size()).is_equal(1)
		if moss_stingers.size() == 1:
			assert_int(int(moss_stingers[0].Damage)).is_equal(30)
			moss_stingers[0].set_physics_process(false)
		moss.AdvanceAi005BeesForTest(1)
		assert_int(int(moss.Ai005HornetRefireSounds)).is_equal(1)
		assert_float(float(moss.Ai005BeeTimer)).is_greater_equal(1.0)
		assert_float(float(moss.Ai005BeeTimer)).is_less_equal(3.8)
		assert_int(int(moss.Ai005HornetStingersFired)).is_equal(1)
	await _free_combat()

	# Bee ramp at ai[1] 120 -> 121: no velocity clamp and accel 0.1.
	world.SpawnManager.SpawnMinion("Bee", arena)
	await get_tree().process_frame
	bee = _find_enemy("Bee")
	assert_object(bee).is_not_null()
	if bee != null:
		bee.set_physics_process(false)
		bee.global_position = arena
		player.global_position = bee.global_position + Vector3(3.0, -0.8, 0.0)
		bee.ResetAi005BeeStateForTest()
		bee.SetAi005BeeStateForTest(0.0, 120.0, Vector3.ZERO, 1)
		var bee_x0: float = bee.global_position.x
		bee.AdvanceAi005BeesForTest(1)
		assert_float(float(bee.Ai005BeeTimer)).is_equal(121.0)
		assert_float(float(bee.Ai005BeeVelocityPx.x)).is_equal_approx(0.1, 0.02)
		assert_float(bee.global_position.x).is_greater(bee_x0)
		assert_int(_find_stingers().size()).is_equal(0)
	await _free_combat()

	# Real physics process branch: Hornet accelerates horizontally toward player.
	world.SpawnManager.SpawnMinion("Hornet", arena)
	await get_tree().process_frame
	hornet = _find_enemy("Hornet")
	assert_object(hornet).is_not_null()
	if hornet != null:
		hornet.set_physics_process(false)
		hornet.global_position = arena
		player.global_position = hornet.global_position + Vector3(3.0, -0.8, 0.0)
		hornet.ResetAi005BeeStateForTest()
		var hx0: float = hornet.global_position.x
		hornet.set_physics_process(true)
		for _i in range(12):
			await get_tree().physics_frame
		hornet.set_physics_process(false)
		assert_float(hornet.global_position.x).override_failure_message(
			"Hornet runtime physics process should accelerate toward player +X").is_greater(hx0 + 0.005)
		assert_bool(bool(hornet.IsAi005BeesActive)).is_true()

	await _free_combat()
	await Helper.dispose_world(self, world)
