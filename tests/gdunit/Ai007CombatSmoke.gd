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

func test_ai007_danger_scan_and_melee_state15_damage_enemy() -> void:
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

	# Freeze the starting Guide far away so it does not act as a social partner.
	var guide = _find_npc("Guide")
	if guide != null:
		guide.global_position = Vector3(base_x + 20.0, stand_y, base_z + 20.0)

	var stylist = world.SpawnManager.SpawnNpcAtPosition("Stylist",
		Vector3(base_x, stand_y, base_z))
	assert_object(stylist).override_failure_message("Could not spawn Stylist").is_not_null()
	if stylist == null:
		await Helper.dispose_world(self, world)
		return
	stylist.set_physics_process(false)
	stylist.global_position = Vector3(base_x, stand_y, base_z)
	stylist.velocity = Vector3.ZERO
	stylist.HasMovedIn = true
	stylist.HomePosition = stylist.global_position
	stylist.SetAi007HomeForTest(stylist.global_position)
	assert_bool(bool(stylist.IsAi007Active)).override_failure_message(
		"Stylist should run AI_007").is_true()

	var enemy = world.SpawnManager.SpawnMinionEntity("Zombie",
		Vector3(base_x - 1.1, stand_y, base_z))
	assert_object(enemy).override_failure_message("Could not spawn Zombie").is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.global_position = Vector3(base_x - 1.1, stand_y, base_z)
	enemy.Health.MaxHealth = 500
	enemy.Health.CurrentHealth = 500
	var hp_before := int(enemy.Health.CurrentHealth)

	# All random rolls return 0: danger scan selects the Zombie 35px to the
	# left, AttackType 3 triggers state 15, and the first swing hits it.
	stylist.Ai007NextIntOverrideForTest = 0
	stylist.ResetAi007ForTest(1)
	stylist.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	stylist.AdvanceAi007ForTest(1)
	assert_bool(bool(stylist.Ai007ThreatNearby)).override_failure_message(
		"Danger scan should detect Zombie within 60px").is_true()
	assert_int(int(stylist.Ai007ThreatDirection)).is_equal(-1)
	assert_int(int(stylist.Ai007Ai0)).override_failure_message(
		"Stylist attack trigger should enter state 15").is_equal(15)
	assert_int(int(stylist.Ai007Ai1)).is_equal(12)
	assert_int(int(stylist.Ai007Direction)).is_equal(-1)
	assert_int(int(stylist.Ai007AttackStarts)).is_equal(1)

	# Next tick executes the state 15 swing at ai1=11; the 32x32 swing rect
	# overlaps the Zombie capsule and applies damage.
	stylist.AdvanceAi007ForTest(1)
	assert_bool(bool(stylist.Ai007AttackSwingActive)).is_true()
	assert_int(int(stylist.Ai007MeleeSwings)).is_equal(1)
	assert_int(int(stylist.Ai007MeleeHits)).override_failure_message(
		"State 15 swing should hit Zombie capsule").is_equal(1)
	assert_int(int(enemy.Health.CurrentHealth)).override_failure_message(
		"Zombie should lose health from Stylist swing").is_less(hp_before)
	var hp_after_hit := int(enemy.Health.CurrentHealth)
	# Vanilla sets target immune[myPlayer] = ai1 + 2 (~0.22s): a second swing
	# in the same frame must not hit again.
	stylist.AdvanceAi007ForTest(1)
	assert_int(int(stylist.Ai007MeleeHits)).is_equal(1)
	assert_int(int(enemy.Health.CurrentHealth)).is_equal(hp_after_hit)

	await Helper.dispose_world(self, world)
