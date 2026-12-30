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

func _spawn_enemy(world: Node, type_id: String, pos: Vector3) -> Node:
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

func _count_models(enemy: Node) -> int:
	var count := 0
	for child in enemy.get_children():
		if str(child.name) == "Enemy3dModel":
			count += 1
	return count

func test_vampire_159_and_vampirebat_158_ai_transforms_and_stats() -> void:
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
	world.DayCycleNode.SetMinutes(0.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.StopEclipse()
	world.WorldEvents.EndBloodMoon()
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	# Open air 20 m above the surface avoids terrain/tree LOS intersections.
	var air_anchor: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = air_anchor

	# Spawned VampireBat 158: vanilla 0.75 knockback multiplier maps to 0.25 resistance.
	var bat := _spawn_enemy(world, "VampireBat", air_anchor + Vector3(10.0, 0.0, 0.0))
	assert_object(bat).is_not_null()
	if bat == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(bat.IsDemon)).override_failure_message(
		"VampireBat must run AI_014").is_true()
	assert_bool(bool(bat.Ai014IsVampireBat)).is_true()
	assert_bool(bool(bat.Ai014UsesWater)).is_false()
	assert_int(int(bat.Health.MaxHealth)).is_equal(750)
	assert_int(int(bat.Health.Defense)).is_equal(32)
	assert_int(int(bat.ContactDamage)).is_equal(60)
	assert_float(float(bat.Health.KnockbackResistance)).is_equal_approx(0.25, 0.001)
	assert_bool(bool(bat.IsFlying)).is_true()
	var bat_sprite = bat.get_node_or_null("Hd2dSprite")
	assert_object(bat_sprite).is_not_null()
	if bat_sprite != null:
		assert_str(str(bat_sprite.SpriteName)).is_equal("NPC_158")
		assert_int(int(bat_sprite.TotalFrames)).is_equal(4)
	assert_int(_count_models(bat)).is_equal(1)

	# Night AI_014 steering toward player far to the left: -0.2 px/tick, ai[1] += 2.
	player.global_position = air_anchor
	bat.global_position = air_anchor + Vector3(10.0, 0.0, 0.0)
	bat.ResetDemonStateForTest()
	bat.AdvanceDemonForTest(1)
	var bat_velocity: Vector3 = bat.DemonVelocityPxPerTick
	assert_float(bat_velocity.x).override_failure_message(
		"VampireBat should accelerate 0.2 px/tick toward player").is_equal_approx(-0.2, 0.0001)
	assert_float(bat.DemonHoverTimer).override_failure_message(
		"VampireBat ai[1] increments twice per tick").is_equal_approx(2.0, 0.001)
	assert_int(int(bat.DemonAttackTimer)).is_equal(0)

	# Day above surface: flee right and up (target is left) at 0.2 each.
	world.DayCycleNode.SetMinutes(600.0)
	assert_bool(bool(world.DayCycleNode.IsNight)).is_false()
	bat.global_position = air_anchor + Vector3(10.0, 0.0, 0.0)
	bat.ResetDemonStateForTest()
	player.global_position = air_anchor
	bat.AdvanceDemonForTest(1)
	bat_velocity = bat.DemonVelocityPxPerTick
	assert_float(bat_velocity.x).override_failure_message(
		"VampireBat daytime flee flips horizontal away from player").is_equal_approx(0.2, 0.0001)
	assert_float(bat_velocity.y).override_failure_message(
		"VampireBat daytime flee rises upward").is_equal_approx(0.2, 0.0001)

	# Solar Eclipse suppresses daytime flee and restores normal chase.
	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(world.WorldEvents.StartEclipse()).is_true()
	bat.global_position = air_anchor + Vector3(10.0, 0.0, 0.0)
	bat.ResetDemonStateForTest()
	player.global_position = air_anchor + Vector3(0.0, -3.0, 0.0)
	bat.AdvanceDemonForTest(1)
	bat_velocity = bat.DemonVelocityPxPerTick
	assert_float(bat_velocity.x).override_failure_message(
		"Solar Eclipse must suppress VampireBat horizontal flee").is_equal_approx(-0.2, 0.0001)
	assert_float(bat_velocity.y).override_failure_message(
		"Solar Eclipse must suppress VampireBat upward flee").is_equal_approx(-0.2, 0.0001)
	world.WorldEvents.StopEclipse()
	world.DayCycleNode.SetMinutes(0.0)

	# Bat -> Vampire Transform(159): within 200 px, bat bottom above player's feet,
	# clear LOS. Preserves health ratio, velocity and becomes grounded AI_003.
	world.DayCycleNode.SetMinutes(0.0)
	bat.global_position = air_anchor + Vector3(2.0, 2.0, 0.0)
	player.global_position = air_anchor
	bat.Health.CurrentHealth = 300
	bat.ResetDemonStateForTest()
	bat.AdvanceDemonForTest(1)
	assert_str(str(bat.TypeId)).override_failure_message(
		"VampireBat should transform into Vampire within 200 px above player").is_equal("Vampire")
	assert_bool(bool(bat.IsDemon)).is_false()
	assert_bool(bool(bat.IsAi003Fighter)).is_true()
	assert_bool(bool(bat.Ai003HasVampire)).is_true()
	assert_bool(bool(bat.Ai003DoorPushAllowed)).is_true()
	assert_bool(bool(bat.Ai003DayDiscouragedImmune)).is_false()
	assert_float(float(bat.Ai003BaseMaxSpeedPx)).is_equal_approx(6.0, 0.001)
	assert_int(int(bat.Health.MaxHealth)).is_equal(750)
	assert_int(int(bat.Health.CurrentHealth)).override_failure_message(
		"Transform must preserve health ratio 300/750").is_equal(300)
	assert_int(int(bat.Health.Defense)).is_equal(24)
	assert_int(int(bat.ContactDamage)).is_equal(80)
	assert_float(float(bat.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	assert_bool(bool(bat.IsFlying)).is_false()
	assert_int(int(bat.DemonVampireTransforms)).is_equal(1)
	var transform_velocity: Vector3 = bat.Ai003VelocityPx
	assert_float(transform_velocity.x).override_failure_message(
		"Transform must preserve bat velocity").is_equal_approx(-0.2, 0.0001)
	assert_float(transform_velocity.y).is_equal_approx(-0.2, 0.0001)
	assert_float(float(bat.Ai003Ai1)).override_failure_message(
		"AI_014 continues one ai[1] increment after Transform(159)").is_equal_approx(1.0, 0.001)
	var vampire_sprite = bat.get_node_or_null("Hd2dSprite")
	assert_object(vampire_sprite).is_not_null()
	if vampire_sprite != null:
		assert_str(str(vampire_sprite.SpriteName)).is_equal("NPC_159")
		assert_int(int(vampire_sprite.TotalFrames)).is_equal(15)
	assert_int(_count_models(bat)).is_equal(1)
	await _clear_combat()

	# Vampire -> VampireBat Transform(158): center distance > 300 px.
	world.DayCycleNode.SetMinutes(0.0)
	player.global_position = air_anchor
	var vampire := _spawn_enemy(world, "Vampire", air_anchor + Vector3(12.0, 0.0, 0.0))
	assert_object(vampire).is_not_null()
	if vampire != null:
		assert_bool(bool(vampire.IsAi003Fighter)).is_true()
		assert_bool(bool(vampire.Ai003HasVampire)).is_true()
		assert_int(int(vampire.Health.MaxHealth)).is_equal(750)
		assert_int(int(vampire.Health.Defense)).is_equal(24)
		assert_int(int(vampire.ContactDamage)).is_equal(80)
		assert_float(float(vampire.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
		assert_bool(bool(vampire.IsFlying)).is_false()
		# Within 300 px (8 m = 256 px) does not revert.
		player.global_position = air_anchor + Vector3(4.0, 0.0, 0.0)
		vampire.ResetAi003FighterForTest(Vector3.LEFT)
		vampire.AdvanceAi003FighterForTest(1)
		assert_str(str(vampire.TypeId)).override_failure_message(
			"Vampire must not revert at 256 px").is_equal("Vampire")
		assert_int(int(vampire.Ai003VampireBatTransforms)).is_equal(0)

		# Move player far (>300 px) and transform. Health 450/750 preserved.
		player.global_position = air_anchor
		vampire.global_position = air_anchor + Vector3(12.0, 0.0, 0.0)
		vampire.Health.CurrentHealth = 450
		vampire.ResetAi003FighterForTest(Vector3.LEFT)
		vampire.AdvanceAi003FighterForTest(1)
		assert_str(str(vampire.TypeId)).override_failure_message(
			"Vampire should revert to VampireBat beyond 300 px").is_equal("VampireBat")
		assert_bool(bool(vampire.IsAi003Fighter)).is_false()
		assert_bool(bool(vampire.IsDemon)).is_true()
		assert_bool(bool(vampire.Ai014IsVampireBat)).is_true()
		assert_int(int(vampire.Ai003VampireBatTransforms)).is_equal(1)
		assert_int(int(vampire.Health.MaxHealth)).is_equal(750)
		assert_int(int(vampire.Health.CurrentHealth)).override_failure_message(
			"Transform must preserve health ratio 450/750").is_equal(450)
		assert_int(int(vampire.Health.Defense)).is_equal(32)
		assert_int(int(vampire.ContactDamage)).is_equal(60)
		assert_float(float(vampire.Health.KnockbackResistance)).is_equal_approx(0.25, 0.001)
		assert_bool(bool(vampire.IsFlying)).is_true()
		var bat_sprite_after = vampire.get_node_or_null("Hd2dSprite")
		assert_object(bat_sprite_after).is_not_null()
		if bat_sprite_after != null:
			assert_str(str(bat_sprite_after.SpriteName)).is_equal("NPC_158")
			assert_int(int(bat_sprite_after.TotalFrames)).is_equal(4)
		assert_int(_count_models(vampire)).is_equal(1)
		var reverted_velocity: Vector3 = vampire.DemonVelocityPxPerTick
		assert_float(reverted_velocity.x).override_failure_message(
			"Transform must preserve Vampire AI velocity").is_equal_approx(-0.07, 0.01)
		# Next bat AI tick increments ai[1] by two and keeps type (>200 px away).
		vampire.AdvanceDemonForTest(1)
		assert_str(str(vampire.TypeId)).is_equal("VampireBat")
		assert_float(float(vampire.DemonHoverTimer)).is_equal_approx(2.0, 0.001)
		# Integrated _PhysicsProcess branch drives the reverted bat toward player.
		var auto_start_x := float(vampire.global_position.x)
		vampire.set_physics_process(true)
		for _i in range(12):
			await get_tree().physics_frame
		vampire.set_physics_process(false)
		assert_bool(is_instance_valid(vampire)).is_true()
		if is_instance_valid(vampire):
			assert_str(str(vampire.TypeId)).is_equal("VampireBat")
			assert_float(vampire.global_position.x).override_failure_message(
				"Auto _PhysicsProcess VampireBat should chase player to the left").is_less(
					auto_start_x - 0.05)

	await _clear_combat()
	await Helper.dispose_world(self, world)
