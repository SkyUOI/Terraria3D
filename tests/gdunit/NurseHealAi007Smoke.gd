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

func test_ai007_nurse_heals_injured_guide_with_projectile_584() -> void:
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
	var nurse = world.SpawnManager.SpawnNpcAtPosition("Nurse",
		Vector3(base_x + 1.0, stand_y, base_z))
	assert_object(nurse).override_failure_message("Could not spawn Nurse").is_not_null()
	if guide == null or nurse == null:
		await Helper.dispose_world(self, world)
		return
	nurse.set_physics_process(false)
	nurse.global_position = Vector3(base_x + 1.0, stand_y, base_z)
	nurse.velocity = Vector3.ZERO
	nurse.HasMovedIn = true
	nurse.HomePosition = nurse.global_position
	nurse.SetAi007HomeForTest(nurse.global_position)
	assert_bool(bool(nurse.IsAi007Active)).override_failure_message(
		"Nurse should run AI_007").is_true()

	guide.set_physics_process(false)
	guide.global_position = Vector3(base_x - 1.0, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	guide.HomePosition = guide.global_position
	guide.SetAi007HomeForTest(guide.global_position)
	assert_bool(bool(guide.IsAi007Active)).is_true()
	guide.Health.CurrentHealth = guide.Health.MaxHealth - 30
	var target_health: int = int(guide.Health.MaxHealth) - 10
	assert_int(int(guide.Health.CurrentHealth)).is_equal(int(guide.Health.MaxHealth) - 30)

	# Non-zero roll fails random social emotes before the heal check.
	nurse.Ai007NextIntOverrideForTest = 1
	nurse.ResetAi007ForTest(-1)
	nurse.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, -1, 0.0, 0.0)
	guide.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)

	# Tick 1: Nurse sees injured Guide (<500px, LOS) and enters state 13.
	nurse.AdvanceAi007ForTest(1)
	assert_int(int(nurse.Ai007Ai0)).override_failure_message(
		"Nurse should enter heal state 13").is_equal(13)
	assert_int(int(nurse.Ai007Ai1)).is_equal(34)
	assert_int(int(nurse.Ai007Direction)).is_equal(-1)
	assert_bool(bool(nurse.Ai007HealProjectileRequested)).is_false()
	# Tick 2 executes state 13 localAI3==1 and spawns Projectile 584.
	nurse.AdvanceAi007ForTest(1)
	assert_bool(bool(nurse.Ai007HealProjectileRequested)).override_failure_message(
		"Nurse state 13 localAI3==1 should request heal projectile").is_true()
	assert_int(int(nurse.Ai007HealProjectilesFired)).override_failure_message(
		"Nurse state 13 localAI3==1 should spawn Projectile 584").is_equal(1)
	var projectiles := get_tree().get_nodes_in_group("town_heal_projectile")
	assert_int(projectiles.size()).override_failure_message(
		"Projectile 584 node missing after nurse heal cast").is_equal(1)
	# Let real projectile physics fly (~8px/tick) and heal the Guide.
	var healed := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(guide.Health.CurrentHealth) >= int(target_health):
			healed = true
			break
	assert_bool(healed).override_failure_message(
		"Guide was not healed by Projectile 584: hp=%d target=%d" % [int(guide.Health.CurrentHealth), int(target_health)]).is_true()
	assert_int(int(guide.Health.CurrentHealth)).is_equal(int(target_health))
	for _i in range(20):
		await get_tree().physics_frame
		if get_tree().get_nodes_in_group("town_heal_projectile").is_empty():
			break
	assert_bool(get_tree().get_nodes_in_group("town_heal_projectile").is_empty()).override_failure_message(
		"Heal projectile should free itself after healing").is_true()

	await Helper.dispose_world(self, world)
