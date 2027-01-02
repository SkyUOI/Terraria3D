extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_desert_ghoul_family_ai003_lunge_and_runtime_chase() -> void:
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
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	var rows := [
		["DesertGhoul", 180, 26, 50],
		["DesertGhoulCorruption", 250, 30, 60],
		["DesertGhoulCrimson", 220, 32, 64],
		["DesertGhoulHallow", 300, 32, 54],
	]
	var status: Array = []
	var spawn_x := -4.5
	for row in rows:
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(spawn_x, 0.0, 0.0))
		var enemy: Node = _find_enemy(str(row[0]))
		if enemy != null:
			enemy.set_physics_process(false)
		await get_tree().process_frame
		status.append(enemy)
		spawn_x += 3.0
	await get_tree().process_frame
	await get_tree().process_frame
	for i in range(rows.size()):
		var row: Array = rows[i]
		var enemy: Node = status[i] if is_instance_valid(status[i]) else _find_enemy(str(row[0]))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy == null:
			continue
		status[i] = enemy
		enemy.set_physics_process(false)
		assert_bool(bool(enemy.IsAi003Ghoul)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_false()
		assert_int(int(enemy.Health.MaxHealth)).is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
		var light_node = enemy.get_node_or_null("GhoulLight")
		if str(row[0]) == "DesertGhoul":
			assert_object(light_node).override_failure_message(
				"DesertGhoul 524 has no vanilla ambient light").is_null()
		else:
			assert_object(light_node).override_failure_message(
				"Missing vanilla ambient light for " + str(row[0])).is_not_null()
			if light_node != null:
				var expected_light := Color(0.35, 0.5, 0.1)
				if str(row[0]) == "DesertGhoulCrimson":
					expected_light = Color(0.4, 0.4, 0.2)
				elif str(row[0]) == "DesertGhoulHallow":
					expected_light = Color(0.24, 0.12, 0.4)
				assert_bool(light_node.light_color.is_equal_approx(expected_light)).override_failure_message(
					str(row[0]) + " ambient light color mismatch").is_true()
	if status.size() < 4 or status[0] == null:
		await Helper.dispose_world(self, world)
		return
	var ghoul: Node = status[0]

	# 64 px horizontal, same center height, speed 1.2 -> lunge x2 and +4 up hop.
	player.global_position = ghoul.global_position + Vector3(2.0, -0.8, 0.0)
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3(1.2, 0.0, 0.0))
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	var v: Vector3 = ghoul.Ai003GhoulVelocityPx
	assert_float(v.y).override_failure_message(
		"Desert Ghoul within 100x50 px moving >=1 should hop +4 px/tick").is_equal_approx(4.0, 0.01)
	assert_float(v.x).override_failure_message(
		"Desert Ghoul lunge should double speed (1.27 -> 2.54)").is_equal_approx(2.54, 0.03)

	# Vertical 64 px outside the 50 px window: no lunge hop.
	player.global_position = ghoul.global_position + Vector3(2.0, 1.2, 0.0)
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3(1.2, 0.0, 0.0))
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	var v_high: Vector3 = ghoul.Ai003GhoulVelocityPx
	assert_float(v_high.y).override_failure_message(
		"Desert Ghoul outside 50 px vertical window must not lunge").is_equal_approx(0.0, 0.01)

	# Real physics runtime branch: ghoul chases horizontally toward nearby player.
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	player.global_position = ghoul.global_position + Vector3(4.0, 0.0, 0.0)
	var x0: float = ghoul.global_position.x
	ghoul.set_physics_process(true)
	for _i in range(15):
		await get_tree().physics_frame
	ghoul.set_physics_process(false)
	assert_float(ghoul.global_position.x).override_failure_message(
		"Desert Ghoul runtime AI_003 physics should accelerate/chase toward player X").is_greater(x0 + 0.02)

	# Vanilla 1/700 ambient legacy sound type 29 style 55/56.
	ghoul.set_physics_process(false)
	ghoul.ResetAi003GhoulStateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	ghoul.Ai003GhoulAmbientRollOverrideForTest = 1
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	assert_int(int(ghoul.Ai003GhoulAmbientSoundCount)).is_equal(0)
	ghoul.Ai003GhoulAmbientRollOverrideForTest = 0
	ghoul.AdvanceAi003GhoulForTest(1, true, true)
	assert_int(int(ghoul.Ai003GhoulAmbientSoundCount)).override_failure_message(
		"Ghoul ambient 1/700 roll=0 should play a legacy ambient cue").is_equal(1)

	await _free_enemies()
	await Helper.dispose_world(self, world)

func test_desert_ghoul_door_push_opens_placed_door() -> void:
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
	await _free_enemies()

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
	for x in range(cx - 10, cx + 11):
		for y in range(fy - 1, fy + 1):
			for z in range(cz - 7, cz + 8):
				tool.set_voxel(Vector3i(x, y, z), stone)
	for x in range(cx - 10, cx + 11):
		for y in range(fy + 1, fy + 8):
			for z in range(cz - 7, cz + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for _f in range(16):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y

	# Place a real door at cx+2 and clear the doorway cells above the floor.
	var door_cell := Vector3i(cx + 2, fy + 1, cz)
	for x in range(door_cell.x - 1, door_cell.x + 2):
		for y in range(fy + 1, fy + 5):
			for z in range(cz - 1, cz + 2):
				tool.set_voxel(Vector3i(x, y, z), 0)
	tool.set_voxel(door_cell + Vector3i(0, 3, 0), stone)
	tool.set_voxel(door_cell + Vector3i(1, 3, 0), stone)
	for _f in range(16):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout
	var door_anchor_world: Vector3 = terrain.to_global(
		Vector3(door_cell.x + 0.5, door_cell.y + 1.0, door_cell.z + 0.5))
	player.global_position = door_anchor_world + Vector3(1.0, 0.0, 1.0)
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	assert_bool(player.SelectItemById("EbonwoodDoor")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(door_cell)).override_failure_message(
		"Failed to place test door").is_true()
	await get_tree().process_frame
	var doors = get_tree().get_nodes_in_group("placed_doors")
	var door = doors.back() if doors.size() > 0 else null
	assert_object(door).override_failure_message("Door was not placed").is_not_null()
	if door == null:
		await Helper.dispose_world(self, world)
		return
	door.set_physics_process(false)
	await get_tree().physics_frame
	var door_x: float = door.global_position.x + 0.25
	var door_z: float = door.global_position.z

	world.SpawnManager.SpawnMinion("DesertGhoul",
		Vector3(door_x, floor_y + 1.2, door_z - 0.8))
	await get_tree().process_frame
	await get_tree().process_frame
	var ghoul: Node = _find_enemy("DesertGhoul")
	assert_object(ghoul).override_failure_message("Could not spawn door Ghoul").is_not_null()
	if ghoul == null:
		await Helper.dispose_world(self, world)
		return
	ghoul.set_physics_process(false)
	ghoul.global_position = Vector3(door_x, floor_y + 0.75, door_z - 0.8)
	ghoul.velocity = Vector3.ZERO
	ghoul.ResetAi003GhoulStateForTest(Vector3(0.0, 0.0, 1.0), Vector3.ZERO)
	# Keep the player beyond the 100 px lunge window so the deterministic
	# Advance helper stays grounded while 120 door-push ticks accumulate.
	player.global_position = Vector3(door_x, floor_y + 0.75, door_z + 4.0)
	ghoul.AdvanceAi003GhoulForTest(120, true, true)
	assert_int(int(ghoul.Ai003GhoulDoorInteractions)).override_failure_message(
		"Desert Ghoul should open door after 120 door-push ticks").is_greater_equal(1)
	assert_bool(bool(door.IsOpen)).override_failure_message(
		"Door should be open after Desert Ghoul push").is_true()

	await _free_enemies()
	await Helper.dispose_world(self, world)
