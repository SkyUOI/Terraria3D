extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_in_group(group: String) -> Node:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null

func _clear_combat() -> void:
	for group in ["enemy", "boss_projectile", "magic_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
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

func _spawn_golem(world: Node, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion("RockGolem", pos)
	var enemy := _find_enemy("RockGolem")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.velocity = Vector3.ZERO
		var ai_node = enemy.get_node_or_null("Ai")
		if ai_node != null:
			ai_node.set_physics_process(false)
			ai_node.set_process(false)
		enemy.global_position = pos
	return enemy

func _place_golem(enemy: Node, x: float, z: float, floor_y: float, heading: Vector3) -> void:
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

func test_rock_golem_631_profile_charge_persistent_shot_and_goodworld_boulder() -> void:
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
	world.SpawnManager.MaxSpawns = 200
	await _clear_combat()

	# High open arena above the surface.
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
	_fill_box(tool, Vector3i(cx - 12, fy - 1, cz - 8), Vector3i(cx + 12, fy, cz + 8), stone)
	_fill_box(tool, Vector3i(cx - 12, fy + 1, cz - 8), Vector3i(cx + 12, fy + 8, cz + 8), 0)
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

	var golem := _spawn_golem(world, Vector3(base_x, floor_y + 1.2, base_z))
	assert_object(golem).is_not_null()
	if golem == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(golem.IsAi003Fighter)).is_true()
	assert_bool(bool(golem.Ai003HasRockGolem)).is_true()
	assert_float(float(golem.Ai003BaseMaxSpeedPx)).is_equal_approx(0.9, 0.001)
	assert_bool(bool(golem.Ai003DoorPushAllowed)).is_false()
	assert_int(int(golem.Health.MaxHealth)).is_equal(1000)
	assert_int(int(golem.Health.Defense)).is_equal(35)
	assert_int(int(golem.ContactDamage)).is_equal(85)
	assert_float(float(golem.Health.KnockbackResistance)).is_equal_approx(0.9, 0.001)
	assert_bool(bool(golem.IsFlying)).is_false()
	var sprite = golem.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_631")
		assert_int(int(sprite.TotalFrames)).is_equal(21)
	var model_count := 0
	for child in golem.get_children():
		if str(child.name) == "Enemy3dModel":
			model_count += 1
	assert_int(model_count).is_equal(1)

	# Far standby: ai[2] remains 0 and ai[3] rises toward 65.
	_place_golem(golem, base_x, base_z, floor_y, Vector3.RIGHT)
	player.global_position = golem.global_position + Vector3(12.0, 0.0, 0.0)
	golem.AdvanceAi003FighterForTest(1)
	assert_float(float(golem.Ai003Ai2)).is_equal_approx(0.0, 0.001)
	assert_float(float(golem.Ai003Ai3)).is_greater_equal(65.0)

	# Near + LOS: enters ai[2]=100, ai[3]=0.
	_place_golem(golem, base_x, base_z, floor_y, Vector3.RIGHT)
	player.global_position = golem.global_position + Vector3(-3.0, 0.0, 0.0)
	golem.AdvanceAi003FighterForTest(1)
	assert_float(float(golem.Ai003Ai2)).is_equal_approx(100.0, 0.001)
	# First manual tick after ResetAi003FighterForTest has no previous position,
	# so the shared stuck counter may increment the zeroed ai[3] by one.
	assert_float(float(golem.Ai003Ai3)).is_less_equal(1.0)

	# Runtime charge tick at ai[2]=83 -> 84 fires hostile Projectile 909.
	_place_golem(golem, base_x, base_z, floor_y, Vector3.RIGHT)
	golem.SetAi003FighterStateForTest(0.0, 0.0, 83.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	player.global_position = golem.global_position + Vector3(-3.0, 0.0, 0.0)
	golem.AdvanceAi003FighterForTest(1)
	assert_float(float(golem.Ai003Ai2)).is_equal_approx(84.0, 0.001)
	assert_int(int(golem.Ai003RockGolemShotsFired)).is_equal(1)
	assert_int(int(golem.Ai003RockGolemLastShotDamage)).is_equal(20)
	assert_float(float(golem.Ai003RockGolemLastShotVelocityPx.length())).is_equal_approx(8.0, 0.01)
	var rock = _find_in_group("rock_golem_projectile909")
	assert_object(rock).override_failure_message(
		"Rock Golem ai[2] 84 should spawn Projectile 909").is_not_null()
	if rock != null:
		rock.set_physics_process(false)
		assert_str(str(rock.SpriteName)).is_equal("Projectile_909")
		assert_int(int(rock.SpriteFrames)).is_equal(6)
		assert_bool(int(rock.SpriteFrame) >= 1 and int(rock.SpriteFrame) <= 6).is_true()
		assert_int(int(rock.Damage)).is_equal(20)
		assert_int(int(rock.Ai0)).is_equal(0)
		assert_int(int(rock.TimeLeftTicks)).is_equal(3600)
		var initial_velocity: Vector3 = rock.VelocityPxPerTick
		assert_float(initial_velocity.length()).is_equal_approx(8.0, 0.01)
		rock.AdvanceRockForTest(1)
		assert_int(int(rock.Ai0)).is_equal(1)
		assert_int(int(rock.TimeLeftTicks)).is_equal(3579)
		var next_velocity: Vector3 = rock.VelocityPxPerTick
		assert_float(next_velocity.y).is_equal_approx(initial_velocity.y + 0.7, 0.001)
		assert_float(next_velocity.x).is_equal_approx(initial_velocity.x, 0.001)
		assert_bool(rock.is_queued_for_deletion()).is_false()
		rock.queue_free()
	await get_tree().process_frame

	# Expert difficulty scales the raw 20 projectile damage x2.
	world.SetWorldDifficulty("Expert")
	_place_golem(golem, base_x, base_z, floor_y, Vector3.RIGHT)
	golem.SetAi003FighterStateForTest(0.0, 0.0, 83.0, 0.0, Vector3.ZERO, Vector3.RIGHT)
	player.global_position = golem.global_position + Vector3(-3.0, 0.0, 0.0)
	golem.AdvanceAi003FighterForTest(1)
	assert_int(int(golem.Ai003RockGolemShotsFired)).is_equal(1)
	assert_int(int(golem.Ai003RockGolemLastShotDamage)).is_equal(40)
	var expert_rock = _find_in_group("rock_golem_projectile909")
	assert_object(expert_rock).is_not_null()
	if expert_rock != null:
		expert_rock.set_physics_process(false)
		assert_int(int(expert_rock.Damage)).is_equal(40)
		expert_rock.queue_free()
	await get_tree().process_frame

	# GoodWorld death: spawns Projectile 99 Boulder at center with vanilla
	# damage 70/knockback 10 and AI_025 rolling-boulder fields. The hook
	# mirrors WorldPlan.GetGoodWorld without depending on uncommitted test helpers.
	world.SetWorldDifficulty("Classic")
	golem.SetRockGolemGoodWorldSpawnOverrideForTest(true)
	golem.TakeDamage(9999, Vector3.ZERO, 0.0, 0)
	var boulder = _find_in_group("rock_golem_boulder")
	assert_object(boulder).override_failure_message(
		"GoodWorld Rock Golem death should spawn Projectile 99 Boulder").is_not_null()
	if boulder != null:
		assert_int(int(boulder.Damage)).is_equal(70)
		assert_float(float(boulder.Knockback)).is_equal_approx(10.0, 0.001)
		assert_str(str(boulder.SpriteName)).is_equal("Projectile_99")
		assert_float(float(boulder.LifeSeconds)).is_equal_approx(60.0, 0.001)
		assert_float(float(boulder.TerrainBounceDamping)).is_equal_approx(0.2, 0.001)
		assert_float(float(boulder.TerrainBounceMinSpeedPx)).is_equal_approx(5.0, 0.001)
		assert_bool(bool(boulder.TerrainBounceStrictThreshold)).is_true()
		assert_bool(bool(boulder.KillOnSideTerrainHit)).is_true()
		assert_float(float(boulder.HorizontalRollAccelerationPx)).is_equal_approx(0.05, 0.001)
		assert_float(float(boulder.HorizontalRollMaxSpeedPx)).is_equal_approx(7.0, 0.001)
		assert_float(float(boulder.CollisionRadius)).is_equal_approx(31.0 * 0.03125 * 0.5, 0.001)
	assert_int(int(golem.Ai003RockGolemBouldersSpawned)).is_equal(1)
	golem.SetRockGolemGoodWorldSpawnOverrideForTest(false)

	await _clear_combat()
	await Helper.dispose_world(self, world)
