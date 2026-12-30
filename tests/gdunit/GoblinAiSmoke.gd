extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_combat() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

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

func _spawn_fighter(world: Node, type_id: String, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion(type_id, pos)
	var enemy := _find_enemy(type_id)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.velocity = Vector3.ZERO
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
			ai_node.set_process(false)
		enemy.global_position = pos
	return enemy

func _place_fighter(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
	var half := _collider_half_height(enemy)
	enemy.global_position = Vector3(x, floor_y + half + 0.02, z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi003FighterForTest(heading)

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _wait_for_ray_hit(world: Node, from: Vector3, to: Vector3, want_hit: bool,
		max_ms: int = 20000) -> bool:
	var deadline := Time.get_ticks_msec() + max_ms
	while Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		var space: PhysicsDirectSpaceState3D = (world as Node3D).get_world_3d().direct_space_state
		var hit: Dictionary = space.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
		if (hit.size() > 0) == want_hit:
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_goblin_family_profiles_day_rules_invasion_exemption_and_chase() -> void:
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
	await _clear_combat()

	# Flat high-open arena above the surface for deterministic LOS/ground.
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
	_fill_box(tool, Vector3i(cx - 10, fy + 1, cz - 7), Vector3i(cx + 10, fy + 8, cz + 7), 0)
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var top_center: Vector3 = terrain.to_global(Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	var base_x := top_center.x
	var base_z := top_center.z
	var floor_y := top_center.y
	var floor_ready := await _wait_for_ray_hit(world,
		Vector3(base_x, floor_y + 2.0, base_z),
		Vector3(base_x, floor_y - 1.0, base_z), true)
	assert_bool(floor_ready).override_failure_message(
		"Arena floor collision did not become ready.").is_true()

	# Profiles, vanilla stats/sprites, models and door/day metadata.
	var roster := [
		{"id": "GoblinPeon", "speed": 1.5, "hp": 60, "def": 4, "dmg": 12, "kb": 0.2,
			"sprite": "NPC_26", "breaks": true, "progress": 5.0,
			"goblin_exempt": true, "day_immune": false},
		{"id": "GoblinThief", "speed": 2.0, "hp": 80, "def": 6, "dmg": 20, "kb": 0.3,
			"sprite": "NPC_27", "breaks": false, "progress": 6.0,
			"goblin_exempt": true, "day_immune": false},
		{"id": "GoblinWarrior", "speed": 1.0, "hp": 110, "def": 8, "dmg": 25, "kb": 0.5,
			"sprite": "NPC_28", "breaks": false, "progress": 5.0,
			"goblin_exempt": true, "day_immune": false},
		{"id": "GoblinScout", "speed": 1.5, "hp": 80, "def": 6, "dmg": 20, "kb": 0.3,
			"sprite": "NPC_73", "breaks": false, "progress": 5.0,
			"goblin_exempt": false, "day_immune": true},
	]
	for row in roster:
		var enemy := _spawn_fighter(world, str(row["id"]),
			Vector3(base_x, floor_y + 1.2, base_z))
		assert_object(enemy).override_failure_message(
			"Failed to spawn " + str(row["id"])).is_not_null()
		if enemy == null:
			continue
		assert_bool(bool(enemy.IsAi003Fighter)).override_failure_message(
			str(row["id"]) + " should use AI_003 fighter").is_true()
		assert_float(float(enemy.Ai003BaseMaxSpeedPx)).override_failure_message(
			str(row["id"]) + " speed").is_equal_approx(float(row["speed"]), 0.001)
		assert_bool(bool(enemy.Ai003DoorPushAllowed)).is_true()
		assert_bool(bool(enemy.Ai003BreaksDoorOnOpen)).override_failure_message(
			str(row["id"]) + " breaks door").is_equal(bool(row["breaks"]))
		assert_float(float(enemy.Ai003DoorProgressPerPush)).override_failure_message(
			str(row["id"]) + " door progress").is_equal_approx(float(row["progress"]), 0.001)
		assert_bool(bool(enemy.Ai003GoblinArmyDayExempt)).override_failure_message(
			str(row["id"]) + " goblin army exemption").is_equal(bool(row["goblin_exempt"]))
		assert_bool(bool(enemy.Ai003DayDiscouragedImmune)).override_failure_message(
			str(row["id"]) + " day immunity").is_equal(bool(row["day_immune"]))
		assert_int(int(enemy.Health.MaxHealth)).is_equal(int(row["hp"]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row["def"]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row["dmg"]))
		assert_float(float(enemy.Health.KnockbackResistance)).is_equal_approx(
			float(row["kb"]), 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row["sprite"]))
			assert_int(int(sprite.TotalFrames)).is_equal(16)
		var model_count := 0
		for child in enemy.get_children():
			if str(child.name) == "Enemy3dModel":
				model_count += 1
		assert_int(model_count).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame
	await _clear_combat()

	# Day: Scout ignores daytime discouragement and chases left.
	var scout := _spawn_fighter(world, "GoblinScout",
		Vector3(base_x + 2.0, floor_y + 1.2, base_z))
	assert_object(scout).is_not_null()
	if scout != null:
		_place_fighter(scout, base_x + 2.0, base_z, floor_y, Vector3.RIGHT)
		player.global_position = scout.global_position + Vector3(-4.0, 0.0, 0.0)
		scout.AdvanceAi003FighterForTest(1)
		assert_bool(bool(scout.Ai003DespawnEncouraged)).is_false()
		assert_float(float(scout.Ai003VelocityPx.x)).override_failure_message(
			"Day-immune GoblinScout should chase player left").is_equal_approx(-0.07, 0.001)
		await _clear_combat()

	# Day outside Goblin Army: Peon is discouraged, raises EncourageDespawn
	# and walks with its idle facing rather than chasing left.
	var peon := _spawn_fighter(world, "GoblinPeon",
		Vector3(base_x + 2.0, floor_y + 1.2, base_z))
	assert_object(peon).is_not_null()
	if peon != null:
		_place_fighter(peon, base_x + 2.0, base_z, floor_y, Vector3.RIGHT)
		player.global_position = peon.global_position + Vector3(-4.0, 0.0, 0.0)
		peon.AdvanceAi003FighterForTest(1)
		assert_bool(bool(peon.Ai003DespawnEncouraged)).override_failure_message(
			"Day surface GoblinPeon outside invasion should be discouraged").is_true()
		assert_float(float(peon.Ai003VelocityPx.x)).is_greater(0.0)

		# During Goblin Army invasion the same Peon is exempt from daytime
		# discouragement and chases the player to the left.
		world.WorldEvents.StartInvasion("GoblinArmy")
		assert_str(str(world.WorldEvents.ActiveInvasion)).is_equal("GoblinArmy")
		_place_fighter(peon, base_x + 2.0, base_z, floor_y, Vector3.RIGHT)
		player.global_position = peon.global_position + Vector3(-4.0, 0.0, 0.0)
		peon.AdvanceAi003FighterForTest(1)
		assert_bool(bool(peon.Ai003DespawnEncouraged)).override_failure_message(
			"GoblinPeon during Goblin Army must not be day-discouraged").is_false()
		assert_float(float(peon.Ai003VelocityPx.x)).override_failure_message(
			"GoblinArmy Peon should chase left during daytime").is_equal_approx(-0.07, 0.001)
		# No automatic petrification/special removal for goblins.
		await get_tree().physics_frame
		assert_str(str(peon.TypeId)).is_equal("GoblinPeon")

	await _clear_combat()
	await Helper.dispose_world(self, world)
