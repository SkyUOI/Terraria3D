extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_drippler_ai022_flight_cycle() -> void:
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
	await _clear_entities()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(60.0) # night (Blood Moon hours)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("Drippler", player.global_position + Vector3(0.0, 40.0, 0.0))
	var drippler: Node = _find_enemy("Drippler")
	assert_object(drippler).override_failure_message("Failed to spawn Drippler").is_not_null()
	if drippler == null:
		await Helper.dispose_world(self, world)
		return
	drippler.set_physics_process(false)
	assert_bool(bool(drippler.IsDrippler)).is_true()
	assert_bool(bool(drippler.IsFlying)).is_true()
	assert_int(int(drippler.Health.MaxHealth)).is_equal(50)
	assert_int(int(drippler.Health.Defense)).is_equal(14)
	assert_int(int(drippler.ContactDamage)).is_equal(28)
	var sprite = drippler.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("Drippler missing Hd2dSprite").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_490")
		assert_int(int(sprite.TotalFrames)).is_equal(8)
	var ai_node = drippler.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Open-air lane high above terrain; align player center with Drippler center.
	drippler.global_position = player.global_position + Vector3(0.0, 60.0, 0.0)
	player.global_position = drippler.global_position + Vector3(5.0, -0.33125, 0.0)
	player.velocity = Vector3.ZERO
	drippler.ResetDripplerStateForTest()
	drippler.SetDripplerCycleForTest(59.0, 1)
	drippler.SetDripplerVelocityForTest(Vector3(1.5, 0.0, 0.0), 0.0)
	drippler.AdvanceDripplerForTest(1)
	assert_float(float(drippler.DripplerCycle)).override_failure_message(
		"ai[2] 59 -> 60 must reset to -200").is_equal(-200.0)
	assert_int(int(drippler.DripplerFacingSign)).is_equal(1)
	assert_float(float(drippler.DripplerHorizontalVelocityPx.x)).override_failure_message(
		"cycle flip must reverse horizontal velocity").is_equal_approx(-1.5, 0.001)
	# No solid ahead (high air): +0.03 fall plus +0.04 vertical steering (player center equal).
	assert_float(float(drippler.DripplerVerticalVelocityPx)).is_equal_approx(0.07, 0.01)

	# Retreat phase: -200 -> -199, faces away, accelerates away from player.
	drippler.ResetDripplerStateForTest()
	drippler.SetDripplerCycleForTest(-200.0, 1)
	player.global_position = drippler.global_position + Vector3(5.0, -0.33125, 0.0)
	drippler.AdvanceDripplerForTest(1)
	assert_float(float(drippler.DripplerCycle)).is_equal(-199.0)
	assert_int(int(drippler.DripplerFacingSign)).is_equal(-1)
	assert_float(float(drippler.DripplerHorizontalVelocityPx.x)).is_less(0.0)

	# Out-of-bounds anchor resets ai[2] to 0 and re-anchors.
	drippler.ResetDripplerStateForTest()
	drippler.SetDripplerAnchorForTest(drippler.global_position + Vector3(2.0, 0.0, 0.0))
	drippler.SetDripplerCycleForTest(5.0, 1)
	drippler.AdvanceDripplerForTest(1)
	assert_float(float(drippler.DripplerCycle)).is_equal(0.0)
	drippler.AdvanceDripplerForTest(1)
	assert_float(float(drippler.DripplerCycle)).override_failure_message(
		"After re-anchor the next in-bounds tick increments ai[2]").is_equal(1.0)

	# Daytime: cycle frozen and zero horizontal velocity gets a 1.5 px/tick kick.
	world.DayCycleNode.SetMinutes(600.0)
	drippler.ResetDripplerStateForTest()
	drippler.SetDripplerCycleForTest(5.0, 1)
	drippler.SetDripplerVelocityForTest(Vector3.ZERO, 0.0)
	drippler.AdvanceDripplerForTest(1)
	assert_float(float(drippler.DripplerCycle)).is_equal(5.0)
	var day_vx: float = float(drippler.DripplerHorizontalVelocityPx.x)
	assert_bool(absf(day_vx) > 0.0 and absf(day_vx) <= 1.5001).override_failure_message(
		"Daytime horizontal kick should be within (-1.5, 1.5] and non-zero, got %f" % day_vx).is_true()
	world.DayCycleNode.SetMinutes(60.0)

	# Hit resets ai[2] to 0.
	drippler.ResetDripplerStateForTest()
	drippler.SetDripplerCycleForTest(40.0, 1)
	drippler.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	assert_float(float(drippler.DripplerCycle)).override_failure_message(
		"justHit must reset ai[2] to 0").is_equal(0.0)

	await Helper.dispose_world(self, world)
