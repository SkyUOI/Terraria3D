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

func test_flying_fish_and_antlions_ai044() -> void:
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("FlyingFish", player.global_position + Vector3(0.0, 40.0, 0.0))
	var fish: Node = _find_enemy("FlyingFish")
	assert_object(fish).override_failure_message("Failed to spawn FlyingFish").is_not_null()
	if fish == null:
		await Helper.dispose_world(self, world)
		return
	fish.set_physics_process(false)
	assert_bool(bool(fish.IsFlyingProwler)).is_true()
	assert_int(int(fish.FlyingProwlerKind)).is_equal(1)
	assert_bool(bool(fish.IsFlying)).is_true()
	assert_int(int(fish.Health.MaxHealth)).is_equal(20)
	assert_int(int(fish.Health.Defense)).is_equal(4)
	assert_int(int(fish.ContactDamage)).is_equal(9)
	var sprite = fish.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_224")
		assert_int(int(sprite.TotalFrames)).is_equal(4)
	var ai_node = fish.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Open-air chase: player 10 world units (320 px) to +X, CanHit true resets ai[0]=90.
	fish.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
	player.global_position = fish.global_position + Vector3(10.0, -0.8, 0.0)
	player.velocity = Vector3.ZERO
	fish.ResetFlyingProwlerStateForTest()
	var distance_before: float = fish.global_position.distance_to(player.global_position)
	fish.AdvanceFlyingProwlerForTest(60)
	assert_float(float(fish.FlyingProwlerTimer)).override_failure_message(
		"Line of sight should keep AI_044 ai[0] at 90").is_equal(90.0)
	var velocity_px: Vector3 = fish.FlyingProwlerVelocityPx
	assert_float(velocity_px.x).override_failure_message(
		"Flying Fish should accelerate toward player on +X").is_between(0.5, 3.05)
	assert_float(absf(velocity_px.y)).is_less_equal(1.05)
	assert_bool(fish.global_position.distance_to(player.global_position) < distance_before).is_true()

	# Knockback is folded into AI velocity.
	fish.ResetFlyingProwlerStateForTest()
	fish.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_bool(fish.FlyingProwlerVelocityPx.length() > 0.01).override_failure_message(
		"FlyingProwler knockback should fold into AI velocity").is_true()

	# Vanilla 224 targets player top (NPC.cs 26075) while self reference is
	# center. Put fish 0.3wu above player center and 1.1wu above player root:
	# player top is still +0.356wu above fish -> vertical velocity accelerates
	# up; player-center targeting would accelerate down.
	player.global_position = player.global_position + Vector3(0.0, 30.0, 0.0)
	fish.global_position = player.global_position + Vector3(0.0, 1.1, 0.0)
	fish.ResetFlyingProwlerStateForTest()
	fish.SetFlyingProwlerStateForTest(10.0, Vector3.ZERO, 1, 1)
	fish.AdvanceFlyingProwlerForTest(1)
	assert_float(fish.FlyingProwlerVelocityPx.y).override_failure_message(
		"Flying Fish vertical target must use player top, causing upward acceleration").is_equal_approx(0.01, 0.001)

	# Vanilla FindFrame 62414-62423 fish pitch: velocity (2, 1) -> rotation
	# -sign(vx)*vy*0.2 = -0.2 rad, mapped to model -Z roll +0.2.
	fish.global_position = player.global_position + Vector3(10.0, 1.1, 0.0)
	fish.ResetFlyingProwlerStateForTest()
	fish.SetFlyingProwlerStateForTest(10.0, Vector3(2.0, 1.0, 0.0), 1, 1)
	fish.AdvanceFlyingProwlerForTest(1)
	assert_float(float(fish.FlyingProwlerRotationRadians)).override_failure_message(
		"Flying Fish pitch should follow finalized vy with -vx sign").is_equal_approx(-0.2, 0.001)
	var fish_model = fish.get_node_or_null("Enemy3dModel")
	assert_object(fish_model).override_failure_message(
		"Flying Fish missing 3D model for pitch roll").is_not_null()
	if fish_model != null:
		assert_float(fish_model.rotation.z).override_failure_message(
			"Flying Fish model roll should mirror -RotationRadians").is_equal_approx(0.2, 0.001)

	# Flying Antlion (581) and Giant Flying Antlion (509) share AI_044.
	var roster := [
		["FlyingAntlion", "NPC_581", 9, 2, 60, 8, 29],
		["GiantFlyingAntlion", "NPC_509", 9, 3, 90, 12, 34],
	]
	for entry in roster:
		await _clear_entities()
		world.SpawnManager.SpawnMinion(str(entry[0]), player.global_position + Vector3(0.0, 40.0, 0.0))
		var mob: Node = _find_enemy(str(entry[0]))
		assert_object(mob).override_failure_message("Failed to spawn " + str(entry[0])).is_not_null()
		if mob == null:
			continue
		mob.set_physics_process(false)
		assert_bool(bool(mob.IsFlyingProwler)).is_true()
		assert_int(int(mob.FlyingProwlerKind)).is_equal(int(entry[3]))
		assert_int(int(mob.Health.MaxHealth)).is_equal(int(entry[4]))
		assert_int(int(mob.Health.Defense)).is_equal(int(entry[5]))
		assert_int(int(mob.ContactDamage)).is_equal(int(entry[6]))
		var s = mob.get_node_or_null("Hd2dSprite")
		assert_object(s).is_not_null()
		if s != null:
			assert_str(str(s.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(s.TotalFrames)).is_equal(int(entry[2]))
		# Antlion AI_044 rotation = incoming velocity.X * 0.1 (before accel)
		# mapped to model -Z roll.
		mob.global_position = player.global_position + Vector3(0.0, 40.0, 0.0)
		player.global_position = mob.global_position + Vector3(10.0, -0.8, 0.0)
		mob.ResetFlyingProwlerStateForTest()
		mob.SetFlyingProwlerStateForTest(10.0, Vector3(2.0, 0.0, 0.0), 1, 1)
		mob.AdvanceFlyingProwlerForTest(1)
		assert_float(float(mob.FlyingProwlerRotationRadians)).override_failure_message(
			str(entry[0]) + " rotation should use incoming velocity X 2 * 0.1").is_equal_approx(0.2, 0.001)
		var model = mob.get_node_or_null("Enemy3dModel")
		assert_object(model).override_failure_message(
			str(entry[0]) + " missing 3D model for roll").is_not_null()
		if model != null:
			assert_float(model.rotation.z).override_failure_message(
				str(entry[0]) + " model roll should mirror -RotationRadians").is_equal_approx(-0.2, 0.001)

	await Helper.dispose_world(self, world)
