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

func test_ai007_town_social_pair_talk_chair_sit_and_home_night_sit() -> void:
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
	var guide = _find_npc("Guide")
	var oldman = _find_npc("OldMan")
	assert_object(guide).override_failure_message("Missing Guide").is_not_null()
	assert_object(oldman).override_failure_message("Missing OldMan").is_not_null()
	if guide == null or oldman == null:
		await Helper.dispose_world(self, world)
		return

	# Flat stone arena above the surface.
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
	# Player far outside 150 px so face/party branches stay unavailable.
	player.global_position = Vector3(base_x + 5.0, floor_y + 2.0, base_z + 5.0)

	# --- Pair talk ai0=3/4 between Guide and OldMan 2 m apart (~64 px) ---
	var gx := base_x - 1.0
	var ox := base_x + 1.0
	guide.set_physics_process(false)
	oldman.set_physics_process(false)
	guide.global_position = Vector3(gx, stand_y, base_z)
	oldman.global_position = Vector3(ox, stand_y, base_z)
	guide.velocity = Vector3.ZERO
	oldman.velocity = Vector3.ZERO
	guide.HasMovedIn = true
	oldman.HasMovedIn = true
	guide.SetAi007HomeForTest(guide.global_position)
	oldman.SetAi007HomeForTest(oldman.global_position)
	assert_bool(bool(guide.IsAi007Active)).is_true()
	assert_bool(bool(oldman.IsAi007Active)).is_true()
	guide.ResetAi007ForTest(1)
	oldman.ResetAi007ForTest(1)
	guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	oldman.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
	# Forced zero makes the first social Next(300)==0 and every subsequent
	# timer roll minimal; runtime candidate scan supplies OldMan.
	guide.Ai007NextIntOverrideForTest = 0
	guide.AdvanceAi007ForTest(1)
	assert_int(int(guide.Ai007Ai0)).override_failure_message(
		"Guide should start pair talk ai0=3").is_equal(3)
	assert_int(int(oldman.Ai007Ai0)).override_failure_message(
		"OldMan should receive partner talk ai0=4").is_equal(4)
	assert_int(int(guide.Ai007Ai1)).is_equal(int(oldman.Ai007Ai1))
	assert_int(int(guide.Ai007Direction)).is_equal(1)
	assert_int(int(oldman.Ai007Direction)).is_equal(-1)
	guide.Ai007NextIntOverrideForTest = -1

	# --- Auto-sit on a placed WoodenChair adjacent to the Guide ---
	var chair_cell := Vector3i(cx - 1, fy + 1, cz)
	player.ClearMainInventory()
	player.GiveItem("WoodenChair", 1)
	assert_bool(player.SelectItemById("WoodenChair")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(chair_cell)).override_failure_message(
		"Could not place WoodenChair").is_true()
	var chair: Node3D = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "WoodenChair" and node.VoxelPos == chair_cell:
			chair = node
			break
	assert_object(chair).override_failure_message("Chair node missing").is_not_null()
	if chair != null:
		assert_bool(absf(chair.global_position.x - gx) < 0.95).override_failure_message(
			"Chair should be within sitting tile of Guide, chair=%.2f guide=%.2f" % [chair.global_position.x, gx]).is_true()
		world.DayCycleNode.SetMinutes(600.0)
		guide.global_position = Vector3(gx, stand_y, base_z)
		guide.ResetAi007ForTest(1)
		guide.SetAi007StateForTest(1.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
		guide.Ai007NextIntOverrideForTest = 0
		guide.AdvanceAi007ForTest(1)
		assert_int(int(guide.Ai007Ai0)).override_failure_message(
			"Walking Guide near chair should enter sitting ai0=5").is_equal(5)
		assert_int(int(guide.Ai007Ai1)).override_failure_message(
			"Auto-sit timer should be 900+Next(10800) = 900 with override 0").is_equal(900)
		assert_int(int(guide.Ai007Direction)).is_equal(1)
		# Chair remains nearby and seated timer continues counting down.
		guide.AdvanceAi007ForTest(5)
		assert_int(int(guide.Ai007Ai0)).is_equal(5)
		assert_bool(int(guide.Ai007Ai1) < 900).is_true()
		guide.Ai007NextIntOverrideForTest = -1

		# --- Night home sitting uses home chair detection (TryForcingSitting) ---
		world.DayCycleNode.SetMinutes(60.0)
		guide.HasMovedIn = true
		guide.HomePosition = Vector3(gx, stand_y, base_z)
		guide.SetAi007HomeForTest(guide.global_position)
		guide.global_position = Vector3(gx, stand_y, base_z)
		guide.ResetAi007ForTest(1)
		guide.SetAi007StateForTest(0.0, 500.0, 0.0, 0.0, 1, 0.0, 0.0)
		guide.Ai007NextIntOverrideForTest = 0
		guide.AdvanceAi007ForTest(1)
		assert_int(int(guide.Ai007Ai0)).override_failure_message(
			"Night home with chair should TryForcingSitting ai0=5").is_equal(5)
		assert_int(int(guide.Ai007Ai1)).is_equal(900)
		# Forced Next(80)==0 makes the following home-leash 1/80 roll fire and
		# flip the chair direction in the same idle tick (vanilla branch order).
		assert_int(abs(int(guide.Ai007Direction))).is_equal(1)
		guide.Ai007NextIntOverrideForTest = -1
		chair.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
