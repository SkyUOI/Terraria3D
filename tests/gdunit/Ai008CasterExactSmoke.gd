extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not enemy.is_queued_for_deletion():
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai008_exact_cast_summon_offsets_and_terrain_teleport() -> void:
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
	world.SpawnManager.MaxSpawns = 200
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	await _clear_entities()

	# Tim: exact ai[0] 99 -> 100 cast windup and ChaosBallTim at CenterY-36px.
	world.SpawnManager.SpawnMinion("Tim", player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var tim = _find_enemy(world, "Tim")
	assert_object(tim).is_not_null()
	if tim == null:
		await Helper.dispose_world(self, world)
		return
	tim.set_physics_process(false)
	var tim_pos: Vector3 = player.global_position + Vector3(4.0, 0.0, 0.0)
	tim.global_position = tim_pos
	tim.ResetCasterStateForTest()
	tim.SetCasterStateForTest(99, 0)
	tim.AdvanceCasterForTest(1)
	assert_int(int(tim.CasterAttackTimer)).is_equal(100)
	assert_int(int(tim.CasterCastTimer)).is_equal(29)
	assert_int(int(tim.CasterSummonsSpawned)).is_equal(0)
	tim.AdvanceCasterForTest(4)
	assert_int(int(tim.CasterCastTimer)).is_equal(25)
	assert_int(int(tim.CasterSummonsSpawned)).is_equal(1)
	assert_int(int(tim.CasterCastSoundCount)).is_equal(1)
	var chaos = _find_enemy(world, "ChaosBallTim")
	assert_object(chaos).override_failure_message(
		"Tim should spawn ChaosBallTim at ai[1]==25").is_not_null()
	if chaos != null:
		var expected = Vector3(
			float(tim.CasterCenterXPx) * 0.03125,
			-(float(tim.CasterCenterYPx) - 36.0) * 0.03125,
			tim.global_position.z)
		assert_bool(chaos.global_position.is_equal_approx(expected)).override_failure_message(
			"ChaosBallTim spawn center expected %s got %s" % [expected, chaos.global_position]).is_true()

	# Exact tile teleport schedule on real terrain: ai0 649 -> reset 1, ai1=20
	# then decrement 19, pending tile stored; next tick teleports to tile center
	# (tileX*16+8, tileY*16-20) with 2 Item8 sounds and 2 dust bursts.
	tim.ResetCasterStateForTest()
	tim.SetCasterStateForTest(649, 0)
	tim.AdvanceCasterForTest(1)
	assert_int(int(tim.CasterAttackTimer)).is_equal(1)
	assert_int(int(tim.CasterCastTimer)).is_equal(19)
	assert_bool(bool(tim.CasterDestinationPending)).is_true()
	var tile_x: int = int(tim.CasterPendingTileX)
	var tile_y: int = int(tim.CasterPendingTileY)
	assert_int(tile_x).is_not_equal(0)
	assert_int(tile_y).is_not_equal(0)
	tim.AdvanceCasterForTest(1)
	assert_bool(bool(tim.CasterDestinationPending)).is_false()
	assert_int(int(tim.CasterTeleportCount)).is_equal(1)
	assert_int(int(tim.CasterTeleportSoundCount)).is_equal(2)
	assert_int(int(tim.CasterTeleportDustCount)).is_equal(2)
	var expected_pos = Vector3(
		(float(tile_x) * 16.0 + 8.0) * 0.03125,
		-(float(tile_y) * 16.0 - 20.0) * 0.03125,
		tim_pos.z)
	assert_bool(tim.global_position.is_equal_approx(expected_pos)).override_failure_message(
		"Teleport expected %s got %s" % [expected_pos, tim.global_position]).is_true()

	# Fire Imp: 20 ticks from 99 spawns BurningSphere at
	# (CenterX + Direction*8, CenterY-8); target to the left flips direction.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("FireImp", player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var imp = _find_enemy(world, "FireImp")
	assert_object(imp).is_not_null()
	if imp != null:
		imp.set_physics_process(false)
		imp.global_position = player.global_position + Vector3(4.0, 0.0, 0.0)
		imp.ResetCasterStateForTest()
		imp.SetCasterStateForTest(99, 0)
		imp.AdvanceCasterForTest(19)
		assert_int(int(imp.CasterCastTimer)).is_equal(11)
		assert_int(int(imp.CasterSummonsSpawned)).is_equal(0)
		imp.AdvanceCasterForTest(1)
		assert_int(int(imp.CasterCastTimer)).is_equal(10)
		assert_int(int(imp.CasterSummonsSpawned)).is_equal(1)
		assert_int(int(imp.CasterCastSoundCount)).is_equal(1)
		var burning = _find_enemy(world, "BurningSphere")
		assert_object(burning).override_failure_message(
			"Fire Imp should spawn BurningSphere at ai[1]==10").is_not_null()
		if burning != null:
			var expected_burn = Vector3(
				(float(imp.CasterCenterXPx) + float(imp.CasterDirection) * 8.0) * 0.03125,
				-(float(imp.CasterCenterYPx) - 8.0) * 0.03125,
				imp.global_position.z)
			assert_bool(burning.global_position.is_equal_approx(expected_burn)).override_failure_message(
				"BurningSphere expected %s got %s" % [expected_burn, burning.global_position]).is_true()

	# Dark Caster outside a Dungeon with no Skeletron cannot find a dungeon-wall
	# teleport spot: ai0 resets to 1 but no pending destination is stored.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("DarkCaster", player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var dark = _find_enemy(world, "DarkCaster")
	assert_object(dark).is_not_null()
	if dark != null:
		dark.set_physics_process(false)
		dark.global_position = player.global_position + Vector3(4.0, 0.0, 0.0)
		dark.ResetCasterStateForTest()
		dark.SetCasterStateForTest(649, 0)
		dark.AdvanceCasterForTest(1)
		assert_int(int(dark.CasterAttackTimer)).is_equal(1)
		assert_bool(bool(dark.CasterDestinationPending)).is_false()
		assert_int(int(dark.CasterTeleportCount)).is_equal(0)

	await Helper.dispose_world(self, world)
