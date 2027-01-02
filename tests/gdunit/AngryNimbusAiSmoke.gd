extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities_and_projectiles() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_angry_nimbus_ai049_steering_rain_projectile_and_hit() -> void:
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
	await _clear_entities_and_projectiles()
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
	player.Health = 100000
	player.HealthMax = 100000
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	world.SpawnManager.MaxSpawns = 200

	world.SpawnManager.SpawnMinion("AngryNimbus", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var cloud: Node = _find_enemy("AngryNimbus")
	assert_object(cloud).override_failure_message("Failed to spawn AngryNimbus").is_not_null()
	if cloud == null:
		await Helper.dispose_world(self, world)
		return
	cloud.set_physics_process(false)
	# The cloud may already have fired while settling above the player before the
	# test froze its physics process; clear those projectiles and measure deltas.
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	var shots_before := int(cloud.AngryNimbusShotsFired)
	await get_tree().process_frame
	assert_bool(bool(cloud.IsAngryNimbus)).is_true()
	assert_bool(bool(cloud.IsFlying)).is_true()
	assert_int(int(cloud.Health.MaxHealth)).is_equal(300)
	assert_int(int(cloud.Health.Defense)).is_equal(24)
	assert_int(int(cloud.ContactDamage)).is_equal(50)
	var c_sprite = cloud.get_node_or_null("Hd2dSprite")
	assert_object(c_sprite).is_not_null()
	if c_sprite != null:
		assert_str(str(c_sprite.SpriteName)).is_equal("NPC_250")
		assert_int(int(c_sprite.TotalFrames)).is_equal(4)
	var c_ai = cloud.get_node_or_null("Ai")
	if c_ai != null:
		assert_bool(c_ai.is_physics_processing()).is_false()

	# Vanilla IdleSounds 1/700 legacy (29,41..43) ambient cue (deterministic roll hook).
	cloud.ResetAngryNimbusStateForTest()
	cloud.AngryNimbusAmbientSoundRollOverride = 0
	cloud.AdvanceAngryNimbusForTest(1)
	assert_int(int(cloud.AngryNimbusAmbientSoundCount)).override_failure_message(
		"Angry Nimbus ambient sound should play when 1/700 roll hits").is_equal(1)
	var ambient_style := int(cloud.AngryNimbusLastAmbientSoundStyle)
	assert_int(ambient_style).override_failure_message(
		"Angry Nimbus ambient sound style should be 41..43").is_between(41, 43)

	# Steering toward the point 200 px above player center: 0.25 accel on both target axes.
	cloud.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	cloud.ResetAngryNimbusStateForTest()
	cloud.SetAngryNimbusVelocityForTest(Vector3.ZERO)
	cloud.AdvanceAngryNimbusForTest(1)
	var v: Vector3 = cloud.AngryNimbusVelocityPx
	assert_float(v.x).override_failure_message(
		"Angry Nimbus X accel should be 0.25, got %f" % v.x).is_equal_approx(0.25, 0.002)
	assert_float(v.y).override_failure_message(
		"Angry Nimbus Y accel should be 0.25 toward point above player, got %f" % v.y).is_equal_approx(0.25, 0.002)
	assert_float(absf(v.z)).is_less(0.001)
	assert_int(int(cloud.AngryNimbusShotsFired) - shots_before).is_equal(0)
	cloud.AdvanceAngryNimbusForTest(18)
	assert_float(cloud.AngryNimbusVelocityPx.length()).is_between(1.0, 4.2)

	# Cloud above and overlapping player: 9th counted tick fires Projectile 264.
	cloud.global_position = player.global_position + Vector3(0.0, 2.0, 0.0)
	cloud.ResetAngryNimbusStateForTest()
	cloud.SetAngryNimbusVelocityForTest(Vector3.ZERO)
	cloud.AdvanceAngryNimbusForTest(8)
	assert_int(int(cloud.AngryNimbusShotsFired) - shots_before).override_failure_message(
		"Angry Nimbus must not fire before ai[0] > 8").is_equal(0)
	assert_float(float(cloud.AngryNimbusAttackCounter)).is_equal(8.0)
	cloud.AdvanceAngryNimbusForTest(1)
	assert_int(int(cloud.AngryNimbusShotsFired) - shots_before).override_failure_message(
		"Angry Nimbus must fire at ai[0] > 8").is_equal(1)
	assert_float(float(cloud.AngryNimbusAttackCounter)).is_equal(0.0)
	var shot: Node = null
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile) and str(projectile.SpriteName) == "Projectile_264":
			shot = projectile
			break
	assert_object(shot).override_failure_message("Projectile 264 Rain Nimbus not spawned").is_not_null()
	if shot != null:
		assert_int(int(shot.Damage)).is_equal(20)
		assert_float(float(shot.LifeSeconds)).is_equal_approx(1.0, 0.01)
		var shot_vel: Vector3 = shot.Velocity
		assert_float(shot_vel.x).is_equal_approx(0.0, 0.01)
		assert_float(shot_vel.y).override_failure_message(
			"Rain Nimbus must fall downward at 5*2 px/tick, got %f" % shot_vel.y).is_equal_approx(
			-10.0 * 0.03125 * 60.0, 0.5)
		var origin: Vector3 = cloud.AngryNimbusLastShotOrigin
		assert_float(origin.y).is_less(cloud.global_position.y)
		# Move the shot well above the player before letting physics frames run so
		# the downward trail/shimmer tests do not hit the frozen player early.
		shot.global_position = cloud.global_position + Vector3(0.0, 10.0, 0.0)
		# Projectile 264 downward dust/rotation update per fixed tick (rotation pi).
		var dust_before := int(shot.Vanilla264DustTicks)
		for _p in range(2):
			await get_tree().physics_frame
		assert_int(int(shot.Vanilla264DustTicks)).override_failure_message(
			"Projectile 264 downward flight should emit Dust 54 trail").is_greater(dust_before)
		assert_float(float(shot.Vanilla264Rotation)).is_equal_approx(PI, 0.1)
		var shot_sprite = shot.get_node_or_null("HazardSprite")
		if shot_sprite != null:
			assert_float(shot_sprite.rotation.z).override_failure_message(
				"Projectile 264 sprite roll should mirror -Rotation").is_equal_approx(-PI, 0.1)
		# Full Shimmer on bottom cell flips downward velocity upward.
		world.FluidSystem.AddFluidBox("TestRainNimbusShimmer", 4,
			shot.global_position + Vector3(0.0, -0.2, 0.0), Vector3(8.0, 8.0, 8.0))
		shot.Velocity = Vector3(0.0, -10.0 * 0.03125 * 60.0, 0.0)
		var shimmer_before := int(shot.Vanilla264ShimmerFlips)
		for _p in range(2):
			await get_tree().physics_frame
		assert_int(int(shot.Vanilla264ShimmerFlips)).override_failure_message(
			"Projectile 264 should flip once in full Shimmer").is_greater(shimmer_before)
		assert_float(shot.Velocity.y).override_failure_message(
			"Projectile 264 Shimmer flip should reverse downward velocity").is_greater(0.0)
		# Hit player: 20 damage; penetrate=-1 keeps projectile alive through hit.
		shot.Velocity = Vector3.ZERO
		shot.global_position = player.global_position + Vector3(0.0, 0.7, 0.0)
		player.Health = 100000
		player.ResetDamageInvincibilityForTest()
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(100000 - int(player.Health)).override_failure_message(
			"Rain Nimbus hit should deal 20 damage").is_equal(20)
		assert_object(shot).override_failure_message(
			"Projectile 264 penetrate=-1 should remain active after hit").is_not_null()
		assert_bool(is_instance_valid(shot) and not shot.is_queued_for_deletion()).override_failure_message(
			"Projectile 264 should not queue free on first player hit").is_true()

	# Cloud below the player does not count/fire.
	cloud.global_position = player.global_position + Vector3(0.0, -2.0, 0.0)
	cloud.ResetAngryNimbusStateForTest()
	cloud.SetAngryNimbusVelocityForTest(Vector3.ZERO)
	cloud.AdvanceAngryNimbusForTest(10)
	assert_float(float(cloud.AngryNimbusAttackCounter)).is_equal(0.0)
	assert_int(int(cloud.AngryNimbusShotsFired) - shots_before).is_equal(1)

	await Helper.dispose_world(self, world)
