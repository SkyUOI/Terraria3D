extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _collider_half_height(enemy: Node) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.95

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _place(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	enemy.global_position = Vector3(x, floor_y + _collider_half_height(enemy) + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func test_ai003_desert_variants_profiles_steering_and_scorpion_wall_transform() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

	# Build a flat stone arena above the surface like Ai003FighterSmoke.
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
	_fill_box(tool, Vector3i(cx - 10, fy - 1, cz - 7), Vector3i(cx + 10, fy, cz + 7), stone)
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 7, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y

	var roster := [
		["DesertLamiaLight", 350, 28, 52, 3.0, true, false, 0],
		["DesertLamiaDark", 350, 28, 52, 3.0, true, false, 0],
		["DesertScorpionWalk", 320, 24, 66, 2.0, true, false, 1],
		["DesertBeast", 270, 34, 65, 5.0, true, false, 4],
		["DemonTaxCollector", 400, 20, 14, 1.0, false, true, 4],
		["WalkingAntlion", 80, 10, 25, 3.5, true, false, 2],
		["GiantWalkingAntlion", 110, 16, 38, 3.5, true, false, 2],
		["LarvaeAntlion", 30, 2, 10, 3.0, true, false, 3],
	]
	var nodes := {}
	var spawn_index := 0
	for entry in roster:
		var type_id: String = str(entry[0])
		var pos := Vector3(base_x - 3.0 + (spawn_index % 4) * 2.0,
			floor_y + 6.0, base_z - 2.0 + (spawn_index / 4) * 4.0)
		world.SpawnManager.SpawnMinion(type_id, pos)
		var enemy = _find_enemy(type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			var ai_node = enemy.get_node_or_null("Ai")
			if ai_node != null:
				ai_node.set_physics_process(false)
				ai_node.set_process(false)
			enemy.global_position = pos
			assert_bool(bool(enemy.IsAi003Fighter)).override_failure_message(
				type_id + " should be configured as AI_003 fighter").is_true()
			assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
				type_id + " HP").is_equal(int(entry[1]))
			assert_int(int(enemy.Health.Defense)).is_equal(int(entry[2]))
			assert_int(int(enemy.ContactDamage)).is_equal(int(entry[3]))
			assert_float(float(enemy.Ai003BaseMaxSpeedPx)).is_equal_approx(float(entry[4]), 0.001)
			assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).is_equal(bool(entry[5]))
			assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_equal(bool(entry[6]))
			assert_bool(bool(enemy.Ai003HasLamiaSteering)).is_equal(int(entry[7]) == 0)
			assert_bool(bool(enemy.Ai003HasDesertScorpionWalk)).is_equal(int(entry[7]) == 1)
			assert_bool(bool(enemy.Ai003HasWalkingAntlionSteering)).is_equal(int(entry[7]) == 2)
			assert_bool(bool(enemy.Ai003HasLarvaeAntlionSteering)).is_equal(int(entry[7]) == 3)
			nodes[type_id] = enemy
		spawn_index += 1
	await get_tree().process_frame

	var lamia = nodes.get("DesertLamiaLight")
	var walking = nodes.get("WalkingAntlion")
	var giant = nodes.get("GiantWalkingAntlion")
	var larvae = nodes.get("LarvaeAntlion")
	var scorpion = nodes.get("DesertScorpionWalk")
	if lamia == null or walking == null or giant == null or larvae == null or scorpion == null:
		await Helper.dispose_world(self, world)
		return

	# Put the player at the far right of the arena; tested enemies stand on the
	# flat platform at distinct cells so colliders do not overlap.
	player.global_position = Vector3(base_x + 4.0, floor_y + 1.2, base_z + 1.5)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Lamia grounded reversal: velocity -1 -> *0.99 + 0.07 = -0.92.
	_place(lamia, base_x - 4.0, base_z, floor_y, Vector3.RIGHT)
	lamia.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(-1.0, 0.0, 0.0), Vector3.RIGHT)
	lamia.AdvanceAi003FighterForTest(1)
	assert_float(float(lamia.Ai003VelocityPx.x)).override_failure_message(
		"Lamia reversal should be -0.92").is_equal_approx(-0.92, 0.05)

	# Walking Antlion >2.75 tier: 3.0 -> (3*90+3.5)/91 = 3.00549.
	_place(walking, base_x - 2.8, base_z, floor_y, Vector3.RIGHT)
	walking.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(3.0, 0.0, 0.0), Vector3.RIGHT)
	walking.AdvanceAi003FighterForTest(1)
	assert_float(float(walking.Ai003VelocityPx.x)).override_failure_message(
		"Walking Antlion scaled steering mismatch").is_equal_approx(273.5 / 91.0, 0.05)

	_place(giant, base_x - 1.6, base_z, floor_y, Vector3.RIGHT)
	giant.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	giant.AdvanceAi003FighterForTest(1)
	assert_float(float(giant.Ai003VelocityPx.x)).override_failure_message(
		"Giant Walking Antlion base steering mismatch").is_equal_approx(2.5 / 11.0, 0.05)

	# Larvae Antlion >2.5 tier: 2.6 -> (2.6*82+3)/83 = 2.60482.
	_place(larvae, base_x - 0.4, base_z, floor_y, Vector3.RIGHT)
	larvae.SetAi003FighterStateForTest(0.0, 0.0, 0.0, 0.0, Vector3(2.6, 0.0, 0.0), Vector3.RIGHT)
	larvae.AdvanceAi003FighterForTest(1)
	assert_float(float(larvae.Ai003VelocityPx.x)).override_failure_message(
		"Larvae Antlion scaled steering mismatch").is_equal_approx(216.2 / 83.0, 0.05)

	# Vanilla NPCCanStickToWalls requires >4 walled cells in the 3x3 grid:
	# on open ground scorpion must stay ground form.
	_place(scorpion, base_x + 0.8, base_z, floor_y, Vector3.RIGHT)
	assert_int(int(scorpion.Health.MaxHealth)).is_equal(320)
	scorpion.AdvanceAi003FighterForTest(1)
	assert_str(str(scorpion.TypeId)).override_failure_message(
		"Scorpion without nearby walls must remain ground form").is_equal("DesertScorpionWalk")
	# Place wall faces opening into all 9 cells of the scorpion's 3x3 XY grid
	# around center (air cell = solidCell + UP) so the scan counts >4 cells.
	var scorpion_cell := Vector3i(
		floori(scorpion.global_position.x / 0.5),
		floori(scorpion.global_position.y / 0.5),
		floori(scorpion.global_position.z / 0.5))
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			var air_cell := scorpion_cell + Vector3i(dx, dy, 0)
			var solid_cell := air_cell - Vector3i.UP
			assert_bool(world.Walls.PlaceWall(solid_cell, Vector3i.UP, "WoodWall")).is_true()
	_place(scorpion, base_x + 0.8, base_z, floor_y, Vector3.RIGHT)
	scorpion.AdvanceAi003FighterForTest(1)
	assert_str(str(scorpion.TypeId)).override_failure_message(
		"Scorpion should transform to DesertScorpionWall").is_equal("DesertScorpionWall")
	assert_bool(bool(scorpion.IsAi003Fighter)).is_false()
	assert_bool(bool(scorpion.IsWallCreeperAi040)).override_failure_message(
		"Transformed scorpion should run AI_040 wall creeper").is_true()
	assert_int(int(scorpion.Ai003DesertScorpionWallTransforms)).is_equal(1)
	assert_int(int(scorpion.Health.MaxHealth)).is_equal(320)
	assert_int(int(scorpion.Health.Defense)).is_equal(24)
	assert_int(int(scorpion.ContactDamage)).is_equal(66)

	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
