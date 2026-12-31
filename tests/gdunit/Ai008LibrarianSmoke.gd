extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for group_name in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _projectiles() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _proj_speed(node: Node) -> float:
	var velocity: Vector3 = node.get("Velocity")
	return velocity.length()

func test_ai008_librarian_skeleton_counters_cast_projectile_and_hit_reset() -> void:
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

	world.SpawnManager.SpawnMinion("LibrarianSkeleton",
		player.global_position + Vector3(4.0, 3.0, 0.0))
	await get_tree().process_frame
	var librarian = _find_enemy(world, "LibrarianSkeleton")
	assert_object(librarian).is_not_null()
	if librarian == null:
		await Helper.dispose_world(self, world)
		return
	librarian.set_physics_process(false)
	librarian.global_position = player.global_position + Vector3(4.0, 0.0, 0.0)
	librarian.ResetCasterStateForTest()
	assert_bool(bool(librarian.IsCaster)).is_true()

	# Cast schedule 100/200/300 -> ai1=30, decrement to 29; localAI0 increments
	# each tick and localAI3 latches direction once localAI0 > 1.
	librarian.SetCasterStateForTest(99, 0)
	librarian.AdvanceCasterForTest(1)
	assert_int(int(librarian.CasterAttackTimer)).is_equal(100)
	assert_int(int(librarian.CasterCastTimer)).is_equal(29)
	assert_int(int(librarian.CasterCastSoundCount)).is_equal(0)
	assert_float(float(librarian.CasterLocalAi0)).is_equal_approx(1.0, 0.001)
	assert_float(float(librarian.CasterLocalAi3)).is_equal_approx(0.0, 0.001)
	librarian.AdvanceCasterForTest(4)
	assert_int(int(librarian.CasterCastTimer)).is_equal(25)
	assert_int(int(librarian.CasterCastSoundCount)).is_equal(1)
	assert_int(int(librarian.CasterProjectilesSpawned)).is_equal(1)
	assert_int(int(librarian.CasterLastProjectileId)).is_equal(1092)
	assert_float(float(librarian.CasterLocalAi0)).is_equal_approx(5.0, 0.001)
	assert_float(float(librarian.CasterLocalAi3)).is_equal_approx(
		float(int(librarian.CasterDirection)), 0.001)

	# Projectile 1092: damage 13, 420-tick life, spawn within the vanilla
	# circular(30,15) fallback ellipse (no Books tiles in the 3D voxel layer),
	# initial upward 3 px/tick hover and 45-tick delay before 9 px/tick homing.
	var projs := _projectiles()
	assert_int(projs.size()).is_equal(1)
	if projs.size() > 0:
		var proj = projs[0]
		assert_int(int(proj.get("Damage"))).is_equal(13)
		assert_float(float(proj.get("LifeSeconds"))).is_equal_approx(7.0, 0.01)
		assert_float(float(proj.get("HomingDelaySeconds"))).is_equal_approx(0.75, 0.001)
		assert_float(float(proj.get("HomingTurnRatePerSecond"))).is_equal_approx(60.0, 0.001)
		assert_float(float(proj.get("HomingTargetSpeed"))).is_equal_approx(16.875, 0.01)
		assert_float(_proj_speed(proj)).is_equal_approx(5.625, 0.01)
		var caster_world_center := Vector3(
			float(librarian.CasterCenterXPx) * 0.03125,
			-float(librarian.CasterCenterYPx) * 0.03125,
			librarian.global_position.z)
		assert_float(proj.global_position.z).is_equal_approx(
			librarian.global_position.z, 0.001)
		var dx_px: float = abs((proj.global_position.x - caster_world_center.x) / 0.03125)
		var dy_px: float = abs((proj.global_position.y - caster_world_center.y) / 0.03125)
		assert_bool(dx_px <= 30.05).override_failure_message(
			"Librarian book projectile X offset %.3f px exceeds 30 px" % dx_px).is_true()
		assert_bool(dy_px <= 15.05).override_failure_message(
			"Librarian book projectile Y offset %.3f px exceeds 15 px" % dy_px).is_true()

	# StrikeNPC_Inner hit reset: ai0=400 (then +1 on the tick), localAI1 =
	# localAI0(5)+250=255, localAI2=10 then decays to 9, localAI0 5->6.
	librarian.NotifyCasterHitForTest()
	librarian.AdvanceCasterForTest(1)
	assert_int(int(librarian.CasterAttackTimer)).is_equal(401)
	assert_float(float(librarian.CasterLocalAi0)).is_equal_approx(6.0, 0.001)
	assert_float(float(librarian.CasterLocalAi1)).is_equal_approx(255.0, 0.001)
	assert_float(float(librarian.CasterLocalAi2)).is_equal_approx(9.0, 0.001)

	# Outside a Dungeon with no AnyNPCs(35), the near-books and normal teleport
	# searches find no valid dungeon-wall tile on the surface: ai0 still resets
	# to 1 and localAI0/localAI1/localAI3 reset per vanilla, but no destination
	# is scheduled.
	librarian.ResetCasterStateForTest()
	librarian.SetCasterStateForTest(649, 0)
	librarian.AdvanceCasterForTest(1)
	assert_int(int(librarian.CasterAttackTimer)).is_equal(1)
	assert_int(int(librarian.CasterCastTimer)).is_equal(0)
	assert_bool(bool(librarian.CasterDestinationPending)).is_false()
	assert_int(int(librarian.CasterTeleportCount)).is_equal(0)
	assert_float(float(librarian.CasterLocalAi0)).is_equal_approx(0.0, 0.001)
	assert_float(float(librarian.CasterLocalAi1)).is_equal_approx(650.0, 0.001)
	assert_float(float(librarian.CasterLocalAi3)).is_equal_approx(0.0, 0.001)

	await _clear_entities()
	await Helper.dispose_world(self, world)
