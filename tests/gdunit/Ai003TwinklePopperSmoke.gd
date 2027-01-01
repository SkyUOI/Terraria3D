extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _half_height(enemy: Node) -> float:
	var collider = enemy.get_node_or_null("HitCollider")
	if collider != null and collider.shape != null:
		var shape = collider.shape
		if shape is BoxShape3D:
			return shape.size.y * 0.5
		if shape is CapsuleShape3D:
			return shape.height * 0.5
		if shape is SphereShape3D:
			return shape.radius
	return 0.85

func _clear_enemies() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "lunar_enemy_dust",
			"boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _lunar_enemies(type_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			out.append(node)
	return out

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func test_twinkle_popper_409_ai003_child_spawn_launch_and_knockback() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_enemies()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	# Noon on the surface: 409 is NotDiscouraged (day-immune).
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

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
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 14),
		Vector3i(cx + 14, fy, cz + 14), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 14),
		Vector3i(cx + 14, fy + 20, cz + 14), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame

	var popper = world.SpawnManager.SpawnLunarEnemy(
		"StardustTwinklePopper", floor_center + Vector3(-2.0, 0.9, 0.0),
		"StardustPillar")
	assert_object(popper).override_failure_message(
		"Failed to spawn StardustTwinklePopper 409").is_not_null()
	if popper == null:
		await Helper.dispose_world(self, world)
		return
	popper.global_position = Vector3(floor_center.x - 2.0,
		floor_center.y + _half_height(popper) + 0.02, floor_center.z)
	popper.velocity = Vector3.ZERO
	assert_bool(bool(popper.IsLunarAi003TwinklePopper)).is_true()
	assert_bool(bool(popper.IsFlying)).is_false()
	assert_bool(bool(popper.LunarAi003TwinklePopperDoorPushAllowed)).is_false()
	assert_float(float(popper.LunarAi003TwinklePopperMaxSpeedPx)).is_equal_approx(2.0, 0.001)
	assert_int(int(popper.Health.MaxHealth)).is_equal(800)
	assert_int(int(popper.Health.Defense)).is_equal(40)
	assert_int(int(popper.ContactDamage)).is_equal(70)
	assert_float(float(popper.Health.KnockbackResistance)).is_equal_approx(0.6, 0.001)
	assert_float(float(popper.LunarAi003TwinklePopperAi1)).is_equal_approx(0.0, 0.001)
	assert_float(float(popper.LunarAi003TwinklePopperAi2)).is_equal_approx(0.0, 0.001)
	assert_int(int(popper.LunarAi003TwinklePopperSpawns)).is_equal(0)
	var sprite = popper.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_409")
		assert_int(int(sprite.TotalFrames)).is_equal(11)

	# Real _PhysicsProcess: attack triggers ai1=60/ai2 code and fires one
	# Twinkle (NPC 410) on the tick ai1 reaches 30 (~30 physics frames).
	popper.ResetLunarAi003TwinklePopperStateForTest()
	popper.set_physics_process(true)
	var spawned := false
	for _i in range(50):
		await get_tree().physics_frame
		if int(popper.LunarAi003TwinklePopperSpawns) >= 1:
			spawned = true
			break
	assert_bool(spawned).override_failure_message(
		"Twinkle Popper should spawn a Twinkle child at ai1==30").is_true()
	popper.set_physics_process(false)
	assert_int(int(popper.LunarAi003TwinklePopperSpawns)).is_equal(1)
	assert_float(float(popper.LunarAi003TwinklePopperAi1)).is_between(26.0, 30.0)
	assert_float(float(popper.LunarAi003TwinklePopperAi2)).is_between(1.0, 5.0)
	assert_bool(bool(popper.LunarAi003TwinklePopperDespawnEncouraged)).is_false()
	var child_offset: Vector3 = popper.LunarAi003TwinklePopperLastChildOffsetPx
	assert_float(child_offset.x).is_equal_approx(0.0, 0.01)
	assert_float(child_offset.y).is_equal_approx(11.0, 0.01)
	assert_float(child_offset.z).is_equal_approx(0.0, 0.01)
	var launch_px: Vector3 = popper.LunarAi003TwinklePopperLastChildVelocityPx
	assert_float(launch_px.x).override_failure_message(
		"Twinkle child should launch toward player (+X)").is_greater(1.5)
	assert_float(launch_px.y).override_failure_message(
		"Twinkle child should launch upward with -6 screen boost").is_greater(4.5)

	var children := _lunar_enemies("StardustTwinkle")
	assert_int(children.size()).override_failure_message(
		"expected one spawned StardustTwinkle child").is_equal(1)
	if children.size() == 1:
		var child = children[0]
		child.set_physics_process(false)
		assert_bool(bool(child.IsLunarAi026)).is_true()
		assert_bool(bool(child.IsLunarAi026StardustTwinkle)).is_true()
		assert_int(int(child.Health.MaxHealth)).is_equal(200)
		assert_int(int(child.Health.Defense)).is_equal(10)
		assert_int(int(child.ContactDamage)).is_equal(80)
		assert_str(str(child.PillarTypeId)).is_equal("StardustPillar")
		var child_sprite = child.get_node_or_null("Hd2dSprite")
		assert_object(child_sprite).is_not_null()
		if child_sprite != null:
			assert_str(str(child_sprite.SpriteName)).is_equal("NPC_410")
			assert_int(int(child_sprite.TotalFrames)).is_equal(5)
		var child_v: Vector3 = child.LunarAi026VelocityPx
		assert_float(child_v.x).is_equal_approx(launch_px.x, 0.6)
		assert_float(child_v.y).is_equal_approx(launch_px.y, 0.6)
		# Child bottom placed at parent center -> center +11px * .03125.
		var dy: float = float(child.global_position.y) - float(popper.global_position.y)
		assert_float(dy).override_failure_message(
			"child center should spawn above parent center (dy=" + str(dy) + ")").is_between(0.15, 1.2)

	# OnDamage folds knockback: vanilla knockBackResist .4 -> repo resistance
	# .6 -> kbScale .4 -> +2.0 world/s -> 2.0/(.03125*60)=+1.0667 px/tick.
	# Defense 40 reduces 100 damage to 80.
	var hp_before: int = int(popper.Health.CurrentHealth)
	var vx_before: float = Vector3(popper.LunarAi003TwinklePopperVelocityPx).x
	popper.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	var vx_after: float = Vector3(popper.LunarAi003TwinklePopperVelocityPx).x
	assert_int(hp_before - int(popper.Health.CurrentHealth)).is_equal(80)
	assert_float(vx_after - vx_before).override_failure_message(
		"Twinkle Popper knockback should fold +1.0667 px/tick").is_equal_approx(
			1.0666667, 0.03)
	await _clear_enemies()
	await Helper.dispose_world(self, world)
