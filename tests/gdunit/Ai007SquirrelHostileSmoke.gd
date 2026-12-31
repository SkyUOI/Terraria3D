extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(critter: Node) -> float:
	var collider = critter.get_node_or_null("HitCollider")
	if collider != null and collider.shape is BoxShape3D:
		return collider.shape.size.y * 0.5
	return 0.25

func test_ai007_squirrel_turn_on_player_cenx_and_roll_override_fighters() -> void:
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
	player.PlayerName = "guest"

	var squirrel = world.SpawnManager.SpawnAmbientCritterForTest(
		"Squirrel", Vector3(base_x - 2.0, floor_y + 1.0, base_z))
	assert_object(squirrel).override_failure_message("Missing Squirrel").is_not_null()
	if squirrel != null:
		squirrel.set_physics_process(false)
		var half := _half_height(squirrel)
		squirrel.global_position = Vector3(base_x - 2.0, floor_y + half + 0.02, base_z)
		squirrel.velocity = Vector3.ZERO
		squirrel.ResetAi007CritterForTest(1)
		player.global_position = Vector3(base_x + 2.5, floor_y + 1.0, base_z)
		# guest + no negative luck: stays ordinary catchable critter.
		squirrel.AdvanceAi007CritterForTest(3)
		assert_bool(bool(squirrel.Ai007CritterHostile)).override_failure_message(
			"Normal guest luck should not trigger squirrel hostility").is_false()
		assert_int(int(squirrel.Health.MaxHealth)).is_equal(5)
		assert_int(int(squirrel.Health.Defense)).is_equal(0)
		assert_int(int(squirrel.ContactDamage)).is_equal(0)

		# Developer name Cenx triggers IsThisCenx conversion immediately.
		player.PlayerName = "Cenx"
		squirrel.SetAi007CritterStateForTest(0.0, 0.0, 0.0, 0.0, 1, 0.0, 0.0)
		squirrel.AdvanceAi007CritterForTest(1)
		assert_bool(bool(squirrel.Ai007CritterHostile)).override_failure_message(
			"Cenx player should trigger AI_007 squirrel turn-on-player").is_true()
		assert_int(int(squirrel.Health.MaxHealth)).is_equal(25)
		assert_int(int(squirrel.Health.MaxHealth)).is_equal(25)
		assert_int(int(squirrel.Health.CurrentHealth)).is_equal(25)
		assert_int(int(squirrel.Health.Defense)).is_equal(6)
		assert_int(int(squirrel.ContactDamage)).is_equal(20)
		var start_x: float = squirrel.global_position.x
		squirrel.AdvanceAi007CritterForTest(60)
		assert_int(int(squirrel.Ai007CritterHostileTicks)).override_failure_message(
			"Converted squirrel should run AI_003 fighter ticks").is_greater(0)
		assert_bool(squirrel.global_position.x > start_x + 0.1).override_failure_message(
			"Converted squirrel should chase player +X, %.2f -> %.2f" % [start_x, squirrel.global_position.x]).is_true()
		squirrel.queue_free()
		await get_tree().process_frame

	# Roll override path with a normal guest name.
	player.PlayerName = "guest"
	var rolled = world.SpawnManager.SpawnAmbientCritterForTest(
		"Squirrel", Vector3(base_x - 2.0, floor_y + 1.0, base_z))
	assert_object(rolled).is_not_null()
	if rolled != null:
		rolled.set_physics_process(false)
		var half := _half_height(rolled)
		rolled.global_position = Vector3(base_x - 2.0, floor_y + half + 0.02, base_z)
		rolled.ResetAi007CritterForTest(1)
		rolled.Ai007CritterTurnOnPlayerRollOverrideForTest = 0
		rolled.AdvanceAi007CritterForTest(1)
		assert_bool(bool(rolled.Ai007CritterHostile)).override_failure_message(
			"RollOnlyBadLuckExtreme(3000)==0 override should convert").is_true()
		assert_int(int(rolled.Health.MaxHealth)).is_equal(25)
		rolled.queue_free()
		await get_tree().process_frame

	# Non-squirrel critter ignores the Cenx trigger and keeps 5 HP.
	player.PlayerName = "Cenx"
	var bunny = world.SpawnManager.SpawnAmbientCritterForTest(
		"Bunny", Vector3(base_x, floor_y + 1.0, base_z))
	assert_object(bunny).is_not_null()
	if bunny != null:
		bunny.set_physics_process(false)
		var half := _half_height(bunny)
		bunny.global_position = Vector3(base_x, floor_y + half + 0.02, base_z)
		bunny.ResetAi007CritterForTest(1)
		bunny.AdvanceAi007CritterForTest(5)
		assert_bool(bool(bunny.Ai007CritterHostile)).override_failure_message(
			"Bunny must not turn on players").is_false()
		assert_int(int(bunny.Health.MaxHealth)).is_equal(5)
		assert_int(int(bunny.ContactDamage)).is_equal(0)
		bunny.queue_free()
		await get_tree().process_frame

	player.PlayerName = "guest"
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
