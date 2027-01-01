extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["mothron_enemy", "mothron_young", "mothron_dust", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _find_mothron_young(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("mothron_young"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_mothron_ai088_justhit_despawn_up_and_egg_lay_runtime() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.WorldEvents.EclipseNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var events = world.WorldEvents
	assert_bool(bool(events.StartEclipse())).is_true()
	var base: Vector3 = player.global_position
	var mothron = events.SpawnMothronEnemyForTest(477, base + Vector3(0.0, 7.0, 7.0))
	assert_object(mothron).override_failure_message("Failed to spawn Mothron").is_not_null()
	if mothron == null:
		await Helper.dispose_world(self, world)
		return
	mothron.ForceMothronAttackForTest("Hover")
	await get_tree().physics_frame
	mothron.set_physics_process(false)
	var timer_before := float(mothron.MothronAi088AttackTimerTicks)
	mothron.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	var bonus := float(mothron.MothronAi088AttackTimerTicks) - timer_before
	assert_float(bonus).override_failure_message(
		"AI_088 justHit should add rand(10,30) to attack timer").is_between(9.999, 29.001)

	# State -1 despawn drift is Godot +Y (vanilla screen velocity.Y negative/up).
	mothron.set_physics_process(true)
	mothron.ForceMothronAttackForTest("Despawn")
	for _i in range(4):
		await get_tree().physics_frame
	assert_float(mothron.velocity.y).override_failure_message(
		"AI_088 despawn drift must move upward (Godot +Y)").is_greater(0.0)
	await _clear_combat()

	# State 3/3.1 and 4/4.1/4.2: egg-laying flight reaches spot and lays NPC 478.
	var planter = events.SpawnMothronEnemyForTest(477, base + Vector3(0.0, 6.0, 5.0))
	assert_object(planter).override_failure_message("Failed to spawn egg-laying Mothron").is_not_null()
	if planter != null:
		planter.ForceMothronAttackForTest("LayEgg")
		var saw_spot := false
		for _i in range(480):
			await get_tree().physics_frame
			if bool(planter.MothronAi088HasEggSpot):
				saw_spot = true
			if int(planter.EggsLaidCount) >= 1:
				break
		assert_bool(saw_spot).override_failure_message(
			"AI_088 state 4 should find an egg spot").is_true()
		assert_int(int(planter.EggsLaidCount)).override_failure_message(
			"AI_088 state 4.1/4.2 should lay a Mothron Egg").is_greater_equal(1)
		var egg = _find_mothron_young("MothronEgg")
		assert_object(egg).override_failure_message("LayEgg did not spawn MothronEgg").is_not_null()
		if egg != null:
			assert_int(int(egg.NpcId)).is_equal(478)
			egg.queue_free()
		planter.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
