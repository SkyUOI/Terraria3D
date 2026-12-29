extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROSTER := [
	["DarkCaster", "NPC_32", 6, 50, 2, 20, 1],
	["Tim", "NPC_45", 3, 200, 4, 20, 2],
	["FireImp", "NPC_24", 10, 70, 16, 30, 3],
]

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_caster_ai008_summon_timers_and_teleport() -> void:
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
	# Spawn caster and verify stats/sprite/config for all three.
	for entry in ROSTER:
		var type_id: String = str(entry[0])
		await _clear_entities()
		world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(4.0, 14.0, 3.0))
		for _i in range(4):
			await get_tree().physics_frame
		var caster: Node = _find_enemy(world, type_id)
		assert_object(caster).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if caster == null:
			continue
		caster.set_physics_process(false)
		assert_bool(bool(caster.IsCaster)).is_true()
		assert_int(int(caster.CasterKind)).is_equal(int(entry[6]))
		assert_bool(bool(caster.IsFlying)).is_false()
		assert_int(int(caster.Health.MaxHealth)).is_equal(int(entry[3]))
		assert_int(int(caster.Health.Defense)).is_equal(int(entry[4]))
		assert_int(int(caster.ContactDamage)).is_equal(int(entry[5]))
		var sprite = caster.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(entry[2]))

	# Dark Caster: ai[0] 100 -> ai[1] 30 -> Water Sphere at 25; teleport hook executes.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("DarkCaster", player.global_position + Vector3(4.0, 14.0, 3.0))
	for _i in range(4):
		await get_tree().physics_frame
	var dark: Node = _find_enemy(world, "DarkCaster")
	assert_object(dark).is_not_null()
	if dark != null:
		dark.set_physics_process(false)
		player.global_position = dark.global_position + Vector3(4.0, -0.2, 0.0)
		dark.ResetCasterStateForTest()
		dark.SetCasterStateForTest(99, 0)
		dark.AdvanceCasterForTest(1)
		assert_int(int(dark.CasterAttackTimer)).is_equal(100)
		assert_int(int(dark.CasterCastTimer)).override_failure_message(
			"ai[1] should be 30 minus same-tick decrement = 29").is_equal(29)
		dark.AdvanceCasterForTest(3)
		assert_int(int(dark.CasterCastTimer)).is_equal(26)
		assert_int(int(dark.CasterSummonsSpawned)).is_equal(0)
		dark.AdvanceCasterForTest(1)
		assert_int(int(dark.CasterCastTimer)).is_equal(25)
		assert_int(int(dark.CasterSummonsSpawned)).override_failure_message(
			"Dark Caster should spawn Water Sphere at ai[1] == 25").is_equal(1)
		assert_object(_find_enemy(world, "WaterSphere")).is_not_null()

		var dest: Vector3 = dark.global_position + Vector3(3.0, 0.0, 0.0)
		dark.SetCasterStateForTest(10, 0)
		dark.SetCasterDestinationForTest(dest)
		dark.AdvanceCasterForTest(1)
		assert_bool(dark.global_position.is_equal_approx(dest)).override_failure_message(
			"next tick should teleport to the stored destination").is_true()
		assert_bool(bool(dark.CasterDestinationPending)).is_false()

	# Tim: same cast schedule but spawns Chaos Ball (NPC 665).
	await _clear_entities()
	world.SpawnManager.SpawnMinion("Tim", player.global_position + Vector3(4.0, 14.0, 3.0))
	for _i in range(4):
		await get_tree().physics_frame
	var tim: Node = _find_enemy(world, "Tim")
	assert_object(tim).is_not_null()
	if tim != null:
		tim.set_physics_process(false)
		player.global_position = tim.global_position + Vector3(4.0, -0.2, 0.0)
		tim.ResetCasterStateForTest()
		tim.SetCasterStateForTest(99, 0)
		tim.AdvanceCasterForTest(5)
		assert_int(int(tim.CasterSummonsSpawned)).override_failure_message(
			"Tim should spawn Chaos Ball at ai[1] == 25").is_equal(1)
		assert_object(_find_enemy(world, "ChaosBallTim")).is_not_null()

	# Fire Imp: casts Burning Sphere at ai[1] == 10.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("FireImp", player.global_position + Vector3(4.0, 14.0, 3.0))
	for _i in range(4):
		await get_tree().physics_frame
	var imp: Node = _find_enemy(world, "FireImp")
	assert_object(imp).is_not_null()
	if imp != null:
		imp.set_physics_process(false)
		player.global_position = imp.global_position + Vector3(4.0, -0.2, 0.0)
		imp.ResetCasterStateForTest()
		imp.SetCasterStateForTest(99, 0)
		imp.AdvanceCasterForTest(19)
		assert_int(int(imp.CasterCastTimer)).is_equal(11)
		assert_int(int(imp.CasterSummonsSpawned)).is_equal(0)
		imp.AdvanceCasterForTest(1)
		assert_int(int(imp.CasterCastTimer)).override_failure_message(
			"Fire Imp should trigger at ai[1] == 10").is_equal(10)
		assert_int(int(imp.CasterSummonsSpawned)).override_failure_message(
			"Fire Imp should spawn Burning Sphere at ai[1] == 10").is_equal(1)
		assert_object(_find_enemy(world, "BurningSphere")).is_not_null()

	await Helper.dispose_world(self, world)
