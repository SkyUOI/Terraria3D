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

func test_mimic_and_ice_mimic_ai025() -> void:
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
	var ground_pos: Vector3 = player.global_position
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("Mimic", player.global_position + Vector3(4.5, 0.2, 0.0))
	var mimic: Node = _find_enemy("Mimic")
	assert_object(mimic).override_failure_message("Failed to spawn Mimic").is_not_null()
	if mimic == null:
		await Helper.dispose_world(self, world)
		return
	mimic.set_physics_process(false)
	assert_bool(bool(mimic.IsMimic)).is_true()
	assert_bool(bool(mimic.IsFlying)).is_false()
	assert_int(int(mimic.Health.MaxHealth)).is_equal(500)
	assert_int(int(mimic.Health.Defense)).is_equal(30)
	assert_int(int(mimic.ContactDamage)).is_equal(80)
	var sprite = mimic.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("Mimic missing Hd2dSprite").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_85")
		assert_int(int(sprite.TotalFrames)).is_equal(18)
	var ai_node = mimic.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Dormant mimic at known floor spot: player outside the 100 px trigger box.
	var floor_y: float = ground_pos.y - 0.725
	var half_height := 0.4
	var collider_node = mimic.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			half_height = shape.size.y * 0.5
		elif shape is CapsuleShape3D:
			half_height = shape.height * 0.5
		elif shape is SphereShape3D:
			half_height = shape.radius
	mimic.global_position = Vector3(ground_pos.x, floor_y + half_height, ground_pos.z)
	var dbg_space = world.get_world_3d().direct_space_state
	var dbg_q = PhysicsRayQueryParameters3D.create(mimic.global_position + Vector3(0, 1.0, 0), mimic.global_position + Vector3(0, -2.0, 0))
	dbg_q.exclude = [mimic.get_rid()]
	mimic.ResetMimicStateForTest()
	mimic.SetMimicVelocityForTest(Vector3.ZERO)
	player.global_position = ground_pos + Vector3(5.0, 0.0, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	mimic.AdvanceMimicForTest(5)
	mimic.AdvanceMimicForTest(4)
	assert_float(float(mimic.MimicAwake)).override_failure_message(
		"Mimic must stay dormant while player is outside trigger box").is_equal(0.0)
	var band := int(mimic.MimicDepthBand)
	assert_bool(band >= 1 and band <= 3).override_failure_message(
		"Mimic ai[3] depth band must be 1..3, got %d" % band).is_true()

	# Player enters expanded box -> wakes; next 12 grounded ticks trigger low jump.
	player.global_position = mimic.global_position + Vector3(2.0, 0.5, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	mimic.AdvanceMimicForTest(1)
	assert_float(float(mimic.MimicAwake)).override_failure_message(
		"Player within 100px box must wake Mimic").is_equal(1.0)
	mimic.AdvanceMimicForTest(11)
	assert_int(int(mimic.MimicJumpCycle)).is_equal(0)
	assert_float(float(mimic.MimicGroundTimer)).is_equal(11.0)
	mimic.AdvanceMimicForTest(1)
	assert_int(int(mimic.MimicJumpCycle)).override_failure_message(
		"Mimic low jump should advance ai[1] to 1").is_equal(1)
	var jump_velocity: Vector3 = mimic.MimicVelocityPx
	assert_float(jump_velocity.x).override_failure_message(
		"Mimic low jump horizontal speed 3.5 px/tick toward player").is_equal_approx(3.5, 0.001)
	assert_float(jump_velocity.y).override_failure_message(
		"Mimic low jump vertical speed 4 px/tick").is_equal_approx(4.0, 0.001)
	# Next airborne tick applies 0.3 px/tick^2 gravity.
	mimic.AdvanceMimicForTest(1)
	assert_float(float(mimic.MimicVelocityPx.y)).override_failure_message(
		"Airborne Mimic gravity should reduce upward velocity by 0.3").is_equal_approx(3.7, 0.01)

	# Damage wakes a dormant mimic.
	mimic.ResetMimicStateForTest()
	player.global_position = mimic.global_position + Vector3(5.0, 0.0, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	mimic.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	mimic.AdvanceMimicForTest(1)
	assert_float(float(mimic.MimicAwake)).override_failure_message(
		"Damaged Mimic must wake").is_equal(1.0)

	# Ice Mimic (NPC 629) shares AI_025 and stats/sprite.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("IceMimic", player.global_position + Vector3(4.0, 0.2, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var ice: Node = _find_enemy("IceMimic")
	assert_object(ice).override_failure_message("Failed to spawn IceMimic").is_not_null()
	if ice != null:
		ice.set_physics_process(false)
		assert_bool(bool(ice.IsMimic)).is_true()
		assert_bool(bool(ice.IsFlying)).is_false()
		assert_int(int(ice.Health.MaxHealth)).is_equal(500)
		assert_int(int(ice.Health.Defense)).is_equal(30)
		assert_int(int(ice.ContactDamage)).is_equal(80)
		var ice_sprite = ice.get_node_or_null("Hd2dSprite")
		assert_object(ice_sprite).is_not_null()
		if ice_sprite != null:
			assert_str(str(ice_sprite.SpriteName)).is_equal("NPC_629")
			assert_int(int(ice_sprite.TotalFrames)).is_equal(6)
		# Initial AI_025 ai[3]==0 setup: +8px (0.25wu) X offset then forced band 1.
		ice.ResetMimicStateForTest()
		ice.SetMimicVelocityForTest(Vector3.ZERO)
		ice.global_position = Vector3(ground_pos.x, 36.0, ground_pos.z)
		var ice_start_x: float = ice.global_position.x
		ice.AdvanceMimicForTest(1)
		assert_int(int(ice.MimicDepthBand)).override_failure_message(
			"IceMimic type 629 must force ai[3]=1").is_equal(1)
		assert_float(ice.global_position.x).override_failure_message(
			"AI_025 initial setup must shift X by +8px (0.25 wu)").is_equal_approx(
				ice_start_x + 0.25, 0.02)

	await Helper.dispose_world(self, world)
