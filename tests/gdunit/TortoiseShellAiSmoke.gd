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

func _collider_half_height(enemy: Node, fallback: float = 0.4) -> float:
	var collider_node = enemy.get_node_or_null("HitCollider")
	if collider_node != null and collider_node.shape != null:
		var shape = collider_node.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		elif shape is CapsuleShape3D:
			return shape.height * 0.5
		elif shape is SphereShape3D:
			return shape.radius
	return fallback

func test_tortoise_shelly_ai039_walk_charge_stats_and_sprites() -> void:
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

	# Giant Tortoise (153): 470 HP / 30 DEF / 80 DMG, AI_039 walk and charge stats.
	world.SpawnManager.SpawnMinion("GiantTortoise", ground_pos + Vector3(4.0, 0.2, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var giant: Node = _find_enemy("GiantTortoise")
	assert_object(giant).override_failure_message("Failed to spawn GiantTortoise").is_not_null()
	if giant == null:
		await Helper.dispose_world(self, world)
		return
	giant.set_physics_process(false)
	assert_bool(bool(giant.IsTortoise)).is_true()
	assert_bool(bool(giant.IsShellyTortoise)).is_false()
	assert_bool(bool(giant.IsIceTortoise)).is_false()
	assert_bool(bool(giant.IsFlying)).is_false()
	assert_int(int(giant.Health.MaxHealth)).is_equal(470)
	assert_int(int(giant.Health.Defense)).is_equal(30)
	assert_int(int(giant.ContactDamage)).is_equal(80)
	var sprite = giant.get_node_or_null("Hd2dSprite")
	assert_object(sprite).override_failure_message("GiantTortoise missing Hd2dSprite").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_153")
		assert_int(int(sprite.TotalFrames)).is_equal(8)
	var ai_node = giant.get_node_or_null("Ai")
	if ai_node != null:
		assert_bool(ai_node.is_physics_processing()).is_false()

	# Use open air above the spawn terrain so the deterministic walk test is not
	# blocked by terrain bumps in different world-generation layouts.
	var arena: Vector3 = ground_pos + Vector3(0.0, 30.0, 0.0)
	giant.global_position = arena
	player.global_position = arena + Vector3(4.0, 0.0, 0.0)
	giant.ResetTortoiseStateForTest()
	giant.SetTortoiseVelocityForTest(Vector3.ZERO)
	giant.AdvanceTortoiseForTest(1)
	assert_float(float(giant.TortoiseStateNumber)).is_equal(0.0)
	assert_float(float(giant.TortoiseTimer)).is_equal_approx(1.0, 0.01)
	var start_x: float = giant.global_position.x
	var start_horizontal := absf(player.global_position.x - giant.global_position.x)
	giant.AdvanceTortoiseForTest(20)
	var end_horizontal := absf(player.global_position.x - giant.global_position.x)
	var walk_vel: Vector3 = giant.TortoiseVelocityPx
	assert_float(walk_vel.x).override_failure_message(
		"AI_039 walk should accelerate toward +X target, got %.3f" % walk_vel.x).is_between(0.8, 1.05)
	assert_float(giant.global_position.x).override_failure_message(
		"Tortoise should walk toward +X player").is_greater(start_x + 0.1)
	assert_bool(end_horizontal < start_horizontal).override_failure_message(
		"Tortoise horizontal distance should shrink").is_true()
	assert_int(int(giant.TortoiseFacingSign)).is_equal(1)

	# Charge state 3 first tick: boosts defense x2 and contact damage x2 in Classic.
	giant.SetTortoiseStateForTest(3.0, 0.0, 0.0)
	giant.SetTortoiseVelocityForTest(Vector3.ZERO)
	giant.SetTortoiseHeadingForTest(1.0, 0.0)
	giant.AdvanceTortoiseForTest(1)
	assert_float(float(giant.TortoiseStateNumber)).is_equal(3.0)
	assert_float(float(giant.TortoiseTimer)).is_equal(2.0)
	assert_float(float(giant.TortoiseSpin)).is_equal_approx(0.3, 0.001)
	assert_float(float(giant.TortoiseRotationRadians)).is_equal_approx(0.6, 0.001)
	assert_float(giant.TortoiseChargeHorizontalPx.length()).is_greater(1.0)
	assert_int(int(giant.Health.Defense)).is_equal(60)
	assert_int(int(giant.ContactDamage)).is_equal(160)
	var giant_model = giant.get_node_or_null("Enemy3dModel")
	assert_object(giant_model).override_failure_message(
		"GiantTortoise model missing for AI_039 roll").is_not_null()
	if giant_model != null:
		assert_float(giant_model.rotation.z).override_failure_message(
			"AI_039 model roll should mirror -RotationRadians").is_equal_approx(-0.6, 0.001)

	# Returning through state 0 restores base defense/damage and Classic
	# knockback resistance (vanilla 0.3 -> repo inverted 0.7).
	giant.SetTortoiseStateForTest(0.0, 0.0, 0.0)
	giant.AdvanceTortoiseForTest(1)
	assert_int(int(giant.Health.Defense)).is_equal(30)
	assert_int(int(giant.ContactDamage)).is_equal(80)
	assert_float(float(giant.Health.KnockbackResistance)).is_equal_approx(0.7, 0.001)
	if giant_model != null:
		assert_float(giant_model.rotation.z).is_equal_approx(0.0, 0.001)

	# Expert charge damage is defDamage*2*0.9 = 144; defense still x2.
	world.SetWorldDifficulty("Expert")
	giant.SetTortoiseStateForTest(3.0, 0.0, 0.0)
	giant.SetTortoiseVelocityForTest(Vector3.ZERO)
	giant.SetTortoiseHeadingForTest(1.0, 0.0)
	giant.AdvanceTortoiseForTest(1)
	assert_int(int(giant.Health.Defense)).is_equal(60)
	assert_int(int(giant.ContactDamage)).is_equal(144)
	giant.SetTortoiseStateForTest(0.0, 0.0, 0.0)
	giant.AdvanceTortoiseForTest(1)
	assert_int(int(giant.ContactDamage)).is_equal(80)
	assert_float(float(giant.Health.KnockbackResistance)).is_equal_approx(0.73, 0.001)
	world.SetWorldDifficulty("Classic")

	# Damage folds knockback into AI velocity and resets state to walking on next tick.
	giant.ResetTortoiseStateForTest()
	giant.TakeDamage(1, Vector3(1.0, 0.0, 0.0), 4.0, 0)
	assert_float(float(giant.TortoiseVelocityPx.length())).override_failure_message(
		"AI_039 knockback should fold into Tortoise velocity").is_greater(0.01)
	giant.SetTortoiseStateForTest(3.0, 20.0, 0.3)
	giant.AdvanceTortoiseForTest(1)
	assert_float(float(giant.TortoiseStateNumber)).is_equal(0.0)
	assert_int(int(giant.Health.Defense)).is_equal(30)

	# Ice Tortoise (154): shares AI_039 with ice flag/sprite/stats.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("IceTortoise", ground_pos + Vector3(4.0, 0.2, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var ice: Node = _find_enemy("IceTortoise")
	assert_object(ice).override_failure_message("Failed to spawn IceTortoise").is_not_null()
	if ice != null:
		ice.set_physics_process(false)
		assert_bool(bool(ice.IsTortoise)).is_true()
		assert_bool(bool(ice.IsIceTortoise)).is_true()
		assert_bool(bool(ice.IsShellyTortoise)).is_false()
		assert_int(int(ice.Health.MaxHealth)).is_equal(400)
		assert_int(int(ice.Health.Defense)).is_equal(28)
		assert_int(int(ice.ContactDamage)).is_equal(55)
		var ice_sprite = ice.get_node_or_null("Hd2dSprite")
		assert_object(ice_sprite).is_not_null()
		if ice_sprite != null:
			assert_str(str(ice_sprite.SpriteName)).is_equal("NPC_154")
			assert_int(int(ice_sprite.TotalFrames)).is_equal(8)

	# Giant Shelly (496/497): 50 HP / 12 DEF / 16 DMG, 60 tick windup, x2 Classic charge.
	for shelly_id in ["GiantShelly", "GiantShelly2"]:
		await _clear_entities()
		world.SpawnManager.SpawnMinion(shelly_id, ground_pos + Vector3(4.0, 0.2, 0.0))
		await get_tree().process_frame
		await get_tree().process_frame
		var shelly: Node = _find_enemy(shelly_id)
		assert_object(shelly).override_failure_message("Failed to spawn %s" % shelly_id).is_not_null()
		if shelly == null:
			continue
		shelly.set_physics_process(false)
		assert_bool(bool(shelly.IsTortoise)).is_true()
		assert_bool(bool(shelly.IsShellyTortoise)).is_true()
		assert_int(int(shelly.Health.MaxHealth)).is_equal(50)
		assert_int(int(shelly.Health.Defense)).is_equal(12)
		assert_int(int(shelly.ContactDamage)).is_equal(16)
		var expected_sprite := "NPC_496" if shelly_id == "GiantShelly" else "NPC_497"
		var shelly_sprite = shelly.get_node_or_null("Hd2dSprite")
		assert_object(shelly_sprite).is_not_null()
		if shelly_sprite != null:
			assert_str(str(shelly_sprite.SpriteName)).is_equal(expected_sprite)
			assert_int(int(shelly_sprite.TotalFrames)).is_equal(12)
		shelly.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		shelly.ResetTortoiseStateForTest()
		shelly.SetTortoiseVelocityForTest(Vector3.ZERO)
		shelly.SetTortoiseStateForTest(1.0, 0.0, 0.0)
		shelly.AdvanceTortoiseForTest(59)
		assert_float(float(shelly.TortoiseStateNumber)).override_failure_message(
			"Shelly windup should not end before 60 ticks").is_equal(1.0)
		assert_float(float(shelly.TortoiseTimer)).is_equal_approx(29.5, 0.01)
		shelly.AdvanceTortoiseForTest(1)
		assert_float(float(shelly.TortoiseStateNumber)).is_equal(3.0)
		shelly.AdvanceTortoiseForTest(1)
		assert_int(int(shelly.Health.Defense)).is_equal(24)
		assert_int(int(shelly.ContactDamage)).override_failure_message(
			"Giant Shelly charge uses vanilla num616 1.5 (16*1.5=24)").is_equal(24)

	# Fresh Expert spawn: defDamage/defDefense must remain unscaled 80/30
	# (charge damage 144, not 288) and knockback resistance x0.9.
	world.SetWorldDifficulty("Expert")
	await _clear_entities()
	world.SpawnManager.SpawnMinion("GiantTortoise", ground_pos + Vector3(4.0, 0.2, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var expert_giant: Node = _find_enemy("GiantTortoise")
	assert_object(expert_giant).override_failure_message(
		"Failed to spawn Expert GiantTortoise").is_not_null()
	if expert_giant != null:
		expert_giant.set_physics_process(false)
		expert_giant.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		expert_giant.ResetTortoiseStateForTest()
		expert_giant.SetTortoiseVelocityForTest(Vector3.ZERO)
		expert_giant.AdvanceTortoiseForTest(1)
		assert_int(int(expert_giant.ContactDamage)).override_failure_message(
			"Expert state0 must use unscaled vanilla defDamage 80").is_equal(80)
		assert_int(int(expert_giant.Health.Defense)).is_equal(30)
		assert_float(float(expert_giant.Health.KnockbackResistance)).is_equal_approx(0.73, 0.001)
		expert_giant.SetTortoiseStateForTest(3.0, 0.0, 0.0)
		expert_giant.SetTortoiseVelocityForTest(Vector3.ZERO)
		expert_giant.SetTortoiseHeadingForTest(1.0, 0.0)
		expert_giant.AdvanceTortoiseForTest(1)
		assert_int(int(expert_giant.ContactDamage)).override_failure_message(
			"Expert GiantTortoise charge must be defDamage*2*0.9=144").is_equal(144)
		assert_int(int(expert_giant.Health.Defense)).is_equal(60)

	await _clear_entities()
	world.SpawnManager.SpawnMinion("GiantShelly", ground_pos + Vector3(4.0, 0.2, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var expert_shelly: Node = _find_enemy("GiantShelly")
	assert_object(expert_shelly).override_failure_message(
		"Failed to spawn Expert GiantShelly").is_not_null()
	if expert_shelly != null:
		expert_shelly.set_physics_process(false)
		expert_shelly.global_position = arena
		player.global_position = arena + Vector3(4.0, 0.0, 0.0)
		expert_shelly.ResetTortoiseStateForTest()
		expert_shelly.SetTortoiseVelocityForTest(Vector3.ZERO)
		expert_shelly.AdvanceTortoiseForTest(1)
		assert_int(int(expert_shelly.ContactDamage)).is_equal(16)
		assert_float(float(expert_shelly.Health.KnockbackResistance)).is_equal_approx(0.325, 0.001)
		expert_shelly.SetTortoiseStateForTest(3.0, 0.0, 0.0)
		expert_shelly.SetTortoiseVelocityForTest(Vector3.ZERO)
		expert_shelly.SetTortoiseHeadingForTest(1.0, 0.0)
		expert_shelly.AdvanceTortoiseForTest(1)
		assert_int(int(expert_shelly.ContactDamage)).override_failure_message(
			"Expert Giant Shelly charge must be 16*1.5*0.9=21").is_equal(21)

	await Helper.dispose_world(self, world)
