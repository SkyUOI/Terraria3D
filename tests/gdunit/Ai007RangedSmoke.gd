extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func test_ai007_guide_ranged_state12_spawns_arrow_and_damages_enemy() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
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
	world.SpawnManager.MaxSpawns = 200

	# Flat stone arena.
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
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 7), Vector3i(cx + 12, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 7), Vector3i(cx + 12, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var stand_y := floor_y + 0.96
	player.global_position = Vector3(base_x + 5.0, floor_y + 2.0, base_z + 5.0)

	var guide = _find_npc("Guide")
	assert_object(guide).override_failure_message("Missing Guide").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)
	assert_bool(bool(guide.IsAi007Active)).override_failure_message(
		"Guide should run AI_007").is_true()

	var enemy = world.SpawnManager.SpawnMinionEntity("Zombie",
		Vector3(base_x + 2.5, stand_y, base_z))
	assert_object(enemy).override_failure_message("Could not spawn Zombie").is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.global_position = Vector3(base_x + 2.5, stand_y, base_z)
	enemy.Health.MaxHealth = 500
	enemy.Health.CurrentHealth = 500
	var hp_before := int(enemy.Health.CurrentHealth)

	# Guide AttackType 1: roll 0 triggers state 12, first tick fires Arrow 1
	# toward the Zombie 80px to the right.
	guide.Ai007NextIntOverrideForTest = 0
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	guide.AdvanceAi007ForTest(1)
	assert_bool(bool(guide.Ai007ThreatNearby)).override_failure_message(
		"Danger scan should detect Zombie within 700px").is_true()
	assert_int(int(guide.Ai007Ai0)).override_failure_message(
		"Guide AttackType 1 trigger should enter state 12").is_equal(12)
	assert_int(int(guide.Ai007Ai1)).is_equal(30)
	assert_int(int(guide.Ai007Direction)).is_equal(1)
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007RangedShots)).override_failure_message(
		"Guide state 12 should spawn a ranged projectile").is_equal(1)
	var projectiles := get_tree().get_nodes_in_group("town_attack_projectile")
	assert_int(projectiles.size()).override_failure_message(
		"TownAttackProjectile node missing").is_equal(1)
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(enemy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Arrow did not damage Zombie: hp=%d" % int(enemy.Health.CurrentHealth)).is_true()
	for _i in range(30):
		await get_tree().physics_frame
		if get_tree().get_nodes_in_group("town_attack_projectile").is_empty():
			break
	assert_bool(get_tree().get_nodes_in_group("town_attack_projectile").is_empty()).override_failure_message(
		"Arrow projectile should expire after hit").is_true()

	await Helper.dispose_world(self, world)
